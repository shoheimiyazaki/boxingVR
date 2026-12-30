"""撲刀の勝ち抜きの大会の画面（紙・藍・朱。skins/vkf.py の部品で描く）。"""
from edit import SANS, W, box, ease
from skins.vkf import INK, GREY, NAVY, RED, RULE, WHITE, heading, ink


def bracket(org, title, slots, won):
    """勝ち上がり表: 下に地方と名を縦書きで並べ、勝った人の線を朱で上へ伸ばす。"""
    def draw(f, t, dur):
        heading(f, title)
        n = len(slots)
        at = [W / 2 + (i - (n - 1) / 2) * 212 for i in range(n)]
        for i, ((region, name), x) in enumerate(zip(slots, at)):
            k = ease((t - .2 - i * .08) / .4)
            out = any(w is not None and i // 2 ** (r + 1) == j and w != i for r, row in enumerate(won) for j, w in enumerate(row))
            box(f, x - 44, 566, x + 44, 572, NAVY, k)
            ink(f, name, 52, x, 588, "mt", GREY if out else INK, k, weight=700, vertical=True, spacing=.04, most=230)
            ink(f, region, 32, x, 866, "mm", GREY if out else NAVY, k, SANS, 600, 0, most=190)
        rows, base, hot = [(x, 566) for x in at], 566, list(range(n))
        for r, row in enumerate(won):
            top, k, nxt, keep = base - 112, ease((t - .8 - r * .25) / .4), [], []
            for j, w in enumerate(row):
                pair = rows[2 * j:2 * j + 2]
                mid = (pair[0][0] + pair[1][0]) / 2
                for s in sorted((0, 1), key=lambda s: w is not None and hot[2 * j + s] == w):  # 勝った側の線を上に
                    x = pair[s][0]
                    win = w is not None and hot[2 * j + s] == w
                    c, h = (RED, 5) if win else (NAVY, 2)
                    box(f, x - h, top, x + h, base, c, k)
                    box(f, min(x, mid) - (h if x < mid else 0), top - h, max(x, mid) + (h if x > mid else 0), top + h, c, k)
                nxt.append((mid, top))
                keep.append(w)
            rows, hot, base = nxt, keep, top
        x, last = rows[0][0], won[-1][0]
        c, h = (NAVY, 2) if last is None else (RED, 5)
        k = ease((t - 1.6) / .4)
        box(f, x - h, base - 34, x + h, base, c, k)
        if last is not None:
            ink(f, f"優勝　{slots[last][1]}", 46, x + 34, base - 34, "lm", RED, k, weight=700)
    return draw


def treated(org, fight, rows):
    """試合の間の治療の結果: 済んだ処置と、残るけが。rows は {"red": [(部位, 失った物, 残りの割合)], "blue": …}。"""
    def draw(f, t, dur):
        heading(f, "試合間の治療")
        for s, x0 in (("red", 96), ("blue", W / 2 + 24)):
            x1 = x0 + W / 2 - 120
            k = ease((t - .3) / .4)
            box(f, x0, 184, x1, 268, RED if s == "red" else WHITE, k)
            if s == "blue":
                for a in ((x0, 184, x1, 187), (x0, 265, x1, 268), (x0, 184, x0 + 3, 268), (x1 - 3, 184, x1, 268)):
                    box(f, *a, NAVY, k)
            ink(f, fight.people[s]["name"], 48, (x0 + x1) / 2, 226, "mm", WHITE if s == "red" else INK, k, weight=700, most=700)
            for i, (a, b) in enumerate((("止血・輸血", "済み"), ("刀" if fight.card.get("division") == "shinken" else "木刀", "新しい物に交換"))):
                y, q = 322 + i * 76, ease((t - .6 - i * .2) / .4)
                ink(f, a, 36, x0 + 16, y, "lm", NAVY, q, SANS, 600)
                ink(f, b, 40, x1 - 16, y, "rm", INK, q, weight=700)
                box(f, x0, y + 36, x1, y + 38, RULE, q)
            q = ease((t - 1.1) / .4)
            ink(f, "治らないけが", 36, x0 + 16, 500, "lm", RED, q, SANS, 700)
            for i, (part, kind, share) in enumerate(rows[s] or [("大きな物は無い", "", None)]):
                y, q = 576 + i * 92, ease((t - 1.3 - i * .25) / .4)
                ink(f, part, 46, x0 + 16, y, "lm", INK, q, weight=700)
                if share is not None:
                    ink(f, "失った" if kind == "失った" else f"{kind} 残り {share * 100:.0f}%", 48, x1 - 16, y, "rm", RED if share < .6 else INK, q, weight=700, spacing=0)
                box(f, x0, y + 44, x1, y + 46, RULE, q)
    return draw
