"""ライブの版の言葉: 先を知らない実況と解説が、試合を見ながら話す。番組の時計を進めながら、LLM に「いままで」だけを渡して続きを書かせる。

- 映像が動いている間: ひと息ぶんずつ書かせ、声の実際の長さだけ時計を進める。話の途中で大きな出来事が起きたら、文の区切り（間に合わなければ言葉の途中）で切り、
  その出来事を渡して次を書かせる。先を知らないので、切れ方も驚き方も本物になる。
- 時計を止めた間: 言葉に合わせて画面が待つ。止めた絵・スロー・図のどれを見ながら言うかを、台詞ごとに選ばせる。
- 読み: 時計を止めるたびに、2 人が「次に止めるまでに起きること」を 1 つずつ賭ける。起きたらその場で当たり、起きないまま次に止まれば外れ。
- 様子（間合い・息・ふらつき）は、変わったときだけ渡す。毎回渡していた時は「肩で息です」を 3 回続けて読み上げた（2026-12-25）。

1 試合 = 1 つの会話（claude を起動したまま問いを流し込む）。問いと答えは calls.jsonl に残し、問いが同じ所までは聞き直さない。
"""
import json
import os
import re
import subprocess

import director
from record import COUNT, SIDES, STRONG, gap

SEATS = {"実況": "announcer", "解説": "commentator"}
VOICE = {"announcer": ("Haruto", ((1.12, 1.0), (1.2, 1.04), (1.3, 1.09), (1.36, 1.16))), "commentator": ("Haruka", ((1.08, 1.0), (1.13, 1.02), (1.2, 1.05), (1.26, 1.1)))}  # 熱（0〜3）ごとの速さと高さ
REACT = .14  # 出来事から声が出るまで [s]
BAN = r"VGV|ボット|物理|セル|ダメージ|シミュ|％|%|スタミナ|意識レベル|プロンプト|JSON"
SWINGS = {"scheitelhau": "頭への振り下ろし", "men-do-tsuki": "頭・胴・突きの連続", "men-tsuki": "頭から突きへの連続", "men-do": "頭から胴への連続", "gyaku-kesa": "斜めの振り上げ", "kesa": "斜めの振り下ろし", "zornhau": "斜めの振り下ろし", "zwerchhau": "横の振り", "do": "胴への横の振り", "stich": "突き", "tsuki": "突き", "men": "頭への振り下ろし"}


def swing(b, move):
    from record import MOVES
    return MOVES.get(move) or next((v for k, v in SWINGS.items() if k in move.lower()), "振り" if b.armed else "拳")


