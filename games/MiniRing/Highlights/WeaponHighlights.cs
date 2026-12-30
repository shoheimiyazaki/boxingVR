using System.Numerics;
using MiniRing.Audio;
using MiniRing.Weapons;

namespace MiniRing.Highlights;

/// <summary>
/// 武器戦の見どころを拾う観測の値（2026-12-12。docs/EXCITEMENT.md §7）。強さは見えている物理量（切っ先の速さ・外れた距離・よけの速さ・
/// 打撃のエネルギー）から連続に出す。技の種類ごとの重みは <see cref="ExcitementTuning.Weights"/>、総合点の配合は <see cref="WeaponExcitementTuning"/>。
/// 長さは試合の長さを「人の m」（身長 1.75 m）に直す。
/// </summary>
public sealed record WeaponHighlightTuning
{
    public static WeaponHighlightTuning Default { get; } = new();

    /// <summary>切っ先が相手の体へ向かって速さ（体ごと動いた分を引く）がこれを超えたら「振りの打ち出し」[人の m/s]。剣の振りは体の動きより速い。</summary>
    public float SwingLaunchSpeed { get; init; } = 3.5f;

    /// <summary>振りの飛行を見る最長 [s]。これを過ぎたら外れた振りとして閉じる。</summary>
    public float SwingSeconds { get; init; } = 1.0f;

    /// <summary>体の半径 [人の m]。切っ先と体の中心の距離からこれを引いた物が「外れた隙間」。</summary>
    public float BodyRadius { get; init; } = 0.17f;

    /// <summary>紙一重の帯 [人の m]: 外れた隙間がこれ未満なら「ぎりぎり」。当たった振りは数えない。</summary>
    public float NearMissBand { get; init; } = 0.28f;

    /// <summary>紙一重の強さの基準の切っ先の速さ [人の m/s]。</summary>
    public float NearMissSpeedRef { get; init; } = 6f;

    /// <summary>よけの速さの基準 [人の m/s]（体が振りの進む向きから逃げる速さ）。</summary>
    public float EvadeSpeedRef { get; init; } = 1.2f;

    /// <summary>武器どうしの接触を同じ受けと数える間隔 [s]（つばぜり合いで毎歩鳴る接触を 1 回にする）。</summary>
    public float ParryCooldown { get; init; } = 0.4f;

    /// <summary>受けの強さの基準の切っ先の速さ [人の m/s]。</summary>
    public float ParrySpeedRef { get; init; } = 6f;

    /// <summary>受け・よけ・逃げの後、この間に当てたら「返し」[s]。</summary>
    public float RiposteWindow { get; init; } = 1.2f;

    /// <summary>当たりの強さの基準のエネルギー [J]。武器の当たりは 0.5 × 運動量 × 速さの見積もり。</summary>
    public float EnergyRef { get; init; } = 40f;

    /// <summary>この強さの当たり（<see cref="EnergyRef"/> に対する割合）未満はかすり傷として返し・かいくぐりに数えない。</summary>
    public float MinHitShare { get; init; } = 0.15f;

    /// <summary>連続の振りと見なす打ち出しの間隔 [s]。</summary>
    public float ComboGap { get; init; } = 1.3f;

    /// <summary>連続の振りで「向きを変えた」と見なす角度 [°]（前の振りの向きとの差）。</summary>
    public float ComboTurnDegrees { get; init; } = 35f;

    /// <summary>間合いの中: 胸と胸の距離が、長い方の「腕 + 武器」の届きのこの割合以内。体を 1 歩と振りで当たる範囲。</summary>
    public float EngageShare { get; init; } = 0.85f;

    /// <summary>間合いの外: 同じく届きのこの割合より遠い（間の帯は履歴で保つ。ばたつきを数えない）。</summary>
    public float DisengageShare { get; init; } = 1.15f;

