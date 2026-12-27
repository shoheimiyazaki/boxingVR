"""団体ごとの画面。tv.py・look.py の部品を、団体の側で描き直した物。

ここに同じ名の関数がある部品だけが置き換わり、無い物は tv.py・look.py の形のまま（VFC は全部そのまま）。
"""
import importlib
import os

_here = os.path.dirname(os.path.abspath(__file__))
_loaded = {}


def of(org):
    """団体の画面のモジュール。無ければ None。"""
    if org not in _loaded:
        _loaded[org] = importlib.import_module(f"skins.{org}") if os.path.exists(f"{_here}/{org}.py") else None
    return _loaded[org]


def skinned(draw):
    """第 1 引数が団体の名か、団体の名を持つ組（look.THEMES の値）の部品を、団体の描き方があればそちらへ回す。"""
    def pick(org, *a, **k):
        skin = of(org if isinstance(org, str) else org["org"].lower())
        return (getattr(skin, draw.__name__, None) or draw)(org, *a, **k)
    pick.__name__, pick.__doc__, pick.plain = draw.__name__, draw.__doc__, draw
    return pick