def log(b):
    """試合の出来事を時刻の順に [(時刻, 大きな出来事か, 文)]。"""
    out, n = [], b.names
    landed = {(h["by"], round(h["t"], 2)) for h in b.hits}
    for h in b.hits:
        how = "（強い当たり）" if b.big(h) >= STRONG else "（受けた）" if not h["clean"] else "（軽い）"
        nth = sum(x["by"] == h["by"] and x["where"] == h["where"] and x["clean"] and x["t"] <= h["t"] for x in b.hits)
        quiet = not any(h["t"] - 2.5 < x["t"] < h["t"] for x in b.hits)  # 静けさを破った一発は、軽くても、いまの言葉を切る（「まだ動かない」と言う間に当たっていた）
        out.append((h["t"], b.big(h) >= STRONG or (quiet and h["t"] > 1), f"{b.say_hit(h).replace('（受けられた）', '')}{how}" + (f" {h['where']}へは {nth} 発目" if h["clean"] and nth > 1 else "")))
    for t, who, _, move in b.moves:
        if move == "Feint":
            out.append((t + .1, False, f"{n[who]}が、打つふりだけをした"))
        elif not any(s == who and -.05 < x - t < .95 for s, x in landed):
            out.append((t + .6, None, f"{n[who]}の{swing(b, move)}"))  # None は空振り（seen が 1 行にまとめる）
    for t, who, note in b.near:
        g = gap(note)
        if g:
            out.append((t, False, f"{n[who]}がかわした。{g[0]}まで {g[1]} センチ"))
    for t, who, _ in b.parries:
        out.append((t, False, f"{n[who]}が、相手の武器を受け止めた"))
    out += [(t + .01, False, f"{n[who]}は、相手が打っている最中に当てた") for t, who in b.counters]
    out += [(x["t"], True, f"{n[x['who']]}の{x['part']}が" + ("折れた" if x["what"] == "骨" else "断たれた")) for x in b.breaks]
    for d in b.downs:
        who = n[d["who"]]
        out.append((d["t"], True, f"{who}が倒れた"))
        out += [(d["t"] + k * COUNT, False, f"数え {k}") for k in range(1, 11) if b.counted and d["t"] + k * COUNT < (d["up"] or b.end + .1)]
        if d["up"]:
            out.append((d["up"], True, f"{who}が立ち上がった" + (f"（{d['count']} まで数えた所）" if b.counted else "")))
    for k, (a, z) in enumerate(b.rounds):
        out.append((a, k > 0, f"第 {k + 1} ラウンド開始のゴング" if b.counted else "試合開始"))
        if z < b.end - .01:
            out.append((z, True, f"第 {k + 1} ラウンド終了のゴング。休みは {b.rounds[k + 1][0] - z:.0f} 秒" if k + 1 < len(b.rounds) else f"第 {k + 1} ラウンド終了のゴング"))
    out.append((b.end, True, "試合終了。" + ((f"K.O. で" if "K.O" in b.finish else "") + f"{n[b.winner]}の勝ち" if b.winner else "引き分け")))
    return sorted(out, key=lambda e: e[0])


def level(x, names):
    return next(text for least, text in names if x >= least)


def now(b, t, floor=False):
    """その瞬間に見える様子 {何の様子か: 言葉}。"""
    at = {s: b.at(s, t) for s in SIDES}
    old = {s: b.at(s, max(0, t - 1.2)) for s in SIDES}
    dx, dz = at["blue"]["head_x"] - at["red"]["head_x"], at["blue"]["head_z"] - at["red"]["head_z"]
    far = max(.01, (dx * dx + dz * dz) ** .5)
    rows = {"2 人の間": level(far, ((3, "遠く離れている"), (1.9, "踏み込まないと届かない"), (1.1, "一歩で届く"), (0, "手の届く近さ")) if not b.armed else ((3.6, "遠く離れている"), (2.4, "踏み込めば刃が届く"), (1.4, "刃の届く間合い"), (0, "体がぶつかる近さ")))}
    mid = [(b.at("red", 0)[k] + b.at("blue", 0)[k]) / 2 for k in ("head_x", "head_z")]
    for s, sign in (("red", 1), ("blue", -1)):
        x, y = at[s], old[s]
        go = sign * ((x["head_x"] - y["head_x"]) * dx + (x["head_z"] - y["head_z"]) * dz) / far
        rope = 2.65 - max(abs(x["head_x"] - mid[0]), abs(x["head_z"] - mid[1]))
        rows |= {f"{b.names[s]}の{k}": v for k, v in {
            "動き": "倒れている" if x["state"] != "Standing" else "ロープを背負っている" if not floor and rope < .6 else ("前へ出ている" if go > 0 else "下がっている") if abs(go) > .3 else "足を止めている",
            "息": level(x["stamina"], ((.7, "整っている"), (.45, "上がってきた"), (.22, "荒い"), (-1, "切れていて、動きが重い"))),
            # 倒れている人に「足もとはしっかり」と渡すと、立ったと読まれた（2026-12-25）
            **({"足もと": level(x["consciousness"], ((.93, "しっかりしている"), (.6, "少しふらついている"), (-1, "大きくふらついている")))} if x["state"] == "Standing" else
               {"意識": level(x["consciousness"], ((.8, "ある"), (.3, "ぼんやりしている"), (-1, "無い")))}),
            "傷": level(x["blood_lost"], ((.15, "血がだいぶ流れている"), (.04, "血が出ている"), (-1, "目立つ傷は無い")))}.items()}
    return rows


