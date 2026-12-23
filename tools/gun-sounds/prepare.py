"""銃の音の素材を作る: The Free Firearm Sound Library（CC0）の録音から、出来事 1 つずつを切り出して games/MiniRing/Assets/Guns/*.wav へ。

  py -3 -I tools/gun-sounds/prepare.py <録音のフォルダ> games/MiniRing/Assets/Guns

録音は github.com/buddingmonkey/FreeFirearmsSFXLibrary（CC0）の Master Tracks（A_4.wav …）と Prepared SFX（P_<銃>_<名前>.wav に改名）。
SOURCES の 1 行 = 作る音 1 つ: 名前 → [(録音, 始め [s], 長さ [s], 速さ（1 より小さいと低く長い）, 大きさ, 置く時刻 [s])] を重ねる。
"""
import os, struct, sys
import numpy as np
from scipy.signal import resample_poly, butter, sosfilt
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from wavio import read

RATE = 44100
SHOT, ACT = 1.4, 0.35
SOURCES = {
    # 発射（肩の近くのマイク）
    'pistol-shot': [('P_Walther_PPQ_X_31P', 1.08, SHOT, 1, 1, 0)],
    'pistol9-shot': [('P_Walther_PPQ_X_39P', 6.44, SHOT, 0.95, 1, 0)],
    'pistol45-shot': [('P_1911_A_42P', 0.94, SHOT, 0.94, 1, 0)],
    'revolver-shot': [('P_Smith_&_Wesson_642_V_27P', 0.80, SHOT, 0.9, 1, 0), ('P_Smith_&_Wesson_642_V_22P', 0.67, SHOT, 0.7, 0.5, 0)],
    'shotgun-shot': [('P_Nova_O_21P', 0.43, SHOT, 0.92, 1, 0)],
    'overunder-shot': [('P_CD_H_21P', 0.46, SHOT, 0.85, 1, 0)],
    'smg-shot': [('P_Carl_Gustav_M45_G_31P', 3.50, 0.9, 1, 1, 0)],
    'rifle-shot': [('P_AK-47_C_28P', 0.61, SHOT, 1, 1, 0)],
    'antimateriel-shot': [('P_Mosin_Nagant_M_21P', 1.03, 1.8, 0.8, 0.9, 0), ('P_Mosin_Nagant_M_26P', 1.13, 1.8, 0.5, 1, 0)],
    # 先台（引く・押す）
    'pump-back': [('O_4', 0.99, 0.30, 1, 1, 0)],
    'pump-forward': [('O_5', 1.07, 0.30, 1, 1, 0)],
    'shell-in': [('H_3', 0.90, 0.38, 1, 1, 0)],
    # 弾倉
    'pistol-out': [('X_5', 1.35, ACT, 1, 1, 0)], 'pistol-in': [('X_4', 3.01, ACT, 1, 1, 0)],
    'pistol45-out': [('A_5', 0.19, ACT, 1, 1, 0)], 'pistol45-in': [('A_4', 2.94, ACT, 1, 1, 0)],
    'smg-out': [('G_9', 1.20, ACT, 1, 1, 0)], 'smg-in': [('G_8', 1.87, ACT, 1, 1, 0)],
    'rifle-out': [('C_11', 0.28, ACT, 1, 1, 0)], 'rifle-in': [('C_10', 0.21, ACT, 1, 1, 0)],
    'antimateriel-out': [('N_11', 2.14, 0.4, 0.8, 1, 0)], 'antimateriel-in': [('N_10', 2.75, 0.4, 0.8, 1, 0)],
    # 遊底・ボルト
    'pistol-back': [('X_8', 0.86, ACT, 1, 1, 0)], 'pistol-forward': [('X_11', 0.75, ACT, 1, 1, 0)],
    'pistol45-back': [('A_8', 0.44, ACT, 1, 1, 0)], 'pistol45-forward': [('A_17', 0.89, ACT, 1, 1, 0)],
    'smg-back': [('G_10', 0.95, ACT, 1, 1, 0)], 'smg-forward': [('G_3', 0.70, ACT, 1, 1, 0)],
    'rifle-back': [('C_12', 0.88, ACT, 1, 1, 0)], 'rifle-forward': [('C_13', 0.14, ACT, 1, 1, 0)],
    'antimateriel-back': [('M_4', 0.84, 0.45, 0.75, 1, 0)], 'antimateriel-forward': [('M_6', 0.78, 0.5, 0.75, 1, 0)],
    # 回転弾倉: 開いて薬莢を落とす / 6 発を差して閉じる
    'revolver-out': [('V_11', 1.49, ACT, 1, 0.8, 0), ('V_3', 0.76, 0.6, 1, 1, 0.12)],
    'revolver-in': [('V_18', 3.42, 0.3, 1, 0.8, 0), ('V_12', 0.86, ACT, 1, 1, 0.16)],
    # 中折れ: 錠を外して折る / 2 発を差して閉じる
    'overunder-out': [('H_13', 0.21, 0.2, 1, 0.8, 0), ('K_4', 1.38, ACT, 0.85, 1, 0.08)],
    'overunder-in': [('O_7', 0.17, 0.4, 1, 0.6, 0), ('K_5', 1.09, ACT, 0.85, 1, 0.22)],
    # 空撃ち
    'pistol-dry': [('X_18', 0.57, 0.2, 1, 1, 0)], 'revolver-dry': [('V_5', 1.53, 0.2, 1, 1, 0)], 'long-dry': [('O_8', 0.24, 0.2, 1, 1, 0)],
}


