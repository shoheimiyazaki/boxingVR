"""画面の表示の英訳（表示を英語にする団体。show.json の "screen": "en"）。字幕と声は日本語のまま。

画面へ字を描く所（tv.letters・look.text・skins._draw.glyphs）が、描く前に screen() を通す。番組の部品は日本語のまま組み、ここで決まった形の文と言葉を置き換える。
選手・国など番組ごとの名は、show.json の "english" に {日本語: 英語} で書く。訳の無い言葉は left に残り、組み立ての終わりに一覧が出る（画面に日本語が残った印）。
"""
import re

WORDS = {
    # 時計・見出し
    "生中継": "LIVE", "リプレイ": "REPLAY", "スロー": "SLOW-MO", "静止画": "FREEZE", "休憩": "BREAK", "インターバル": "BREAK", "時計ストップ": "CLOCK STOPPED", "休み": "BREAK", "最終ラウンド": "FINAL ROUND",
    "試合データ": "FIGHT STATS", "本日の対戦カード": "TONIGHT'S CARD", "本日の結果": "RESULTS", "一撃データ": "HEAVIEST SHOTS", "赤コーナー": "RED CORNER", "青コーナー": "BLUE CORNER", "メインイベント": "MAIN EVENT",
    "ボクシング部門": "BOXING", "総合部門": "MMA", "王座戦": "TITLE FIGHT", "無差別級": "OPEN WEIGHT", "引き分け": "DRAW", "判定": "DECISION", "試合終了": "FIGHT OVER", "致命傷": "FATAL WOUND", "勝者": "WINNER", "勝ち": "WINNER", "対": "VS",
    # 表
    "当てた数": "LANDED", "頭への当たり": "HEAD SHOTS", "いちばん速い当たり": "FASTEST", "いちばん強い当たり": "HARDEST", "最も強い一撃": "HARDEST SHOT", "当たった所": "LANDED ON", "強さ": "POWER", "当たりの強さ": "POWER", "回": "回", "相手を倒した数": "KNOCKDOWNS", "失った血": "BLOOD LOST", "選手": "FIGHTER", "最も重い一撃": "HEAVIEST SHOT", "最速": "TOP SPEED", "乗った重さ": "MASS BEHIND IT",
    "うち体の分": "FROM BODY", "頭へ": "HEAD", "発": "", "乗っていた重さ": "MASS BEHIND IT", "当たった速さ": "IMPACT SPEED", "ぶつかる速さ": "IMPACT SPEED",
    # つながりの帯
    "当たり": "IMPACT", "傷": "TISSUE", "体の変化": "EFFECT", "結果": "RESULT", "息": "BREATH", "血の酸素": "BLOOD OXYGEN", "脳の酸素": "BRAIN OXYGEN", "腹の働き": "CORE", "体の張り": "MUSCLE TONE", "息の詰まり": "WINDED", "意識": "AWARE", "血液": "BLOOD", "体に残る血": "BLOOD LEFT", "血圧": "PRESSURE",
    "ほぼ無傷": "NO REAL DAMAGE", "皮膚と筋肉": "SKIN AND MUSCLE", "脳しんとう": "CONCUSSION", "動脈からの出血": "ARTERIAL BLEED", "息が詰まる": "WINDED", "変化は小さい": "LITTLE CHANGE", "立ち続ける": "STAYS UP", "倒れる": "GOES DOWN", "倒れたまま": "STAYS DOWN", "立てない": "CAN'T GET UP", "意識が落ちる": "BLACKS OUT",
    "止まる": "STOPS", "横隔膜の反射": "DIAPHRAGM SPASM", "頭への一発ではない": "NOT A HEAD SHOT", "試合の始めから": "SINCE THE OPENING BELL", "神経の反射と傷み": "NERVE REFLEX, BRUISING", "胴への当たり": "BODY SHOT", "失血": "BLOOD LOSS", "腹への打撃": "BODY SHOTS",
    "皮膚の下まで届いた傷はほとんど無い": "ALMOST NOTHING PAST THE SKIN", "体の表面は切れていない": "NO CUT ON THE SURFACE", "止血": "BANDAGE", "添え木": "SPLINT",
    # 技
    "左ジャブ": "LEFT JAB", "右ジャブ": "RIGHT JAB", "右ストレート": "RIGHT CROSS", "左ストレート": "LEFT CROSS", "左フック": "LEFT HOOK", "右フック": "RIGHT HOOK", "左アッパー": "LEFT UPPERCUT", "右アッパー": "RIGHT UPPERCUT", "上から落とす右": "OVERHAND RIGHT", "上から落とす左": "OVERHAND LEFT",
    "腹へのジャブ": "BODY JAB", "腹への右ストレート": "RIGHT TO THE BODY", "腹への左ストレート": "LEFT TO THE BODY", "左のボディブロー": "LEFT BODY HOOK", "右のボディブロー": "RIGHT BODY HOOK", "蹴り": "KICK", "左の拳": "LEFT HAND", "右の拳": "RIGHT HAND", "拳": "PUNCH", "打撃": "STRIKE",
    # 体
    "あご": "CHIN", "こめかみ": "TEMPLE", "頭": "HEAD", "鼻": "NOSE", "目": "EYE", "首": "NECK", "腹": "BODY", "胸": "CHEST", "右の脇腹": "LIVER", "みぞおち": "SOLAR PLEXUS", "左の脇腹": "LEFT RIBS", "腰の横": "KIDNEY", "構えた腕": "GUARD", "肘": "ELBOW", "肩": "SHOULDER", "腕": "ARM", "手": "HAND", "脚": "LEG",
    "太もも": "THIGH", "膝": "KNEE", "すね": "SHIN", "足": "FOOT", "股": "GROIN", "背中": "BACK", "腰": "HIP", "上腕": "UPPER ARM", "前腕": "FOREARM", "顔": "FACE", "肝臓": "LIVER", "腸": "GUT", "肺": "LUNGS", "心臓": "HEART", "骨": "BONE", "動脈": "ARTERY", "皮膚": "SKIN", "筋肉": "MUSCLE", "頭蓋骨": "SKULL", "脳": "BRAIN",
}
FORMS = [(re.compile(a), b) for a, b in (
    (r"第\s*(\d+)\s*ラウンド\s*終了", "END OF ROUND {1}"), (r"第\s*(\d+)\s*ラウンド\s*(\d+)秒", "ROUND {1}  0:{2:0>2}"), (r"第\s*(\d+)\s*ラウンド\s*([\d:]+)", "ROUND {1}  {2}"), (r"第\s*(\d+)\s*ラウンド", "ROUND {1}"), (r"第\s*(\d+)\s*試合", "BOUT {1}"),
    (r"時速\s*(\d+)\s*(?:キロ|km)", "{1} KM/H"), (r"(\d+) ラウンド終了", "AFTER {1} ROUNDS"), (r"ほか全 (\d+) 試合", "{1} FIGHTS"), (r"(\d+)歳", "{1} YRS"), (r"身長 (\d+)cm", "{1} CM"), (r"体重 (\d+)kg", "{1} KG"), (r"(\d+)勝(\d+)敗（(\d+)KO）", "{1}-{2} ({3} KO)"),
    (r"(\d+) 秒の間に", "IN {1} SECONDS"), (r"(\d+) 秒後に倒れる", "DOWN {1}S LATER"), (r"倒れるまでの (\d+) 秒", "LAST {1} SECONDS"), (r"(\d+)秒", "{1}S"), (r"乗った重さ ([\d.]+) kg", "{1} KG BEHIND IT"), (r"出血 毎秒 (\d+) mL", "BLEEDING {1} ML/S"), (r"意識は? ?(\d+)%", "AWARE {1}%"), (r"脳の酸素 (\d+)%", "BRAIN O2 {1}%"),
    (r"([胴腹])へ (\d+) 発", "{2} BODY SHOTS"), (r"(.+)の状態", "{1}'S VITALS"), (r"(.+)を失う", "{1} LOST"), (r"(.+)に届く", "REACHES {1}"), (r"流れた血の ?(.+)", "{1} OF THE BLOOD LOST"), (r"(.+) × (.+)", "{1} VS {2}"), (r"(WVC) (.+)", "{1} {2}"))]