def cause(b, d):
    """倒れた理由から、画面に出ない細かい秒を落とす。"""
    return re.sub(r"倒れる [\d.]+ 秒前から", "倒れる少し前から", re.sub(r"[\d.]+ 秒後に倒れた", "そのすぐ後に倒れた", b.say_cause(d)))


SYSTEM = """あなたは、格闘技の放送席に並んで座る 2 人の言葉を書きます。

実況は{announcer}さん。{announcer_who}
解説は{commentator}さん。{commentator_who}

この番組の場:
- 2 人も視聴者も、この試合を初めて見ています。先に何が起きるかは誰も知りません。あなたに届くのも、いまこの瞬間までに起きたことだけです。
- 実況は、目の前で起きたことに、その場で声が出る人です。視聴者は画面を見ています。実況の声で、いま何を見ればいいかと、何が起きたかが分かります。
- 解説は、見えたことから次を読む人です。
- 2 人は、起きたことを報告するだけの人ではありません。次の瞬間に何が起きるかを、視聴者と一緒に待っています。
- 2 人の手元には、映像を止めるボタンと、巻き戻すボタンがあります。止めている間は、試合の時間も止まっています。
- 時計を止めるたびに、2 人は「次に時計を止めるまでに起きること」を 1 つずつ読みます。これは 2 人の勝負です。同じ物は読みません。声に出して言い、画面には札で出ます。試合を見ていれば誰にでも、起きたかどうかが分かる形にします（誰が、何をするか）。
  読んだことが起きたら、その場で当たり。起きないまま次に時計が止まれば、外れです。「〜しない」「〜できない」という読みは、次に時計が止まるまでそのままなら当たりです。外れるのが普通です。先を知らないのですから。
- 視聴者は、この 2 人の選手を今日初めて見ます。格闘技の細かい言葉も知りません。画面の字（選手の表・当たった場所・時間）は、視聴者が自分で読めます。

話し方:
- 耳で聞いて一度で分かる、短い話し言葉。声は 1 秒に約 7 字です。画面の字幕にもなります。
- 知らないことは言い切らない。選手の気持ちや狙いは、見えたことからの見立てとして言う。
- 数は、届いた記録にある数だけを、同じ意味で使う。
- heat は声の熱です。0 は落ち着いた声、1 は身を乗り出した声、2 は張り上げた声、3 は叫び（1 試合に数えるほどしか無い声）。

答えは、毎回 JSON だけを書きます。
{{"lines": [{{"who": "実況" か "解説", "scene": 番号（時計を止めている時だけ）, "say": "…", "heat": 0〜3}}, …], "reads": [{{"who": "実況" か "解説", "text": "画面の札に出す読み（16 字まで）"}}], "settled": [{{"id": 読みの番号, "hit": true か false}}]}}
reads と settled は、無ければ空にします。

{rules}

{people}"""


