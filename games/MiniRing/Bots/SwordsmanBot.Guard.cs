using System.Numerics;
using MiniRing.Motion;

namespace MiniRing.Bots;

/// <summary>守り: 相手の型と武器の線を読み、受ける・受け流す・足と頭で外すを選んで続ける。</summary>
public sealed partial class SwordsmanBot
{
    /// <summary>相手の刃を 1 歩見る（技の最中も見続ける）。</summary>
    private void WatchForm(in FighterSense sense, float dt)
    {
        if (!_defense.KnowForms || sense.OpponentBlade is not { Present: true, Kind: { } kind } || !FormSwordsman.HasForms(kind))
        {
            _reader?.Reset();
            return;
        }

        if (_reader is null || _reader.Weapon != kind)
        {
            _reader = new FormReader(kind);
        }

        var line = _lines.First(l => l.Length > 1e-4f);
        var origin = FormForecast.OriginOf(sense);
        var toSelf = (sense.Self.Origin - origin) with { Y = 0f };
        if (toSelf.LengthSquared() > 1e-8f)
        {
            _reader.See(line, origin, Vector3.Normalize(toSelf), sense.OpponentArmReach > 0f ? sense.OpponentArmReach : sense.ArmReach, dt);
        }
    }

    /// <summary>来る打ちの読み: 相手の型が分かっていればその続きから、分からなければ今の動きから。</summary>
    private WeaponThreat? ReadThreat(in FighterSense sense) =>
        (FormOracle is { } oracle ? oracle() : _reader?.Cue) is { } cue && _lines.FirstOrDefault(l => l.Length > 1e-4f) is { Length: > 1e-4f } line
            ? WeaponDefense.ReadForm(sense, line, cue, _defense, FormHorizon)
            : WeaponDefense.Read(sense, _lines, _defense);

