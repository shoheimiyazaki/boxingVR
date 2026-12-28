using System.Globalization;
using System.Numerics;
using MiniRing.Weapons;

namespace MiniRing.Training;

/// <summary>試し切り 1 回の結果。</summary>
/// <param name="PeakTip">刃先のいちばん速い速さ [m/s]。</param>
/// <param name="Hit">いちばん良い当たり（一本になる当たり、無ければいちばん速い当たり）を審判が見る量。当たっていなければ null。</param>
/// <param name="Point">有効打突なら、その的。</param>
/// <param name="HitAt">当たった時刻 [s]（振り始めから）。</param>
/// <param name="Cells">削れたボクセルの数（全部の当たりの合計）。</param>
/// <param name="Clash">相手の武器に触れたか。</param>
/// <param name="Why">一本にならなかった理由（一本なら空）。</param>
/// <param name="HitPoint"><paramref name="Hit"/> が当たった点（物理の座標）。</param>
public sealed record SwingOutcome(float PeakTip, StrikeReading? Hit, PointTarget? Point, float HitAt, int Cells, bool Clash, string Why, Vector3? HitPoint = null);

/// <summary>
/// 試し切りの測り: 振り始めから終わりまでの当たりを、試合の審判と同じ読み（<see cref="BoxingGame.ReadStrike"/>）と線（<see cref="PointRules.Judge"/>）で見て、
/// 一本にならなければ何が足りないかを言う。試合の計算には触れない（読むだけ）。
/// </summary>
public sealed class SwingMeter
{
    private readonly BoxingGame _game;
    private readonly Fighter _self;
    private readonly PointRules _rules;
    private readonly StrikeMeter _tip;
    private StrikeReading? _best;
    private PointTarget? _point;
    private float _bestAt;
    private Vector3? _bestPoint;
    private int _cells;
    private float _time = -1f;

    public SwingMeter(BoxingGame game, Fighter self, Fighter victim, WeaponKind weapon, PointRules rules)
    {
        ArgumentNullException.ThrowIfNull(game);
        (_game, _self, _rules) = (game, self, rules);
        _tip = new StrikeMeter(weapon);
        _tip.Bind(game, self, victim);
    }

    /// <summary>直近の結果。まだ振っていなければ null。</summary>
    public SwingOutcome? Last { get; private set; }

    /// <summary>振った回数と、一本になった回数。</summary>
    public (int Swings, int Points) Tally { get; private set; }

    /// <summary>世界を 1 歩進めるたびに呼ぶ。<paramref name="striking"/> は技の最中か。技が終わった歩で結果を締める。</summary>
    public void Observe(bool striking, float dt)
    {
        _tip.Watch();
        if (striking)
        {
            _time = _time < 0f ? 0f : _time + dt;
            _tip.Sample();
            Read();
        }
        else if (_time >= 0f)
        {
            _tip.Finish();
            Last = new SwingOutcome(_tip.LastPeakTip, _best, _point, _bestAt, _cells, _tip.Last == StrikeOutcome.Blocked, _point is null ? Explain(_best, _rules) : "", _bestPoint);
            Tally = (Tally.Swings + 1, Tally.Points + (_point is null ? 0 : 1));
            (_best, _point, _bestAt, _bestPoint, _cells, _time) = (null, null, 0f, null, 0, -1f);
        }
    }

    private void Read()
    {
        if (_game.WeaponOf(_self) is not { } weapon)
        {
            return;
        }

        foreach (var hit in _game.WeaponHits)
        {
            if (hit.Attacker != _self || hit.Victim == _self)
            {
                continue;
            }

            _cells += hit.Cells;
            var reading = BoxingGame.ReadStrike(hit, weapon);
            var target = _rules.Judge(reading);
            if (_point is null && (target is not null || _best is not { } best || reading.Speed > best.Speed))
            {
                (_best, _point, _bestAt, _bestPoint) = (reading, target, _time, hit.Point);
            }
        }
    }

    /// <summary>この当たりが一本にならない理由（<see cref="PointRules.Judge"/> と同じ順・同じ線）。一本なら空。</summary>
    public static string Explain(StrikeReading? hit, PointRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (hit is not { } h)
        {
            return "体に当たっていない";
        }

        if (rules.Judge(h) is not null)
        {
            return "";
        }

        static string F(float v, string format = "0") => v.ToString(format, CultureInfo.InvariantCulture);
        var why = new List<string>();
        if (!(h.FromTip <= rules.StrikeLength))
        {
            why.Add($"近すぎ・根元に当たった（切っ先から {F(h.FromTip * 100f)} cm、{F(rules.StrikeLength * 100f)} cm まで）");
        }

        var thrust = h.AxisDegrees <= rules.ThrustDegrees;
        var min = thrust ? rules.ThrustMinSpeed : rules.MinSpeed;
        if (h.Speed < min)
        {
            why.Add($"遅い（{F(h.Speed, "0.0")} m/s、{F(min)} m/s から）");
        }

        if (!thrust && h.EdgeDegrees > rules.EdgeDegrees)
        {
            why.Add($"刃筋が立っていない（{F(h.EdgeDegrees)}°、{F(rules.EdgeDegrees)}° まで）");
        }

        if (!rules.Targets.Any(t => t.Thrust == thrust && t.Zones.Contains(h.Zone) && (t.Parts is null || t.Parts.Contains(h.Part)) && h.FlankDegrees >= t.MinFlankDegrees && h.DownDegrees <= t.MaxDownDegrees))
        {
            why.Add(thrust ? "突きの的（喉）ではない" : "的（面・小手・脇を横へ払う胴）ではない");
        }

        return string.Join("・", why);
    }
}