class Mind:
    """1 試合ぶんの会話。"""

    def __init__(self, root, system, model):
        self.path, self.model = f"{root}/calls.jsonl", model
        self.system_file = f"{root}/system.md"
        old = [json.loads(x) for x in open(self.path, encoding="utf-8")] if os.path.exists(self.path) else []
        same = os.path.exists(self.system_file) and open(self.system_file, encoding="utf-8").read() == system and old and old[0].get("model") == model
        open(self.system_file, "w", encoding="utf-8").write(system)
        self.old, self.done, self.proc, self.cost = old if same else [], [], None, 0.0

    def ask(self, prompt):
        i = len(self.done)
        if i < len(self.old) and self.old[i]["prompt"] == prompt:
            r = self.old[i]
        else:
            self.old = []
            r = {"prompt": prompt, "reply": self._send(prompt), "model": self.model}
        self.done.append(r)
        with open(self.path, "w", encoding="utf-8") as f:
            f.writelines(json.dumps(x, ensure_ascii=False) + "\n" for x in self.done)
        return r["reply"]

    def _send(self, prompt):
        if os.environ.get("NIGHT_WRITER") == "desk":
            return director.by_hand(prompt, open(self.system_file, encoding="utf-8").read())
        if not self.proc:
            if self.done:  # 途中から聞き直す: 新しい会話に、ここまでのやりとりを先に見せる
                prompt = "ここまでの問いと、あなたの答えです。\n\n" + "\n\n".join(f"[問い]\n{x['prompt']}\n[答え]\n{x['reply']}" for x in self.done) + "\n\n[いまの問い]\n" + prompt
            self.proc = subprocess.Popen(f'claude -p --model {self.model} --input-format stream-json --output-format stream-json --verbose --system-prompt-file "{self.system_file}" --tools "" --setting-sources "" --strict-mcp-config', shell=True, stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, env=os.environ | {"CLAUDECODE": ""})
        self.proc.stdin.write((json.dumps({"type": "user", "message": {"role": "user", "content": [{"type": "text", "text": prompt}]}}, ensure_ascii=False) + "\n").encode())
        self.proc.stdin.flush()
        for raw in self.proc.stdout:
            try:
                x = json.loads(raw)
            except ValueError:
                continue
            if x.get("type") == "result":
                if x.get("is_error"):
                    raise RuntimeError(f"書き手の答えが失敗しました: {str(x.get('result'))[:300]}")
                self.cost = x.get("total_cost_usd", self.cost)
                return x["result"]
        raise RuntimeError("書き手が途中で終わりました")

    def close(self):
        if self.proc:
            self.proc.stdin.close()
            self.proc.wait(30)