    /// <summary>
    /// 武器を選ばない守り（<see cref="WeaponDefense"/>）の 1 歩: 相手の武器の線（と拳）を読み、当たりそうなら <see cref="SwordDefense.Mode"/> に従って
    /// 受け流す・足と頭で外す。読めている間は毎歩、構えと足を読み直す（来る線を追う）。読めなくなっても <see cref="SwordDefense.HoldTime"/> 秒は続ける。
    /// 守っていなければ null。
    /// </summary>
    private FighterCommand? Guard(in FighterSense sense, Vector3 face)
    {
        var lines = _lines;
        var read = ReadThreat(sense);
        if (ProbeReads)
        {
            LastRead = read is not null;
            LastGuess = WeaponDefense.ReadGuess(sense, lines, _defense, _walkSpeed);
            LastInside = WeaponDefense.ProbeInside(sense, lines, _defense);
        }

        // 見込みの守り: 脳が決めた（guess(action, on)）なら、使うときはいちばん早い見込みの打ちを守る（出る時間との比べは脳がした）。決めていなければ教育の値。
        var useGuess = _guessNow ?? _defense.Guess;
        var guessed = read is null && useGuess ? (_guessNow is true ? WeaponDefense.ReadGuess(sense, lines, _defense, _walkSpeed).Earliest : WeaponDefense.Guess(sense, lines, _defense, _walkSpeed)) : null;
        Guessing = guessed is not null;
        if ((read ?? guessed) is { } threat)
        {
            // 返しの間合いを詰める途中でも、新しい脅威が来たらその計画を取り消す。
            if (_counterPlanned)
            {
                _counterPlanned = false;
                _plan = null;
                _attacking = false;
            }
            var parry = _defense.Mode is DefenseMode.Parry or DefenseMode.ParryAndStep;
            var step = _defense.Mode is DefenseMode.Step or DefenseMode.ParryAndStep;
            var fresh = !Defending;
            // 受け流しの構えは、1 つの打ちに 1 度だけ決めて続ける（毎歩決め直すと刀の向きが揺れ、回る途中で自分を斬る）。
            // 別の打ち（別の武器・拳、来る向きが 60° 以上変わった）が来たら決め直す。
            var direction = threat.Velocity.LengthSquared() > 1e-10f ? Vector3.Normalize(threat.Velocity) : _threatDirection;
            var hiltMoved = Vector3.Distance(threat.Line.Hilt, _threatHilt) > 0.5f * sense.ArmReach;
            var turned = Vector3.Dot(direction, _threatDirection) < 0.5f;
            var newBlow = fresh || hiltMoved || turned;
            var fist = threat.Line.Length < 1e-4f;
            // 自分の方が遠くまで届く（間合いを保つ、Outreaches）間は、相手の遠間の外へ出る向きも外し方に数える。
            // 受けるか（Exposure）と実際の足の運びは同じ足の運びで読む（一つの現象に一つのモデル）。
            _keepAway = _hitAndAway is null && Outreaches(sense) ? HoldTheirs : 0f;
            var footwork = step ? WeaponDefense.BestStep(sense, lines, _defense, _walkSpeed, face, _keepAway, threat) : (Move: Vector3.Zero, Head: Vector3.Zero);
            // 足と頭だけで届く範囲の外へ出られるなら、刃を出さない（BlockWhenExposed）。打ちの途中でも毎歩読み直す: 打ち始めには外せた打ちも、
            // 相手が踏み込む・振りが伸びると外し切れなくなる。そうなった歩で刃を出す（受けない決めを打ちの終わりまで持ち越さない）。
            var exposed = !_defense.BlockWhenExposed || !step || WeaponDefense.Exposure(sense, threat, _defense.BlockMargin > 0f ? _defense with { Margin = _defense.Margin + _defense.BlockMargin } : _defense, footwork.Move, footwork.Head, _walkSpeed) > 0f;
            // 今 BlockWhenExposed を使うのは刀（Cover・Adaptive なし）だけ。盾（Cover）と組むと受けない時も左手の差し入れで _block が非 null になり、
            // Adaptive と組むと実際の足は StepShare で縮むのに Exposure は縮めない足で測る。どちらかと組む前にここを直す（docs/WEAPON_DEFENSE.md §19）。
            // 届かない（MakeParry が null）間は毎歩受けの形を探し直す（外し切れない短い間だけ）。
            var cornered = !newBlow && parry && _block is null && _defense.BlockWhenExposed && step && exposed;
            if (newBlow || cornered)
            {
                _parryThreat = threat;
                _blowTime = _time;
                // 折れて短くなった刀は、残った長さで受ける。
                var blade = MathF.Max(0.1f, _bladeLength - (_lost / MathF.Max(1e-3f, sense.ArmReach)));
                // 二刀流: まず左手の短い刀で受ける（右手の刀は構えたまま、すぐ返せる）。左で遮れなければ、右の刀で受ける。
                _block = parry && exposed ? MakeOffParry(sense, threat, null) : null;
                _offBlock = _block is not null;
                OffBlocks += _offBlock ? 1 : 0;
                _block ??= parry && exposed ? MakeParry(sense, threat, blade, _guardNow.Blade, null) : null;
                if (!_offBlock && _block is { } parried && _guardNow.LeftFacing != default)
                {
                    _block = parried with { Left = _guardNow.Left, LeftFacing = _guardNow.LeftFacing, LeftEdge = _guardNow.LeftEdge }; // 左手は盾の位置（剣の握りの後ろではない）
                }

                // 空いた手の物（盾・グローブ）を、来る線が通る所へ差し入れる。受けの構えは、右手の剣の受け（あれば）に左手の目標を足したもの。
                var covering = _defense.Cover && OffhandRadius > 0f;
                if (covering)
                {
                    var basis = _block ?? _guardNow;
                    _block = basis with { Left = WeaponDefense.Cover(sense, threat, basis.Left, basis.LeftFacing, OffhandRadius) };
                }

                var attempted = _block is not null;
                if (cornered)
                {
                    BlockChange = attempted ? "外し切れなくなった・受けた" : BlockChange;
                }
                else if (!fresh)
                {
                    var why = (hiltMoved ? "握りが動いた" : "向きが変わった") + (fist != _threatFist ? "（刃↔拳）" : fist ? "（拳）" : string.Empty);
                    BlockChange = why + "・" + (attempted ? "受け直した" : exposed ? "届かないので解いた" : "外せるので解いた");
                }

                _counter = attempted && _defense.Counter && !Passive;
                Blocks += attempted ? 1 : 0;
                if (newBlow)
                {
                    _readStart = _time;
                    _threatFist = fist;
                    _threatDirection = direction;
                    _evadedThisBlow = false;
                }
            }

            // 置き直し（Track）: 受けを決めた後も、今の読みと今の刀の位置から置き所を直す。ふさげないと読んだ歩は、前の命令を続ける。
            if (_defense.Track && !newBlow && parry && exposed && _block is { } held && !_defense.Adaptive)
            {
                var blade = MathF.Max(0.1f, _bladeLength - (_lost / MathF.Max(1e-3f, sense.ArmReach)));
                if (_offBlock)
                {
                    if (MakeOffParry(sense, threat, held) is { } left)
                    {
                        _parryThreat = threat;
                        _block = left;
                        Tracked++;
                    }
                }
                else if (MakeParry(sense, threat, blade, held.Blade, null, held) is { } again)
                {
                    _parryThreat = threat;
                    _block = _guardNow.LeftFacing != default ? again with { Left = held.Left, LeftFacing = held.LeftFacing, LeftEdge = held.LeftEdge } : again;
                    Tracked++;
                }
            }

            if (_defense.Adaptive && parry && _block is not null && !_offBlock)
            {
                // 迎える線は打ち始めに固定し、負荷の連続量だけ追う。刀の向きの符号は前の受けを基準にして揺れ返しを避ける。
                var blade = MathF.Max(0.1f, _bladeLength - (_lost / MathF.Max(1e-3f, sense.ArmReach)));
                var adapted = MakeParry(sense, _parryThreat, blade, _block?.Blade ?? _guardNow.Blade, WeaponDefense.Response(sense, threat, _defense)) ?? _block!.Value;
                if (_guardNow.LeftFacing != default)
                {
                    adapted = adapted with { Left = _guardNow.Left, LeftFacing = _guardNow.LeftFacing, LeftEdge = _guardNow.LeftEdge };
                }

                if (_defense.Cover && OffhandRadius > 0f)
                {
                    adapted = adapted with { Left = WeaponDefense.Cover(sense, threat, adapted.Left, adapted.LeftFacing, OffhandRadius) };
                }
                _block = adapted;
            }

            // 受けの接触が相手の刃を流している間は、受けを解く前に返しへ移る（SwordDefense.CounterOverlap）。
            if (_counter && _block is not null)
            {
                MaxSlide = MathF.Max(MaxSlide, WeaponDefense.SlideShare(sense, _defense));
            }

            if (_counter && _block is not null && _defense.CounterOverlap > 0f && WeaponDefense.SlideShare(sense, _defense) is var slide and > 0f &&
                WeaponDefense.CounterOpening(sense, _defense, _defense.CounterOverlap * slide))
            {
                _defendUntil = _time;
                _block = null;
                _evade = _head = Vector3.Zero;
                Overlaps++;
                BlockChange = "返しへ（流しの重なり）";
                return null;
            }

            _threatHilt = threat.Line.Hilt;
            (_evade, _head) = footwork;
            if (_block is not null && _defense.BlockStay > 0f)
            {
                _evade *= 1f - _defense.BlockStay;
                _head *= 1f - _defense.BlockStay;
            }

            if (_defense.Adaptive && parry && step)
            {
                // 残り時間が短い・届く範囲へ深く入る・負荷が大きいほど、足と頭へ寄せる。
                var share = WeaponDefense.Response(sense, threat, _defense).StepShare;
                _evade *= share;
                _head *= share;
            }
            if (!_evadedThisBlow && (_evade != Vector3.Zero || _head != Vector3.Zero))
            {
                Evasions++;
                _evadedThisBlow = true;
            }

            _counter |= _defense.CounterEvaded && _evadedThisBlow && _defense.Counter && !Passive;

            Plan = new GuardPlan(_time, _blowTime, _evade, _head, sense.Self.Rotate(_head * sense.ArmReach), exposed, _block is not null, threat, _walkSpeed);
            _defendUntil = _time + _defense.HoldTime;
        }
        else if ((_defense.Adaptive || _defense.CounterRelease) && _counter)
        {
            // ただ時間が過ぎたから返すのではなく、刃の向きと動きが体の線から外れたことを確かめる。
            if (WeaponDefense.CounterOpening(sense, _defense))
            {
                _defendUntil = _time;
                _block = null;
                _evade = _head = Vector3.Zero;
                BlockChange = "返しへ（開いた）";
            }
            else if (_defense.Adaptive && !Defending)
            {
                _counter = false;
            }
        }

        if (!Defending)
        {
            return null;
        }

        var guarded = MotionImitation.ToCommand((_block ?? _guardNow) with { Head = _guardNow.Head + _head }, sense, face, 0f, _walkSpeed, _maxTwist, _evade);
        // 相手の遠間の内で受けながら、外し方が下がる向きなら、歩いて下がらず脚のバネを放って一気に下がる（踏み込みの逆。詰めてくる拳の相手は
        // 歩く速さが同じで、歩いて下がるだけでは離れない）。バネが縮め直されるまでの弱さは体（足の運びと筋肉の仕事）から出る。
        var gap = (sense.OpponentChest - sense.Self.Origin) with { Y = 0f };
        if (_defense.Hop > 0f && PlanIsCurrent && Plan is { } plan && plan.Threat.Time <= _defense.Hop && Vector3.Dot(_evade, face) < -0.1f)
        {
            Hops++;
            return guarded with { Step = AwayFrom(sense, Vector3.Normalize(_evade), face) };
        }

        if (_defense.Room && _evade != Vector3.Zero)
        {
            guarded = guarded with { MoveWorld = Footing(sense, guarded.MoveWorld, face, sense.ArmReach) };
        }

        return _keepAway > 0f && gap.Length() < _keepAway && Vector3.Dot(_evade, face) < 0f
            ? guarded with { Step = Vector3.Normalize(_evade), MoveWorld = _defense.StepWalks ? guarded.MoveWorld : Vector3.Zero }
            : guarded;
    }

