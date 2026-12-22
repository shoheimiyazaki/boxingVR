using System.Globalization;
using System.Numerics;
using System.Text.Encodings.Web;
using System.Text.Json;
using MiniRing.Bots;
using MiniRing.Weapons;

namespace MiniRing.Training;

/// <summary>
/// 守る側から見た 1 歩（<see cref="DefenseLedger"/> の 1 行）。位置は頭から見た右・上・前 [腕の長さ]（<see cref="HeadVec"/>）、速さは [m/s]。
/// 脳の量（技・守り・受けの枠・構えの重み・読み）は、その歩の命令を作った後の状態。重み（<see cref="RaisedWeight"/>）は代理の量で、体の形は
/// <see cref="Grip"/>・<see cref="Tip"/>（実測）と、命令（<see cref="CommandGrip"/>）・構えの目標（<see cref="GuardGrip"/>）を <see cref="DefenseJudge"/> で比べる。
/// </summary>
public sealed record DefenseSample(
    float T,
    int Side,
    string Path,
    string? Technique,
    float Progress,
    bool Striking,
    bool Defending,
    bool Block,
    bool Guessing,
    float RaisedWeight,
    bool Read,
    float GuessTime,
    float Escape,
    float Inside,
    float ReadAge,
    bool? Exposed,
    HeadVec Grip,
    HeadVec Tip,
    HeadVec? CommandGrip,
    HeadVec? CommandTip,
    HeadVec? GuardGrip,
    HeadVec? GuardTip,
    HeadVec? OpponentGrip,
    HeadVec? OpponentTip,
    HeadVec OpponentTipVelocity,
    string? OpponentTechnique,
    float OpponentAboveSince,
    float ChestDistance,
    float HeadHeight,
    float OpponentHeadHeight,
    HeadVec? RaisedGrip = null,
    HeadVec? RaisedTip = null,
    float Consciousness = 1f,
    float OpponentClosing = 0f)
{
    /// <summary>命令を決めた経路の名前（<see cref="DefenseLedger.PathOf"/>）。</summary>
    public const string PathTechnique = "技";
    public const string PathBlock = "受けの枠";
    public const string PathEvade = "外し";
    public const string PathStance = "構え";
    public const string PathOther = "-";

    /// <summary>守りが信じている打ち（守りの最中だけ。<see cref="SwordsmanBot.Plan"/>）。</summary>
    public WeaponThreat? Threat { get; init; }

    /// <summary>相手の型の読み（<see cref="FormReader"/>）: 読んだ型の名前と、1 歩あたりのずれ。読んでいなければ null。</summary>
    public (string? Name, float Error)? FormRead { get; init; }
}

/// <summary>打ちの出来事（体への当たり・刃どうしの接触・倒れた・死んだ）。<see cref="Point"/>・<see cref="Swing"/> は受けた側の頭から見た量。</summary>
public sealed record DefenseEvent(float T, string Kind, int Attacker, int Victim, string Part, float Speed, HeadVec Point, HeadVec Swing)
{
    public const string Hit = "当たり";
    public const string Clash = "刃どうし";
    public const string Down = "倒れた";
    public const string Death = "死んだ";
}

/// <summary>
/// 打ち 1 回（攻める側の技 1 つ: 始めから終わり + <see cref="DefenseTolerances.StrikeTail"/>）と、その結果・受ける側の状態。判定は <see cref="DefenseJudge"/> の定義で、
/// 当たる・触れる時刻（無ければ技の終わり）の受ける側の 1 歩から出す。
/// </summary>
public sealed record DefenseStrike(
    int Attacker,
    string Technique,
    float Start,
    float End,
    string Outcome,
    float? Contact,
    DefenseEvent? Hit,
    DefenseEvent? Clash,
    DefenseSample? AtContact,
    bool Formed,
    bool Tracking,
    bool Covered,
    float CoverDistance,
    float BladeGap,
    float? ReadLead,
    float? GuessLead,
    float? BlockLead,
    float? DefendLead,
    float? ReadEver,
    float? DefendEnded,
    float? StrikingAtRead,
    float WindupLead,
    float PeakUp,
    float PeakAt,
    IReadOnlyList<(float Ago, HeadVec? Tip)> OpponentPath,
    float HeightDifference,
    IReadOnlyList<DefenseEvent>? AllHits = null,
    bool RaisedFormed = false,
    float PathAge = float.NaN)
{
    public const string Landed = "入った";
    public const string BlockedThenLanded = "受けて入った";
    public const string Blocked = "触れて入らず"; // 刃どうしが触れて体へ入らなかった（止めたかは DefenseJudge.Stopped: 迫る刃だったか）
    public const string Missed = "外れた";

    /// <summary>この打ちの当たりの全部（時刻順。<see cref="Hit"/> は最初の 1 つ）。</summary>
    public IReadOnlyList<DefenseEvent> Hits => AllHits ?? (Hit is null ? [] : [Hit]);

    /// <summary>上から（最初の当たりの振りの向きの下向き成分 &gt; 0.5、2026-12-19 の §23 と同じ）。</summary>
    public bool FromAbove => Hit is { } h && IsFromAbove(h);

    /// <summary>頭（と首）へ当たった（最初の当たり。§23・§29 の数え `agg2.py` と同じく首も含める）。</summary>
    public bool ToHead => Hit is { } h && IsHead(h);

    /// <summary>当たり 1 つが上から（振りの下向き成分 &gt; 0.5）。</summary>
    public static bool IsFromAbove(DefenseEvent hit) => -hit.Swing.Up > 0.5f;

    /// <summary>当たり 1 つが頭か首。</summary>
    public static bool IsHead(DefenseEvent hit) => hit.Part is "Head" or "Neck";
}

