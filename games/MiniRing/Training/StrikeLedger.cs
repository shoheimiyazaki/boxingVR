using System.Globalization;
using MiniRing.Diagnostics;
using MiniRing.Weapons;

namespace MiniRing.Training;

/// <summary>打ち込みで起きた細かい出来事の印（<see cref="StrikeLedger"/> が集める）。</summary>
[Flags]
public enum StrikeEvents
{
    None = 0,

    /// <summary>打ち手の武器が折れた（つながりが切れて先が分かれた）。</summary>
    SelfSnapped = 1,

    /// <summary>打ち手が武器を手から失った（落とした・折れ切った）。</summary>
    SelfLost = 2,

    /// <summary>受け手の武器が折れた。</summary>
    VictimSnapped = 4,

    /// <summary>受け手が武器を手から失った（落とした）。</summary>
    VictimLost = 8,

    /// <summary>打ち手の武器が受け手の手・前腕・上腕に触れた（手首・拳・グローブを含む）。</summary>
    ArmHit = 16,

    /// <summary>武器どうしが触れた。</summary>
    Clash = 32,

    /// <summary>骨が折れた・曲がった。</summary>
    BoneBroke = 64,

    /// <summary>部位が断たれて離れた。</summary>
    Severed = 128,

    /// <summary>打ち手の武器の質量が打っている間に大きく減った（折れなくても削れた）。</summary>
    SelfWorn = 256,

    /// <summary>受け手の武器の質量が大きく減った。</summary>
    VictimWorn = 512,

    /// <summary>打ち手の手が武器を駆動しなくなった（腕が断たれた・折れた。武器は力の抜けた手にぶら下がったまま残ることがある）。</summary>
    SelfDisarmed = 1024,

    /// <summary>受け手の手が武器を駆動しなくなった（腕が断たれた・折れた。武器は力の抜けた手にぶら下がったまま残ることがある）。</summary>
    VictimDisarmed = 2048,
}

/// <summary>
/// 打ち込みの出来事の台帳（読むだけ。試合の計算には入らない）。打ち手と受け手の間で起きたことを、世界を 1 歩進めるたびに <see cref="Watch"/> で写す。
/// 写すもの: 武器の接触（<see cref="HitLog"/> の出来事: 武器どうし・体の部位への当たり・削れたセル・折れた欠片の質量）・骨折・断裂・
/// 武器の持ち手の変わり目（握っていた武器が無くなった = 落とした・折れ切った。そのとき腕の状態と直前の接触の相手）・武器の質量の目減り。
/// 続けて同じ組で起きた接触は 1 行にまとめ（最初と最後の時刻・件数・最大の速さと力・削れたセルの合計）、行は時刻順に <see cref="Take"/> で取り出す。
/// 結果を 1 つの分類（頭に当たった・外れ…）に潰すと、武器が折れた・手首に当たって落とした、のような中身が消える（2026-12-21 の打ち込みで起きた）。
/// </summary>
public sealed class StrikeLedger
{
    /// <summary>世界の 1 歩の長さ [s]（試合の固定ステップ）。</summary>
    private const float StepSeconds = 1f / 240f;

    /// <summary>同じ組の接触をこの間隔 [s] より空いたら別の行にする。</summary>
    private const float MergeGap = 0.05f;

    /// <summary>武器の質量がこの割合より多く減ったら、削れた・折れたとして書く。</summary>
    private const float MassDropShare = 0.03f;

    /// <summary>落とした原因の手がかりとして遡る時間 [s]。</summary>
    private const float CauseWindow = 0.3f;

    private readonly BoxingGame _game;
    private readonly Fighter _self;
    private readonly Fighter _victim;
    private readonly HitLog _log;
    private readonly Dictionary<string, Aggregate> _open = [];
    private readonly List<(float T, string Text)> _ready = [];
    private readonly Dictionary<Fighter, (bool Armed, float Grams)> _weapons = [];
    private readonly Dictionary<Fighter, bool> _driving = [];
    private readonly List<(float T, string Who, string What)> _recent = [];
    private readonly List<(float T, string Text)> _history = [];
    private readonly object _gate = new();
    private float _clock;
    private int _seen;

