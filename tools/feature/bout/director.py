"""番組の語りを書く演出役（LLM、1 回の問い）。試合の事実を全部知っていて、題名・冒頭の問い・最後の答えだけを書く。

機械で確かめる: 語りの中の数が事実の中にあるか・声にした長さが枠に収まるか・冒頭で結末を言っていないか。外れたら理由を返して書き直させる。
何を問いにするかは演出役が決める（例や順位は渡さない。docs/LLM_CONTENT.md §1）。
"""
import json
import os
import re
import subprocess
import threading
import time
import urllib.error
import urllib.request

VOICE = {"voice": "Yuki", "speed": 1.02}
BAN = r"VGV|ボット|物理|セル|ダメージ|シミュ|％|%"
KANJI = {c: str(i) for i, c in enumerate("〇一二三四五六七八九")}


def say(url, text, **k):
    req = urllib.request.Request(url, json.dumps({"text": text} | k).encode(), {"Content-Type": "application/json"})
    for wait in (1, 2, 4, 8, 15, None):  # 何本もの試合が同時に頼むと、受付があふれて断られることがある
        try:
            return json.load(urllib.request.urlopen(req, timeout=300))
        except (urllib.error.URLError, ConnectionError, TimeoutError) as e:
            if wait is None or isinstance(e, urllib.error.HTTPError):
                raise
            time.sleep(wait)


def numbers(s):
    s = re.sub(r"[一二三四五六七八九](?=[発回秒度本歳勝敗戦つ割歩])", lambda m: KANJI[m[0]], s)
    return set(re.findall(r"\d+(?:\.\d+)?", s))


def facts(b, people):
    rows = []
    for s in ("red", "blue"):
        p, r = people[s]["profile"], people[s]["profile"]["fightRecord"]
        rows.append(f"- {'赤' if s == 'red' else '青'} {b.names[s]}（{people[s]['tagline']}）: {p['age']}歳・{p['heightCm']} cm・{p['weightKg']} kg・{r['wins']}勝{r['losses']}敗（K.O. {r['kos']}）。{p['fightingStyle']}")
    for s in ("red", "blue"):
        k = b.ledger(b.end)[s]
        rows.append(f"- 試合を通して {b.names[s]}: 振った {k['swings']} 回、頭に当てた {k['head']} 発、腹と胸に当てた {k['body']} 発、" + (f"腕と脚に当てた {k['limbs']} 発、相手の武器を受け止めた {k['parried']} 回、" if b.armed else f"腕や肩で止められた {k['blocked']} 発、") + f"倒れた {k['downs']} 回")
    rows.append("- 流れ（秒は試合の始まりから）:")
    for h in sorted(b.hits, key=lambda h: -b.big(h))[:12]:
        rows.append((h["t"], f"  - {h['t']:.1f} 秒 {b.say_hit(h)}"))
    for d in b.downs:
        rows.append((d["t"] + .01, f"  - {d['t']:.1f} 秒 {b.names[d['who']]}が倒れた。理由: {b.say_cause(d)}。" + (f"{d['up'] - d['t']:.1f} 秒後に立った（{d['count']} まで数えた）" if d["up"] else "立てなかった")))
    for x in b.breaks:
        rows.append((x["t"], f"  - {x['t']:.1f} 秒 {b.names[x['who']]}の{x['part']}が" + ("折れた" if x["what"] == "骨" else "断たれた")))
    if b.armed:
        rows += [f"- 終わりまでに失った血: {b.names[s]} 体の {b.at(s, b.end)['blood_lost'] * 100:.0f} %" for s in ("red", "blue")]
    head = [r for r in rows if isinstance(r, str)]
    return "\n".join(head + [r for _, r in sorted(r for r in rows if not isinstance(r, str))] + [f"- 決着: {b.end:.1f} 秒、{b.names[b.winner] + 'の勝ち' if b.winner else '引き分け'}（{b.finish.split('—')[0].strip()}）"])


def first_json(text):
    """文字列の始めの JSON を読む。答えの後ろに、もう 1 つの JSON や説明が続いていても、始めの 1 つだけを使う。"""
    return json.JSONDecoder().raw_decode(text)[0]


TURN = threading.local()  # いま問いを出している仕事の場所（root）。問いをファイルで渡すとき、どの試合の物かが分かるように