/// <summary>台帳・動画に焼き込む版の印。</summary>
public static class DefenseLedgerMeta
{
    /// <summary>体・材料・判断の版（同じ版・同じ種・同じ引数なら同じ試合）。</summary>
    public static string Versions => string.Create(CultureInfo.InvariantCulture,
        $"体 {Fighter.BodyVersion}・材料 {Materials.MaterialTable.Version}・判断 {BoxerBot.LogicVersion}");
}

/// <summary>
/// 守りの台帳（読むだけ。試合の計算に入らない）。世界を 1 歩進めるたびに <see cref="Observe"/> を呼ぶと、両者について守る側から見た 1 行
/// （<see cref="DefenseSample"/>）と、その歩の出来事（<see cref="DefenseEvent"/>）を写す。攻める側の技の始めと終わりから打ちを区切り
/// （剣士のボットなら技の切り替わり、ほかは <see cref="BeginStrike"/>・<see cref="EndStrike"/>）、<see cref="Strikes"/> で結果と判定を付ける。
/// <para>剣士のボットの読み（<see cref="SwordsmanBot.LastRead"/>・<see cref="SwordsmanBot.LastGuess"/>）を残すため、作るときに
/// <see cref="SwordsmanBot.ProbeReads"/> を真にする（試合の結果を変えないことは DefenseLedgerTests が見る）。</para>
/// <para>経路（<see cref="PathOf"/>）は脳の状態から決まる: <c>ReadCore</c> は技 → 守り（受けの枠 / 外し）→ 構え の順に命令を返すので、命令を作った後に
/// 技を出していれば技、守っていれば受けの枠か外し、どちらでもなければ構え（間合いの取り方の歩きを含む）。</para>
/// </summary>
public sealed class DefenseLedger
{
    /// <summary>技の外の当たり（打ちの区切りが無い）の、読み・守りの先を測る窓の長さ [s]（決着の打ちの窓と同じ 1 秒。§23 の初撃の読みは 0.07 s、振りかぶりの予告は 0.3〜0.5 s で、1 秒あれば足りる）。</summary>
    public const float LooseLookback = 1f;

    /// <summary>打ちの始めの相手の切っ先の経路を、当たる何秒前で残すか。</summary>
    public static IReadOnlyList<float> PathAgos { get; } = [0.3f, 0.2f, 0.1f, 0f];

    private readonly BoxingGame _game;
    private readonly int _every;
    private readonly List<DefenseSample> _samples = [];
    private readonly List<DefenseEvent> _events = [];
    private readonly List<(int Side, string Name, float Start, float End)> _strikes = [];
    private readonly (string Name, float Start, object? Ref)?[] _open = new (string, float, object?)?[2];
    private readonly float[] _aboveSince = [-1f, -1f];
    private readonly bool[] _down = new bool[2];
    private readonly bool[] _dead = new bool[2];
    private int _count;
    private float _last;

    public DefenseLedger(BoxingGame game, int every = 1)
    {
        ArgumentNullException.ThrowIfNull(game);
        _game = game;
        _every = Math.Max(1, every);
        foreach (var side in new[] { 0, 1 })
        {
            if (BotOf(side) is { } bot)
            {
                bot.ProbeReads = true;
            }
        }
    }

    public IReadOnlyList<DefenseSample> Samples => _samples;

    public IReadOnlyList<DefenseEvent> Events => _events;

    /// <summary>赤（0 = Player）・青（1 = Cpu）の選手。</summary>
    public Fighter FighterOf(int side) => side == 0 ? _game.Player : _game.Cpu;

    /// <summary>その側の剣士のボット（無ければ null）。</summary>
    public SwordsmanBot? BotOf(int side)
    {
        var control = side == 0 ? _game.PlayerControl : _game.CpuControl;
        return (control is DisarmedFallback d ? d.Armed : control) as SwordsmanBot;
    }

    /// <summary>剣士のボットでない攻める側の打ちの始め（ドリルの打ち手など）。</summary>
    public void BeginStrike(int side, string name, float t)
    {
        EndStrike(side, t);
        _open[side] = (name, t, null);
    }

    /// <summary>剣士のボットでない攻める側の打ちの終わり。</summary>
    public void EndStrike(int side, float t)
    {
        if (_open[side] is { } open)
        {
            _strikes.Add((side, open.Name, open.Start, t));
            _open[side] = null;
        }
    }

    /// <summary>世界を 1 歩進めた後に呼ぶ（<paramref name="t"/> はその歩の終わりの時刻 [s]）。</summary>
    public void Observe(float t)
    {
        _last = t;
        NoteEvents(t);
        for (var side = 0; side < 2; side++)
        {
            NoteAbove(side, t);
            NoteStrike(side, t);
        }

        if (_count++ % _every != 0)
        {
            return;
        }

        for (var side = 0; side < 2; side++)
        {
            _samples.Add(Sample(side, t));
        }
    }