class Broadcast:
    """番組の時計。play と stop を順に呼ぶと、区間（segs）・台詞（lines）・読み（reads）ができる。"""

    def __init__(self, b, mind, url, floor=False):
        self.b, self.mind, self.url, self.floor = b, mind, url, floor
        self.log, self.told, self.looks = log(b), -1.0, {}  # told: 試合のどこまでを書き手に伝えたか。looks: 前に伝えた様子
        self.segs, self.lines, self.reads = [], [], []
        self.t, self.p, self.note = 0.0, 0.0, ""  # 番組の終わり・声の次の始まり・切れた台詞の知らせ

    # ---- 問い ----
    def seen(self, t):
        fresh = [(x, major, text) for x, major, text in self.log if self.told < x <= t + 1e-6]
        rows = [f"- {'いま' if t - x < .35 else f'{t - x:.0f} 秒前' if t - x >= 1 else '少し前'}: {text}" for x, major, text in fresh if major is not None]
        missed = [text for _, major, text in fresh if major is None]
        if missed:
            rows.append("- 当たらなかった物: " + "、".join(f"{m}{f' {missed.count(m)} 回' if missed.count(m) > 1 else ''}" for m in dict.fromkeys(missed)))
        self.told = t
        looks = now(self.b, t, self.floor)
        changed = {k: v for k, v in looks.items() if self.looks.get(k) != v and not (k not in self.looks and k.endswith(("足もと", "傷")))}
        self.looks = looks
        said = [x["at"] + x["voice"]["seconds"] for x in self.lines if x["speaker"] == "commentator"]
        quiet = self.p - (said[-1] if said else 0)
        lying = [self.b.names[k] for k in SIDES if self.b.at(k, t)["state"] != "Standing"]
        floor = f"\n\nいま倒れている選手: {'と'.join(lying)}（まだ立っていない）" if lying else ""
        return "前の問いから、いままでに起きたこと:\n" + ("\n".join(rows) if rows else "- 当たりも振りも無い") + ("\n\n様子が変わった所:\n" + "\n".join(f"- {k}: {v}" for k, v in changed.items()) if changed else "") + floor + (f"\n\n解説は {quiet:.0f} 秒、声を出していません。" if quiet > 9 else "")

    def score(self, t):
        k = self.b.ledger(t)
        return "ここまでに当てた数: " + "、".join(f"{self.b.names[s]} 頭 {k[s]['head']} 発・腹と胸 {k[s]['body']} 発" for s in SIDES)

    def open_reads(self):
        rows = [f"- {i}: {r['who']}の読み「{r['text']}」" for i, r in enumerate(self.reads) if r["end"] is None]
        return "\n\n答えの出ていない読み（起きたら settled に入れる）:\n" + "\n".join(rows) if rows else ""

    def ask(self, prompt, scenes=0, most=None, bets=False):
        """決まりに合う答えになるまで、直す所を返して 2 回まで書き直させる。"""
        known = director.numbers(prompt + self.mind_text()) | {str(i) for i in range(11)}
        say = self.note + prompt
        self.note = ""
        for left in (2, 1, 0):
            m = re.search(r"\{.*\}", self.mind.ask(say), re.S)
            try:
                r = json.loads(m[0])
                lines = [x | {"heat": max(0, min(3, int(x.get("heat", 0))))} for x in r.get("lines", []) if x.get("who") in SEATS and str(x.get("say", "")).strip()]
            except (TypeError, ValueError, AttributeError):
                say = "答えが JSON として読めませんでした。決まりの形で、もう一度書いてください。"
                continue
            wrong = []
            for x in lines:
                bad = re.search(BAN, x["say"])
                extra = director.numbers(x["say"]) - known
                if bad:
                    wrong.append(f"「{x['say']}」に、番組で使わない言葉（{bad[0]}）があります")
                if extra:
                    wrong.append(f"「{x['say']}」の数 {'・'.join(sorted(extra))} は、届いた記録にありません")
                if scenes and x.get("scene") not in range(1, scenes + 1):
                    wrong.append(f"「{x['say']}」に、どの画面で言うか（scene 1〜{scenes}）がありません")
            order = [x.get("scene", 0) for x in lines]
            if scenes and not wrong and order != sorted(order):
                wrong.append("scene は、画面の出る順に並べてください")
            wrong += [f"読み「{x.get('text')}」が長すぎます（16 字まで）" for x in r.get("reads", []) if len(str(x.get("text", ""))) > 18]
            if bets and {x.get("who") for x in r.get("reads", [])} != set(SEATS):
                wrong.append("reads に、実況と解説の新しい読みが 1 つずつ要ります")
            for x in lines:
                x["voice"] = self.voice(x)
            long = sum(x["voice"]["seconds"] for x in lines)
            if most and long > most * 1.3:
                wrong.append(f"声にすると全部で {long:.0f} 秒になり、長すぎます（{most} 秒ほどに）")
            if not wrong or not left:
                return {"lines": [x for x in lines if not (scenes and x.get("scene") not in range(1, scenes + 1)) and not re.search(BAN, x["say"])], "reads": [x for x in r.get("reads", []) if x.get("who") in SEATS and x.get("text")], "settled": r.get("settled", [])}
            say = "次の所を直して、答えの全体をもう一度書いてください。\n" + "\n".join(f"- {w}" for w in wrong)
        return {"lines": [], "reads": [], "settled": []}

    def mind_text(self):
        return open(self.mind.system_file, encoding="utf-8").read() + "".join(x["prompt"] for x in self.mind.done)

    def voice(self, x):
        name, speeds = VOICE[SEATS[x["who"]]]
        speed, pitch = speeds[x["heat"]]
        return director.say(self.url, x["say"].strip(), voice=name, speed=speed, pitch=pitch)

    # ---- 台詞と読みを置く ----
    def put(self, x, at, stopped=None):
        text = x["say"].strip()
        row = {"speaker": SEATS[x["who"]], "at": round(at, 3), "text": text, "voice": x["voice"], "heat": x["heat"]}
        if stopped is not None:
            cuts = x["voice"]["cuts"]
            parts = [p for p in re.split(r"(?<=[。？！?!])", text) if re.search(r"\w", p)]
            k = max(i for i, c in enumerate(cuts) if c <= stopped + 1e-6)
            if stopped in cuts:  # 文の区切り
                said = "".join(parts[:k])
            else:
                end = cuts[k + 1] if k + 1 < len(cuts) else x["voice"]["seconds"]
                part = parts[min(k, len(parts) - 1)]
                said = "".join(parts[:k]) + part[:max(1, int(len(part) * (stopped - cuts[k]) / (end - cuts[k])))]
            row |= {"text": said, "stopped": round(stopped, 3), "whole": x["voice"]}
            self.note = f"（{x['who']}の「{text}」は、「{said}」まで言った所で、次の出来事が起きた）\n\n"
        self.lines.append(row)

    def mark(self, r, at, stopped=False):
        for x in r["settled"]:
            i = x.get("id")
            if isinstance(i, int) and 0 <= i < len(self.reads) and self.reads[i]["end"] is None and (x.get("hit") or stopped):
                self.reads[i] |= {"end": round(at, 2), "hit": bool(x.get("hit"))}
        if not stopped:
            return
        for old in self.reads:  # 起きないまま時計が止まった
            if old["end"] is None:
                old |= {"end": round(at, 2), "hit": False}
        for x in r["reads"]:
            self.reads.append({"who": x["who"], "text": x["text"].strip("「」。"), "at": round(at, 2), "end": None, "hit": None})

    # ---- 流す ----
    def play(self, clips):
        start = self.t
        pieces = []
        for name, a, z, n in clips:
            dur = round((z - a) * 60) / 60
            self.segs.append({"kind": "play", "take": name, "at": self.t, "dur": dur, "a": a, "b": z, "speed": 1.0, "round": n})
            pieces.append((self.t, a, z))
            self.t += dur
        shown = lambda t: next((p0 + t - a for p0, a, z in pieces if a - .01 <= t <= z), None)

        def match(p):
            p0, a, z = next(x for x in reversed(pieces) if x[0] <= p + 1e-6)
            return min(z, a + p - p0)
        big = sorted(shown(t) for t, major, _ in self.log if major and shown(t) is not None and shown(t) > start + .05)
        calls = {shown(t) for t in [d["t"] for d in self.b.downs] + [self.b.end]}  # 必ずその場で声にする出来事
        self.p = max(self.p, start + .1)
        while self.p < self.t - .5:
            while (soon := next((e for e in big if self.p <= e < self.p + (.95 if e in calls else .35)), None)) is not None:
                self.p = soon + REACT  # 話し始める所で起きた大きな出来事は、見てから声にする
            t = match(self.p)
            r = self.ask(f"試合は動いています。\n\n{self.seen(t)}{self.open_reads()}\n\nいまこの瞬間から声に出す言葉を、ひと息ぶん（1〜2 文、長くて 4 秒ほど）書いてください。映像は待ってくれません。大きな出来事が起きれば、言葉はそこで切れます。新しい読みは、時計を止めた時だけです。")
            self.mark(r, self.p + .2)
            if not r["lines"]:
                self.p += 1.0
            for x in r["lines"]:
                v = x["voice"]
                hit = next((e for e in big if self.p + .3 < e < self.p + v["seconds"] - .05), None)
                if hit is None:
                    self.put(x, self.p)
                    self.p += v["seconds"] + .1
                    continue
                room = hit + REACT - self.p
                whole = [c for c in v["cuts"][1:] if c <= room + .25]
                if whole:
                    self.put(x, self.p, whole[-1])
                elif v["seconds"] <= room + .35:
                    self.put(x, self.p)
                elif room > .6:
                    self.put(x, self.p, room)
                self.p = max(hit + REACT, self.p + (whole[-1] if whole else 0) + .05)
                break
        # 話し終わる前に時計が止まれば、言葉は止めた絵の上へ続く

    # ---- 止める ----
    LENGTH = {"opening": 40, "before": 13, "hit": 19, "down": 23, "rest": 26, "end": 36}
    AIM = {"opening": "ここで時計を止めました。題名を出し、2 人の選手を初めて見る人に紹介してから、それぞれの最初の読みを出す所です。", "before": "ここで時計を止めました。次に何が起きるかを、2 人で読み合う所です。",
           "hit": "ここで時計を止めました。いまの場面を巻き戻して見て、この先を読む所です。", "down": "倒れた所で時計を止めました。巻き戻して何が起きたかを確かめ、このあとどうなるかを読む所です。",
           "rest": "ラウンドが終わったので、時計を止めました。次のラウンドを読む所です。", "end": "試合は終わりました。決め手をもう一度見て、2 人の読みがどうだったかを振り返り、番組を締める所です。"}

    def stop(self, x):
        b, t = self.b, x["t"]
        listing = "\n".join(f"{i + 1}: {s['what']}（少なくとも {s['least']:.0f} 秒）" for i, s in enumerate(x["scenes"]))
        found = ""
        downs = [d for d in b.downs if d["t"] <= t]
        if x["why"] in ("down", "end") and downs:
            found = f"\n\n巻き戻して見て、解説に分かったこと: {cause(b, downs[-1])}"
        ended = ("\n\n2 人の読みの結果:\n" + "\n".join(f"- {r['who']}「{r['text']}」: {'当たり' if r['hit'] else '外れ' if r['hit'] is False else '答えなし'}" for r in self.reads if r["end"] is not None)) if x["why"] == "end" else ""
        due = "" if x["why"] in ("opening", "end") else "\n\nまず前の読みの答えを付け（起きていなければ外れ）、2 人それぞれの次の読みを、理由と一緒に声に出してください。"
        r = self.ask(f"{self.AIM[x['why']]}{due}\n\n{self.seen(t)}\n\n{self.score(t)}{found}{self.open_reads()}{ended}\n\n画面に出る物（この順。scene の番号で選ぶ。言葉の長さに合わせて、画面は待ちます）:\n{listing}\n\n2 人のやりとりを、全部で {self.LENGTH[x['why']]} 秒ほど（{self.LENGTH[x['why']] * 7} 字まで）書いてください。", len(x["scenes"]), self.LENGTH[x["why"]], x["why"] != "end")
        first = True
        for i, s in enumerate(x["scenes"]):
            if s["kind"] == "slow":
                c = s["clips"][0]
                self.segs.append({"kind": "rewind", "take": x["take"], "at": self.t, "dur": .8, "a": max(c["a"], t - 6), "b": t, "round": x["round"]})
                self.t = round(self.t + .8, 4)
            start = self.t
            self.p = max(self.p, start + (.3 if first else .2))
            for y in (y for y in r["lines"] if y["scene"] == i + 1):
                self.put(y, self.p)
                self.p += y["voice"]["seconds"] + .16
                first = False
            dur = round(max(s["least"], self.p + .15 - start) * 60) / 60
            self.segs.append({k: v for k, v in s.items() if k not in ("least", "what")} | {"at": start, "dur": dur, "take": x["take"], "t": t, "round": x["round"], "why": x["why"]})
            self.t = round(start + dur, 4)
            if i == len(x["scenes"]) - 1:
                self.settle(r, x, start)
        self.p = max(self.p, self.t)

    def settle(self, r, x, start):
        """答え合わせは止めた頭で、新しい読みの札は、その人が最後の画面で話す所で出す。"""
        if x["why"] == "end":
            r = r | {"reads": []}
        opened = next(s["at"] for s in self.segs if s.get("why") == x["why"] and s.get("t") == x["t"])
        self.mark(r, start if x["why"] == "end" else opened + .5, True)
        for seat, who in ((v, k) for k, v in SEATS.items()):
            said = [y["at"] for y in self.lines if y["speaker"] == seat and y["at"] >= start]
            for y in self.reads:
                if y["who"] == who and y["end"] is None:
                    y["at"] = round(max(start, said[-1] if said else start) + .3, 2)