    public StrikeLedger(BoxingGame game, Fighter self, Fighter victim)
    {
        (_game, _self, _victim) = (game, self, victim);
        _log = new HitLog(game);
    }

    /// <summary>前に <see cref="Take"/> してからの出来事の印。</summary>
    public StrikeEvents Flags { get; private set; }

    /// <summary>これまでに書いた行の数（回の区切りに使う）。</summary>
    public int Lines { get; private set; }

    /// <summary>世界を 1 歩進めるたびに呼ぶ。</summary>
    public void Watch()
    {
        lock (_gate)
        {
            WatchCore();
        }
    }

    /// <summary>これまでの出来事（取り出した分も含む）の新しい方から <paramref name="count"/> 行、時刻順（画面に出す用。取り出しを妨げない）。</summary>
    public IReadOnlyList<string> Recent(int count)
    {
        lock (_gate)
        {
            return [.. _history.Concat(_ready).Concat(_open.Values.Select(a => (T: a.First, Text: a.ToLine()))).OrderBy(x => x.T).TakeLast(count).Select(x => x.Text)];
        }
    }

    private void WatchCore()
    {
        _clock += StepSeconds;
        _log.Record(_clock);
        for (; _seen < _log.Events.Count; _seen++)
        {
            Note(_log.Events[_seen]);
        }

        Track(_self, "自分");
        Track(_victim, "相手");
        Flush(force: false);
        if (_ready.Count > 400)
        {
            _ready.RemoveRange(0, _ready.Count - 400); // 取り出す人がいない（Studio）間も増え続けない
        }
    }

    /// <summary>前に取り出してからの出来事を、時刻順の行で取り出す（取り出すと空になり、<see cref="Flags"/> も戻る）。</summary>
    public (IReadOnlyList<string> Lines, StrikeEvents Flags) Take()
    {
        lock (_gate)
        {
            Flush(force: true);
            var lines = _ready.OrderBy(r => r.T).Select(r => r.Text).ToList();
            _history.AddRange(_ready);
            if (_history.Count > 200)
            {
                _history.RemoveRange(0, _history.Count - 200);
            }

            _ready.Clear();
            var flags = Flags;
            Flags = StrikeEvents.None;
            return (lines, flags);
        }
    }

    private string Who(string label) => label == _log.Label(_self) ? "自分" : label == _log.Label(_victim) ? "相手" : label.Length == 0 ? "持ち主なし" : label;

    private void Note(HitLogEvent e)
    {
        switch (e.Kind)
        {
            case HitLogKind.Cut:
                NoteCut(e);
                break;
            case HitLogKind.WeaponHit:
                Add(e.Time, $"{Who(e.Attacker)}→{Who(e.Victim)}の{e.Part}", $"当たり {e.Tool} 速さ {F(e.Speed, 1)} m/s {e.Note}", StrikeEvents.None);
                break;
            case HitLogKind.SelfWeaponHit:
                Add(e.Time, $"{Who(e.Attacker)}の{e.Tool}が自分の{e.Part}", $"自傷 速さ {F(e.Speed, 1)} m/s {e.Note}", StrikeEvents.None);
                break;
            case HitLogKind.Bone:
                Flags |= StrikeEvents.BoneBroke;
                Ready(e.Time, $"t={F(e.Time, 2)} 骨が{(e.Note.StartsWith("bent", StringComparison.Ordinal) ? "曲がった" : "折れた")}: {Who(e.Victim)}の{e.Part} ({e.Note})");
                break;
            case HitLogKind.Sever:
                Flags |= StrikeEvents.Severed;
                Ready(e.Time, $"t={F(e.Time, 2)} 断たれた: {Who(e.Victim)}の{e.Part}");
                break;
            case HitLogKind.Down:
                Ready(e.Time, $"t={F(e.Time, 2)} {Who(e.Victim)}が倒れた");
                break;
            case HitLogKind.Death:
                Ready(e.Time, $"t={F(e.Time, 2)} {Who(e.Victim)}が死んだ ({e.Note})");
                break;
        }
    }

