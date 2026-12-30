"""放送席の言葉: 実況と解説の台詞を LLM に書かせ、声にし、記録と照らす。

- 生の区間: 区間の終わりまでに起きた事だけを、時刻つきで渡す。台詞には「どの時刻の後に言うか」を付けさせ、声の長さを測って、区間に収まらなければ 1 回だけ直させる。
- 解析: 番号つきの事実（facts.py）と、画面に出る物を渡す。台詞には使った事実の番号を付けさせる。
- 照合: 数・部位の左右・選手の名前・使わない言葉は機械で、記録に無い因果は別の LLM（照合役）で見る。外れた台詞は理由を返して書き直させ、2 度外れたら落とす。
1 試合 = 1 つの会話（live_talk.Mind）。同じ問いは聞き直さない。
"""
import json
import os
import re
import threading

import director
import facts as F
import views as V
from fight import SIDES
from live_talk import Mind, now

REPO = os.path.abspath(os.path.dirname(os.path.abspath(__file__)) + "/../../..")
MODEL = os.environ.get("NIGHT_MODEL", "claude-opus-5-6")
SEATS = {"実況": "announcer", "解説": "commentator"}
# 声: (名前, 平らなときの速さ・高さ, 熱が 1 上がるごとの速さ・高さ)
CAST = {
    "vfc": {"announcer": ("久世", "kuze", "Haruto", 1.12, .95, .07, .03), "commentator": ("鷹宮", "takamiya", "Haruka", 1.1, 1.0, .05, .01)},
    "wvc": {"announcer": ("立花", "tachibana", "Haruto", 1.16, 1.04, .08, .05), "commentator": ("佐伯", "saeki", "Aoi", 1.1, 1.0, .05, .01)},
    "ivf": {"announcer": ("水城", "mizuki", "Sakura", 1.12, 1.0, .07, .03), "commentator": ("権田", "gonda", "Haruto", 1.08, .9, .06, .03)},
    "vkf": {"announcer": ("相沢", "aizawa", "Yuki", 1.06, 1.0, .06, .02), "commentator": ("桐生", "kiryu", "Haruto", 1.04, .93, .04, .01)},
}
RULES = {
    "vfc": "VFC の決まり: 武器を持った 1 対 1。六角形の金網の中。レフェリーはいない。ダウンは数えない。倒れた相手を打ってもよい。決着は、死ぬか、意識を失って倒れたまま 10 を数えられるか。立つか意識が戻れば数え直し。1 ラウンド 50 秒、最大 5 ラウンド。5 ラウンドで決着が付かなければ引き分け。休みの間に、傷に包帯を巻き、折れた所に添え木を当てる。",
    "wvc": "WVC の決まり: 武器は無し、体重の区切りの無い 1 対 1。ボクシング部門はグローブを着けて拳だけ。レフェリーがいて、倒れたら 10 まで数える。総合の部門は蹴りも肘もあり、倒れた相手も打てる。ダウンは数えず、意識を失えば止まる。1 ラウンド 50 秒、3 ラウンド（王座戦は 5 ラウンド）。最後まで行けば判定。",
    "ivf": "IVF の決まり: 体重で階級を分けたボクシング。1 ラウンド 50 秒。倒れたら 10 まで数える。1 つのラウンドで 3 回倒れると、その場で負け。最後まで行けば判定。",
    "vkf": "撲刀（ぼくとう）の決まり: 全日本撲刀連盟の競技。防具を着けず、木の刀で打ち合う三本勝負。剣道とは別の競技。赤方と白方に分かれ、胸のたすきの色で見分ける。試合場には主審が 1 人立ち、声は出さず、笛と赤白の旗で示す（始め・一本は短く 1 回、反則は続けて 2 回、勝負ありは長く 1 回）。ゴングもラウンドも無い。面・小手・胴・突きの有効打突で一本、先に 2 本取った側の勝ち。一本になるのは、切っ先から 45 センチまでの所で、時速 29 キロ以上（突きは 14 キロ以上）で、刃筋（刃の向きと振りの向き）のずれが 45 度以内（突きは 30 度以内）の打ち。胴は、胸か腹の脇を横へ払った打ちだけで、胸や腹の正面への打ちと、上から振り下ろした打ちは、当たっても胴にならない。突きは、のどかあごへの突きだけ（ある当たりがなぜ一本でないかは、その理由が事実に書いてある時だけ言う）。反則 2 回で相手に一本。倒れて 10 を数えられるか、気を失えば、その場で負け。主審が倒れると、その試合はそこから規則が無くなる。",
}
MANNER = {
    "ivf": """
この放送の見せ方（リプレイ）:
- リプレイは、選手の目線のカメラ、パンチの寄りのスロー、顔や体の傷の前後の並べで見せます。体の中の図やグラフは出ません。
- 話すのは、その目線から何が見えて何が見えなかったか、手はどこにあったか、どうやって当てたか、打たれた顔や体がどう変わったかです。リングの中に立っている人の話し方で。体の中の仕組みや、臓器・酸素・脳の説明はしません。
""",  # 団体ごとの放送の作法（docs/BOKUTO.md §0: 理念は崇高、試合は凄惨。その落差に、放送席は最後まで気づかない）
    "vkf": """
この放送の作法（上の書き方より優先します）:
- 2 人は、撲刀を人をつくる道として心から敬っています。伝統ある武道の大会の中継として、静かに、折り目正しい「です・ます」で話します。声を張り上げず、叫びません。一本が決まっても、短く告げるだけです。heat は 0 か 1 です。
- 起きたことは、隠さず、見えたとおりに言います。骨が折れても、腕が落ちても、血が流れても、天気を伝えるように落ち着いて言い、すぐに技量・間合い・姿勢・残心・礼法の話へ戻ります。良い例「小手あり。腕が落ちましたが、残心は見事でした」。悪い例「うわあ、腕が飛びました！」。
- 驚く、怖がる、心配して騒ぐ、冗談を言う、皮肉を言う、おかしさに気づいているそぶりを見せる、はどれもしません。2 人にとっては、ふだんどおりの良い大会です。
- 打たれた側にも敬意を払います。打たれ方、倒れ方、起き上がり方にも、修錬の跡を見ます。
- 競技の名前は「撲刀」、手に持つ道具は「木の刀」と言います（どちらも同じ音なので、道具をほかの言葉で呼びません）。
- 連盟の標語「打受相成」（打つ者と受ける者が、互いに成長する）や、「倒れることもまた修錬なり」「強打必ずしも良打ならず」「刀は折れても心は折れず」のような教えは、1 試合に 1 回までなら引けます。
""",
}
BARRED = {"vkf": r"剣道|VKF|ゴング|木刀|竹刀|うわ|やば|ひどい|むごい", "vkf/shinken": r"剣道|VKF|ゴング|木刀|木の刀|竹刀|うわ|やば|ひどい|むごい"}  # 団体（/ 部門）ごとの、使わない言葉
SUPPLY = "武器を落とすか折ると「やめ」で止まり、立っていた選手には反則が付く。両者が開始線に戻ると、場外から新しい物が、まだ握れる手へ投げ渡され、選手は空中で受け取る。右手が使えなくなった選手は、左手で握って続ける。"  # 撲刀の武器の補給（docs/KENDO.md「落とした木刀の投げ渡し」）


