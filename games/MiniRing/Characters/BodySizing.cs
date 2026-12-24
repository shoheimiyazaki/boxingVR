namespace MiniRing.Characters;

/// <summary>
/// 体格（<see cref="BodyBuild"/>）と、名簿の紙の身長・体重を 1 つの式でつなぐ（CLAUDE.md §1.5・§1.7: 紙の数字は見えている体から）。
/// <para>
/// 身長 = 物理の体の立った高さ（<see cref="PhysicalHeightMeters"/>: 足の裏から頭の上まで、部位の箱を生成の並びで積んだ高さ）、
/// 体重 = 物理の体の質量（<see cref="PhysicalMassKg"/>: 部位の体積に比例。試合の体の <see cref="Fighter.TotalMass"/> と同じ）。
/// 名簿のプロフィール（<see cref="CharacterProfile.HeightOf"/>・<see cref="CharacterProfile.WeightOf"/>）、計量・階級、キャラメイクはこの値だけを使う
/// （2026-11-24 まで紙は 175 cm × 比・72 kg × 比² × 太さという別の式で、基準で 29 cm・4 kg ずれていた）。
/// </para>
/// <para>
/// キャラメイクの逆向き（<see cref="Solve"/>）: 指定の身長になる身長の比を、次に指定の体重になる太さ（<see cref="BodyBuild.Muscle"/>）を二分法で解く
/// （高さは身長の比に、質量は太さに単調に増える）。解いた体格から出し直すとちょうど指定の値に戻る。強さの倍率は持たない（決めるのは寸法だけ）。
/// </para>
/// </summary>
public static class BodySizing
{
    /// <summary>体格の比の下限・上限（<see cref="BodyBuild.Validate"/> と同じ）。</summary>
    public const float MinRatio = 0.6f;

    /// <inheritdoc cref="MinRatio"/>
    public const float MaxRatio = 1.5f;

    /// <summary>身長・体重・腕・脚（と四足か・足す脚の対の数: <see cref="BodyBuild.FourLegged"/>・<see cref="BodyBuild.ExtraLegPairs"/>）から体格を解く。範囲の外（体格の比が 0.6〜1.5 に入らない）なら、どの値が外れたかを書いた例外。</summary>
    public static BodyBuild Solve(int heightCm, int weightKg, float arms = 1f, float legs = 1f, bool fourLegged = false, int extraLegPairs = 0, MiniRing.Body.Morphology? form = null)
    {
        foreach (var (value, name, param) in new[] { (arms, "腕の長さ", nameof(arms)), (legs, "脚の長さ", nameof(legs)) })
        {
            if (!float.IsFinite(value) || value is < MinRatio or > MaxRatio)
            {
                throw new ArgumentOutOfRangeException(param, value, $"{name}は基準の {MinRatio}〜{MaxRatio} 倍にしてください。");
            }
        }

        (arms, legs) = (MathF.Round(arms, 4), MathF.Round(legs, 4));
        var height = HeightRatio(heightCm, legs, fourLegged, extraLegPairs, form);
        var (lo, hi) = WeightRange(heightCm, arms, legs, fourLegged, extraLegPairs, form);
        if (weightKg < lo || weightKg > hi)
        {
            throw new ArgumentOutOfRangeException(nameof(weightKg), weightKg, $"身長 {heightCm} cm で作れる体重は {lo}〜{hi} kg です（筋肉の太さが基準の {MinRatio}〜{MaxRatio} 倍）。");
        }

        // 計量の体重（0.1 kg の目盛り）がちょうど weightKg になる太さ（kg に丸めた体重で止めると 61.4 kg の体が 61 kg になり、階級の境 61.2 を越えた）。
        var muscle = Bisect(m => PhysicalMassKg(new BodyBuild(height, arms, legs, m, fourLegged, extraLegPairs) { Form = form }), weightKg, m => CharacterProfile.ScaleWeightOf(new BodyBuild(height, arms, legs, m, fourLegged, extraLegPairs) { Form = form }) == weightKg)
            ?? throw new InvalidOperationException($"身長 {heightCm} cm で体重 {weightKg} kg になる太さが見つかりませんでした。");
        return new BodyBuild(height, arms, legs, muscle, fourLegged, extraLegPairs) { Form = form }.Validate();
    }