def clip(folder, name, start, length, pace):
    rate, x, _ = read(os.path.join(folder, name + '.wav'))
    a = max(0, int((start - 0.004) * rate))
    x = x[a:a + int(length * pace * rate)]
    m = x[:, np.argmax((x ** 2).sum(0))]  # 大きい方のマイク（足すと位相で痩せる）
    up, down = RATE, int(round(rate * pace))
    g = np.gcd(up, down)
    return resample_poly(m, up // g, down // g)


def main(source, out):
    os.makedirs(out, exist_ok=True)
    for name, layers in SOURCES.items():
        shot = name.endswith('-shot')
        parts = [(int(at * RATE), gain, clip(source, src, start, length, pace)) for src, start, length, pace, gain, at in layers]
        y = np.zeros(max(at + len(c) for at, _, c in parts))
        for at, gain, c in parts:
            y[at:at + len(c)] += gain * c / np.abs(c).max()
        y = sosfilt(butter(2, 30 if shot else 90, 'highpass', fs=RATE, output='sos'), y)
        if shot:
            y = np.tanh(2.2 * y / np.abs(y).max())  # 山を抑えて胴の音を前へ
        elif name.startswith('pump'):
            y = np.tanh(3.0 * y / np.abs(y).max())  # 先台の擦れと突き当たりは、発射の響きの中でも聞こえるように太くする
        t = np.arange(len(y))[::-1] / RATE
        y *= np.minimum(1, t / (0.5 * len(y) / RATE if shot else 0.06))  # 終わりを消す
        y *= (0.98 if shot or name.startswith('pump') else 0.75) / np.abs(y).max()
        pcm = (y * 32767).astype('<i2').tobytes()
        with open(os.path.join(out, name + '.wav'), 'wb') as f:
            f.write(b'RIFF' + struct.pack('<I', 36 + len(pcm)) + b'WAVEfmt ' + struct.pack('<IHHIIHH', 16, 1, 1, RATE, RATE * 2, 2, 16) + b'data' + struct.pack('<I', len(pcm)) + pcm)
        e = y ** 2
        print(f'{name:22s} {len(y) / RATE:.2f}s  エネルギーの半分まで {np.searchsorted(np.cumsum(e), e.sum() / 2) / RATE * 1000:.0f} ms')


main(sys.argv[1], sys.argv[2])
