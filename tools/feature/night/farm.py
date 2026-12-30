"""撮影: 要る撮りだけを、いくつかの束に分けて並べて撮る。NIGHT_FILM=tower32 なら、その PC で撮って持ってくる（無ければこの PC で 1 束ずつ）。

束は時刻の順に切る（試合は毎回はじめから計算するので、早い時刻の束は早く終わる）。何を撮ったかは taken.json に残し、指定の変わらない撮りは撮り直さない。
"""
import json
import os
import subprocess
import threading
import time
from concurrent.futures import ThreadPoolExecutor

HOST = os.environ.get("NIGHT_FILM", "")
REMOTE = os.environ.get("NIGHT_REMOTE", "D:/LegacyCFDWork/miyazaki/rt-arena-sword-snap-2-34dbd8")  # この PC の決められた作業場所の中（docs/WORKFLOW.md §5.1）
ENGINE = os.environ.get("NIGHT_ENGINE", "v6")  # 撮る exe の置き場の名前。taken.json にも残し、exe が替われば撮り直す
INTRO = os.environ.get("NIGHT_INTRO", ENGINE)  # 入場だけを撮る exe（試合を選んだ exe のまま、入場の動きの直しだけを入れるとき。入場と第 1 ラウンドは画が切り替わる）
BUNDLE = 3600    # 1 束のコマ数の目安
WORKERS = int(os.environ.get("NIGHT_WORKERS", 6 if HOST else 1))


def frames(t):
    return (t["to"] - t["from"]) / t.get("speed", 1.0) * 60


def engine(t):
    return INTRO if t["name"] in ("tred", "tblue") else ENGINE


def bundles(takes):
    out, size = [[]], 0
    for t in sorted(takes, key=lambda t: t["from"]):
        if out[-1] and (size + frames(t) > BUNDLE or engine(out[-1][-1]) != engine(t)):
            out.append([])
            size = 0
        out[-1].append(t)
        size += frames(t)
    return [b for b in out if b]


def run(cmd):
    r = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace")
    if r.returncode:
        raise RuntimeError(f"{' '.join(cmd)[:200]}: {(r.stderr or r.stdout)[-600:]}")
    return r.stdout


def shoot(job, exe):
    root, card, takes, name = job
    made = engine(takes[0])
    began = time.time()
    path = f"{root}/clips/{name}.json"
    old = [x and x for x in card.get("wounds") or []]
    if HOST and old:  # 持ち越すけがのファイルも送る
        card = card | {"wounds": [x and f"night/{name}.{i}.wounds.json" for i, x in enumerate(old)]}
    json.dump(card | {"takes": takes}, open(path, "w", encoding="utf-8"), ensure_ascii=False)
    if HOST:
        win = REMOTE.replace("/", "\\")
        run(["scp", "-q", path, f"{HOST}:{REMOTE}/night/{name}.json"])
        for i, x in enumerate(old):
            if x:
                run(["scp", "-q", x, f"{HOST}:{REMOTE}/night/{name}.{i}.wounds.json"])
        run(["ssh", HOST, f"cd /d {win} && set PATH=%CD%\\{made};%PATH%&& {made}\\miniring-arena.exe feature --card night\\{name}.json --film night\\{name} --supersample 1.5"])
        run(["scp", "-q", f"{HOST}:{REMOTE}/night/{name}/*", f"{root}/clips/"])
        run(["ssh", HOST, f"cd /d {win}\\night && rmdir /s /q {name} && del {name}.json" + "".join(f" {name}.{i}.wounds.json" for i, x in enumerate(old) if x)])
    else:
        run([exe.replace(f"/{ENGINE}/", f"/{made}/"), "feature", "--card", path, "--film", f"{root}/clips", "--supersample", "1.5"])
    os.remove(path)
    return time.time() - began


def mark(t, card):
    """撮りの指定に、絵を変える物（exe・服の色・照明）を足した印。どれかが替われば撮り直す。"""
    return t | {"engine": engine(t)} | {k: card[k] for k in ("corners", "light") if k in card}


def film(jobs, exe):
    """jobs は [(部品の場所, 札, 撮り)]。"""
    todo, lock = [], threading.Lock()
    for root, card, takes in jobs:
        os.makedirs(f"{root}/clips", exist_ok=True)
        have = {t["name"]: t for t in json.load(open(f"{root}/taken.json", encoding="utf-8"))} if os.path.exists(f"{root}/taken.json") else {}
        need = [t for t in takes if have.get(t["name"]) != mark(t, card) or not all(os.path.exists(f"{root}/clips/{t['name']}{e}") for e in (".mp4", ".wav", ".cam.csv") + ((".face.mp4",) if t.get("faces") else ()))]
        tag = f"{os.path.basename(os.path.dirname(root))}-{os.path.basename(root)}"
        todo += [(root, card, b, f"{tag}-{i}") for i, b in enumerate(bundles(need))]
    if HOST and todo:
        subprocess.run(["ssh", HOST, f"mkdir {REMOTE}/night".replace("/", "\\")], capture_output=True)
    print(f"撮影: {len(todo)} 束・{sum(frames(t) for j in todo for t in j[2]):.0f} コマ", flush=True)

    def one(job):
        for attempt in range(2):
            try:
                spent = shoot(job, exe)
                break
            except RuntimeError as e:
                print(f"{job[3]} 失敗（{attempt + 1} 回目）: {e}", flush=True)
        else:
            return job[3]
        with lock:
            path = f"{job[0]}/taken.json"
            old = {t["name"]: t for t in json.load(open(path, encoding="utf-8"))} if os.path.exists(path) else {}
            json.dump(list((old | {t["name"]: mark(t, job[1]) for t in job[2]}).values()), open(path, "w", encoding="utf-8"), ensure_ascii=False)
        print(f"{job[3]}: {len(job[2])} 撮り・{sum(map(frames, job[2])):.0f} コマ・{spent:.0f} 秒", flush=True)

    with ThreadPoolExecutor(WORKERS) as pool:
        bad = [x for x in pool.map(one, todo) if x]
    if bad:
        raise SystemExit(f"撮れなかった束: {bad}")
