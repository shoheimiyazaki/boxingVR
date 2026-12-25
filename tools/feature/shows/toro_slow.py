"""『八度目のカウント』のスロー・寄りの撮りを toro_shots.json に足す（1 ステップ = 2 コマの 1/8 倍速か、1/4 倍速）。"""
import json
import os

path = os.path.join(os.path.dirname(os.path.abspath(__file__)), "toro_shots.json")
d = json.load(open(path, encoding="utf-8"))
pair = lambda n, a, b, v, **k: {"name": n, "from": a, "to": b, "speed": v, "on": "pair", "el": 6, "dist": 2.1} | k
d["fights"]["slow"] = {"card": "main", "seed": 1, "takes": [
    {"name": "pr", "from": 0.3, "to": 2.5, "speed": 0.4, "on": "redHead", "az": 8, "el": 3, "dist": 1.15, "distTo": 0.95},
    {"name": "pb", "from": 0.3, "to": 2.5, "speed": 0.4, "on": "blueHead", "az": -8, "el": 0, "dist": 1.15, "distTo": 0.95},
    {"name": "both", "from": 0.2, "to": 3.0, "speed": 0.4, "on": "red", "az": 160, "el": 6, "dist": 2.6},
    pair("a1", 10.3, 11.1, .125), pair("b1", 72.75, 73.65, .125), {"name": "b1c", "from": 73.0, "to": 73.45, "speed": .125, "on": "redHead", "az": 95, "el": 4, "dist": 1.2},
    pair("b2", 79.6, 80.5, .125), pair("c2", 144.5, 145.65, .125),
    {"name": "kr", "from": 145.4, "to": 163.0, "on": "redHead", "az": 25, "el": 16, "dist": 1.9},
    {"name": "krw", "from": 153.0, "to": 163.0, "on": "red", "az": 200, "el": 8, "dist": 2.6},
    pair("d2", 213.1, 216.8, .25, az=180), pair("e3", 268.3, 269.5, .25), pair("e6", 285.0, 286.5, .25),
    pair("f1", 310.0, 311.0, .125), {"name": "f1c", "from": 310.2, "to": 310.65, "speed": .125, "on": "redHead", "az": 90, "el": 4, "dist": 1.25},
    {"name": "kf", "from": 310.9, "to": 327.5, "on": "redHead", "az": 25, "el": 16, "dist": 1.9},
    {"name": "wb", "from": 318.0, "to": 327.5, "speed": 0.7, "on": "blueHead", "az": 15, "el": 2, "dist": 1.4},
]}
json.dump(d, open(path, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