def persona(path, root):
    s = open(f"{root}/{path}", encoding="utf-8").read()
    return re.sub(r"\s+", " ", re.search(r"## 人物\s+(.+?)(?=\n## |\Z)", s, re.S)[1]).strip()


def cast(repo, org):
    raw = re.sub(r'^((?:[^"/\n]|"(?:\\.|[^"\\])*"|/(?!/))*)//.*$', r"\1", open(f"{repo}/games/MiniRing.Arena/Orgs/{org}.json", encoding="utf-8-sig").read(), flags=re.M)
    c = json.loads(raw)["cast"]
    return {k: (c[k]["name"], persona(c[k]["persona"], repo)) for k in ("announcer", "commentator")}


def contrast(people):
    """体と戦績は、数の並びではなく 2 人の差で渡す（表の数字は画面に出ている。渡すと、紹介がその読み上げになった）。"""
    a, z = (people[s]["profile"] for s in SIDES)
    na, nz = (people[s]["hudName"] for s in SIDES)
    rows = []
    for key, same, unit, more in (("heightCm", "背の高さ", "センチ", "背が高い"), ("weightKg", "重さ", "キロ", "重い"), ("age", "年", "歳", "年上")):
        d = a[key] - z[key]
        rows.append(f"{na if d > 0 else nz}のほうが {abs(d)} {unit}{more}" if d else f"{same}は同じ")
    share = [10 * p["fightRecord"]["kos"] / max(1, p["fightRecord"]["wins"]) for p in (a, z)]
    rows.append(f"勝ちのうち、倒して終わらせたのは {na}が 10 回に {share[0]:.0f} 回、{nz}が 10 回に {share[1]:.0f} 回")
    return "2 人の差（それぞれの数は、画面の表に出ている）:\n" + "\n".join(f"- {r}" for r in rows)