def law(org, card):
    """団体の決まりの言葉の鍵。真剣之部は、木刀之部と武器の呼び名だけが違う。"""
    return f"{org}/shinken" if card.get("division") == "shinken" else org


def steel(org, say):
    """真剣之部の言い方に替える（渡す文の中の「木の刀」は刀）。"""
    return say.replace("（どちらも同じ音なので、道具をほかの言葉で呼びません）", "").replace("木の刀", "刀") if org.endswith("/shinken") else say

BAN = r"VGV|ボット|プログラム|シミュレ|セル(?!フ)|JSON|物語|運命|宿命|伝説|ドラマ|まるで|命運|悲劇|死闘|激闘|魂|散っ|彼女|彼(?![方岸])|語り継|幕を|幕が|舞台|戦士|血祭|地獄|悪夢|切り札|まさに|フィクション|ゲーム|キャラ"

SYSTEM = """格闘技の生中継で、放送席の 2 人が実際にしゃべった言葉を書きます。読み上げ原稿でも、説明文でもありません。試合を見ながら口から出た言葉です。

実況は{announcer}。{announcer_who}

解説は{commentator}。{commentator_who}

番組: {show}
{rules}

選手の体は、細かい立方体（ボクセル）が集まってできています。皮膚・筋肉・骨・動脈・臓器がそれぞれの固さを持ち、打たれた所が実際に失われ、そこから血が流れ、足りなくなれば脳の酸素が落ちます。この競技ではふつうのことで、視聴者も知っています。
{manner}
実況のしゃべり:
- 動きを追いかけます。名前、技、当たった所を、起きた順に短く切って言います。文として整っていなくてかまいません。驚いたら声が先に出ます。
- 動きが無い時は、間合いや構え、会場の様子、これまでの流れをひとこと。無理に埋めません。

解説のしゃべり:
- 見て思ったことを、自分から言います。感心する、心配する、先を読む、実況の言葉を受けて続ける。理由の説明は、聞きたくなった所でだけします。
- 理由を話す時は、体のどこがどうなって、この後どう動けなくなるかを、隣の人に話すように言います。

2 人のやりとり:
- 実況が質問して解説が答える形ばかりにしません。1 つの場面で、質問は多くて 1 回。解説から先に話し出す、実況が受けて流す、2 人の感想が重なる、片方だけが話す、がまざります。
- 数字は画面に出ています。口で言うのは、1 つの場面で多くて 1 つ。言わない場面が多くてかまいません。
- 同じ言い方の文が続かないようにします。まとめの決まり文句、対になった言い回し、「この場面」「この試合の鍵」のような改まった前置きは付けません。

守ること:
- 起きた事実は、渡された記録にあることだけ。数は記録の数を、同じ意味で使います。記録に無い原因は言わず、見立ては見立てだと分かるように言います。体の仕組みの一般の知識は、数を付けずに言えます。
- 物語や講談の言い回し、大げさなたとえ、選手の内心の作り話は使いません。
- 選手は、男女の代名詞を使わず、名前で呼びます。名前は {names} です。
- 1 つの台詞は 1〜2 文。声は 1 秒に約 7 字です。字幕にもなります。
- heat は声の熱です。0 は落ち着いた声、1 は身を乗り出した声、2 は張り上げた声。

答えは、毎回 JSON だけを書きます: {{"lines": [{{"who": "実況" か "解説", "say": "…", "heat": 0〜2, …その回に頼まれた欄}}]}}
"""