    /// <summary>この身長 [cm] になる身長の比（脚の長さの比 <paramref name="legs"/> のとき）。範囲の外は例外。</summary>
    public static float HeightRatio(int heightCm, float legs = 1f, bool fourLegged = false, int extraLegPairs = 0, MiniRing.Body.Morphology? form = null)
    {
        float Cm(float h) => PhysicalHeightMeters(new BodyBuild(h, 1f, legs, 1f, fourLegged, extraLegPairs) { Form = form }) * 100f;
        var (lo, hi) = ((int)MathF.Ceiling(Cm(MinRatio)), (int)MathF.Floor(Cm(MaxRatio)));
        if (heightCm < lo || heightCm > hi)
        {
            throw new ArgumentOutOfRangeException(nameof(heightCm), heightCm, $"身長は {lo}〜{hi} cm にしてください（脚の長さ {legs:0.00}）。");
        }

        return Bisect(Cm, heightCm, h => CharacterProfile.HeightOf(new BodyBuild(h, 1f, legs, 1f, fourLegged, extraLegPairs) { Form = form }) == heightCm)
            ?? throw new InvalidOperationException($"身長 {heightCm} cm になる身長の比が見つかりませんでした。");
    }

    /// <summary>この身長で作れる体重の範囲 [kg]（筋肉の太さが 0.6〜1.5 倍）。</summary>
    public static (int Min, int Max) WeightRange(int heightCm, float arms = 1f, float legs = 1f, bool fourLegged = false, int extraLegPairs = 0, MiniRing.Body.Morphology? form = null)
    {
        var h = HeightRatio(heightCm, legs, fourLegged, extraLegPairs, form);
        return ((int)MathF.Ceiling(PhysicalMassKg(new BodyBuild(h, arms, legs, MinRatio, fourLegged, extraLegPairs) { Form = form })), (int)MathF.Floor(PhysicalMassKg(new BodyBuild(h, arms, legs, MaxRatio, fourLegged, extraLegPairs) { Form = form })));
    }

    /// <summary>
    /// 減量・増量（2026-11-26、キャンペーンの試合と試合の間）: 骨格（身長・腕・脚の比）はそのままに、筋肉の太さ（<see cref="BodyBuild.Muscle"/>）だけを変えて
    /// 計量の体重が <paramref name="weightKg"/> になる体格。強さは断面（<see cref="BodyBuild.SectionRatio"/>）から出るので、減量で太さが減ればその分だけ力も落ちる（隠れた倍率は無い。§1.7）。
    /// 作れない体重（太さが 0.6〜1.5 倍を外れる）は、作れる範囲を書いた例外。
    /// </summary>
    public static BodyBuild WithWeight(BodyBuild build, int weightKg)
    {
        ArgumentNullException.ThrowIfNull(build);
        var (lo, hi) = WeightRange(build);
        if (weightKg < lo || weightKg > hi)
        {
            throw new ArgumentOutOfRangeException(nameof(weightKg), weightKg, $"この骨格で作れる体重は {lo}〜{hi} kg です（筋肉の太さが基準の {MinRatio}〜{MaxRatio} 倍）。");
        }

        if (CharacterProfile.ScaleWeightOf(build) == weightKg)
        {
            return build;
        }

        var muscle = Bisect(m => PhysicalMassKg(build with { Muscle = m }), weightKg, m => CharacterProfile.ScaleWeightOf(build with { Muscle = m }) == weightKg)
            ?? throw new InvalidOperationException($"体重 {weightKg} kg になる太さが見つかりませんでした。");
        return (build with { Muscle = muscle }).Validate();
    }

    /// <summary>この骨格（身長・腕・脚）で作れる体重の範囲 [kg]（筋肉の太さが <paramref name="minMuscle"/>〜<paramref name="maxMuscle"/> 倍、既定は 0.6〜1.5 倍）。</summary>
    public static (int Min, int Max) WeightRange(BodyBuild build, float minMuscle = MinRatio, float maxMuscle = MaxRatio)
    {
        ArgumentNullException.ThrowIfNull(build);
        return ((int)MathF.Ceiling(PhysicalMassKg(build with { Muscle = minMuscle })), (int)MathF.Floor(PhysicalMassKg(build with { Muscle = maxMuscle })));
    }

