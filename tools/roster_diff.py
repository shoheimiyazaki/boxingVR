"""Per-character win rates of two rosterleague runs (same seed, before / after a change).

    py -3 tools/roster_diff.py <before.md> <after.md> [<before2.md> <after2.md> ...]

Reads the 成績 table (キャラ, スタイル・装備, 勝-分-敗) of each file and prints, per character, the win rate
(wins + draws / 2) before and after for each pair of files and the summed difference, sorted by textbook.
"""
import re, sys


def standings(path):
    rows = {}
    for line in open(path, encoding='utf-8'):
        m = re.match(r'^\| \d+ \| (\S+) \| ([^|・]+)・[^|]* \| [^|]* \| (\d+)-(\d+)-(\d+) \|', line)
        if m:
            w, d, l = (int(x) for x in m.group(3, 4, 5))
            rows[m.group(1)] = (m.group(2).strip(), (w + d / 2) / (w + d + l), w + d + l)
    return rows


def main():
    files = sys.argv[1:]
    if len(files) < 2 or len(files) % 2:
        raise SystemExit(__doc__)
    runs = [(standings(files[i]), standings(files[i + 1])) for i in range(0, len(files), 2)]
    names = sorted(runs[0][1], key=lambda n: (runs[0][1][n][0], n))
    head = ' | '.join(f'run {i + 1} before → after' for i in range(len(runs)))
    print(f'| キャラ | 教科書 | {head} | 差の和 [pp] |')
    print('|---|---|' + '---|' * len(runs) + '---|')
    for n in names:
        cells, total = [], 0.0
        for before, after in runs:
            b, a = before[n][1], after[n][1]
            cells.append(f'{100 * b:.0f} → {100 * a:.0f}')
            total += a - b
        print(f'| {n} | {runs[0][1][n][0]} | {" | ".join(cells)} | {100 * total:+.0f} |')
    games = runs[0][1][names[0]][2]
    print(f'\n1 人 {games} 試合 / 1 回。勝率の差の揺れ（2 標準誤差）は 1 回で約 ±{200 * (0.25 / games) ** 0.5 * 2 ** 0.5:.0f} pp。')


if __name__ == '__main__':
    main()
