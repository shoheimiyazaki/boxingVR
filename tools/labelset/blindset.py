"""目隠しの読み手（サブエージェント）の作業場を作る。動画の名前をランダムな番号に付け替え、ラベル・選んだ型は入れない。
py -3 tools/labelset/blindset.py <ラベルの場所> <作業場> --targets L01,L02,... [--examples L03,...] [--digest 1] [--seed 1]
- 作業場には: TASK.md（問いと答え方）、X??.coarse.png / X??.fine.png（コマの一覧）、--digest なら X??.digest.md（台帳の物理の要約）、
  --examples なら手本（E??.* と EXAMPLES.md: 人の答えと一言）。
- 番号と L の対応は <ラベルの場所>/blind_maps/<作業場の名前>.json（作業場の外）。
- 採点: py -3 tools/labelset/compare.py <ラベルの場所> <場所>/human.txt <名前>=<作業場>/answers.txt@<対応の json>"""
import json, os, random, shutil, sys

def arg(name, default=None):
    return sys.argv[sys.argv.index(name) + 1] if name in sys.argv else default

M = sys.argv[1].rstrip('/') + '/'
W = sys.argv[2].rstrip('/') + '/'
targets = arg('--targets').split(',')
examples = [x for x in (arg('--examples') or '').split(',') if x]
use_digest = arg('--digest', '0') in ('1', 'true')
rng = random.Random(int(arg('--seed', '1')))
os.makedirs(W, exist_ok=True)
key = {k['id']: k for k in json.load(open(M + 'key.json', encoding='utf-8'))}
human = {l.split()[0]: l.rstrip('\n') for l in open(M + 'human.txt', encoding='utf-8') if l[:1] == 'L'}

def ids(prefix, xs):
    nums = rng.sample(range(10, 100), len(xs))
    pairs = list(zip(xs, [f'{prefix}{n}' for n in nums]))
    rng.shuffle(pairs)
    return pairs

def copy(lid, nid):
    shutil.copy(f'{M}clips/{lid}.sheet.png', f'{W}{nid}.coarse.png')
    shutil.copy(f'{M}clips/{lid}.fine.png', f'{W}{nid}.fine.png')
    if os.path.exists(f'{M}clips/{lid}.context.png'):
        shutil.copy(f'{M}clips/{lid}.context.png', f'{W}{nid}.context.png')
    if use_digest:
        shutil.copy(f'{M}digest/{lid}.md', f'{W}{nid}.digest.md')

def who(lid):
    k = key[lid]; v = 1 - k['attacker']; col = {0: '赤', 1: '青'}
    return f"受け手 = {col[v]}のパンツの {k['victim']}、打ち手 = {col[k['attacker']]}のパンツの {k['attackerName']}、問いの打ちは {k['contact']:.2f} s"

T = ids('X', targets); E = ids('E', examples)
for lid, nid in T + E: copy(lid, nid)
os.makedirs(M + 'blind_maps', exist_ok=True)
json.dump({nid: lid for lid, nid in T}, open(f"{M}blind_maps/{os.path.basename(W.rstrip('/'))}.json", 'w'), indent=1)

task = open(os.path.join(os.path.dirname(__file__), 'TASK_TEMPLATE.md'), encoding='utf-8').read()
task = task.replace('{{DIGEST}}', open(os.path.join(os.path.dirname(__file__), 'DIGEST_GUIDE.md'), encoding='utf-8').read() if use_digest else '台帳の要約は無い。コマの一覧だけから答える。')
task = task.replace('{{EXAMPLES}}', '手本は EXAMPLES.md（人が動画を見て答えたもの。人の目が正）。先に全部読み、人が何を手がかりにしているかを掴んでから答える。' if E else '手本は無い。')
task += '\n## 答える動画\n\n' + '\n'.join(f'- {nid}: {who(lid)}' for lid, nid in sorted(T, key=lambda p: p[1])) + '\n'
open(W + 'TASK.md', 'w', encoding='utf-8').write(task)
if E:
    ex = ['# 手本（人の答え。書式は「Q1 Q2 Q3 Q4 Q5 一言」、? は人が答えなかった所）', '']
    for lid, nid in sorted(E, key=lambda p: p[1]):
        h = human[lid].split(None, 1)[1]
        ex.append(f'- {nid}（{who(lid)}）: {h}')
    open(W + 'EXAMPLES.md', 'w', encoding='utf-8').write('\n'.join(ex) + '\n')
print(W, len(T), 'targets', len(E), 'examples')