    private void NoteCut(HitLogEvent e)
    {
        var flags = StrikeEvents.None;
        var victimIsWeapon = IsWeaponName(e.Part);
        var toolIsWeapon = IsWeaponName(e.Tool);
        if (victimIsWeapon && toolIsWeapon)
        {
            flags |= StrikeEvents.Clash;
        }

        if (e.Part is "Hand" or "Forearm" or "UpperArm" || e.Tool is "Hand")
        {
            flags |= StrikeEvents.ArmHit;
        }

        if (e.Note.Contains(" snapped", StringComparison.Ordinal))
        {
            var toolOwner = e.Attacker;
            if (e.Note.Contains("=tool(", StringComparison.Ordinal))
            {
                flags |= toolOwner == _log.Label(_self) ? StrikeEvents.SelfSnapped : StrikeEvents.VictimSnapped;
            }

            if (e.Note.Contains("victim(", StringComparison.Ordinal))
            {
                flags |= e.Victim == _log.Label(_self) ? StrikeEvents.SelfSnapped : StrikeEvents.VictimSnapped;
            }
        }

        Flags |= flags;
        Add(e.Time, $"{Who(e.Attacker)}の{e.Tool}→{Who(e.Victim)}の{e.Part}", null, flags, e);
    }

    private static bool IsWeaponName(string name) => Enum.TryParse<WeaponKind>(name, out _);

    private void Add(float t, string key, string? text, StrikeEvents flags, HitLogEvent? cut = null)
    {
        if (!_open.TryGetValue(key, out var open) || t - open.Last > MergeGap)
        {
            if (open is not null)
            {
                _ready.Add((open.First, open.ToLine()));
                Lines++;
            }

            open = new Aggregate(key, t);
            _open[key] = open;
        }

        open.Add(t, cut, text, flags);
        _recent.Add((t, key, cut is null ? "当たり" : "接触"));
    }

    private void Ready(float t, string text)
    {
        _ready.Add((t, text));
        Lines++;
    }

    private void Flush(bool force)
    {
        var done = _open.Where(kv => force || _clock - kv.Value.Last > MergeGap).ToList();
        foreach (var (key, agg) in done)
        {
            _ready.Add((agg.First, agg.ToLine()));
            Lines++;
            _open.Remove(key);
        }

        _recent.RemoveAll(r => _clock - r.T > CauseWindow);
    }

    /// <summary>握っている武器の持ち手の変わり目と質量の目減り（接触の記録に出ない落とし方も拾う）。</summary>
    private void Track(Fighter f, string name)
    {
        var weapon = _game.WeaponOf(f);
        var armed = weapon is not null;
        var grams = weapon is null ? 0f : _game.World.GetMass(weapon.Body.BodyId) * 1000f;
        var had = _weapons.TryGetValue(f, out var before) ? before : (Armed: armed, Grams: grams);
        var isSelf = ReferenceEquals(f, _self);
        if (had.Armed && !armed)
        {
            Flags |= isSelf ? StrikeEvents.SelfLost : StrikeEvents.VictimLost;
            Ready(_clock, $"t={F(_clock, 2)} {name}が武器を手から失った（直前 {F(had.Grams, 0)} g）。{ArmState(f)}。直前の接触: {Cause(name)}");
        }
        else if (had.Armed && armed && grams < had.Grams * (1f - MassDropShare))
        {
            Flags |= isSelf ? StrikeEvents.SelfWorn : StrikeEvents.VictimWorn;
            Ready(_clock, $"t={F(_clock, 2)} {name}の武器の質量 {F(had.Grams, 0)} → {F(grams, 0)} g");
        }

        _weapons[f] = (armed, armed ? grams : had.Grams);

        // 武器を握って駆動している手が無くなった（腕が断たれる・折れる）: 武器は力の抜けた手にぶら下がって、まだ「持っている」ことが多い。
        var driving = f.Wields(Hand.Right) || f.Wields(Hand.Left);
        if (_driving.TryGetValue(f, out var wasDriving) && wasDriving && !driving)
        {
            Flags |= isSelf ? StrikeEvents.SelfDisarmed : StrikeEvents.VictimDisarmed;
            Ready(_clock, $"t={F(_clock, 2)} {name}の手が武器を駆動しなくなった。{ArmState(f)}。直前の接触: {Cause(name)}");
        }

        _driving[f] = driving;
    }

