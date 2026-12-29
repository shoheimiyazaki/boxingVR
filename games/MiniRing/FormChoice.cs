using System.Numerics;
using MiniRing.Bots;
using MiniRing.Motion;
using MiniRing.Weapons;

namespace MiniRing;

/// <summary>
/// 武器の型を意図から選ぶ段（docs/INTENT_CONTROL.md「技の選び方」）。候補はボットと同じ技の一覧（<see cref="FormSwordsman.Techniques(WeaponKind, float, float, IReadOnlyDictionary{string, FormTune}?, bool, IReadOnlyDictionary{string, MoveFile}?, MotionFrame?)"/>）で、
/// 出し方も同じ型の経路。ここは選ぶだけ。どの型も同じ式で点を付ける: 間合いの合い × 弱・強への合い × 斬りの向き × 教科書の重み × 当たりやすさ（平均より当たらない型だけ下げる、<see cref="SwordFormLanding"/>） × 新しさ。
/// </summary>
internal sealed class FormChoice
{
    /// <summary>間合いのずれを許す幅 [m]。ボットが技を出す窓（<see cref="MotionTechnique.Window"/> 0.0845 m）の 1.5 倍: 人は間合いをボットほど細かく合わせない。</summary>
    private const float RangeWidth = 0.13f;

    /// <summary>押した方向と逆へ走る斬りにも残す点の割合（方向は好みで、間合いの合わない技を無理に出さない）。</summary>
    private const float WayFloor = 0.3f;

    /// <summary>弱・強の逆の端の型に残す点の割合。</summary>
    private const float WeightFloor = 0.15f;

    /// <summary>強で、終わるまでが最も長い型（3 打の続き技）に残す点の割合。1 回押しただけで 2.5 秒縛られる型ばかりにしない。</summary>
    private const float LongFloor = 0.5f;

    /// <summary>型 1 つの、選ぶために読む値（型の経路から出す）。<c>Quick</c>・<c>Mighty</c> は一覧の中の順位 [0..1]。</summary>
    internal readonly record struct Entry(MotionTechnique Technique, Vector3 Way, float Quick, float Mighty, float Liking);

    private readonly IReadOnlyList<Entry> _entries;

    public FormChoice(WeaponKind weapon, float armReach, WeaponStyle style)
        => _entries = Build(weapon, armReach, style);

    internal IReadOnlyList<Entry> Entries => _entries;

    private static IReadOnlyList<Entry> Build(WeaponKind weapon, float reach, WeaponStyle style)
    {
        var least = MathF.Max(0f, (style.InnerMinReach ?? style.MinReach) - FormSwordsman.LengthShortfall(weapon));
        var read = FormSwordsman.Techniques(weapon, reach, least, style.Forms, flows: style.FlowMoves)
            .Select(t => (Technique: t, Liking: MathF.Sqrt(style.TechniqueWeights?.GetValueOrDefault(t.Name, 1f) ?? 1f) * MathF.Min(1f, SwordFormLanding.Of(weapon, t.Name)), Read: ReadPath(t, reach)))
            .Where(x => x.Liking > 0f).ToArray();
        float Rank(Func<(MotionTechnique Technique, float Liking, (Vector3 Way, float Speed, float Commit) Read), float> of, float value)
            => read.Length < 2 ? 1f : read.Count(x => of(x) < value) / (read.Length - 1f);
        return [.. read.Select(x => new Entry(x.Technique, x.Read.Way, 1f - Rank(y => y.Read.Commit, x.Read.Commit), Rank(y => y.Read.Speed, x.Read.Speed), x.Liking))];
    }

    /// <summary>型の経路から、初めの打ちの先の向き（体フレーム、長さ 1）・先の最大の速さ・縛られる時間（着くまで ＋ 全体の半分）を読む。</summary>
    private static (Vector3 Way, float Speed, float Commit) ReadPath(MotionTechnique technique, float reach)
    {
        var motion = technique.Motion;
        if (motion.Kick is not null)
        {
            return (Vector3.UnitZ, 0f, motion.Duration);
        }

        var frames = motion.Frames;
        var first = MotionAim.Curve(technique, reach).Strikes[0].Time;
        var tip = (MotionAim.StrikingEndX(technique, reach) - Weapon.GripOf(technique.Weapon).X) / reach;
        Vector3 Tip(int i) => frames[i].Right + (frames[i].Blade * tip);
        var last = Math.Clamp((int)MathF.Round(first / motion.FrameTime), 1, frames.Count - 1);
        var (way, top) = (Vector3.UnitZ, 0f);
        for (var i = 1; i < frames.Count; i++)
        {
            var step = Tip(i) - Tip(i - 1);
            if (step.Length() <= top) { continue; }
            top = step.Length();
            if (i <= last) { way = Vector3.Normalize(step); }
        }

        return (way, top / motion.FrameTime, first + (0.5f * motion.Duration));
    }

    /// <summary>
    /// いちばん合う型。<paramref name="way"/> は押した方向（X = 右、Y = 前）: 横はその側へ走る斬り、前は振り下ろし・突き、後ろは斬り上げ。
    /// 弱は早く終わる型、強は先の速い型（速さの 2 乗が打ちのエネルギー）。
    /// </summary>
    public MotionTechnique? Pick(float gap, Vector2 way, bool heavy, ChoiceMemory memory)
    {
        MotionTechnique? best = null;
        var top = 0f;
        foreach (var e in _entries)
        {
            var off = (gap - e.Technique.Range) / RangeWidth;
            var toward = MathF.Abs(way.X) > MathF.Abs(way.Y) ? -e.Way.X * MathF.Sign(way.X) // 体のローカル +X は左
                : way.Y > 0f ? MathF.Max(-e.Way.Y, e.Way.Z)
                : way.Y < 0f ? e.Way.Y : 1f;
            var score = e.Liking * memory.Fresh(e.Technique.Name) / (1f + (off * off))
                * float.Lerp(WayFloor, 1f, MathF.Max(0f, toward))
                * float.Lerp(WeightFloor, 1f, heavy ? e.Mighty * float.Lerp(LongFloor, 1f, e.Quick) : e.Quick);
            if (score > top)
            {
                (best, top) = (e.Technique, score);
            }
        }

        return best;
    }
}