    /// <summary>間合いに入ってから、この間に振りを打ち出したら「攻めのための踏み込み」[s]。</summary>
    public float CommitSeconds { get; init; } = 1.0f;

    /// <summary>踏み込みの速さの基準 [人の m/s]（詰める速さの胸と胸の距離の縮み）。</summary>
    public float ApproachSpeedRef { get; init; } = 1.2f;

    /// <summary>間合いの中の守りの見どころとして数える、間合いの中にいた最短の秒数。</summary>
    public float CloseDefenseSeconds { get; init; } = 2.0f;

    /// <summary>間合いの中の守り: この間に受け・よけが何回あれば 1 の強さ。</summary>
    public float CloseDefenseRef { get; init; } = 3f;

    /// <summary>相打ち: 両者の当たりがこの間に重なったら無謀な打ち合い [s]。</summary>
    public float TradeWindow { get; init; } = 0.5f;

    /// <summary>同じ側の当たりがこの間以内に続けば 1 つの打撃の連なり [s]。</summary>
    public float BurstGap { get; init; } = 1.0f;

    /// <summary>守りなしで打たれた: 打たれる前のこの間に受け・よけ・逃げが無い当たり [s]。</summary>
    public float UndefendedWindow { get; init; } = 2.5f;
}

/// <summary>
/// 武器戦の見どころを拾う観測（2026-12-12）。<b>読むだけ</b>: 物理・判断・乱数に触れない（チェックサムは変わらない）。1 歩ごとに <see cref="Observe"/> を呼ぶ。
/// 拾う物: 受け（武器どうしの接触）・よけ・間合いの外へ逃げる・返し（受け・よけの後の当たり）・攻めのための踏み込み・連続の振り・守りをかいくぐった当たり・
/// 間合いの中の守り・相打ち（無謀）。ほかの出来事（ダウン・骨折・切断…）は拳と同じ <see cref="MatchHighlights"/> が拾う。
/// 間合い・守りなしの被弾・試合の長さは <see cref="Rhythm"/> と <see cref="Reckless"/> に溜める。
/// </summary>
public sealed class WeaponHighlights
{
    private readonly WeaponHighlightTuning _t;
    private readonly List<Highlight> _events = [];
    private readonly Side _red = new();
    private readonly Side _blue = new();
    private readonly List<(float Time, bool Red)> _defenses = []; // 受け・よけ・逃げ（守った側）
    private readonly List<(float Time, bool Red, float Energy)> _hits = [];
    private bool _engaged;
    private float _engagedSince;
    private float _stretchStart;
    private float _first = float.NaN;
    private float _last;
    private float _engagedSeconds;
    private float _outSeconds;
    private float _longestOut;
    private float _longestIn;
    private float _outRun;
    private float _inRun;
    private int _transitions;
    private int _undefendedHits;
    private int _trades;
    private int _hitCount;
    private float _lastRedHit = float.NegativeInfinity;
    private float _lastBlueHit = float.NegativeInfinity;
    private float _firstHit = float.NaN;
    private float _firstClash = float.NaN;
    private readonly List<float> _rangeSamples = [];
    private float _nextParry = float.NegativeInfinity;

    public WeaponHighlights(WeaponHighlightTuning? tuning = null) => _t = tuning ?? WeaponHighlightTuning.Default;

    public IReadOnlyList<Highlight> Events => _events;

    /// <summary>間合いのメリハリの記録。</summary>
    public RhythmStats Rhythm => new(_engagedSeconds, _outSeconds, _transitions, _longestIn, _longestOut, Math.Max(0f, _last - (float.IsNaN(_first) ? _last : _first)), _rangeSamples.Count > 1 ? StdDev(_rangeSamples) : 0f);

    /// <summary>無謀さの記録。</summary>
    public RecklessStats Reckless => new(_hitCount, _undefendedHits, _trades, _firstHit, _firstClash);