    /// <summary>まだ閉じていない打ちを閉じる（試合の終わりに呼ぶ。<see cref="Strikes"/> が呼ぶ）。</summary>
    public void Close()
    {
        for (var side = 0; side < 2; side++)
        {
            if (_open[side] is { } open)
            {
                _strikes.Add((side, open.Name, open.Start, _last));
                _open[side] = null;
            }
        }
    }

    /// <summary>
    /// 命令を決めた経路: 技 → 守り（受けの枠 / 外し）→ 構え（<c>SwordsmanBot.ReadCore</c> の順）。剣士のボットでなければ「-」。
    /// </summary>
    public static string PathOf(SwordsmanBot? bot) => bot is null ? DefenseSample.PathOther
        : bot.Striking ? DefenseSample.PathTechnique
        : bot.Defending ? (bot.HasBlock ? DefenseSample.PathBlock : DefenseSample.PathEvade)
        : DefenseSample.PathStance;

    /// <summary>その側のボットが今出している打ち（名前と、打ちを見分ける参照）。剣士のボットは技、棍棒のボット（ドリルの打ち手）は振り。どちらでもなければ null。</summary>
    private (string Name, object Ref)? CurrentStrike(int side)
    {
        if (BotOf(side) is { } bot)
        {
            return bot.Current is { } technique ? (technique.Name, technique) : null;
        }

        var control = side == 0 ? _game.PlayerControl : _game.CpuControl;
        return control is ClubBot { Current: { } swing } ? (swing.Family.ToString(), swing) : null;
    }

    private void NoteStrike(int side, float t)
    {
        if (BotOf(side) is null && (side == 0 ? _game.PlayerControl : _game.CpuControl) is not ClubBot)
        {
            return;  // 打ちを知らないボット: 呼ぶ側が BeginStrike / EndStrike で区切る。
        }

        var current = CurrentStrike(side);
        if (_open[side] is { } open && !ReferenceEquals(open.Ref, current?.Ref))
        {
            _strikes.Add((side, open.Name, open.Start, t));
            _open[side] = null;
        }

        if (current is { } c && _open[side] is null)
        {
            _open[side] = (c.Name, t, c.Ref);
        }
    }

    private void NoteAbove(int side, float t)
    {
        // 相手の武器（握り・切っ先の高い方）が自分の頭より上にある区間の始まり（予告の長さ）。
        var self = FighterOf(side);
        var top = float.NegativeInfinity;
        if (Blade(FighterOf(1 - side)) is { } blade)
        {
            top = MathF.Max(blade.Grip.Y, blade.Tip.Y);
        }

        if (top > self.HeadPosition.Y)
        {
            _aboveSince[side] = _aboveSince[side] < 0f ? t : _aboveSince[side];
        }
        else
        {
            _aboveSince[side] = -1f;
        }
    }

    private void NoteEvents(float t)
    {
        foreach (var h in _game.WeaponHits)
        {
            var victim = SideOf(h.Victim);
            var attacker = SideOf(h.Attacker);
            if (victim < 0 || attacker < 0)
            {
                continue;
            }

            var v = FighterOf(victim);
            var swing = h.Swing.LengthSquared() > 1e-10f ? Vector3.Normalize(h.Swing) : Vector3.Zero;
            _events.Add(new DefenseEvent(t, DefenseEvent.Hit, attacker, victim, h.Part.ToString(), h.Speed,
                HeadVec.FromWorld(v.Frame, v.HeadPosition, h.Point, v.ArmReach), HeadVec.FromWorldVelocity(v.Frame, swing)));
        }

        var red = _game.WeaponOf(_game.Player)?.Body;
        var blue = _game.WeaponOf(_game.Cpu)?.Body;
        if (red is not null && blue is not null)
        {
            foreach (var c in _game.RecentCuts)
            {
                if (c.Touched && ((c.A == red && c.B == blue) || (c.A == blue && c.B == red)))
                {
                    // 刃どうしは、どちらが打ったかを打ちの区切りで決める（ここでは赤を「受けた側」として頭からの位置を残す）。
                    var p = _game.Player;
                    _events.Add(new DefenseEvent(t, DefenseEvent.Clash, -1, -1, "Weapon", c.ApproachSpeed, HeadVec.FromWorld(p.Frame, p.HeadPosition, c.Point, p.ArmReach), default));
                }
            }
        }

        for (var side = 0; side < 2; side++)
        {
            var f = FighterOf(side);
            if (f.IsKnockedDown && !_down[side])
            {
                _events.Add(new DefenseEvent(t, DefenseEvent.Down, -1, side, string.Empty, 0f, default, default));
            }

            if (f.IsDead && !_dead[side])
            {
                _events.Add(new DefenseEvent(t, DefenseEvent.Death, -1, side, string.Empty, 0f, default, default));
            }

            (_down[side], _dead[side]) = (f.IsKnockedDown, f.IsDead);
        }
    }

    private int SideOf(Fighter f) => ReferenceEquals(f, _game.Player) ? 0 : ReferenceEquals(f, _game.Cpu) ? 1 : -1;