    /// <summary>今の受けが左手の 2 本目の武器か（二刀流）。</summary>
    private bool _offBlock;

    /// <summary>左手の 2 本目の武器で受けに入った回数（測る用）。</summary>
    public int OffBlocks { get; private set; }

    /// <summary>
    /// 左手の 2 本目の武器で受ける構え（二刀流）。右手の刀と同じ、道の途中で迎える受け（<see cref="WeaponDefense.InterceptParry"/>）を左の肩から届く範囲で解き、右手は構えのまま残す。
    /// 2 本目を握っていない・遮れないなら null。
    /// </summary>
    private MotionFrame? MakeOffParry(in FighterSense sense, in WeaponThreat threat, MotionFrame? held)
    {
        if (!_defense.OffParry || sense.SelfOffWeapon is not { Held: true } off || off.Blade == default || _guardNow.LeftEdge == default)
        {
            return null;
        }

        var reach = MathF.Max(1e-3f, sense.ArmReach);
        var basis = held ?? _guardNow;
        var last = new MotionFrame(basis.Left, basis.Left, basis.LeftFacing, basis.LeftEdge, Vector3.Zero, 0f, Vector3.Zero);
        return WeaponDefense.InterceptParry(sense, threat, _defense, last, sense.Self.WorldToLocal(off.Grip) / reach, Vector3.Normalize(sense.Self.InverseRotate(off.Blade)),
            MathF.Max(0.1f, off.Reach / reach), 0f, offHandWith: _guardNow.Right) is { } left
            ? _guardNow with { Left = left.Right, LeftFacing = left.Blade, LeftEdge = left.Edge }
            : null;
    }