def run(root, b, card, people, blocks, url, model, repo):
    """番組の言葉を書き、{"segs", "lines", "reads", "names", "cost"} を返す。"""
    import feed
    os.makedirs(f"{root}/live", exist_ok=True)
    c = cast(repo, card.get("org") or ("wvc" if b.counted else "vfc"))
    rules = "試合の決まり: " + ("倒れたら 10 まで数え、数え終わるまでに立てなければ K.O. です。" if b.counted else "ラウンドも、レフェリーも、数えも無い試合です。倒れて動けないまま 6 秒たつと決着で、数える声はありません。") + ("" if card.get("org") else "どの団体の試合でもありません。") + " 画面には、当たった技と場所の名前、かわした距離、時間が字で出ています。"
    paper = "\n\n".join(re.sub(r"^- (?:\d+歳|戦績).*\n", "", feed.dossier(people[s]), flags=re.M) for s in SIDES) + "\n\n" + contrast(people)
    mind = Mind(f"{root}/live", SYSTEM.format(announcer=c["announcer"][0], announcer_who=c["announcer"][1], commentator=c["commentator"][0], commentator_who=c["commentator"][1], rules=rules, people="2 人の選手の資料:\n\n" + paper), model)
    cast_ = Broadcast(b, mind, url, card.get("ring") == "floor")
    try:
        for k in blocks:
            if k["kind"] == "play":
                cast_.play(k["clips"])
            else:
                cast_.stop(k)
            print(f"{cast_.t:6.1f} 秒まで（問い {len(mind.done)} 回）", flush=True)
    finally:
        mind.close()
    return {"segs": cast_.segs, "lines": cast_.lines, "reads": cast_.reads, "names": {k: v[0] for k, v in c.items()}, "cost": round(mind.cost, 2)}