    /// <summary>間合いの記録: 中にいた秒・外にいた秒・出入りの回数・中の最長・外の最長・計った秒・胸と胸の距離の散らばり（届きに対する割合）。</summary>
    public readonly record struct RhythmStats(float InSeconds, float OutSeconds, int Transitions, float LongestIn, float LongestOut, float Seconds, float RangeSpread);

    /// <summary>当たりの数・守りなしの当たり・相打ち・最初の当たりの秒・最初の武器どうしの接触の秒。</summary>
    public readonly record struct RecklessStats(int Hits, int UndefendedHits, int Trades, float FirstHit, float FirstClash);

    private sealed class Flight
    {
        public float Start;
        public Vector3 Direction;
        public float MinGap = float.MaxValue;
        public float SpeedAtMin;
        public float EvadeAtMin;
        public float BackAtMin;
        public bool Landed;
        public bool Parried;
    }

    private sealed class Side
    {
        public Fighter? Fighter;
        public float Scale = 1f;
        public Vector3 Tip;
        public Vector3 Hilt;
        public Vector3 Chest;
        public Vector3 Head;
        public Vector3 HeadVelocity;
        public Vector3 ChestVelocity;
        public Vector3 TipVelocity;
        public float Reach; // 腕 + 武器 [sim m]
        public bool Armed = true;
        public Flight? Flight;
        public readonly List<(float Time, Vector3 Direction, bool Missed)> Chain = [];
        public float ChainLast = float.NegativeInfinity;
        public float LastDefense = float.NegativeInfinity;
        public string LastDefenseKind = "";
    }

    public void Observe(BoxingGame game, float time, float dt)
    {
        ArgumentNullException.ThrowIfNull(game);
        if (float.IsNaN(_first))
        {
            _first = time;
        }

        _last = time;
        if (dt <= 0f)
        {
            return;
        }

        var fresh = Bind(game, _red, game.Player) | Bind(game, _blue, game.Cpu);
        if (fresh)
        {
            return;
        }

        Track(_red, game.MainHandOf(_red.Fighter!), dt);
        Track(_blue, game.MainHandOf(_blue.Fighter!), dt);
        var alive = !game.Player.IsDead && !game.Cpu.IsDead && !game.Player.IsKnockedDown && !game.Cpu.IsKnockedDown;
        if (alive)
        {
            Swings(_red, _blue, true, time, dt);
            Swings(_blue, _red, false, time, dt);
            Range(time, dt);
        }

        Contacts(game, time);
        Hits(game, time);
        Closing(time);
    }

    /// <summary>試合の終わり: 続いていた連続の振り・間合いの中の守りを閉じる。</summary>
    public void Finish()
    {
        CloseChain(_red, true, _last);
        CloseChain(_blue, false, _last);
        CloseStretch(_last);
    }

    private static bool Bind(BoxingGame game, Side s, Fighter f)
    {
        if (ReferenceEquals(s.Fighter, f))
        {
            return false;
        }

        s.Fighter = f;
        var floor = MathF.Min(f.AnklePosition(Hand.Left).Y, f.AnklePosition(Hand.Right).Y);
        var height = MathF.Max(1e-3f, (f.HeadPosition.Y - floor) / 0.93f);
        s.Scale = 1.75f / height;
        s.Chest = f.ChestPosition;
        s.Head = f.HeadPosition;
        var hand = game.MainHandOf(f);
        s.Tip = f.BladeTipWorld(hand) ?? f.GloveCenter(hand);
        s.Hilt = f.GloveCenter(hand);
        s.HeadVelocity = s.ChestVelocity = s.TipVelocity = Vector3.Zero;
        var blade = game.WeaponOf(f) is { } w ? Weapon.TipOf(w.Kind).X - Weapon.GripOf(w.Kind).X : 0f;
        s.Reach = f.ArmReach + MathF.Max(0f, blade);
        s.Armed = false; // 生まれた直後の腕は構えへ動く途中で、打ち出しではない
        s.Flight = null;
        s.Chain.Clear();
        s.ChainLast = float.NegativeInfinity;
        return true;
    }