    /// <summary>握っている武器の握りと切っ先（ワールド）、握る手、武器のローカルの握り → 切っ先（無ければ null）。</summary>
    private (Vector3 Grip, Vector3 Tip, Hand Hand, Vector3 LocalAxis, Vector3 Velocity)? Blade(Fighter f)
    {
        if (_game.WeaponOf(f) is not { } held)
        {
            return null;
        }

        var hand = f.WieldedBody(Hand.Left) == held.Body.BodyId && f.WieldedBody(Hand.Right) != held.Body.BodyId ? Hand.Left : Hand.Right;
        var mirrored = Weapon.MirroredOn(held.Kind, hand);
        var ws = _game.World.GetState(held.Body.BodyId);
        var gripLocal = Weapon.GripOf(held.Kind, mirrored);
        var tipLocal = Weapon.TipOf(held.Kind);
        var tip = ws.Position + Vector3.Transform(tipLocal, ws.Orientation);
        var velocity = ws.LinearVelocity + Vector3.Cross(ws.AngularVelocity, tip - ws.Position);
        return (ws.Position + Vector3.Transform(gripLocal, ws.Orientation), tip, hand, tipLocal - gripLocal, velocity);
    }

    private DefenseSample Sample(int side, float t)
    {
        var self = FighterOf(side);
        var other = FighterOf(1 - side);
        var bot = BotOf(side);
        var fresh = bot is { Striking: false }; // 脳がこの歩に守りを読んだ（技の最中は読まない）
        var frame = self.Frame;
        var reach = self.ArmReach;
        var head = self.HeadPosition;
        var headLocal = frame.WorldToLocal(head) / MathF.Max(1e-4f, reach);
        HeadVec grip = default, tip = default;
        HeadVec? commandGrip = null, commandTip = null, guardGrip = null, guardTip = null, raisedGrip = null, raisedTip = null;
        if (Blade(self) is { } mine)
        {
            grip = HeadVec.FromWorld(frame, head, mine.Grip, reach);
            tip = HeadVec.FromWorld(frame, head, mine.Tip, reach);
            var length = tip.DistanceTo(grip);
            var hand = mine.Hand == Hand.Left ? self.LastCommand.Left : self.LastCommand.Right;
            if (hand.Orientation is { } q && mine.LocalAxis.LengthSquared() > 1e-10f)
            {
                // 命令の握り（体の枠のローカル [m]）と武器の向き（体の枠）を、頭から見た位置へ。切っ先は実際の刃の長さで置く。
                commandGrip = HeadVec.FromLocal(hand.TargetLocal / MathF.Max(1e-4f, reach), headLocal);
                var axis = Vector3.Normalize(Vector3.Transform(mine.LocalAxis, q));
                commandTip = commandGrip.Value + (new HeadVec(-axis.X, axis.Y, axis.Z) * length);
            }

            if (bot is not null)
            {
                // 構えの目標（腕の長さ、肩の中心が原点）を、体へ送る時と同じく今の肩の幅へ合わせて後ろへずらす（MotionImitation.ToCommand と同じ式）。
                var half = Vector3.Distance(self.ShoulderPosition(Hand.Left), self.ShoulderPosition(Hand.Right)) / (2f * MathF.Max(1e-4f, reach));
                (HeadVec Grip, HeadVec Tip) Place(in Motion.MotionFrame g)
                {
                    var back = Motion.MotionImitation.FitBack(g.Right, g.Left, half);
                    var at = HeadVec.FromLocal(g.Right - back, headLocal);
                    var blade = g.Blade.LengthSquared() > 1e-10f ? Vector3.Normalize(g.Blade) : Vector3.UnitZ;
                    return (at, at + (new HeadVec(-blade.X, blade.Y, blade.Z) * length));
                }

                (guardGrip, guardTip) = Place(bot.GuardTarget);
                // 上段の構えの完成形（重み 1）。今の目標は重みで混ざった形なので、「上段の構えができた」はこちらと比べる（2026-12-21、ユーザーの目: 9116 の完成は 9.1 s）。
                if (bot.RaisedTarget is { } raised)
                {
                    (raisedGrip, raisedTip) = Place(raised);
                }
            }
        }

        HeadVec? opponentGrip = null, opponentTip = null;
        HeadVec opponentVelocity = default;
        var closing = 0f;
        if (Blade(other) is { } theirs)
        {
            opponentGrip = HeadVec.FromWorld(frame, head, theirs.Grip, reach);
            opponentTip = HeadVec.FromWorld(frame, head, theirs.Tip, reach);
            opponentVelocity = HeadVec.FromWorldVelocity(frame, theirs.Velocity);
            // 相手の切っ先が頭・胸のどちらかへ迫る速さ [m/s]（近づく向きが正。大きい方）。
            float Toward(Vector3 target)
            {
                var rel = theirs.Tip - target;
                var length = rel.Length();
                return length > 1e-4f ? -Vector3.Dot(rel, theirs.Velocity) / length : 0f;
            }

            closing = MathF.Max(Toward(head), Toward(self.ChestPosition));
        }

        var chest = new Vector2(self.ChestPosition.X - other.ChestPosition.X, self.ChestPosition.Z - other.ChestPosition.Z).Length();
        var plan = bot?.Plan;
        bool? exposed = fresh && bot!.Defending && plan is { } p ? p.Exposed : null;
        return new DefenseSample(
            t, side, PathOf(bot), bot?.Current?.Name, bot?.Striking == true ? bot.TechniqueProgress : 0f,
            // 守りの旗（Defending・受けの枠・見込み）も、技の最中は Guard を通らず技の前の値が残る（命令には使われない: ReadCore の順）。命令を決める歩だけ立てる。
            // 受けの枠は守りの最中だけ命令を決める（守っていない間も _block が残ることがある。9116 で 0.68 s 残っていた）。経路の「受けの枠」と同じ意味にする。
            bot?.Striking ?? false, fresh && bot!.Defending, fresh && bot!.Defending && bot.HasBlock, fresh && bot!.Guessing,
            // 読みの欄は脳が読んだ歩だけ（技の最中は Guard を通らず、LastRead などは技の前の値が残る。2026-12-21 のレビュー）。
            bot?.RaisedWeightNow ?? 0f, fresh && bot!.LastRead, fresh ? bot!.LastGuess.Earliest?.Time ?? -1f : -1f, fresh ? bot!.LastGuess.Escape : -1f, fresh ? bot!.LastInside : 0f,
            fresh && bot!.Defending ? bot.ReadAge : -1f, exposed,
            grip, tip, commandGrip, commandTip, guardGrip, guardTip, opponentGrip, opponentTip, opponentVelocity,
            BotOf(1 - side)?.Current?.Name, _aboveSince[side], chest, head.Y, other.HeadPosition.Y, raisedGrip, raisedTip, self.Consciousness, closing)
        {
            FormRead = bot?.Reader is { } reader && fresh ? (reader.Name, reader.Error) : null,
            Threat = fresh && bot!.Defending && bot.PlanIsCurrent ? plan?.Threat : null,
        };
    }