    /// <summary>
    /// 受けの目標の構え。<see cref="SwordDefense.Reach"/> なら、理想の受けを残り時間のうちに手が届く範囲へ置き直し（<see cref="WeaponDefense.ReachableParry"/>）、
    /// 遮れないなら null（受けずに、足と頭だけで外す）。今の手の位置は、握っている武器の実際の握り（<see cref="WeaponSense.Grip"/>）から。
    /// </summary>
    /// <remarks><c>held</c> は、置き直し（<see cref="SwordDefense.Track"/>）なら直前の命令: ここからの動きを惜しみ、残り時間は今の読みのまま、刀の向きは実際の刀から回す。</remarks>
    private MotionFrame? MakeParry(in FighterSense sense, in WeaponThreat threat, float blade, Vector3 currentBlade, WeaponDefense.ParryResponse? response, MotionFrame? held = null)
    {
        var from = sense.SelfWeapon.Held && sense.SelfWeapon.Grip != default ? sense.Self.WorldToLocal(sense.SelfWeapon.Grip) / sense.ArmReach : _guardNow.Right; // 握っていなければ構えの手から（前の受けの手ではない）
        if (_defense.Reach && _defense.Meet > 0f)
        {
            // 道の途中で迎える受けは理想の受けを使わないので、その重い解（1 回 約 0.5 ms）より先に返す。
            var now = sense.SelfWeapon.Held && sense.SelfWeapon.Blade != default ? Vector3.Normalize(sense.Self.InverseRotate(sense.SelfWeapon.Blade)) : currentBlade;
            return WeaponDefense.InterceptParry(sense, threat, _defense, held ?? _guardNow, from, now, blade, _spacing, RearLength ?? float.NaN);
        }

        var ideal = WeaponDefense.Parry(sense, threat, _defense, blade, _spacing, currentBlade, _guardNow.Right, RearLength ?? float.NaN, response);
        if (!_defense.Reach)
        {
            return ideal;
        }

        if (held is { } last)
        {
            var actual = sense.SelfWeapon.Held && sense.SelfWeapon.Blade != default ? Vector3.Normalize(sense.Self.InverseRotate(sense.SelfWeapon.Blade)) : currentBlade;
            return Lifted(WeaponDefense.ReachableParry(sense, threat, _defense, ideal, from, actual, last, blade, _spacing, RearLength ?? float.NaN), threat);
        }

        return Lifted(WeaponDefense.ReachableParry(sense, threat, _defense, ideal, from, currentBlade, _guardNow, blade, _spacing, RearLength ?? float.NaN, _time - _blowTime), threat);
    }