    private static float Flat(Vector3 v) => MathF.Sqrt((v.X * v.X) + (v.Z * v.Z));

    private static void Track(Side me, Hand hand, float dt)
    {
        var f = me.Fighter!;
        var chest = f.ChestPosition;
        var head = f.HeadPosition;
        var hilt = f.GloveCenter(hand);
        var tip = f.BladeTipWorld(hand) ?? hilt;
        me.ChestVelocity = (chest - me.Chest) / dt;
        me.HeadVelocity = (head - me.Head) / dt;
        me.TipVelocity = (tip - me.Tip) / dt;
        (me.Chest, me.Head, me.Tip, me.Hilt) = (chest, head, tip, hilt);
    }

    /// <summary>振りの打ち出し・飛んでいる間の外れ（紙一重・逃げ）・連続の振り。</summary>
    private void Swings(Side me, Side other, bool red, float time, float dt)
    {
        var f = me.Fighter!;
        var opp = other.Fighter!;
        var toward = opp.ChestPosition - me.Tip;
        var dist = toward.Length();
        var dir = dist > 1e-6f ? toward / dist : Vector3.UnitZ;
        var relative = me.TipVelocity - me.ChestVelocity;
        var drive = Vector3.Dot(relative, dir) * me.Scale;
        if (me.Armed && drive >= _t.SwingLaunchSpeed)
        {
            me.Armed = false;
            var direction = me.TipVelocity.LengthSquared() > 1e-8f ? Vector3.Normalize(me.TipVelocity) : dir;
            me.Flight = new Flight { Start = time, Direction = direction };
            if (time - me.ChainLast > _t.ComboGap)
            {
                CloseChain(me, red, time);
            }

            me.Chain.Add((time, direction, false));
            me.ChainLast = time;
        }
        else if (!me.Armed && drive < 0.5f * _t.SwingLaunchSpeed)
        {
            me.Armed = true;
        }

        if (me.Flight is not { } flight)
        {
            return;
        }

        // 外れた隙間: 刃の先と中ほどから相手の頭・胸の中心までの一番近い距離 − 体の半径
        var mid = Vector3.Lerp(me.Hilt, me.Tip, 0.7f);
        var gap = MathF.Min(MathF.Min((opp.ChestPosition - me.Tip).Length(), (opp.HeadPosition - me.Tip).Length()),
            MathF.Min((opp.ChestPosition - mid).Length(), (opp.HeadPosition - mid).Length())) * me.Scale;
        gap -= _t.BodyRadius;
        if (gap < flight.MinGap)
        {
            flight.MinGap = gap;
            flight.SpeedAtMin = me.TipVelocity.Length() * me.Scale;
            (flight.EvadeAtMin, flight.BackAtMin) = Evade(MaxVelocity(other), me.TipVelocity, other.Scale);
        }

        if (time - flight.Start > _t.SwingSeconds || (me.Armed && time - flight.Start > 4 * dt))
        {
            me.Flight = null;
            Close(flight, me, other, red, time);
        }
    }

    private static Vector3 MaxVelocity(Side s) => s.HeadVelocity.LengthSquared() > s.ChestVelocity.LengthSquared() ? s.HeadVelocity : s.ChestVelocity;

    /// <summary>よけの速さ（横へ・上下へ逃げる）と退く速さ（振りの進む向きの奥へ）[人の m/s]。</summary>
    private static (float Side, float Back) Evade(Vector3 bodyVelocity, Vector3 swingVelocity, float scale)
    {
        var len = swingVelocity.Length();
        if (len < 1e-6f)
        {
            return (0f, 0f);
        }

        var u = swingVelocity / len;
        var along = Vector3.Dot(bodyVelocity, u);
        var perp = (bodyVelocity - (along * u)).Length();
        return (perp * scale, MathF.Max(0f, along) * scale);
    }