def persona(name):
    s = open(f"{REPO}/docs/commentary/personas/{name}.md", encoding="utf-8").read()
    return " ".join(re.sub(r"\s+", " ", body).strip() for head, body in re.findall(r"(?ms)^## (\S+)[^\n]*\n(.*?)(?=^## |\Z)", s) if head in ("人物", "場"))  # 口ぐせや例は渡さない（そのまま繰り返される。docs/LLM_CONTENT.md）


def halves(s):
    """全角の数字・記号をふつうの数字に。"""
    return s.translate(str.maketrans("０１２３４５６７８９．", "0123456789."))


def numbers(s):
    return director.numbers(halves(s).replace(",", ""))


SIDED = re.compile(r"(左|右)(の)?(上腕|前腕|腕|太もも|すね|脚|足|手首|手|肩|脇腹|脇)")
SAME = {"腕": ("上腕", "前腕", "手", "小手"), "脚": ("太もも", "すね", "足"), "足": ("太もも", "すね", "足"), "手": ("前腕", "手", "拳"), "手首": ("前腕", "手")}


def faults(say, ground, names, live=False, org=""):
    """台詞の中の、記録に無い物。ground は渡した記録の文。"""
    out = []
    bad = re.findall(BAN, say) + (re.findall(BARRED[org], say) if org in BARRED else [])
    if bad:
        out.append(f"使わない言葉: {'・'.join(dict.fromkeys(bad))}")
    known = numbers(ground)
    known |= {str(round(float(n))) for n in known} | {str(10 - int(n)) for n in re.findall(r"(\d) 割", ground)}
    loose = {"1", "2"} | ({"3"} if live else set())
    odd = sorted(numbers(say) - known - loose)
    if odd:
        out.append(f"記録に無い数: {'・'.join(odd)}")
    for side, _, part in SIDED.findall(say):
        if not any(side + p in ground for p in (part, *SAME.get(part, ()))) and part not in ("肩", "脇腹", "脇"):
            out.append(f"記録に無い左右: {side}{part}")
    return out


