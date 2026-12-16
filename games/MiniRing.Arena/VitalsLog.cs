using System.Globalization;
using System.Text;

namespace MiniRing.Arena;

/// <summary>
/// 意識の内訳の時系列（<c>video --vitals out.csv</c>、<c>--render off</c> でも書く）: 両選手の意識を、掛かる量（脳の組織・脳の酸素の働き）・引かれる量（脳しんとう）と、
/// 酸素の鎖（失った血 → 圧 → 首の通り → 脳へ届く酸素 → 脳の酸素の蓄え）に分けて、決まった間隔で書く。絵は <c>py -3 tools/consciousplot.py out.csv</c>。
/// 読むだけで試合は変えない（同じ引数の動画と同じ試合・同じ時刻。時刻は HUD の「試合の秒」）。
/// </summary>
internal sealed class VitalsLog : IDisposable
{
    private readonly StreamWriter _writer;
    private readonly float _every;
    private float _next;

    public VitalsLog(string path, float every)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        _writer = new StreamWriter(path, false, new UTF8Encoding(false));
        _every = every > 0f ? every : throw new ArgumentOutOfRangeException(nameof(every), "書く間隔は正の秒です。");
        _writer.WriteLine($"# vitals physics {Fighter.PhysicsVersion} logic {MiniRing.Bots.BoxerBot.LogicVersion}");
        _writer.WriteLine("t,corner,name,state,dead,consciousness,brain_tissue,brain_work,clear,concussion,recover_line,concussion_to_shed,wait_s,brain_oxygen,brain_supply,supply_needed,supply_to_wake,pressure,neck_patency,blood_oxygen,blood_loss,heart_oxygen,brain_debt,lets_stand,limiter");
    }

    /// <summary>試合を 1 歩進めた後に呼ぶ（<paramref name="time"/> は試合の秒）。間隔ごとに両選手の 1 行ずつを書く。</summary>
    public void Sample(BoxingGame game, float time)
    {
        ArgumentNullException.ThrowIfNull(game);
        if (time + 1e-4f < _next)
        {
            return;
        }

        _next = time + _every;
        Write(game.Player, "red", time);
        Write(game.Cpu, "blue", time);
    }

    private void Write(Fighter fighter, string corner, float time)
    {
        var p = fighter.ConsciousnessBreakdown();
        var c = CultureInfo.InvariantCulture;
        static string F(float v) => float.IsPositiveInfinity(v) ? "inf" : v.ToString("0.####", CultureInfo.InvariantCulture);
        _writer.WriteLine(string.Join(',',
            time.ToString("0.###", c), corner, fighter.Name.Replace(',', ' '), fighter.State.ToString(), fighter.IsDead ? "1" : "0",
            F(p.Consciousness), F(p.BrainTissue), F(p.BrainWork), F(p.Clear), F(p.Concussion), F(p.RecoverLine), F(p.ConcussionToShed), F(p.WaitSeconds),
            F(p.BrainOxygen), F(p.BrainSupply), F(p.SupplyNeeded), F(p.SupplyToWake), F(p.Pressure), F(p.NeckPatency), F(p.BloodOxygen), F(p.BloodLoss),
            F(p.HeartOxygen), F(p.BrainDebt), p.BodyLetsStand ? "1" : "0", p.Limiter));
    }

    public void Dispose() => _writer.Dispose();
}