KANA = re.compile(r"[ぁ-んァ-ヶ一-龥々]")
on, names, left = False, {}, set()
_done = {}


def load(spec):
    """番組の定義から。"screen": "en" でなければ何も訳さない。"""
    global on, names
    on, names = spec.get("screen") == "en", spec.get("english", {})
    _done.clear()
    left.clear()


def _part(s):
    s = s.strip()
    if not KANA.search(s):
        return s
    for book in (names, WORDS):
        if s in book:
            return book[s]
    for form, out in FORMS:
        m = form.fullmatch(s)
        if m:
            return out.format("", *(_part(x) for x in m.groups()))
    m = re.fullmatch(r"(.+?)の(.+)", s)  # 名に「・」が入る選手は、区切る前に見る
    if m and m[1] in names:
        return f"{_part(m[1])}  {_part(m[2])}"
    for cut, glue in (("　", "   "), ("・", " / "), ("、", ", ")):
        if cut in s:
            return glue.join(x for x in map(_part, s.split(cut)) if x)
    if m and m[1] in ("左", "右"):
        return f"{'LEFT' if m[1] == '左' else 'RIGHT'} {_part(m[2])}"
    if s[0] in "左右" and s[1:] in WORDS:
        return f"{'LEFT' if s[0] == '左' else 'RIGHT'} {WORDS[s[1:]]}"
    if " " in s:
        return " ".join(map(_part, s.split(" ")))
    left.add(s)
    return s


def screen(s):
    """画面に描く字。英語の番組でなければそのまま。"""
    if not on or not KANA.search(s):
        return s
    if s not in _done:
        _done[s] = _part(s)
    return _done[s]


class japanese:
    """この間に描く字は訳さない（字幕）。"""

    def __enter__(self):
        global on
        self.was, on = on, False

    def __exit__(self, *_):
        global on
        on = self.was
