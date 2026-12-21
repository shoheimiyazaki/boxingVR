"""ラベル用の切り出し: 等速（当たる 3 s 前〜0.5 s 後）+ 1/4 スロー（1.6 s 前〜0.3 s 後）、映像だけ。
自分の目で読むためのコマの一覧（当たる 1.2 s 前〜0.15 s 後、時刻入り）も作る。
py -3 tools/labelset/clip.py <ラベルの場所>（key.json と <試合>/<試合>.mp4 がある所。リポジトリの根で）"""
import json, subprocess, os, sys
M = sys.argv[1].rstrip('/') + '/'
key = json.load(open(M + 'key.json', encoding='utf-8'))
out = M + 'clips/'
os.makedirs(out, exist_ok=True)
for k in key:
    src = f"{M}{k['bout']}/{k['bout']}.mp4"
    c = k['contact']
    a, b = max(0.0, c - 3.0), c + 0.5
    sa, sb = max(0.0, c - 1.6), c + 0.3
    dst = f"{out}{k['id']}.mp4"
    subprocess.run(['ffmpeg', '-loglevel', 'error', '-y', '-i', src, '-filter_complex',
                    f"[0:v]trim={a}:{b},setpts=PTS-STARTPTS,scale=960:-2[v1];[0:v]trim={sa}:{sb},setpts=4*(PTS-STARTPTS),scale=960:-2[v2];[v1][v2]concat=n=2:v=1:a=0[v]",
                    '-map', '[v]', '-c:v', 'libx264', '-crf', '26', '-preset', 'slow', '-r', '30', dst], check=True)
    times = ','.join(f'{c + d:.2f}' for d in (-1.2, -0.9, -0.6, -0.45, -0.3, -0.2, -0.13, -0.07, -0.03, 0.0, 0.07, 0.15))
    subprocess.run(['py', '-3', 'tools/sheet.py', src, f"{out}{k['id']}.sheet.png", '--times', times], check=True)
    ctx = ','.join(f'{c + d:.2f}' for d in (-3.0, -2.85, -2.7, -2.55, -2.4, -2.25, -2.1, -1.95, -1.8, -1.65, -1.5, -1.35))
    subprocess.run(['py', '-3', 'tools/sheet.py', src, f"{out}{k['id']}.context.png", '--times', ctx], check=True)
    fine = ','.join(f'{c + d:.3f}' for d in (-0.45, -0.40, -0.35, -0.30, -0.25, -0.20, -0.15, -0.10, -0.05, 0.0, 0.05, 0.10))
    subprocess.run(['py', '-3', 'tools/sheet.py', src, f"{out}{k['id']}.fine.png", '--times', fine], check=True)
    print(k['id'], 'ok')
