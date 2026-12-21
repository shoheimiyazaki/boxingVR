"""B3: A1 の上位の候補を、既存の小さな日本語の言語モデルで選び直す（docs/plans/OFFLINE_COMMENTARY_PLAN.md §4）。

    py tools/commentary/bench/bench.py ... --engine b3=tools/commentary/b3/b3.py:B3Engine

A1 が場面の特徴で上位 CANDIDATES 個を出し、言語モデルが「ここまでの台詞の流れ」に続けて一番自然な候補を選ぶ。
点 = 候補の 1 字あたりの対数尤度（流れを前に置いた条件つき）＋ A1 の点 × A1_WEIGHT。学習し直しはしない（一番安い確かめ）。
モデルは環境変数 B3_MODEL（既定 llm-jp/llm-jp-3-150m）。CPU で動かす。決定的（乱数を使わない）。
"""
import os
import sys
from pathlib import Path

import torch
from transformers import AutoModelForCausalLM, AutoTokenizer

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "bench"))
import bench  # noqa: E402

MODEL = os.environ.get("B3_MODEL", "llm-jp/llm-jp-3-150m")
CANDIDATES = 16     # A1 の上位から選び直す数
HISTORY = 6         # 流れとして前に置く台詞の数
A1_WEIGHT = 0.05    # A1 の点（満点 10.5 前後）を足す重み。言語モデルの点（1 字あたり -1〜-4）と同じくらいの幅にする
# 言語モデルは前の台詞に似た候補ほど自然と見る（言い直しを選ぶ）。前の 5 台詞と 8 字の組がこの割合以上重なる候補は外す
# （外さないと、同じ 8 字の繰り返しが A1 の 3.4 % → 6.9 %。corpus-200 b10、2026-12-19。20 試合では 0.3 で 6.7 %）。
MAX_OVERLAP = float(os.environ.get("B3_MAX_OVERLAP", "0.3"))


class B3Engine:
    def __init__(self, items):
        from collections import defaultdict
        self.by_seat = defaultdict(list)
        for it in items:
            self.by_seat[it["seat"]].append(it)
        torch.set_num_threads(max(1, (os.cpu_count() or 2) // 2))
        self.tok = AutoTokenizer.from_pretrained(MODEL)
        self.lm = AutoModelForCausalLM.from_pretrained(MODEL, torch_dtype=torch.float32).eval()

    @torch.no_grad()
    def loglik(self, prefix, texts):
        """prefix に続く各 text の、1 字あたりの対数尤度。"""
        pre = self.tok(prefix, add_special_tokens=True)["input_ids"]
        out = []
        for t in texts:
            ids = self.tok(t, add_special_tokens=False)["input_ids"]
            x = torch.tensor([pre + ids])
            logp = torch.log_softmax(self.lm(x).logits[0, :-1], dim=-1)
            tgt = x[0, 1:]
            lp = logp[torch.arange(len(tgt)), tgt][len(pre) - 1:].sum().item()
            out.append(lp / max(1, len(t)))
        return out

    def say(self, cx):
        scored = []
        for cand in bench.a1_scored(self.by_seat, cx.row, cx.used, cx.recent, cx.parts, cx.org, cx.techs, cx.pair):
            g = bench.ngrams(cx.render(cand[2]))
            if g and len(g & cx.recent) / len(g) >= MAX_OVERLAP:
                continue
            scored.append(cand)
            if len(scored) == CANDIDATES:
                break
        if not scored:
            raise RuntimeError("A1 の候補がありません")
        rendered = [cx.render(it) for _, _, it in scored]
        prefix = "格闘技の実況中継。\n" + "".join(f"「{h}」\n" for h in cx.history[-HISTORY:]) + "「"
        lm = self.loglik(prefix, [t + "」" for t in rendered])
        best = max(range(len(scored)), key=lambda i: (lm[i] + A1_WEIGHT * scored[i][0], -i))
        return scored[best][2]