def transcript(x):
    who = {"announcer": "実況", "commentator": "解説"}
    rows = [(s["at"], f"\n[{s['at']:6.1f}] ---- " + {"play": f"流す {s.get('a', 0):.1f}〜{s.get('b', 0):.1f}", "still": "止めた絵", "rewind": "巻き戻し", "slow": "スロー", "map": "図", "title": "題名", "tape": "紹介", "verdict": "決着", "board": "読みの一覧"}[s["kind"]] + (f"（{s['why']}）" if s.get("why") else "") + f" {s['dur']:.1f} 秒") for s in x["segs"]]
    rows += [(l["at"] + .001, f"[{l['at']:6.1f}] {who[l['speaker']]}{'!' * l['heat']}: {l['text']}" + ("――" if l.get("stopped") and not re.search(r"[。！？!?]$", l["text"]) else "")) for l in x["lines"]]
    rows += [(r["at"] + .002, f"          【読み {i}】{r['who']}: {r['text']}") for i, r in enumerate(x["reads"])]
    rows += [(r["end"] + .002, f"          【読み {i}】→ {'当たり' if r['hit'] else '外れ' if r['hit'] is False else '取り下げ'}") for i, r in enumerate(x["reads"]) if r["end"] is not None]
    return "\n".join(t for _, t in sorted(rows, key=lambda r: r[0]))