def chatter(lines):
    """リプレイのしゃべりの癖: 質問の繰り返しと、数字の読み上げ。直してほしいことの文（無ければ None）。"""
    asks = sum(bool(re.search(r"[？?]|(か|ですかね)。?$", x["say"])) for x in lines)
    counts = [len(numbers(x["say"])) for x in lines]
    out = []
    if asks > 1:
        out.append(f"質問が {asks} 回あります。1 回までにして、ほかは自分から話すか、受けて続けてください")
    if sum(counts) > len({x.get("beat") for x in lines}) or max(counts, default=0) > 1:
        out.append(f"数字が全部で {sum(counts)} 個あります。画面に出ているので、1 つの画面に 1 つまでに減らしてください")
    return "。".join(out) or None


class Readings:
    """声の読み違いの直し（字幕の文 → 声に渡す文）。番組の全部の試合で共有し、<番組>/readings.json に残す。

    読み上げの口は、文ごとに読んだ音（phonemes）を返す。それを LLM に文と突き合わせさせ、違う読みの言葉をかなに替えて声を作り直す。"""
    lock, open_ = threading.Lock(), {}

    @classmethod
    def shared(cls, root):
        path = os.path.dirname(os.path.dirname(os.path.abspath(root))).replace("\\", "/") + "/readings.json"
        with cls.lock:
            return cls.open_.setdefault(path, cls(path))

    def __init__(self, path):
        self.path = path
        self.words = json.load(open(path, encoding="utf-8")) if os.path.exists(path) else {}

    def apply(self, say):
        """数で始まる言葉は、大きい数の途中（12発 の 2発）には当てない。漢字 1 字の言葉は、ほかの漢字と続く所（大柄 の 柄）には当てない。"""
        for word in sorted(self.words, key=len, reverse=True):
            before, after = ("(?<![0-9.])", "") if word[0].isdigit() else ("(?<![一-龥々])", "(?![一-龥々])") if len(word) == 1 else ("", "")
            say = re.sub(before + re.escape(word) + after, self.words[word], say)
        return say

    def check(self, rows):
        """[(文, 音)] を見て、違う読みを足す。足した言葉を返す。"""
        rows = [(s, p) for s, p in dict(rows).items() if p]
        found = director.ask("日本語の台詞と、読み上げの機械がそれを読んだ音（発音記号）の組です。音が、放送で読むべき読みと違う言葉を探してください。\n\n"
                             "- 例えば 1 つの漢字に読みがいくつもある言葉、音読みと訓読みの取り違え、数え方、人の名前。\n- 発音記号の細かい癖（区切りの空白、長音、β や ɡ などの書き方、母音の無声化）は、読み違いではありません。\n\n"
                             + "\n".join(f"{s} ｜ {p}" for s, p in rows) + '\n\n答えは JSON だけ: {"wrong": [{"word": "台詞の中の、かなに替える言葉（送りがなまで）", "yomi": "正しい読み（ひらがな。外来語や名前はカタカナ）", "heard": "機械が読んだ音をかなで"}]}。無ければ {"wrong": []}', os.environ.get("NIGHT_EAR", "claude-sonnet-5-6"))
        new = {}
        for x in found.get("wrong", []):
            word, yomi = str(x.get("word", "")).strip(), str(x.get("yomi", "")).strip()
            if word and yomi and word != yomi and any(word in s for s, _ in rows) and re.fullmatch(r"[ぁ-んァ-ヶー、。]+", yomi) and re.search(r"[一-龥々0-9A-Za-z]", word):
                new[word] = yomi
        with Readings.lock:
            self.words = new | self.words
            json.dump(self.words, open(self.path, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
        return new


class Desk:
    """1 試合の放送席。"""

    def __init__(self, f, org, show, root, url, note=""):
        self.f, self.org, self.url, self.root = f, org, url, root
        c, self.law = CAST[org], law(org, f.card)
        self.mind = Mind(root, SYSTEM.format(announcer=c["announcer"][0], commentator=c["commentator"][0], announcer_who=persona(c["announcer"][1]), commentator_who=persona(c["commentator"][1]), show=show, rules=steel(self.law, RULES[org] + (SUPPLY if org == "vkf" else "")) + note, manner=steel(self.law, MANNER.get(org, "")), names="と".join(f.names.values())), MODEL)
        self.said, self.dropped = [], []

    # ---- 声 ----
    def voice(self, x):
        _, _, name, speed, pitch, ds, dp = CAST[self.org][x["who"]]
        h = max(0, min(2, int(x.get("heat") or 0)))
        return director.say(self.url, Readings.shared(self.root).apply(x["say"]), voice=name, speed=round(speed + ds * h, 3), pitch=round(pitch + dp * h, 3))

    def ask(self, prompt, ground, extra=(), live=False, fit=None):
        """書かせて、照らして、声にする。だめなら理由を返して 2 回まで書き直させる。fit(lines) は置き方の不満（文）を返す。"""
        reply = self.mind.ask(prompt)
        for attempt in range(3):
            try:
                lines = [{"who": SEATS[x["who"]], "say": str(x["say"]).strip(), "heat": x.get("heat", 0)} | {k: x.get(k) for k in extra} for x in json.loads(re.search(r"\{.*\}", reply, re.S)[0])["lines"]]
                bad = [(i, why) for i, x in enumerate(lines) for why in faults(x["say"], ground, self.f.names, live, self.law)]
                for x in lines:
                    x["voice"] = self.voice(x)
                late = fit(lines) if fit else None
            except (ValueError, KeyError, TypeError) as e:
                lines, bad, late = [], [], f"答えの形が読めません（{e}）。JSON だけを書いてください。"
            if not bad and not late:
                break
            if attempt == 2:
                worst = {i for i, _ in bad}
                self.dropped += [(lines[i]["say"], why) for i, why in bad]
                lines = [x for i, x in enumerate(lines) if i not in worst]
                break
            reply = self.mind.ask("直してください（全部の台詞を、同じ形でもう一度）。\n" + "\n".join([f"- 「{lines[i]['say']}」: {why}" for i, why in bad] + ([f"- {late}"] if late else [])))
        for x in lines:
            x["id"] = len(self.said)
            self.said.append(x | {"ground": ground})
        return lines

    # ---- 選手の紹介 ----
    def tale(self, seconds=8.0):
        rows = F.tale(self.f)
        ground = "\n".join(r["text"] for r in rows)
        out = self.ask(f"""選手が 1 人ずつ入場します。画面には名前・国・身長・体重・戦績と、武器の重さ・長さが出ます。1 人につき {seconds:.0f} 秒ほど（2 人合わせて {int(seconds * 2 * 6.6)} 字まで）。まだ 1 つも打ち合っていません。

記録:
{ground}

頼むこと: {self.f.names['red']}、{self.f.names['blue']} の順に、入場を見ながらの 2 人のしゃべり。名前・国・体重は、直前に場内放送が呼び上げているので繰り返しません。各台詞に、どちらの選手の画面で言うかを "side": "red" か "blue" で付けます。""", ground, ("side",))
        return {s: [x for x in out if (x["side"] or "red") == s] for s in SIDES}

    # ---- 生の区間 ----
    def live(self, s, events, told=0.0):
        f, a, z = self.f, s["a"], s["z"]
        mine = [e for e in events if a - .05 <= e[0] <= z]
        gone = [e for e in events if told < e[0] < a and e[1] >= 1]
        rows = "\n".join(f"- {t - a:.1f} 秒: {text}" for t, w, text, _ in mine) or "- 当たりは無い"
        look = lambda t: " / ".join(f"{k}: {v}" for k, v in now(f.b, t, True).items())
        rd, sec = f.clock(a)
        ground = f"{rows}\n第 {rd} ラウンド\n{F.state(f, a)}\n{look(a)}\n{look(min(z, f.end))}\n" + "\n".join(e[2] for e in gone)
        room = z - a

        def fit(lines):
            p, lost = 0.0, []
            for x in lines:
                x["at"] = max(0.0, min(room, float(x.get("at") or 0)))
                x["p"] = max(p, x["at"] + .16)
                p = x["p"] + x["voice"]["seconds"] + .1
                if x["p"] - x["at"] > 2.2:
                    lost.append(f"「{x['say']}」は、前の台詞が長くて {x['p'] - x['at']:.1f} 秒遅れます")
            if p > room + .35:
                lost.append(f"全部を声にすると、終わりが {p - room:.1f} 秒はみ出します")
            return "。".join(lost) + "。台詞を減らすか短くしてください。" if lost else None
        skipped = f"\nこの前に {a - told:.0f} 秒を飛ばしています（画面に「早送り」と出ます）。その間: " + (" / ".join(e[2] for e in gone) if gone else "当たりは無い") if told and a - told > 1 else ""
        lines = self.ask(f"""生の映像です。{f.when(a, "、開始から")}の所から、{room:.0f} 秒間。声に使えるのは全部で {int(room * 5.4)} 字くらいまでで、黙って見せる間があってもかまいません。{skipped}

始まりの様子: {F.state(f, a)}
{look(a)}

この {room:.0f} 秒に起きること（時刻は、この映像の始まりから）:
{rows}

終わりの様子: {look(min(z, f.end))}

頼むこと: この映像を見ながらの、2 人のしゃべり。各台詞に、それを言い始める時刻を "at"（この映像の始まりからの秒）で付けます。出来事に触れる台詞の "at" は、その出来事の時刻か、その後にします。まだ起きていないことは、言い始める時刻には 2 人とも知りません。""", ground, ("at",), True, fit)
        fit(lines)
        keep, p = [], 0.0
        for x in lines:  # 直しても収まらない台詞は落とす
            x["p"] = max(p, x["at"] + .16)
            if x["p"] - x["at"] > 3.4 or x["p"] + x["voice"]["seconds"] > room + .7:
                self.dropped.append((x["say"], "区間に収まらない"))
                continue
            p = x["p"] + x["voice"]["seconds"] + .1
            keep.append(x)
        return keep

    # ---- 解析 ----
    def topic(self, t, lead, first=False):
        rows = "\n".join(f"{r['id']}. {r['text']}" for r in t["facts"])
        beats = "\n".join(f"- \"{b['name']}\": {b['shows']}。使える事実: {'、'.join(map(str, b['facts']))}" for b in t["beats"])
        room = V.ROOM | {"hit": 13, "inside": 14, "body": 12, "open": 13, "curve": 14}
        whole = sum(room[b["name"]] for b in t["beats"])
        ground = "\n".join(r["text"] for r in t["facts"])
        out = self.ask(f"""{lead}

リプレイは、次の順の画面で流れます。
{beats}

記録:
{rows}

頼むこと: リプレイを見ながらの 2 人のしゃべり。{"その目線で何が見えていたのか、見ている人がリングの中に立った気になるように。" if t.get("view") else "当たりから、体の中、その後の動きまでがどうつながったのかが、初めて見る人にも伝わるように。"}画面が変われば、話も次へ進みます。全部で {whole} 秒、{int(whole * 6.2)} 字くらい（画面 1 つは {int(14 * 6.2)} 字まで）。各台詞に、どの画面で言うかを "beat" で、使った事実の番号を "facts": [番号, …] で付けます。""", ground, ("beat", "facts"), fit=chatter)
        return {b["name"]: [x for x in out if x["beat"] == b["name"]] for b in t["beats"]}

    def aid(self, facts, seconds, tail):
        """休みの始め: 会場の画。"""
        ground = "\n".join(r["text"] for r in facts)
        return self.ask(f"""{'主審の笛で試合が止まり、休みに入りました。' if self.org == 'vkf' else 'ラウンド終了のゴングが鳴って、インターバルに入りました。'}{tail}画面は {seconds:.0f} 秒間。

記録:
{ground}

頼むこと: 今のラウンドを見終えた 2 人の、最初の感想を 2〜3 個、合わせて {int(seconds * 6)} 字まで。この後、リプレイに移ります。""", ground)

    def verdict(self, seconds, how):
        f = self.f
        ground = f"{how}。" + "。".join(e[2] for e in F.events(f) if e[0] > f.end - 12 and e[1] >= 2)
        return self.ask(f"""たった今、試合が終わりました。{'主審の笛が長く鳴り、旗が上がりました。客席は静かに拍手を送っています。' if self.org == 'vkf' else '会場は総立ちです。'}画面には大きく「{how}」と出ます。{seconds:.0f} 秒間。

記録: {ground}

頼むこと: 決着の瞬間の言葉を 1〜2 個、合わせて {int(seconds * 5.5)} 字まで。""", ground)

    def stats(self, rows, seconds):
        f = self.f
        ground = "\n".join(f"{label}: {f.names['red']} {a:.0f}{u}、{f.names['blue']} {b:.0f}{u}" if u != "L" else f"{label}: {f.names['red']} {a:.1f} リットル、{f.names['blue']} {b:.1f} リットル" for label, a, b, u in rows)
        return self.ask(f"""試合データの表が画面に出ました。{seconds:.0f} 秒間。

表:
{ground}
結果: {f.names[f.winner] + 'の勝ち' if f.winner else '引き分け'}

頼むこと: 表を見ながらの、2 人の感想を 2〜3 個、合わせて {int(seconds * 6)} 字まで。""", ground)

    # ---- 照合 ----
    def judge(self):
        """別の目: 記録に無い因果・取り違えを探し、当たった台詞だけ書き直させる。"""
        groups = {}
        for x in self.said:
            groups.setdefault(x["ground"], []).append(x)
        text = "\n\n".join("記録:\n" + g + "\n台詞:\n" + "\n".join(f"[{x['id']}] {'実況' if x['who'] == 'announcer' else '解説'}「{x['say']}」" for x in rows) for g, rows in groups.items())
        found = director.ask(f"""格闘技中継の台詞が、測った記録と合っているかを確かめてください。

次のどれかに当たる台詞だけを挙げます。
1. 記録と食い違う事実（誰が誰に・どこに・何が・数・順番の取り違え）
2. この試合で起きたこととして言っているのに、記録に無い原因や結果（体の仕組みの一般の説明や、見立てと分かる言い方は含めない）
3. 体の仕組みの説明として間違っていること
4. 日本語として意味が通らない所

台詞は短い話し言葉なので、省略や丸めた言い方は問題にしません。

{text}

答えは JSON だけ: {{"problems": [{{"id": 番号, "why": "どの記録と、どう合わないか"}}]}}。無ければ {{"problems": []}}""", MODEL)
        problems = {int(p["id"]): p["why"] for p in found.get("problems", []) if str(p.get("id", "")).isdigit()}
        by_id = {x["id"]: x for x in self.said}
        fixed = {}
        for i, why in list(problems.items())[:12]:
            x = by_id.get(i)
            if x is None:
                continue
            most = x["voice"]["seconds"] + .3
            reply = self.mind.ask(f"台詞「{x['say']}」を直してください。理由: {why}\nこの台詞に使える記録:\n{x['ground']}\n長さは {len(x['say'])} 字まで。この 1 つだけを、同じ JSON の形で。どうしても直せなければ say を空にします。")
            try:
                say = json.loads(re.search(r"\{.*\}", reply, re.S)[0])["lines"][0]["say"].strip()
            except (ValueError, KeyError, IndexError, TypeError):
                say = ""
            y = x | {"say": say}
            if say:
                y["voice"] = self.voice(y)
            if not say or faults(say, x["ground"], self.f.names, True, self.law) or y["voice"]["seconds"] > most + 1:
                self.dropped.append((x["say"], why))
                fixed[i] = None
            else:
                fixed[i] = {"say": say, "voice": y["voice"], "was": x["say"], "why": why}
        return fixed