def by_hand(prompt, system=None):
    """問いをファイルで渡す: <root>/desk/001.q.md に問いを書き、答え 001.a.md が置かれるのを待つ（環境変数 NIGHT_WRITER=desk。`claude -p` を使わずに、ほかの書き手に書いてもらう）。
    決まり（system）の無い問いは照合なので、書き手と別の目が答えられるように <root>/check/ へ分ける。"""
    folder = f"{TURN.root}/{'desk' if system else 'check'}"
    os.makedirs(folder, exist_ok=True)
    for x in sorted(os.listdir(folder)):  # 同じ問いに前の答えがあれば、それを使う（途中で止まって、やり直したとき）
        if not system and x.endswith(".q.md") and open(f"{folder}/{x}", encoding="utf-8").read() == prompt and os.path.exists(f"{folder}/{x[:3]}.a.md"):
            return open(f"{folder}/{x[:3]}.a.md", encoding="utf-8").read()
    n = 1 + max([int(x[:3]) for x in os.listdir(folder) if x.endswith(".q.md")], default=0)
    if system:
        put(f"{folder}/system.md", system)
    put(f"{folder}/{n:03d}.q.md", prompt)
    answer = f"{folder}/{n:03d}.a.md"
    end = time.time() + 3600
    was = None
    while time.time() < end:
        try:
            now = open(answer, encoding="utf-8").read()
        except (FileNotFoundError, PermissionError, UnicodeDecodeError):  # まだ無い・書いている途中
            now = None
        if now and now == was:  # 2 度続けて同じなら、書き終わっている
            return now
        was = now
        time.sleep(.5)
    raise RuntimeError(f"答えが 1 時間届きません: {answer}")


def put(path, text):
    """書き終わってから名前を付ける（読む側が書きかけを見ない）。"""
    with open(path + ".part", "w", encoding="utf-8") as f:
        f.write(text)
    os.replace(path + ".part", path)


def ask(prompt, model):
    if os.environ.get("NIGHT_WRITER") == "desk":
        return first_json(re.search(r"\[\s*\{.*\}\s*\]|\{.*\}", by_hand(prompt), re.S)[0])
    r = subprocess.run(["claude", "-p", "--model", model, "--setting-sources", "", "--strict-mcp-config", "--tools", ""], input=prompt, capture_output=True, text=True, encoding="utf-8", shell=os.name == "nt",
                       env=os.environ | {"CLAUDECODE": ""}, timeout=300)
    m = re.search(r"\[\s*\{.*\}\s*\]|\{.*\}", r.stdout, re.S)
    if not m:
        raise RuntimeError(f"演出役の答えが読めません: {(r.stdout + r.stderr)[:300]}")
    return first_json(m[0])


SHAPE = """番組の形: 冒頭の {question:.1f} 秒は、試合の中の 1 つの場面のスロー映像です（下の「冒頭に使える場面」から選ぶ）。映像は結末の直前で止まり、題名が出ます。そのあと試合を始めから最後まで見せ（実況と解説が付く）、倒れた所はスローでもう一度見せます。最後の {answer:.1f} 秒で、番組の語りが冒頭の問いに答えて終わります。
視聴者は冒頭の時点では、この 2 人も結果も知りません。最後の語りの時点では、勝敗も、誰がいつ倒れたかも、全部見終わっています。

冒頭に使える場面:
{scenes}"""