    /// <summary>体型（太さの比）とこの身長での体重 [kg]。体型を選んだときの体重の初めの値。</summary>
    public static int WeightFor(int heightCm, float muscle, float arms = 1f, float legs = 1f)
        => CharacterProfile.WeightOf(new BodyBuild(HeightRatio(heightCm, legs), arms, legs, muscle).Validate());

    /// <summary>
    /// 物理の体の質量 [kg]: 部位ごとの質量（<see cref="FighterTuning.Masses"/>、体積に比例）の和に、脚の対の数（<see cref="BodyBuild.LegPairs"/>: 四足は後ろの対を足す）だけの
    /// 脚（腿・すね・足・つま先 = 足の質量の残り）と、四足なら脚ごとの基節（coxa）を数えたもの。試合の体（<see cref="Fighter.TotalMass"/>）と同じ値（<c>CharacterMakerTests</c>・<c>AlienTests</c> が確かめる）。
    /// </summary>
    public static float PhysicalMassKg(BodyBuild build)
    {
        ArgumentNullException.ThrowIfNull(build);
        var tuning = FighterTuning.Default with { Build = build };
        var masses = tuning.Masses;
        var leg = masses.Thigh + masses.Shin + masses.Foot + tuning.ToeMass;
        // 四足は脚ごとに骨盤と腿の間の基節（coxa、Fighter.AddRearRig）を 1 つ持つ。
        var coxae = build.Plan.HasRearLegs ? 2f * build.LegPairs * tuning.CoxaMass : 0f;
        var trunkAndArms = masses.Total - (2f * (masses.Thigh + masses.Shin + masses.Foot));
        return trunkAndArms + (2f * build.LegPairs * leg) + coxae;
    }

    /// <summary>
    /// 物理の体の立った高さ [m]: 足の裏から頭の上まで。生成（<see cref="Fighter.Spawn"/> → <c>HumanoidRagdoll</c>）が足・すね・もも・骨盤・胸・頭の箱を
    /// 縦に積み、つなぎ目ごとに <see cref="FighterTuning.JointOverlap"/> だけ重ねる並びと同じ式（<c>CharacterMakerTests</c> が生成した体と比べる）。
    /// </summary>
    public static float PhysicalHeightMeters(BodyBuild build)
    {
        ArgumentNullException.ThrowIfNull(build);
        var tuning = FighterTuning.Default with { Build = build };
        var h = tuning.HalfExtents;
        var stacked = 2f * (h.Foot.Y + h.Shin.Y + h.Thigh.Y + h.Pelvis.Y + h.Chest.Y + h.Head.Y);
        // 脚を張り出して立つ体（BodyPlan.StanceHeight < 1）は、骨盤の中心から足の裏までの高さがその比になる（Fighter.SprawlLegs）。
        var straight = (2f * (h.Foot.Y + h.Shin.Y + h.Thigh.Y)) + h.Pelvis.Y - (3f * tuning.JointOverlap);
        return stacked - (5f * tuning.JointOverlap) - ((1f - build.Plan.StanceHeight) * straight);
    }

    /// <summary>
    /// 単調に増える <paramref name="f"/> が <paramref name="target"/> になる比（0.6〜1.5）を二分法で探し、4 桁に丸めた値のうち <paramref name="exact"/>（丸めた紙の数字が合う）を満たす物。
    /// 見つからなければ null。
    /// </summary>
    private static float? Bisect(Func<float, float> f, float target, Func<float, bool> exact)
    {
        var (lo, hi) = (MinRatio, MaxRatio);
        for (var i = 0; i < 40; i++)
        {
            var mid = (lo + hi) / 2f;
            (lo, hi) = f(mid) < target ? (mid, hi) : (lo, mid);
        }

        var x = MathF.Round((lo + hi) / 2f, 4, MidpointRounding.AwayFromZero);
        for (var step = 0; step <= 20; step++)
        {
            foreach (var candidate in new[] { x + (step * 1e-4f), x - (step * 1e-4f) })
            {
                var c = MathF.Round(candidate, 4, MidpointRounding.AwayFromZero);
                if (c is >= MinRatio and <= MaxRatio && exact(c))
                {
                    return c;
                }
            }
        }

        return null;
    }
}
