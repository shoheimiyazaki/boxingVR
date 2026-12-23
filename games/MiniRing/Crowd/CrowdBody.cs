namespace MiniRing.Crowd;

/// <summary>
/// 会場の NPC（店員・客、docs/plans/STAGES_PLAN.md §5.1）の体の調整値。選手と同じ <see cref="Fighter"/> の同じ体（立ち方・足の運び・起き上がり・筋・材料）で、違いは 2 つだけ:
/// <list type="number">
/// <item><b>歩く速さ</b> <see cref="WalkSpeed"/>: 選手の <see cref="FighterTuning.WalkSpeed"/> 0.92 m/s は構えを保ったすり足の速さ。NPC は構えずに前を向いて歩く・小走りで逃げる人なので、
/// 指令 1 の速さをその速さにする（出せる加速・踏ん張り・足の運びの式は選手と同じ）。</item>
/// <item><b>粗いボクセル</b>（<see cref="FighterTuning.VoxelSize"/> を <see cref="VoxelScale"/> 倍）: 当たりの計算はセルの数に比例して重いので、障害物の体は
/// 1 辺 2 倍（セルの数 1/8）にする。質量は今まで通りボクセルの体積から出る（<c>BodyMassTable</c>、CLAUDE.md §1.7）ので、体の重さは選手とほぼ同じ。</item>
/// </list>
/// 2026-12-23 まで、NPC は凍結した関節の道（<see cref="FighterTuning.SupportPairFight"/>、関節トルクだけで立つ層）で立っていた。その層が歩ける上限は 0.3 m/s で、
/// 店員も客もほとんど動けず選手に関われなかったので、選手と同じ体へ替えた（一つの現象には一つのモデル、CLAUDE.md §1.5）。近道は docs/DEBT.md「会場の NPC」。
/// </summary>
public static class CrowdBody
{
    /// <summary>
    /// ボクセルの 1 辺の倍率。2 倍でセルの数は 1/8（体 1 つの当たりの費用もほぼそれに比例）。3 倍は指・目・顔の層が 1〜2 セルになって形が崩れる
    /// （顔の層は持たない: <see cref="FighterTuning.ModelSubdivisions"/> は描画の細かさで、当たりには響かない）。
    /// </summary>
    public const float VoxelScale = 2f;

    /// <summary>移動の指令 1 の速さ [m/s]。人の小走り（歩きは 1.4、ジョギングは 2.2〜2.7）。普段の歩きは役の <see cref="Venues.VenueExtra.Pace"/> まで。</summary>
    public const float WalkSpeed = 2.2f;

    /// <summary>NPC の体の調整値（試合の調整値 <paramref name="match"/> に、歩く速さとボクセルの粗さを重ねる）。</summary>
    public static FighterTuning For(FighterTuning match)
    {
        ArgumentNullException.ThrowIfNull(match);
        return match with { VoxelSize = match.VoxelSize * VoxelScale, WalkSpeed = WalkSpeed };
    }
}