    /// <summary>その側のこの時刻より前（同じ時刻を含まない）でいちばん近い 1 行。</summary>
    public DefenseSample? SampleBefore(int side, float t) => _samples.LastOrDefault(s => s.Side == side && s.T < t - 1e-4f);

    /// <summary>その側のこの時刻（以前でいちばん近い）の 1 行。</summary>
    public DefenseSample? SampleAt(int side, float t)
    {
        DefenseSample? best = null;
        foreach (var s in _samples)
        {
            if (s.Side != side)
            {
                continue;
            }

            if (s.T > t + 1e-4f)
            {
                break;
            }

            best = s;
        }

        return best;
    }

    /// <summary>
    /// 打ちの一覧（時刻順）と結果・判定。出来事（当たり・刃どうし）は、その時刻を窓（始めから終わり + <see cref="DefenseTolerances.StrikeTail"/>）に含む
    /// いちばん遅く始まった同じ攻め手の打ちへ割り当てる。どの打ちの窓にも入らない当たりは「（技の外）」の打ちとして残す（数え落とさない）。
    /// </summary>
    public IReadOnlyList<DefenseStrike> Strikes(DefenseTolerances? tolerances = null)
    {
        var tol = tolerances ?? DefenseTolerances.Default;
        Close();
        var windows = _strikes.OrderBy(s => s.Start).ThenBy(s => s.Side).ToList();
        var hits = new Dictionary<int, List<DefenseEvent>>();
        var clashes = new Dictionary<int, DefenseEvent>();
        var loose = new List<DefenseEvent>();
        bool Inside(int i, float t) => t >= windows[i].Start - 1e-4f && t <= windows[i].End + tol.StrikeTail + 1e-4f;
        foreach (var e in _events.Where(e => e.Kind is DefenseEvent.Hit or DefenseEvent.Clash))
        {
            if (e.Kind == DefenseEvent.Clash)
            {
                // 刃どうしは両者の打ちに付く（両方が振っていれば、どちらの打ちも刃に触れた）。各側の、いちばん遅く始まった窓へ。
                foreach (var side in new[] { 0, 1 })
                {
                    var j = Enumerable.Range(0, windows.Count).LastOrDefault(i => windows[i].Side == side && Inside(i, e.T), -1);
                    if (j >= 0)
                    {
                        clashes.TryAdd(j, e);
                    }
                }

                continue;
            }

            var index = Enumerable.Range(0, windows.Count).LastOrDefault(i => windows[i].Side == e.Attacker && Inside(i, e.T), -1); // いちばん遅く始まった同じ攻め手の打ち
            if (index < 0)
            {
                loose.Add(e);
                continue;
            }

            if (!hits.TryGetValue(index, out var list))
            {
                hits[index] = list = [];
            }

            list.Add(e); // 同じ打ちの 2 本目からも残す（決着の打ちは最後の当たりで選ぶ）
        }

        var result = new List<DefenseStrike>();
        for (var i = 0; i < windows.Count; i++)
        {
            var w = windows[i];
            result.Add(Judge(w.Side, w.Name, w.Start, w.End, w.Start, hits.GetValueOrDefault(i) ?? [], clashes.GetValueOrDefault(i), tol));
        }

        foreach (var e in loose)
        {
            // 技の外の当たりは打ちの始まりが分からない。読み・守りの先は、当たる前の LooseLookback 秒を窓にして測る（1 歩の窓では先が必ず 0 になる）。
            result.Add(Judge(e.Attacker, "（技の外）", e.T, e.T, e.T - LooseLookback, [e], null, tol));
        }

        return [.. result.OrderBy(s => s.Start).ThenBy(s => s.Attacker)];
    }

