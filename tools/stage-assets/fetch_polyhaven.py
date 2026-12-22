"""Poly Haven（CC0）から、会場の素材の元を assets-src/polyhaven/ へ取る（リポジトリには入れない）。

  py -3 -I tools/stage-assets/fetch_polyhaven.py            stage_models.json のモデル（1K の glTF、色と粗さ/金属の絵だけ）
  py -3 -I tools/stage-assets/fetch_polyhaven.py --skies     SKIES の空（1K の .hdr）
"""
import json, pathlib, sys, urllib.request
from concurrent.futures import ThreadPoolExecutor

HERE = pathlib.Path(__file__).resolve().parent
OUT = HERE.parent.parent / 'assets-src' / 'polyhaven'
SKIES = ['belfast_sunset_puresky', 'the_sky_is_on_fire', 'kloppenheim_02_puresky', 'kloppenheim_07_puresky']
HOST = 'https://dl.polyhaven.org/'


def get(url):
    if not (url.startswith('https://api.polyhaven.com/') or url.startswith(HOST)):
        raise SystemExit(f'知らない場所: {url}')
    with urllib.request.urlopen(urllib.request.Request(url, headers={'User-Agent': 'asset-fetch/1.0'}), timeout=120) as r:
        return r.read()


def save(base, relative, url):
    path = (base / relative).resolve()
    if base.resolve() not in path.parents:
        raise SystemExit(f'外へ出る名前: {relative}')
    if not path.exists():
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(get(url))


def model(asset):
    base = OUT / 'models' / asset
    files = json.loads(get(f'https://api.polyhaven.com/files/{asset}'))
    gltf = files['gltf']['1k']['gltf']
    save(base, f'{asset}.gltf', gltf['url'])
    for name, part in gltf['include'].items():
        if name.endswith('.bin') or not any(k in name.lower() for k in ('_nor', '_disp', '_ao_')):
            save(base, name, part['url'])
    return asset


def sky(asset):
    files = json.loads(get(f'https://api.polyhaven.com/files/{asset}'))
    save(OUT / 'skies', f'{asset}.hdr', files['hdri']['1k']['hdr']['url'])
    return asset


if __name__ == '__main__':
    names, job = (SKIES, sky) if '--skies' in sys.argv else (sorted({m['id'] for m in json.loads((HERE / 'stage_models.json').read_text('utf-8')).values()}), model)
    with ThreadPoolExecutor(6) as pool:
        for future in [pool.submit(job, n) for n in names]:
            try:
                print('ok', future.result(), flush=True)
            except Exception as e:  # 1 つ失敗しても残りは取る
                print('FAILED', e, flush=True)