def write(b, people, slots, scenes, url, model="opus", tries=4, wanted=6):
    """slots は {"question": 秒, "answer": 秒}、scenes は冒頭に使える場面の説明の並び。候補をいくつも書かせ、決まりに合う物だけを残し、別の問いで 1 つを選ばせる。返り値は {"title", "question", "answer", "voices": {...}}。"""
    known = facts(b, people)
    shape = SHAPE.format(**slots, scenes="\n".join(f"{i}: {x}" for i, x in enumerate(scenes)))
    prompt = f"""あなたは、格闘技の試合を 1 本の番組にする演出家です。下の試合の事実を読んで、番組の題名と、語りの 2 か所の組を、互いに違う {wanted} 通り書いてください。

{shape}

1 組に書く物:
- scene: 冒頭に使う場面の番号
- title: 番組の題名（12 字まで）。結末を明かさない
- question: 冒頭の語り。その場面の映像を見ながら聞く。視聴者が答えを知りたくなる問いを 1 つだけ置く。勝者と結末は言わない（1 秒に約 6 字、{slots['question'] - .8:.1f} 秒まで）
- answer: 最後の語り。冒頭の問いに、試合の事実で答える（1 秒に約 6 字、{slots['answer'] - 1.5:.1f} 秒まで）。見終わったことの並べ直しは、答えにならない
- only_here: この問いの答えが、この試合ならではの物である理由（事実の行を挙げる）

決まり: 事実に無いことと、事実から言えない気持ちや狙いは書かない。数は事実にある数だけを、事実と同じ意味で使う。耳で聞いて一度で分かる、短い話し言葉の文にする（ですます）。前置きの無い言葉（視聴者がまだ聞いていない事情）を使わない。

試合の事実:
{known}

答えは [{{"scene": 0, "title": "…", "question": "…", "answer": "…", "only_here": "…"}}, …] の JSON だけ。"""
    allowed, note, good = numbers(known) | {"1", "2"}, "", []
    for _ in range(tries):
        for r in ask(prompt + note, model):
            wrong = check(r, slots, allowed, url) + ([] if r.get("scene") in range(len(scenes)) else ["scene の番号がありません"])
            if wrong:
                note += f"\n- 「{r.get('question')}」「{r.get('answer')}」: {'。'.join(wrong)}"
            else:
                good.append(r)
        if len(good) >= 3:
            break
        note = "\n\n前の答えで、決まりに合わなかった物と理由（合う物を書き直す）:" + note.split("（合う物を書き直す）:")[-1]
    if not good:
        raise RuntimeError("演出役の語りが決まりに収まりません:" + note)
    listing = "\n".join(f"{i}: 場面 {r['scene']} 題名「{r['title']}」 冒頭「{r['question']}」 最後「{r['answer']}」" for i, r in enumerate(good))
    pick = ask(f"""あなたは番組の編集長です。1 つの試合の番組の、題名・冒頭の問い・最後の答えの候補から、放送する 1 つを選びます。

{shape}

試合の事実:
{known}

候補:
{listing}

候補ごとに、次を確かめてください: 事実と食い違う所や、事実から言い過ぎている所は無いか。答えが見る前から分かってしまう問いや、どの試合でも同じ答えになる問いではないか。冒頭の映像と問いは合っているか。冒頭だけを見聞きした人に、意味が一度で通じるか。最後が、見終わった人にとって新しい答えになっているか（倒した当たりや勝者を言い直しただけの物は、新しくない）。
答えは {{"notes": ["0: …", …], "pick": 番号}} の JSON だけ。""", model)
    r = good[int(pick["pick"])]
    return r | {"notes": pick["notes"], "others": [{k: x[k] for k in ("scene", "title", "question", "answer")} for x in good if x is not r]}


def check(r, slots, allowed, url):
    """決まりに合わない所（無ければ空）。声も作って、長さを測る。"""
    if not all(isinstance(r.get(k), str) and r[k].strip() for k in ("title", "question", "answer")):
        return ["書く物がそろっていません"]
    wrong, r["voices"] = [], {}
    if len(r["title"]) > 14:
        wrong.append("title が長すぎます")
    banned = re.search(BAN, r["question"] + r["answer"] + r["title"])
    if banned:
        wrong.append(f"番組で使わない言葉（{banned[0]}）があります")
    if re.search(r"\d+\.\d+\s*秒|\d+\s*秒(に|で|、|の時点)", r["question"] + r["answer"]):
        wrong.append("試合の時計の秒は、視聴者には意味がありません")
    for k in ("question", "answer"):
        extra = numbers(r[k]) - allowed
        if extra:
            wrong.append(f"{k} の数 {'・'.join(sorted(extra))} は事実にありません")
        r["voices"][k] = say(url, r[k], **VOICE)
        room = slots[k] - (.8 if k == "question" else 1.5)
        if r["voices"][k]["seconds"] > room:
            wrong.append(f"{k} は声にすると {r['voices'][k]['seconds']:.1f} 秒で、{room:.1f} 秒に収まりません")
    return wrong