    /// <summary>
    /// 降る刃を上へ弾く（<see cref="SwordDefense.Lift"/>）: 受けの両手の目標を、来る刃の下向きの割合 × <see cref="SwordDefense.Lift"/> だけ上へずらす（刃の向きは変えない）。
    /// 手が受けの点へ着いて止まるのでなく、上へ動いたまま来る刃に当たる（当たって押し返す速さ）。
    /// </summary>
    private MotionFrame? Lifted(MotionFrame? frame, in WeaponThreat threat)
    {
        if (frame is not { } parry || _defense.Lift <= 0f || threat.Velocity.LengthSquared() < 1e-10f)
        {
            return frame;
        }

        var down = MathF.Max(0f, -Vector3.Normalize(threat.Velocity).Y);
        var shift = new Vector3(0f, _defense.Lift * down, 0f);
        return parry with { Right = parry.Right + shift, Left = parry.Left + shift };
    }

    /// <summary>
    /// 相手の剣先が、この先 <see cref="SwordDefense.Horizon"/> 秒のうちに自分の体の線（頭から腰）へ <see cref="SwordDefense.Margin"/> より
    /// 近づくと読めたら、初めてそこまで近づく所（ワールド。受けるのはそこ: 体へ届く前）と剣先の速度を返す。剣先は今の速度のまま進むとして読む。
    /// </summary>
    private (Vector3 Point, Vector3 Velocity)? Threat(in FighterSense sense)
    {
        var reach = sense.ArmReach;
        var shoulder = sense.OpponentBody.Pelvis == default ? sense.OpponentChest : (sense.OpponentBody.LeftShoulder + sense.OpponentBody.RightShoulder) * 0.5f;
        var blade = sense.OpponentBlade;
        if (blade.Present && Incoming(sense, blade.Tip, blade.TipVelocity, shoulder, _opponentReach * reach) is { } cut)
        {
            return cut;
        }

        // 相手の拳も同じに読む（拳の届く長さは腕の長さ。相手の胴の動きは差し引いて、拳を出した動きだけを見る）。
        if (_defense.WatchFists)
        {
            foreach (var fist in new[] { sense.OpponentLeft, sense.OpponentRight })
            {
                if (fist.Position != default && Incoming(sense, fist.Position, fist.Velocity - sense.OpponentVelocity, shoulder, WeaponDefense.ShoulderReach * reach) is { } punch)
                {
                    return punch;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// <paramref name="tip"/>（剣先や拳）が速度 <paramref name="velocity"/> のまま進むとして、相手の肩から <paramref name="limit"/> の内で、
    /// 自分の体の線（頭から腰）へ <see cref="SwordDefense.Margin"/> より近づく初めての所。
    /// </summary>
    private (Vector3 Point, Vector3 Velocity)? Incoming(in FighterSense sense, Vector3 tip, Vector3 velocity, Vector3 shoulder, float limit)
    {
        var reach = sense.ArmReach;
        if (velocity.Length() < _defense.ThreatSpeed * reach)
        {
            return null;
        }

        var top = sense.SelfHead == default ? sense.Self.Origin + new Vector3(0f, 0.4f * reach, 0f) : sense.SelfHead;
        var bottom = sense.Self.Origin - new Vector3(0f, 1.2f * reach, 0f);
        // 近づいてくる（体の線へ向かう）ときだけ。
        if (Vector3.Dot(velocity, ClosestOnSegment(tip, top, bottom) - tip) <= 0f)
        {
            return null;
        }

        for (var k = 0; k <= 12; k++)
        {
            var p = tip + (velocity * (_defense.Horizon * k / 12f));
            if (Vector3.Distance(p, shoulder) > limit)
            {
                break;
            }

            if (Vector3.Distance(p, ClosestOnSegment(p, top, bottom)) < _defense.Margin * reach)
            {
                return (p, velocity);
            }
        }

        return null;
    }

    private void StartDefense(in FighterSense sense, Vector3 face, (Vector3 Point, Vector3 Velocity) threat)
    {
        var reach = sense.ArmReach;
        _defendUntil = _time + _defense.HoldTime;
        if (_random.NextDouble() < _defense.BlockShare)
        {
            // 受け: 剣先の通り道（読んだ所を、少し自分の側へ寄せた所）へ、剣を剣先の動きに直角に横たえる。刃（鎬）を剣先の来る向きへ。
            var local = sense.Self.WorldToLocal(threat.Point) / reach;
            var v = sense.Self.InverseRotate(threat.Velocity);
            v = v.LengthSquared() > 1e-8f ? Vector3.Normalize(v) : -Vector3.UnitZ;
            var axis = Vector3.Cross(v, Vector3.UnitZ);
            if (axis.LengthSquared() < 1e-4f)
            {
                axis = Vector3.Cross(v, Vector3.UnitY); // 真っすぐ来る突き: 剣を横に寝かせて上から押さえる
            }

            axis = Vector3.Normalize(axis);
            axis = axis.Y < -0.2f || (MathF.Abs(axis.Y) <= 0.2f && axis.X < 0f) ? -axis : axis; // 剣先を上か左へ
            var meet = Vector3.Lerp(new Vector3(0f, -0.2f, 0.3f), local, 0.8f) + new Vector3(0f, 0f, 0.15f);
            var right = meet - (axis * (0.5f * _bladeLength));
            _block = SwordForms.Block(right, axis, -v, _spacing);
            Blocks++;
            _counter = _defense.Counter;
        }
        else
        {
            // 外し: 下がりながら、剣先が横へ進む向きの逆（剣先が通り過ぎた側）へ寄る。進む向きへ寄ると刃の通り道に残る。
            _block = null;
            var lateral = threat.Velocity - (Vector3.Dot(threat.Velocity, face) * face);
            lateral.Y = 0f;
            var side = lateral.LengthSquared() > 1e-6f ? -Vector3.Normalize(lateral) * 0.5f : Vector3.Zero;
            _evade = -face + side;
            Evasions++;
        }
    }

    private static Vector3 ClosestOnSegment(Vector3 p, Vector3 a, Vector3 b)
    {
        var ab = b - a;
        var t = ab.LengthSquared() > 1e-12f ? Math.Clamp(Vector3.Dot(p - a, ab) / ab.LengthSquared(), 0f, 1f) : 0f;
        return a + (ab * t);
    }
}