    private static string ArmState(Fighter f) =>
        $"腕 右[切断={f.ArmSevered(Hand.Right)} 力={F(f.ArmStrength(Hand.Right), 2)}] 左[切断={f.ArmSevered(Hand.Left)} 力={F(f.ArmStrength(Hand.Left), 2)}] 力の抜けた手の握り={f.DeadGrips}";

    private string Cause(string name)
    {
        var mine = _recent.Where(r => r.Who.Contains(name == "自分" ? "→自分の" : "→相手の", StringComparison.Ordinal)).Select(r => r.Who).Distinct().ToList();
        return mine.Count == 0 ? "なし（接触の記録に出ない落とし方）" : string.Join(" / ", mine);
    }

    private static string F(float v, int digits) => v.ToString("F" + digits, CultureInfo.InvariantCulture);

    /// <summary>同じ組（打つ道具 → 当たった部位）の続けて起きた接触のまとめ。</summary>
    private sealed class Aggregate(string key, float first)
    {
        private readonly Dictionary<string, int> _removedVictim = [];
        private readonly Dictionary<string, int> _removedTool = [];
        private readonly HashSet<string> _notes = [];
        private int _count;
        private float _maxSpeed;
        private float _maxForce;
        private float _maxPressure;
        private string _snap = "";
        private StrikeEvents _flags;

        public float First { get; } = first;

        public float Last { get; private set; } = first;

        public void Add(float t, HitLogEvent? cut, string? text, StrikeEvents flags)
        {
            Last = t;
            _count++;
            _flags |= flags;
            if (text is not null)
            {
                _notes.Add(text);
            }

            if (cut is null)
            {
                return;
            }

            _maxSpeed = MathF.Max(_maxSpeed, float.IsNaN(cut.Speed) ? 0f : cut.Speed);
            _maxForce = MathF.Max(_maxForce, float.IsNaN(cut.Force) ? 0f : cut.Force);
            _maxPressure = MathF.Max(_maxPressure, float.IsNaN(cut.Pressure) ? 0f : cut.Pressure);
            Tally(_removedVictim, cut.RemovedVictim);
            Tally(_removedTool, cut.RemovedTool);
            var at = cut.Note.IndexOf(" snapped", StringComparison.Ordinal);
            if (at >= 0)
            {
                var tail = cut.Note[(at + 1)..];
                var end = tail.IndexOf(" vrel", StringComparison.Ordinal);
                _snap = " " + (end >= 0 ? tail[..end] : tail);
            }
        }

        public string ToLine()
        {
            var span = Last - First;
            var time = span > 0.005f ? $"t={F(First, 2)}〜{F(Last, 2)}" : $"t={F(First, 2)}";
            var sb = new System.Text.StringBuilder();
            sb.Append(time).Append(' ').Append(key);
            if (_maxSpeed > 0f)
            {
                sb.Append(" 接近 ").Append(F(_maxSpeed, 1)).Append(" m/s 力 ").Append(F(_maxForce, 0)).Append(" 圧 ").Append(_maxPressure.ToString("0.0e0", CultureInfo.InvariantCulture));
            }

            sb.Append(" ×").Append(_count);
            if (_removedVictim.Count > 0 || _removedTool.Count > 0)
            {
                sb.Append(" 削れ[相手側 ").Append(Join(_removedVictim)).Append(" / 道具側 ").Append(Join(_removedTool)).Append(']');
            }

            sb.Append(_snap);
            foreach (var note in _notes.Take(1))
            {
                sb.Append(' ').Append(note);
            }

            if (_flags != StrikeEvents.None)
            {
                sb.Append("  {").Append(_flags).Append('}');
            }

            return sb.ToString();
        }

        private static string Join(Dictionary<string, int> d) => d.Count == 0 ? "-" : string.Join(' ', d.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key}:{kv.Value}"));

        private static void Tally(Dictionary<string, int> into, string tally)
        {
            foreach (var part in tally.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var colon = part.LastIndexOf(':');
                if (colon > 0 && int.TryParse(part[(colon + 1)..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var n))
                {
                    into[part[..colon]] = (into.TryGetValue(part[..colon], out var have) ? have : 0) + n;
                }
            }
        }

        private static string F(float v, int digits) => v.ToString("F" + digits, CultureInfo.InvariantCulture);
    }
}
