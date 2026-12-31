using System.Numerics;

namespace MiniRing.Voxels;

/// <summary>砕けたボクセル 1 個ぶんの音の粒: 何の材質だったか（<see cref="BoxerAnatomy"/> の番号）と、1 発の始まりから鳴るまで [s]。</summary>
public readonly record struct ShatterGrain(byte Material, float Delay);

/// <summary>
/// 1 発で砕けたボクセルの列（音と演出用）。粒は砕けた順（当たった所に近い順）に、少しずつ遅れて並ぶ。
/// <paramref name="Fatal"/> はこの 1 発で臓器が壊れて死んだとき。
/// <paramref name="Cut"/> は、接触そのもの（圧力を狭い所へ集めた面: 刃・切っ先など）がセルを取ったとき。打撃のエネルギーで潰して掘った砕け（拳・床）は false。音専用。
/// <paramref name="Break"/> は武器が折れたとき（粒は無く、折れる音だけ）。
/// </summary>
public sealed record ShatterEvent(Vector3 Point, IReadOnlyList<ShatterGrain> Grains, bool Fatal, bool Cut = false, WeaponBreak? Break = null);

/// <summary>武器が 2 つに分かれたこと（音専用）: 折れた所の材質（<see cref="BoxerAnatomy"/> の番号）と、離れた側・残った側の形。</summary>
public sealed record WeaponBreak(byte Material, BrokenHalf Piece, BrokenHalf Rest);

/// <summary>分かれた片の大きさ: 長さ・幅・厚さ [m] と体積 [m³]。</summary>
public readonly record struct BrokenHalf(float Length, float Width, float Thickness, float Volume);
