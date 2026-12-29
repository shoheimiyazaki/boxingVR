using System.Numerics;
using MiniRing.Bots;
using MiniRing.Motion;
using MiniRing.Weapons;

namespace MiniRing.Desktop;

/// <summary>既存の意図操作に、武器の型と、流派の蹴り・肘を重ねる。技はどれも意図（弱・強・方向）と状況から選ぶ（docs/INTENT_CONTROL.md「技の選び方」）。</summary>
internal sealed class DesktopFighterControl(WeaponKind? weapon = null, bool karate = false, BotStyle? style = null, bool bladePlan = false,
    WeaponStyle? weaponStyle = null)
{
    /// <summary>この操作に渡された、人が操る側のスタイル（名簿のキャラクターなら教育を重ねた解決済みのもの。倒れた相手への攻めの好みに使う）。</summary>
    internal BotStyle? Style { get; } = style;

    private readonly IntentControl _intent = new();
    private readonly List<string> _moves = [];
    private int _punchesNoted;

    /// <summary>出し始めた攻めの技の名前（拳・蹴り・武器の型とも）を、出した順に。倒れた相手への攻め・銃・拾った物の技は入れない。</summary>
    internal IReadOnlyList<string> StartedMoves => _moves;

    /// <summary>始めた守りを、始めた順に。</summary>
    internal IReadOnlyList<Defense> StartedDefenses => _intent.StartedDefenses;

    private void NotePunches()
    {
        for (; _punchesNoted < _intent.StartedTechniques.Count; _punchesNoted++)
        {
            _moves.Add(_intent.StartedTechniques[_punchesNoted].ToString());
        }
    }
    private readonly MiniRing.Grab.GrabIntent _grab = new(FighterTuning.Default);

    /// <summary>今出している拾った物の技（画面の隅に名前を出す。無ければ null）。</summary>
    public MiniRing.Grab.PropTechnique? PropTechnique => _grab.Current;
    private readonly FrontLegStrike _frontLeg = new();
    private readonly ClawMotion[] _claws = [new(), new()];
    private readonly BladeCutPlayback[] _bladeCuts = [new(), new()];
    private static readonly WeaponSwing SwordLight = SwordTechnique.Basics.First(t => t.Name == "kote").Swing;
    private static readonly WeaponSwing SwordHeavy = SwordTechnique.Basics.First(t => t.Name == "men").Swing;
    private WeaponSwing? _swing;
    private SwordMotion? _form;
    private float _formTime;
    private static readonly FighterTuning Body = FighterTuning.Default;
    private readonly bool _forms = FormSwordsman.HasForms(weapon);
    private FormChoice? _choice;
    private readonly LimbStrikes _limbs = new(style ?? (karate ? BotCatalog.Karate : BotCatalog.Boxer));
    private readonly List<Press> _waiting = []; // 押した順。弱・強それぞれ 1 つまで
    private bool _fistLight, _fistHeavy; // 押しているボタンのうち、拳にした物（蹴り・肘にした押下は入れない）
    private float _time;
    private bool _light, _heavy;
    private readonly GroundTrigger _trigger = new();
    private readonly FirearmIntent _gun = new();
    private bool _kickHeld;

    // 向きで振る・受ける（マウスの操作）と、Space の受け（どの操作でも）。型のある武器だけ。
    private readonly BladeGesture? _blade = FormSwordsman.HasForms(weapon) ? new BladeGesture(weapon!.Value) : null;

    /// <summary>向きの操作の今の姿勢（調べもの・試験用）。</summary>
    internal BladeGesture? Blade => _blade;

    // 武器を握っていれば、その長さ（握っている間は sense の今の長さに置き換わる）と握りで。
    private readonly GroundStrike _ground = new(style ?? (karate ? BotCatalog.Karate : BotCatalog.Boxer),
        weapon is { } kind && !Weapon.IsWorn(kind) ? new GroundTool(1f, FormSwordsman.Handles(kind), FormSwordsman.Handles(kind) ? FormSwordsman.Spacing(kind) : 0f) : GroundTool.Fist,
        0x6a6a, club: Weapon.HandlingOf(weapon) == WeaponKind.WoodenClub);

    /// <summary>倒れた相手を打ち下ろす前の構え（武器を握っていればその構え）。</summary>
    private FighterCommand GuardedBasis(in FighterCommand command, in FighterSense sense)
    {
        if (weapon is not { } kind || !sense.SelfWeapon.Held)
        {
            return command;
        }

        if (FormSwordsman.Handles(kind))
        {
            var held = FormSwordsman.GuardCommand(kind, sense, command.FaceDirection, Body.WalkSpeed, Body.MaxTorsoTwistRadians);
            return command with { Left = held.Left, Right = held.Right, TwistBias = held.TwistBias };
        }

        return command with { Right = WeaponSwing.GuardCommand(sense.ArmReach, Weapon.HandlingOf(kind) == WeaponKind.WoodenClub ? SwingFamily.Chop : SwingFamily.Sword) };
    }

    /// <summary>出している蹴り・肘と待っている押下を捨てる（掴む・銃の間に凍って、後で勝手に続きが出ないように）。</summary>
    private void DropMoves()
    {
        _limbs.Cancel();
        _waiting.Clear();
    }

    private static BladeCutRequest CutAtOpponent(Hand hand, bool sweep, in FighterSense sense)
    {
        var travel = Vector3.Normalize(new Vector3(-hand.LocalSide(), sweep ? 0f : -1f, 0f));
        return new BladeCutRequest(sense.Self.WorldToLocal(sense.OpponentChest), travel, Vector3.Cross(Vector3.UnitZ, travel));
    }

    private HandCommand ReadClaw(Hand hand, bool pressed, bool wasPressed, bool sweep, in FighterSense sense, float dt)
    {
        var slot = (int)hand;
        if (bladePlan && !_claws[slot].Active)
        {
            var playback = _bladeCuts[slot];
            if (pressed && !wasPressed && sense.OpponentAlive)
            {
                playback.TryStart(hand, sense, CutAtOpponent(hand, sweep, sense));
            }

            var guard = ClawStroke.Guard(hand, sense.ArmReach).ToCommand(hand);
            var basis = new FighterCommand(Vector3.Zero, sense.Self.Forward, guard, guard);
            if (playback.TryRead(sense, basis, dt, out var command))
            {
                // 従来の経路にもボタンを離した状態を渡しておく。
                _claws[slot].Read(hand, false, sweep, sense, sense.OpponentChest, dt);
                return command.For(hand);
            }

            pressed &= !wasPressed;
        }

        return _claws[slot].Read(hand, pressed, sweep, sense, sense.OpponentChest, dt);
    }

    private bool TryReadSwordPlan(bool trigger, bool sweep, in FighterSense sense, in FighterCommand command, float dt,
        out FighterCommand planned)
    {
        planned = command;
        var hand = sense.BladeGrip(Hand.Right) is not null ? Hand.Right : Hand.Left;
        var playback = _bladeCuts[(int)hand];
        var other = hand == Hand.Right ? Hand.Left : Hand.Right;
        _bladeCuts[(int)other].Cancel();

        if (sense.BladeGrip(hand) is not { } grip || grip.Kind == WeaponKind.SickleClaw ||
            (!trigger && playback.Plan is null))
        {
            playback.Cancel();
            return false;
        }

        var idle = (_form is null || _formTime >= _form.Duration) && (_swing is null || _time >= _swing.Duration);
        if (trigger && idle && sense.OpponentAlive && playback.TryStart(hand, sense, CutAtOpponent(hand, sweep, sense)))
        {
            _form = null;
            _swing = null;
        }

        return playback.TryRead(sense, BladeGuard(grip.Kind, sense, command), dt, out planned);
    }

    private static FighterCommand BladeGuard(WeaponKind kind, in FighterSense sense, in FighterCommand command)
    {
        var held = FormSwordsman.GuardCommand(kind, sense, command.FaceDirection, Body.WalkSpeed, Body.MaxTorsoTwistRadians);
        return command with { Left = held.Left, Right = held.Right, TwistBias = held.TwistBias };
    }

    /// <summary>
    /// 素手の弱・強: 蹴り・肘の方が合えばそれを出し（<see cref="LimbStrikes"/>。拳の最中なら、拳が終わるのを待つ）、そうでなければ拳として意図操作へ渡す。
    /// 返すのは意図操作へ渡す弱・強の押し具合（蹴り・肘にした押下は、離すまで拳にしない）。回避の間の打ち返しと、マウスの操作はいつも拳。
    /// </summary>
    private (bool Light, bool Heavy) Fists(in FighterIntent input, in FighterSense sense, bool light, bool heavy)
    {
        _fistLight &= input.Light;
        _fistHeavy &= input.Heavy;
        if (input.Evade || input.Lean is not null || !sense.OpponentAlive || _intent.Countering)
        {
            // 回避の間と直後の返しは、いつも拳（回避の表の返し）。マウスの操作の左右のボタンも、いつも左右の拳。
            _fistLight |= light;
            _fistHeavy |= heavy;
            _waiting.Clear();
        }

        while (!_limbs.Busy && _waiting.Count > 0)
        {
            var press = _waiting[0];
            var fist = _intent.Weigh(sense, press.Way, press.Heavy).Score;
            if (_limbs.Choose(sense, press.Way, press.Heavy, fist, _intent.Memory) is not { } strike)
            {
                // もう離していれば、この歩だけ押した短押しになる。待っている間に方向が変わっても、押した時の方向で打つ。
                if (press.Heavy) { (_fistHeavy, _intent.HeavyWay) = (true, press.Way); } else { (_fistLight, _intent.LightWay) = (true, press.Way); }
            }
            else if (_intent.Striking || _fistLight || _fistHeavy)
            {
                break; // 出ていく途中の拳（この歩で始める拳も）が終わるのを待つ
            }
            else
            {
                _moves.Add(_limbs.Start(strike, sense, _intent.Memory));
            }

            _waiting.RemoveAt(0);
        }

        return (_fistLight, _fistHeavy);
    }

    public FighterCommand Read(FighterIntent input, in FighterSense sense, float dt, bool kickPressed = false, bool sweep = false)
    {
        if (sense.SelfLeftHanded && sense.SelfFirearm is null)
        {
            // 左手で武器を受けた: ボットと同じく左右を鏡に写して操作し、指令を写し戻す（LeftHanded）。押した方向も写すので、画面の右は右のまま。
            static Vector2 Flip(Vector2 v) => v with { X = -v.X };
            var mirrored = input with
            {
                Direction = Flip(input.Direction), World = input.World is { } at ? Flip(at) : null, Lean = input.Lean is { } lean ? Flip(lean) : null,
            };
            return LeftHanded.Command(Read(mirrored, LeftHanded.Sense(sense), dt, kickPressed, sweep));
        }

        if (sense.SelfFirearm is { } gun)
        {
            // 銃を握っている間: 強 = 撃つ、弱 = 狙う、掴む = 込める（両手がふさがっているので拾わない）。
            DropMoves();
            _intent.Input = input with { Light = false, Heavy = false, Grab = false, Lean = null };
            (_light, _heavy) = (input.Light, input.Heavy);
            return _gun.Read(input, sense, gun, _intent.Read(sense, dt), dt);
        }

        // 掴む・拾う・拾った物で振る・投げる（掴みの段 G）。当てはまらなければ普段の操作。
        var walk = input.World is { } w ? new Vector3(w.X, 0f, w.Y) : Vector3.Zero;
        if (_grab.Read(input, sense, walk, dt) is { } grabbed)
        {
            DropMoves();
            (_light, _heavy) = (input.Light, input.Heavy);
            return grabbed;
        }

        if (sense.SelfBuild?.FourLegged == true)
        {
            _intent.Input = input with { Light = false, Heavy = false, Lean = null };
            var motion = _intent.Read(sense, dt) with
            {
                Left = ReadClaw(Hand.Left, input.Light, _light, sweep, sense, dt),
                Right = ReadClaw(Hand.Right, input.Heavy, _heavy, sweep, sense, dt),
            };
            (_light, _heavy) = (input.Light, input.Heavy);
            return _frontLeg.Read(motion, sense, kickPressed, sweep, dt);
        }

        var light = input.Light && !_light;
        var heavy = input.Heavy && !_heavy;
        (_light, _heavy) = (input.Light, input.Heavy);
        // マウスの操作では左右のボタンが左右の手なので、空手の蹴りは専用のキー（F）。
        var kickNow = karate && input.Lean is not null && kickPressed && !_kickHeld;
        _kickHeld = kickPressed;
        // 倒れた相手を攻める場面では、意図操作へ弱・強を渡さない（普通の技を始めて、立ち上がった時に突然続きが出ないように）。
        var ground = GroundStrike.Applies(sense);
        Remember(input, sense, light, heavy, dt);
        var fists = !sense.SelfWeapon.Held && !ground;
        if (input.Evade || !fists) { _limbs.Cancel(); }
        var (lightDown, heavyDown) = fists ? Fists(input, sense, light, heavy) : (false, false);
        if (kickNow && fists && !input.Evade && !_limbs.Busy) { _moves.Add(_limbs.Start(_limbs.FrontKick, sense, _intent.Memory)); }
        _intent.Input = GroundTrigger.ForIntent(input with { Light = lightDown, Heavy = heavyDown, Lean = sense.SelfWeapon.Held ? null : input.Lean }, ground);
        var command = _intent.Read(sense, dt);
        NotePunches();

        // レフェリーなしで相手が倒れている間は、弱で振り下ろし、強で素手なら踏み下ろし、武器を握っていれば突き下ろす。
        // 押している間は溜め、離して打つ。移動は今のまま（相手の横へ回るのはプレイヤーの操作）。
        var call = _trigger.Update(ground, input.Light, input.Heavy, dt, sense.SelfWeapon.Held ? GroundCall.Thrust : GroundCall.Stomp, out var load);
        if (ground)
        {
            _form = null;
            _swing = null;
            _waiting.Clear();
            _bladeCuts[(int)Hand.Left].Cancel();
            _bladeCuts[(int)Hand.Right].Cancel();
            _blade?.Adopt(FormSwordsman.Guard(weapon!.Value));
            var basis = GuardedBasis(command, sense);
            return _ground.Read(sense, basis, dt, call, load, steer: false);
        }

        _ground.Cancel();

        if (bladePlan && TryReadSwordPlan(heavy && !input.Evade, sweep, sense, command, dt, out var planned))
        {
            _waiting.Clear(); // 計画の斬りに使った押下から、続けて型を出さない
            return planned;
        }

        if (_blade is { } blade && sense.SelfWeapon.Held && (input.Lean is not null || input.Evade))
        {
            // 向きの操作（強のボタン = 振る、弱 = 受ける）と、Space の受け。Space は出しかけの技を捨てて受け、方向を足せば頭と足でも外す。
            _form = null;
            _swing = null;
            _waiting.Clear();
            return blade.Read(sense, command, input.Heavy && !input.Evade, input.Light || input.Evade, input.Evade ? Vector2.Zero : input.Lean ?? Vector2.Zero, dt);
        }

        if (_forms && sense.SelfWeapon.Held)
        {
            // 型のある武器: 弱・強・方向・間合いから、その武器の型を選ぶ（FormChoice。ボットと同じ型・同じ ToCommand）。両手の構えから型を目標の経路として出す。
            var kind = weapon!.Value;
            if (_form is { } running && _formTime >= running.Duration)
            {
                _form = null;
            }

            // 次の型は、構えへ戻りきってから。戻りの途中からつなぐと手数だけ増え、当たる割合が下がった（docs/INTENT_CONTROL.md「技の種類の測定」）。
            _choice ??= new FormChoice(kind, sense.ArmReach, weaponStyle ?? WeaponCatalog.Textbook(kind)); // 初めの歩で作る（押した瞬間に待たせない）
            if (_form is null && _waiting.Count > 0)
            {
                var press = _waiting[^1]; // 型は長いので、最後に押した物だけ
                var gap = Vector3.Distance(sense.OpponentChest with { Y = 0f }, sense.Self.Origin with { Y = 0f });
                if (_choice.Pick(gap, press.Way, press.Heavy, _intent.Memory) is { } picked)
                {
                    _intent.Memory.Note(picked.Name);
                    _form = picked.Motion;
                    _formTime = 0f;
                    _moves.Add(picked.Name);
                }

                _waiting.Clear();
            }

            if (_form is not { } form)
            {
                // 構え（受けの後は、受けた姿勢から構えへ戻る）: 手の目標と胴のひねりだけで、歩き・頭の動きは意図操作のまま。
                return _blade!.Read(sense, command, attack: false, guard: false, Vector2.Zero, dt);
            }

            var held = FormSwordsman.Command(form, _formTime, sense, command.FaceDirection, Body.WalkSpeed, Body.MaxTorsoTwistRadians, command.MoveWorld);
            _blade!.Adopt(form.Sample(_formTime));
            _formTime += dt * SwordStance.Rate;
            return command with
            {
                Left = held.Left,
                Right = held.Right,
                HeadOffset = held.HeadOffset,
                TwistBias = held.TwistBias,
                MoveWorld = held.MoveWorld.LengthSquared() > 1f ? Vector3.Normalize(held.MoveWorld) : held.MoveWorld,
                RightLeg = held.RightLeg,
            };
        }

        _form = null;
        if (weapon.HasValue && sense.SelfWeapon.Held)
        {
            // 型の無い武器（拾った物の握りなど）は、1 本の振り。
            if (_swing is { } previous && _time >= previous.Duration)
            {
                _swing = null;
            }
            if (_swing is null && (light || heavy))
            {
                _swing = heavy ? SwordHeavy : SwordLight;
                _time = 0f;
                _moves.Add(heavy ? "men" : "kote");
            }

            if (_swing is { } swing)
            {
                var (hand, twist, step) = swing.At(_time, sense.ArmReach);
                _time += dt;
                var move = command.MoveWorld + command.FaceDirection * step;
                return command with
                {
                    Right = hand,
                    TwistBias = twist,
                    MoveWorld = move.LengthSquared() > 1f ? Vector3.Normalize(move) : move,
                };
            }
            return command with { Right = WeaponSwing.GuardCommand(sense.ArmReach, SwingFamily.Sword) };
        }

        _swing = null;
        return _limbs.Active ? _limbs.Read(command, sense, dt) : command;
    }

    /// <summary>
    /// 技の最中に押された弱・強を 1 つずつ覚えておき、終わったら出す（武器の型と蹴り・肘。拳どうしは <see cref="IntentControl"/> の先行入力）。
    /// 古くなった押下と、回避を押したときに待っていた物は捨てる。
    /// </summary>
    private void Remember(in FighterIntent input, in FighterSense sense, bool light, bool heavy, float dt)
    {
        for (var i = _waiting.Count - 1; i >= 0; i--)
        {
            var old = _waiting[i];
            if (input.Evade || old.Age > Timing.BufferSeconds) { _waiting.RemoveAt(i); }
            else { _waiting[i] = old with { Age = old.Age + dt }; }
        }

        if (input.Evade) { return; }
        var way = IntentControl.WayOf(input, sense);
        if (light) { Wait(new Press(false, way, 0f)); }
        if (heavy) { Wait(new Press(true, way, 0f)); }
    }

    /// <summary>弱・強それぞれ新しい 1 つだけを、押した順に待たせる。</summary>
    private void Wait(in Press press)
    {
        var heavy = press.Heavy;
        _waiting.RemoveAll(p => p.Heavy == heavy);
        _waiting.Add(press);
    }

    private static readonly IntentTuning Timing = new();

    private readonly record struct Press(bool Heavy, Vector2 Way, float Age);
}