    private DefenseStrike Judge(int attacker, string name, float start, float end, float lookFrom, List<DefenseEvent> hitList, DefenseEvent? clash, DefenseTolerances tol)
    {
        var hit = hitList.Count == 0 ? null : hitList[0];
        var defender = 1 - attacker;
        var outcome = hit is not null
            ? clash is not null && clash.T < hit.T - 1e-5f ? DefenseStrike.BlockedThenLanded : DefenseStrike.Landed
            : clash is not null ? DefenseStrike.Blocked : DefenseStrike.Missed;
        float? contact = hit is null && clash is null ? null : MathF.Min(hit?.T ?? float.MaxValue, clash?.T ?? float.MaxValue);
        var at = contact ?? end;
        // 判定は当たる・触れる直前の歩で取る（当たった歩の行は当たりの後の体と脳: 9005 は当たりで握りが 0.28 ずれ、意識が 0 になった行で
        // 「できていない」と数えていた。9116 は刃どうしが触れた歩に初めて読みと受けの枠が立った。2026-12-21、ユーザーの目との突き合わせ）。
        var window = _samples.Where(s => s.Side == defender && s.T >= lookFrom - 1e-4f && s.T < at - 1e-4f).ToList();
        var sample = window.Count > 0 ? window[^1] : SampleBefore(defender, at);
        // 「先」（Lead）は当たる・触れる時まで続いていた区間の始まりから（途中で切れた読み・守りは数えない）。
        // 窓の中で一度でもあったかは ReadEver、守りを解いてから当たるまでは DefendEnded に分ける（2026-12-21: 1 歩だけの読みを「0.72 秒前に読めていた」と数えかけた）。
        float? Lead(Func<DefenseSample, bool> f)
        {
            if (window.Count == 0 || !f(window[^1]))
            {
                return null;
            }

            var i = window.Count - 1;
            while (i > 0 && f(window[i - 1]))
            {
                i--;
            }

            return at - window[i].T;
        }

        var readFirst = window.FirstOrDefault(s => s.Read);
        var lastDefending = window.LastOrDefault(s => s.Defending);
        var peak = window.Count == 0 ? null : window.Where(s => s.OpponentTip is not null).OrderByDescending(s => s.OpponentTip!.Value.Up).FirstOrDefault();
        var path = PathAgos.Select(ago => (ago, SampleAt(defender, at - ago)?.OpponentTip)).ToList();
        return new DefenseStrike(
            attacker, name, start, end, outcome, contact, hit, clash, sample,
            sample is not null && DefenseJudge.StanceFormed(sample, tol),
            sample is not null && DefenseJudge.Tracking(sample, tol),
            sample is not null && DefenseJudge.HeadCovered(sample, tol),
            sample is null ? float.PositiveInfinity : DefenseJudge.CoverDistance(sample.Grip, sample.Tip, tol.CoverHeight),
            sample is null ? float.NaN : DefenseJudge.BladeGap(sample),
            Lead(s => s.Read), Lead(s => s.GuessTime >= 0f), Lead(s => s.Block), Lead(s => s.Defending),
            readFirst is null ? null : at - readFirst.T,
            lastDefending is not null && sample is { Defending: false } ? at - lastDefending.T : null,
            readFirst is { Striking: true } ? readFirst.Progress : null,
            sample is { OpponentAboveSince: >= 0f } ? at - sample.OpponentAboveSince : -1f,
            peak?.OpponentTip?.Up ?? float.NaN, peak is null ? float.NaN : at - peak.T,
            path,
            sample is null ? 0f : sample.OpponentHeadHeight - sample.HeadHeight,
            hitList,
            sample is not null && DefenseJudge.RaisedFormed(sample, tol),
            PathAgeAt(window));
    }

    /// <summary>窓の最後の歩の経路（技なら同じ技）が、何秒前から続いていたか。歩が無ければ NaN。</summary>
    private static float PathAgeAt(List<DefenseSample> window)
    {
        if (window.Count == 0)
        {
            return float.NaN;
        }

        var last = window[^1];
        var i = window.Count - 1;
        while (i > 0 && window[i - 1].Path == last.Path && window[i - 1].Technique == last.Technique)
        {
            i--;
        }

        return last.T - window[i].T;
    }

