"""完成した番組の点検: 長さ・音の大きさ・黒い画面・無音・止まった絵を一覧にする。 usage: py -3 -X utf8 tools/feature/check.py <動画.mp4>"""
import concurrent.futures as cf
import re
import subprocess
import sys

path = sys.argv[1]


def run(*args):
    return subprocess.run(["ffmpeg", "-hide_banner", "-nostats", *args, "-f", "null", "-"], capture_output=True, text=True, encoding="utf-8", errors="replace").stderr


def stamp(x):
    return f"{int(float(x) // 60)}:{float(x) % 60:04.1f}"


jobs = {
    "音の大きさ": lambda: run("-i", path, "-vn", "-af", "ebur128=peak=true:framelog=quiet"),
    "無音": lambda: run("-i", path, "-vn", "-af", "silencedetect=noise=-50dB:d=0.8"),
    "絵": lambda: run("-i", path, "-an", "-vf", "scale=320:-2,blackdetect=d=0.4:pix_th=0.06,freezedetect=n=-62dB:d=3"),
}
with cf.ThreadPoolExecutor(3) as pool:
    out = dict(zip(jobs, pool.map(lambda f: f(), jobs.values())))
print("長さ", re.search(r"Duration: ([\d:.]+)", out["絵"])[1])
print("音の大きさ", *(re.search(rf"\b{k}:\s+(-?[\d.]+)", out["音の大きさ"].split("Summary")[-1])[0] for k in ("I", "LRA", "Peak")))
for name, key, end in (("無音", "無音", r"silence_end: ([\d.]+) \| silence_duration: ([\d.]+)"), ("黒い画面", "絵", r"black_end:([\d.]+) black_duration:([\d.]+)")):
    print(name, [(stamp(float(e) - float(d)), float(d)) for e, d in re.findall(end, out[key])])
print("止まった絵", list(zip(map(stamp, re.findall(r"freeze_start: ([\d.]+)", out["絵"])), re.findall(r"freeze_duration: ([\d.]+)", out["絵"]))))