    /// <summary>飛んだ振りの終わり: 当たらずに近くを通った（紙一重・逃げ）か、外れて連続の振りの中の 1 本になった。</summary>
    private void Close(Flight flight, Side attacker, Side defender, bool attackerRed, float time)
    {
        var index = attacker.Chain.FindLastIndex(c => MathF.Abs(c.Time - flight.Start) < 1e-4f);
        if (index >= 0)
        {
            attacker.Chain[index] = (attacker.Chain[index].Time, attacker.Chain[index].Direction, !flight.Landed && (flight.Parried || flight.MinGap < _t.NearMissBand)); // 外れた = 受けられた・紙一重でよけられた（遠く外れただけの振りは守りに破られたのではない）
        }

        if (flight.Landed || flight.Parried || flight.MinGap >= _t.NearMissBand)
        {
            return;
        }

        var closeness = Math.Clamp((_t.NearMissBand - MathF.Max(0f, flight.MinGap)) / _t.NearMissBand, 0f, 1f);
        var evade = MathF.Max(flight.EvadeAtMin, flight.BackAtMin);
        var intensity = flight.SpeedAtMin / _t.NearMissSpeedRef * closeness * MathF.Min(1f, evade / _t.EvadeSpeedRef);
        if (intensity < 0.2f)
        {
            return;
        }

        // 主役はよけた側。体が奥へ退く速さが勝てば「間合いの外へ逃げた」、横・上下が勝てば「ぎりぎりのよけ」（測る側のラベル。強さは同じ式）。
        var escaped = flight.BackAtMin > flight.EvadeAtMin;
        var kind = escaped ? HighlightKind.Withdraw : HighlightKind.Evade;
        Add(kind, time, !attackerRed, intensity, $"切っ先 {flight.SpeedAtMin:0.0} m/s が体の {MathF.Max(0f, flight.MinGap) * 100f:0} cm を通過、{(escaped ? "退き" : "よけ")} {evade:0.0} m/s");
        defender.LastDefense = time;
        defender.LastDefenseKind = escaped ? "逃げ" : "よけ";
        _defenses.Add((time, !attackerRed));
    }

    private void CloseChain(Side s, bool red, float time)
    {
        if (s.Chain.Count >= 2)
        {
            var turns = 0;
            for (var i = 1; i < s.Chain.Count; i++)
            {
                var cos = Math.Clamp(Vector3.Dot(s.Chain[i - 1].Direction, s.Chain[i].Direction), -1f, 1f);
                if (MathF.Acos(cos) * 180f / MathF.PI >= _t.ComboTurnDegrees)
                {
                    turns++;
                }
            }

            var swings = s.Chain.Count;
            var variety = turns / (float)(swings - 1);
            Add(HighlightKind.Combo, s.Chain[^1].Time, red, (swings - 1) * (0.5f + (0.5f * variety)), $"{swings} 連（向きを変えた {turns} 回）");
        }

        s.Chain.Clear();
        s.ChainLast = float.NegativeInfinity;
    }

    /// <summary>武器どうしの接触 = 受け。守った側 = 飛んでいる振りが無い（あっても遅い）側。</summary>
    private void Contacts(BoxingGame game, float time)
    {
        foreach (var c in game.RecentContacts)
        {
            if (c.RingOnly || c.Pair is not (ContactPair.MetalMetal or ContactPair.MetalWood or ContactPair.WoodWood or ContactPair.WoodStone) || time < _nextParry)
            {
                continue;
            }

            var attackerRed = AttackerIsRed();
            if (attackerRed is null)
            {
                continue;
            }

            _nextParry = time + _t.ParryCooldown;
            if (float.IsNaN(_firstClash))
            {
                _firstClash = time;
            }

            var attacker = attackerRed.Value ? _red : _blue;
            var defender = attackerRed.Value ? _blue : _red;
            if (attacker.Flight is { } flight)
            {
                flight.Parried = true;
            }

            var speed = attacker.TipVelocity.Length() * attacker.Scale;
            Add(HighlightKind.Parry, time, !attackerRed.Value, Math.Clamp(speed / _t.ParrySpeedRef, 0.25f, 3f), $"{speed:0.0} m/s の振りを受けた");
            defender.LastDefense = time;
            defender.LastDefenseKind = "受け";
            _defenses.Add((time, !attackerRed.Value));
        }
    }