    /// <summary>
    /// 台帳を JSON Lines で書く: 1 行目に <c>meta</c>（<paramref name="meta"/> と許容値）、続けて <c>sample</c>（歩）・<c>event</c>（出来事）・<c>strike</c>（打ち）。
    /// 歩の行には判定に使う差（命令・構えの目標との差、頭の上の覆いの離れ、刃どうしの離れ）と判定の結果も書く（絵の道具が定義を持ち直さない）。
    /// 同じビルド・同じ種・同じ引数なら同じバイト列（数値は丸めて書く）。
    /// </summary>
    public void Write(TextWriter writer, IReadOnlyDictionary<string, string> meta, string[] names, DefenseTolerances? tolerances = null)
    {
        var tol = tolerances ?? DefenseTolerances.Default;
        var strikes = Strikes(tol);
        var options = new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, Indented = false };
        void Line(Action<Utf8JsonWriter> body)
        {
            using var buffer = new MemoryStream();
            using (var w = new Utf8JsonWriter(buffer, options))
            {
                w.WriteStartObject();
                body(w);
                w.WriteEndObject();
            }

            writer.Write(System.Text.Encoding.UTF8.GetString(buffer.ToArray()));
            writer.Write('\n');
        }

        Line(w =>
        {
            w.WriteString("kind", "meta");
            foreach (var (k, v) in meta.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                w.WriteString(k, v);
            }

            w.WriteStartArray("names");
            foreach (var n in names)
            {
                w.WriteStringValue(n);
            }

            w.WriteEndArray();
            w.WriteStartObject("tolerances");
            foreach (var name in DefenseTolerances.Names)
            {
                Num(w, name, (float)typeof(DefenseTolerances).GetProperty(name)!.GetValue(tol)!);
            }

            w.WriteEndObject();
            w.WriteString("axes", "頭から見た 右・上・前 [腕の長さ]、速さ [m/s]");
        });
        foreach (var s in _samples)
        {
            Line(w => WriteSample(w, s, tol));
        }

        foreach (var e in _events)
        {
            Line(w =>
            {
                w.WriteString("kind", "event");
                WriteEvent(w, e);
            });
        }

