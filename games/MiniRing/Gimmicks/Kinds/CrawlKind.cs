using System.Text.Json.Nodes;

namespace MiniRing.Gimmicks.Kinds;

/// <summary>這い回る小さな生き物の巣: 置き場所から次々に這い出し、肉の体を探して登り、食い破って潜り込む（docs/XENOBIOLOGY.md §7）。</summary>
internal sealed class CrawlKind : IGimmickKind
{
    internal const string KindName = "crawl";

    private const int MaxAnimals = 24;

    public string Name => KindName;

    public bool TakesCue => false;

    public Type SpecType => typeof(CrawlSpec);

    public bool BeforeFighters => false;

    public IGimmickSpec Place(JsonObject values, GimmickPlacement at)
    {
        var animal = GimmickValues.Read<Values>(values, at.Where).Animal;
        return new CrawlSpec(at.Name, [.. at.At], animal);
    }

    public IGimmick Build(IGimmickSpec spec, IGimmickHost host) => new CrawlGimmick((CrawlSpec)spec, host);

    public void ValidateAll(string venue, IReadOnlyList<IGimmickSpec> specs)
    {
        var count = specs.Cast<CrawlSpec>().Sum(s => s.Animal.Count);
        if (count > MaxAnimals)
        {
            throw new ArgumentException($"会場 {venue} の這う生き物は合わせて {MaxAnimals} 匹までです（{count}）。");
        }
    }

    private sealed record Values(CrawlAnimal Animal);
}

/// <summary>巣 1 つ（解決済みの値）。</summary>
/// <param name="Name">置いた物の名前。</param>
/// <param name="At">巣の底の真ん中 [m]（会場の座標）。</param>
/// <param name="Animal">生き物の値。</param>
public sealed record CrawlSpec(string Name, float[] At, CrawlAnimal Animal) : IGimmickSpec
{
    public bool Equals(CrawlSpec? other) => other is not null && Name == other.Name && At.AsSpan().SequenceEqual(other.At) && Animal == other.Animal;

    public override int GetHashCode() => HashCode.Combine(Name, Animal);

    public void Validate(string venue)
    {
        if (At is not { Length: 3 } || !At.All(float.IsFinite))
        {
            throw new ArgumentException($"会場 {venue} の巣 {Name} の At は有限の数 3 つです。");
        }

        Animal.Validate($"会場 {venue} の巣 {Name}");
    }
}

/// <summary>生き物の体と暮らしの値。強さの倍率は無い: 害は、あごが 1 秒に削り取る肉の体積から出る。</summary>
/// <param name="Count">巣にいる数。</param>
/// <param name="Hatch">1 匹目が出るまでの時間 [s]。</param>
/// <param name="Every">次の 1 匹までの時間 [s]。</param>
/// <param name="Length">体の長さ [m]。</param>
/// <param name="Radius">胴の太さの半分 [m]（腹が空のとき）。</param>
/// <param name="Speed">走る速さ [m/s]（床の上。体の上ではこの 0.8 倍）。</param>
/// <param name="Leap">跳び付く速さ [m/s]。</param>
/// <param name="BiteRate">1 秒に噛む回数。</param>
/// <param name="Bite">1 回に削り取る肉 [cm³]。</param>
/// <param name="Gut">腹に入る量 [cm³]。これだけ食べると落ちて、吐いてから次の獲物へ向かう。</param>
/// <param name="Grip">脚の爪が耐える引く力 [N]。体が振り回されて、これを超えると落ちる。</param>
/// <param name="Weep">離れた後の傷から流れる血 [cm³/s]（唾液が血を固まらせない）。<see cref="WeepSeconds"/> で弱まる。</param>
/// <param name="Crush">硬い物に挟まれて潰れる仕事 [J]。</param>
public sealed record CrawlAnimal(int Count, float Hatch, float Every, float Length, float Radius, float Speed, float Leap, float BiteRate, float Bite, float Gut, float Grip, float Weep, float Crush)
{
    /// <summary>体の密度 [kg/m³]（ほとんど水）。</summary>
    internal const float Density = 1050f;

    /// <summary>傷が弱まる時定数 [s]。</summary>
    internal const float WeepSeconds = 30f;

    /// <summary>腹が空のときの体積 [m³]。</summary>
    internal float Volume => MathF.PI * Radius * Radius * Length;

    internal void Validate(string where)
    {
        void Range(float value, float lo, float hi, string field)
        {
            if (!(value >= lo && value <= hi))
            {
                throw new ArgumentException($"{where} の {field} は {lo}〜{hi} です（{value}）。");
            }
        }

        Range(Count, 1, 24, nameof(Count));
        Range(Hatch, 0f, 600f, nameof(Hatch));
        Range(Every, 0f, 600f, nameof(Every));
        Range(Length, 0.1f, 0.6f, nameof(Length));
        Range(Radius, 0.005f, 0.05f, nameof(Radius));
        Range(Speed, 0.05f, 4f, nameof(Speed));
        Range(Leap, 0f, 6f, nameof(Leap));
        Range(BiteRate, 0.5f, 10f, nameof(BiteRate));
        Range(Bite, 0f, 30f, nameof(Bite));
        Range(Gut, 1f, 1000f, nameof(Gut));
        Range(Grip, 1f, 500f, nameof(Grip));
        Range(Weep, 0f, 50f, nameof(Weep));
        Range(Crush, 0.1f, 100f, nameof(Crush));
    }
}