    /// <summary>接触で攻めていた側（飛んでいる振りの切っ先が速い方）。どちらも飛んでいなければ null（つばぜり合いの触れ合い）。</summary>
    private bool? AttackerIsRed()
    {
        var r = _red.Flight is not null ? _red.TipVelocity.Length() * _red.Scale : -1f;
        var b = _blue.Flight is not null ? _blue.TipVelocity.Length() * _blue.Scale : -1f;
        if (r < 0f && b < 0f)
        {
            return null;
        }

        return r >= b;
    }

    private void Hits(BoxingGame game, float time)
    {
        foreach (var hit in HighlightSource.Hits(game))
        {
            var red = ReferenceEquals(hit.Attacker, game.Player);
            var attacker = red ? _red : _blue;
            var victim = red ? _blue : _red;
            if (attacker.Flight is { } landedFlight)
            {
                landedFlight.Landed = true; // 軽い当たりでも、当たった振りは「外れた振り」ではない
            }

            var share = hit.Energy / _t.EnergyRef;
            if (share < _t.MinHitShare)
            {
                continue;
            }

            if (float.IsNaN(_firstHit))
            {
                _firstHit = time;
            }

            var chainIndex = attacker.Chain.Count > 0 ? attacker.Chain.Count - 1 : -1;
            if (chainIndex >= 0)
            {
                attacker.Chain[chainIndex] = (attacker.Chain[chainIndex].Time, attacker.Chain[chainIndex].Direction, false);
            }

            // 打撃の連なり（同じ側の当たりが BurstGap 以内に続く間は 1 つ）の始めで、相打ち・守りなしを数える（連打で水増ししない）
            var burstStart = time - (red ? _lastRedHit : _lastBlueHit) > _t.BurstGap;
            if (red)
            {
                _lastRedHit = time;
            }
            else
            {
                _lastBlueHit = time;
            }

            if (burstStart)
            {
                _hitCount++;

                // 相打ち: 反対側の当たりがすぐ前にあった
                if (_hits.Any(h => h.Red != red && time - h.Time <= _t.TradeWindow))
                {
                    _trades++;
                    Add(HighlightKind.Trade, time, red, MathF.Min(1f, MathF.Sqrt(share)), "相打ち（守らずに打ち合った）");
                }

                // 守りなし: 打たれる前に受け・よけ・逃げが無い
                if (time - victim.LastDefense > _t.UndefendedWindow)
                {
                    _undefendedHits++;
                }
            }

            // 返し: 攻めた側が、直前に受け・よけ・逃げをしていた（打撃の連なりの始めで 1 回）
            if (burstStart && time - attacker.LastDefense <= _t.RiposteWindow)
            {
                Add(HighlightKind.Riposte, time, red, MathF.Sqrt(share), $"{attacker.LastDefenseKind}からの返し");
            }

            // かいくぐった: 連続の振りの 2 本目以降が当たり、前の振りは外れた（受けられた・よけられた）
            if (burstStart && attacker.Chain.Count >= 2 && attacker.Chain.Take(attacker.Chain.Count - 1).Any(c => c.Missed))
            {
                Add(HighlightKind.Breakthrough, time, red, MathF.Sqrt(share), $"{attacker.Chain.Count} 連の途中で守りをかいくぐった");
            }

            _hits.Add((time, red, hit.Energy));
        }
    }