        for (var i = 0; i < strikes.Count; i++)
        {
            var index = i;
            Line(w => WriteStrike(w, strikes[index], index, tol));
        }
    }

    private static void WriteSample(Utf8JsonWriter w, DefenseSample s, DefenseTolerances tol)
    {
        w.WriteString("kind", "sample");
        Num(w, "t", s.T);
        w.WriteNumber("side", s.Side);
        w.WriteString("path", s.Path);
        if (s.Technique is { } tech)
        {
            w.WriteString("tech", tech);
            Num(w, "progress", s.Progress);
        }

        Flag(w, "striking", s.Striking);
        Flag(w, "defending", s.Defending);
        Flag(w, "block", s.Block);
        Flag(w, "guessing", s.Guessing);
        Num(w, "raisedWeight", s.RaisedWeight);
        Flag(w, "read", s.Read);
        Num(w, "guessTime", s.GuessTime);
        Num(w, "escape", s.Escape);
        Num(w, "inside", s.Inside);
        Num(w, "readAge", s.ReadAge);
        if (s.Exposed is { } exposed)
        {
            Flag(w, "exposed", exposed);
        }

        Vec(w, "grip", s.Grip);
        Vec(w, "tip", s.Tip);
        Vec(w, "cmdGrip", s.CommandGrip);
        Vec(w, "cmdTip", s.CommandTip);
        Vec(w, "guardGrip", s.GuardGrip);
        Vec(w, "guardTip", s.GuardTip);
        Vec(w, "raisedGrip", s.RaisedGrip);
        Vec(w, "raisedTip", s.RaisedTip);
        Vec(w, "oppGrip", s.OpponentGrip);
        Vec(w, "oppTip", s.OpponentTip);
        Vec(w, "oppTipVel", s.OpponentTipVelocity);
        if (s.FormRead is { } form)
        {
            Num(w, "formError", form.Error);
            if (form.Name is { } formName)
            {
                w.WriteString("formRead", formName); // oppTech（本当の技）と照らす
            }
        }

        if (s.Threat is { } threat)
        {
            // 守りが信じている打ち: 着くまでの時間と、その時の来る線（握り・先、世界）。後の歩の実際の刃（幾何の記録）と比べて、読みの誤差を測る。
            Num(w, "threatIn", threat.Time);
            World(w, "threatGrip", threat.PointAt(0f, threat.Time));
            World(w, "threatTip", threat.PointAt(1f, threat.Time));
            for (var k = 1; k <= 4; k++)
            {
                World(w, $"grip{k}", threat.PointAt(0f, 0.1f * k)); // 0.1〜0.4 秒後の来る線の読み（軌道そのものの誤差を測る）
                World(w, $"tip{k}", threat.PointAt(1f, 0.1f * k));
            }
        }

        if (s.OpponentTechnique is { } ot)
        {
            w.WriteString("oppTech", ot);
        }

        Num(w, "oppAboveSince", s.OpponentAboveSince);
        Num(w, "chestDistance", s.ChestDistance);
        Num(w, "headHeight", s.HeadHeight);
        Num(w, "oppHeadHeight", s.OpponentHeadHeight);
        Num(w, "consciousness", s.Consciousness);
        Num(w, "closing", s.OpponentClosing);
        var (rg, rt) = DefenseJudge.RaisedError(s);
        Num(w, "raisedErrGrip", rg);
        Num(w, "raisedErrTip", rt);
        Flag(w, "raisedFormed", DefenseJudge.RaisedFormed(s, tol));
        var (tg, tt) = DefenseJudge.TrackingError(s);
        var (sg, st) = DefenseJudge.StanceError(s);
        Num(w, "trackGrip", tg);
        Num(w, "trackTip", tt);
        Num(w, "stanceGrip", sg);
        Num(w, "stanceTip", st);
        Num(w, "cover", DefenseJudge.CoverDistance(s.Grip, s.Tip, tol.CoverHeight));
        Num(w, "bladeGap", DefenseJudge.BladeGap(s));
        Flag(w, "tracking", DefenseJudge.Tracking(s, tol));
        Flag(w, "formed", DefenseJudge.StanceFormed(s, tol));
        Flag(w, "covered", DefenseJudge.HeadCovered(s, tol));
    }

    private static void WriteEvent(Utf8JsonWriter w, DefenseEvent e)
    {
        Num(w, "t", e.T);
        w.WriteString("event", e.Kind);
        w.WriteNumber("attacker", e.Attacker);
        w.WriteNumber("victim", e.Victim);
        w.WriteString("part", e.Part);
        Num(w, "speed", e.Speed);
        Vec(w, "point", e.Point);
        Vec(w, "swing", e.Swing);
    }

    private static void WriteStrike(Utf8JsonWriter w, DefenseStrike s, int index, DefenseTolerances tol)
    {
        w.WriteString("kind", "strike");
        w.WriteNumber("index", index);
        w.WriteNumber("attacker", s.Attacker);
        w.WriteString("tech", s.Technique);
        Num(w, "start", s.Start);
        Num(w, "end", s.End);
        w.WriteString("outcome", s.Outcome);
        if (s.Contact is { } c)
        {
            Num(w, "contact", c);
        }

        if (s.Hit is { } h)
        {
            w.WriteStartObject("hit");
            WriteEvent(w, h);
            w.WriteEndObject();
            Flag(w, "fromAbove", s.FromAbove);
            Flag(w, "toHead", s.ToHead);
        }

        if (s.Clash is { } k)
        {
            Num(w, "clash", k.T);
        }

        if (s.AtContact is { } a)
        {
            w.WriteString("path", a.Path);
            if (a.Technique is { } tech)
            {
                w.WriteString("defTech", tech);
            }

            Num(w, "raisedWeight", a.RaisedWeight);
            Num(w, "consciousness", a.Consciousness);
            Num(w, "closing", a.OpponentClosing);
        }

        Num(w, "pathAge", s.PathAge);
        Flag(w, "stopped", DefenseJudge.Stopped(s, tol));
        Flag(w, "raisedFormed", s.RaisedFormed);
        Flag(w, "formed", s.Formed);
        Flag(w, "tracking", s.Tracking);
        Flag(w, "covered", s.Covered);
        Num(w, "cover", s.CoverDistance);
        Num(w, "bladeGap", s.BladeGap);
        Opt(w, "readLead", s.ReadLead);
        Opt(w, "guessLead", s.GuessLead);
        Opt(w, "blockLead", s.BlockLead);
        Opt(w, "defendLead", s.DefendLead);
        Opt(w, "readEver", s.ReadEver);
        Opt(w, "defendEnded", s.DefendEnded);
        Opt(w, "strikingAtRead", s.StrikingAtRead);
        Num(w, "windupLead", s.WindupLead);
        Num(w, "peakUp", s.PeakUp);
        Num(w, "peakAgo", s.PeakAt);
        w.WriteStartArray("oppPath");
        foreach (var (ago, tip) in s.OpponentPath)
        {
            w.WriteStartObject();
            Num(w, "ago", ago);
            Vec(w, "tip", tip);
            w.WriteEndObject();
        }

        w.WriteEndArray();
        Num(w, "heightDiff", s.HeightDifference);
    }

    private static void Flag(Utf8JsonWriter w, string name, bool value)
    {
        if (value)
        {
            w.WriteBoolean(name, true);
        }
    }

    private static void Num(Utf8JsonWriter w, string name, float value)
    {
        if (float.IsFinite(value))
        {
            w.WriteNumber(name, Math.Round((double)value, 4));
        }
        else
        {
            w.WriteNull(name);
        }
    }

    private static void Opt(Utf8JsonWriter w, string name, float? value)
    {
        if (value is { } v)
        {
            Num(w, name, v);
        }
    }

    private static void World(Utf8JsonWriter w, string name, System.Numerics.Vector3 v)
    {
        w.WriteStartArray(name);
        w.WriteNumberValue(Math.Round((double)v.X, 4));
        w.WriteNumberValue(Math.Round((double)v.Y, 4));
        w.WriteNumberValue(Math.Round((double)v.Z, 4));
        w.WriteEndArray();
    }

    private static void Vec(Utf8JsonWriter w, string name, HeadVec? v)
    {
        if (v is not { } h)
        {
            return;
        }

        w.WriteStartArray(name);
        w.WriteNumberValue(Math.Round((double)h.Right, 4));
        w.WriteNumberValue(Math.Round((double)h.Up, 4));
        w.WriteNumberValue(Math.Round((double)h.Forward, 4));
        w.WriteEndArray();
    }

    /// <summary>台帳を書いたファイル名（赤・青・種）。</summary>
    public static string FileName(string red, string blue, int seed) => string.Create(CultureInfo.InvariantCulture, $"{red}-{blue}-{seed}.defense.jsonl");
}