    /// <summary>間合いの出入り・間合いの中の守り・踏み込み。</summary>
    private void Range(float time, float dt)
    {
        var d = Flat(_red.Chest - _blue.Chest);
        var reach = MathF.Max(_red.Reach, _blue.Reach);
        if (reach <= 1e-4f)
        {
            return;
        }

        _rangeSamples.Add(d / reach);
        var inside = _engaged ? d <= _t.DisengageShare * reach : d <= _t.EngageShare * reach;
        if (inside)
        {
            _engagedSeconds += dt;
            _outRun = 0f;
            _inRun += dt;
            _longestIn = MathF.Max(_longestIn, _inRun);
        }
        else
        {
            _outSeconds += dt;
            _inRun = 0f;
            _outRun += dt;
            _longestOut = MathF.Max(_longestOut, _outRun);
        }

        if (inside != _engaged)
        {
            _transitions++;
            if (inside)
            {
                _engagedSince = time;
                _stretchStart = time;
                // 詰めた側（胸と胸の縮みに寄った側）を主役にする。速い方の胸の向かい速さ。
                var chestGap = (_blue.Chest - _red.Chest) with { Y = 0f };
                if (chestGap.LengthSquared() < 1e-8f)
                {
                    _engaged = inside;
                    return;
                }

                var closer = Vector3.Dot(_red.ChestVelocity, _blue.Chest - _red.Chest) >= Vector3.Dot(_blue.ChestVelocity, _red.Chest - _blue.Chest);
                var side = closer ? _red : _blue;
                var speed = MathF.Abs(Vector3.Dot(side.ChestVelocity, Vector3.Normalize(((closer ? _blue : _red).Chest - side.Chest) with { Y = 0f }))) * side.Scale;
                _pendingApproach = (time, closer, MathF.Min(2f, speed / _t.ApproachSpeedRef));
            }
            else
            {
                CloseStretch(time);
            }

            _engaged = inside;
        }
    }

    private (float Time, bool Red, float Speed)? _pendingApproach;

    /// <summary>踏み込みの確定: 間合いに入ってから <see cref="WeaponHighlightTuning.CommitSeconds"/> の間に、詰めた側が振りを打ち出していれば「攻めのための踏み込み」。</summary>
    private void Closing(float time)
    {
        if (_pendingApproach is not { } p || time - p.Time < _t.CommitSeconds)
        {
            return;
        }

        _pendingApproach = null;
        var side = p.Red ? _red : _blue;
        var committed = side.ChainLast >= p.Time && side.ChainLast <= p.Time + _t.CommitSeconds;
        if (committed && p.Speed >= 0.15f)
        {
            Add(HighlightKind.Approach, p.Time, p.Red, p.Speed, $"間合いへ踏み込んで {(side.ChainLast - p.Time):0.0} 秒で振った");
        }

    }

    /// <summary>間合いの中にいた区間を閉じる: 長く中にいて受け・よけが続いたら「間合いの中の守り」。</summary>
    private void CloseStretch(float time)
    {
        if (!_engaged || time - _stretchStart < _t.CloseDefenseSeconds)
        {
            return;
        }

        foreach (var red in new[] { true, false })
        {
            var defenses = _defenses.Count(d => d.Red == red && d.Time >= _stretchStart && d.Time <= time);
            if (defenses >= 2)
            {
                Add(HighlightKind.CloseDefense, time, red, defenses / _t.CloseDefenseRef, $"間合いの中 {time - _stretchStart:0.0} 秒で受け・よけ {defenses} 回");
            }
        }
    }

    private void Add(HighlightKind kind, float time, bool red, float intensity, string note)
        => _events.Add(new Highlight(kind, time, red, MathF.Max(0f, intensity), note));

    private static float StdDev(List<float> x)
    {
        var m = x.Average();
        return MathF.Sqrt(x.Sum(v => (v - m) * (v - m)) / x.Count);
    }
}
