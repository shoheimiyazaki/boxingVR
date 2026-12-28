using System.Numerics;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Desktop;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>マウスの操作（2026-12-28、<c>run-mouse.cmd</c>）: 座標の積み方・上半身の補助・向きの振りと受け・真後ろの視点。</summary>
[TestClass]
[TestCategory("slow")]
public class MouseControlTests
{
    private const float Dt = 1f / 240f;

    [TestMethod]
    public void WeaponAim_StartsAtThePress_AndIsUpWhenTheMouseMovesUp()
    {
        var stance = new MouseStance();
        Assert.AreEqual(Vector2.Zero, stance.Update(new Vector2(80f, 40f), armed: true, attack: false, guard: false, Dt), "nothing is held");
        _ = stance.Update(Vector2.Zero, true, attack: true, guard: false, Dt);
        var aim = Vector2.Zero;
        for (var i = 0; i < 10; i++) { aim = stance.Update(new Vector2(0f, -20f), true, true, false, Dt); }
        Assert.AreEqual(1f, aim.Y, 1e-3f, "screen up is up, limited to the edge");
        Assert.AreEqual(0f, stance.Update(Vector2.Zero, true, attack: false, guard: true, Dt).Length(), "another button starts over");
    }

    [TestMethod]
    public void UpperBody_ReturnsToTheStanceWhenTheMouseRests()
    {
        var stance = new MouseStance();
        var pushed = stance.Update(new Vector2(0f, 120f), armed: false, attack: false, guard: false, Dt);
        Assert.IsLessThan(-0.5f, pushed.Y);
        var rested = pushed;
        for (var i = 0; i < 240 * 3; i++) { rested = stance.Update(Vector2.Zero, false, false, false, Dt); }
        Assert.IsLessThan(0.1f, rested.Length());
    }

    /// <summary>吸い寄せは 8 方向のあいだを滑らかに（向きの順を入れ替えず、中心では何もしない）。下 = 沈む、下がりながらの下・上 = 反る、左右 = 横。</summary>
    [TestMethod]
    public void Lean_IsContinuous_PullsTowardTheEightDirections_AndNamesTheDodges()
    {
        var last = float.NegativeInfinity;
        for (var degrees = -179; degrees < 180; degrees++)
        {
            var angle = degrees * MathF.PI / 180f;
            var v = LeanAssist.Funnel(new Vector2(MathF.Cos(angle), MathF.Sin(angle)));
            var turned = MathF.Atan2(v.Y, v.X);
            Assert.IsGreaterThan(last, turned, $"{degrees}°");
            last = turned;
        }

        var slight = LeanAssist.Funnel(new Vector2(MathF.Sin(0.2f), -MathF.Cos(0.2f)));
        Assert.IsLessThan(0.7f * MathF.Sin(0.2f), MathF.Abs(slight.X), "11° off straight down is pulled to straight down");

        var (book, tuning) = (BotCatalog.Boxer.Defenses, new IntentTuning());
        var duck = LeanAssist.Head(-Vector2.UnitY, 0f, book, tuning);
        var sway = LeanAssist.Head(-Vector2.UnitY, 1f, book, tuning);
        var right = LeanAssist.Head(Vector2.UnitX, 0f, book, tuning);
        Assert.IsLessThan(-0.4f, duck.Y, "down ducks");
        Assert.IsLessThan(duck.Z - 0.2f, sway.Z, "down while walking back leans back");
        Assert.IsGreaterThan(duck.Y, sway.Y, "a sway does not sink like a duck");
        Assert.IsLessThan(-0.3f, right.X, "right is the fighter's right (-X)");
        Assert.AreEqual(Vector3.Zero, LeanAssist.Head(Vector2.Zero, 0f, book, tuning));
    }

    /// <summary>来る拳の線の上へ動かそうとすると、線の外へ寄せる。動かしていなければ勝手には避けない。</summary>
    [TestMethod]
    public void Guide_PushesTheHeadOffAnIncomingFist_OnlyWhileThePlayerMoves()
    {
        using var game = new BoxingGame();
        var sense = game.PlayerSense;
        var reach = sense.ArmReach;
        var from = sense.SelfHead + (sense.Self.Forward * 1.2f * reach);
        var coming = sense with
        {
            OpponentVelocity = Vector3.Zero,
            OpponentLeft = new GloveSense(from, -sense.Self.Forward * 8f * reach),
            OpponentRight = new GloveSense(from, Vector3.Zero),
        };
        var wanted = new Vector3(-0.15f, 0f, 0f);
        Assert.AreEqual(wanted, LeanAssist.Guide(wanted, 0f, coming), "no effort, no help");
        Assert.AreEqual(wanted, LeanAssist.Guide(wanted, 0.5f, coming with { OpponentLeft = new GloveSense(from, Vector3.Zero) }), "no fist, no help");
        var guided = LeanAssist.Guide(wanted, 0.5f, coming);
        Assert.IsLessThan(wanted.X - 0.03f, guided.X, "helped further the way the player was moving");
        Assert.IsLessThanOrEqualTo(LeanAssist.SafeRadius, MathF.Abs(guided.X), "not further than needed");
    }

    private static (BoxingGame Game, DesktopFighterControl Control) Bout(WeaponKind? weapon)
    {
        var corners = BoxingCorners.Default with { PlayerWeapon = weapon, PlayerTwoHanded = weapon is not null, Cpu = _ => new PassiveControl(), UseWeaponBots = false };
        return (new BoxingGame(corners: weapon is null ? corners : corners.StartingAtCorners()), new DesktopFighterControl(weapon));
    }

    /// <summary>体が追う: 下で頭が下がり、左右で頭が横へ動き、下がりながらの下で頭が後ろへ行く。</summary>
    [TestMethod]
    public void TheBodyFollowsTheMouse()
    {
        Vector3 Head(Vector2 lean, Vector2 walk)
        {
            var (game, control) = Bout(null);
            using var _ = game;
            for (var i = 0; i < 240; i++) { game.Step(new BoxingInput(control.Read(new FighterIntent(Vector2.Zero, Lean: Vector2.Zero), game.PlayerSense, Dt), false), Dt); }
            for (var i = 0; i < 96; i++) { game.Step(new BoxingInput(control.Read(new FighterIntent(walk, Lean: lean), game.PlayerSense, Dt), false), Dt); }
            var sense = game.PlayerSense;
            // 腰から見た頭（歩いた分・体の向きに依らない）。
            return sense.Self.InverseRotate(sense.SelfHead - sense.SelfBody.Pelvis) with { Y = sense.SelfHead.Y } / sense.ArmReach;
        }

        var rest = Head(Vector2.Zero, Vector2.Zero);
        var down = Head(-Vector2.UnitY, Vector2.Zero);
        var right = Head(Vector2.UnitX, Vector2.Zero);
        var left = Head(-Vector2.UnitX, Vector2.Zero);
        var back = Head(-Vector2.UnitY, -Vector2.UnitY);
        var walkBack = Head(Vector2.Zero, -Vector2.UnitY);
        Console.WriteLine($"lean 構え {rest:0.00} 下 {down:0.00} 右 {right:0.00} 左 {left:0.00} 下がりながら下 {back:0.00} 下がるだけ {walkBack:0.00}");
        Assert.IsLessThan(rest.Y - 0.25f, down.Y, "ducks");
        Assert.IsLessThan(left.X - 0.3f, right.X, "slips to both sides");
        Assert.IsLessThan(walkBack.Z - 0.1f, back.Z, "sways");
    }

    /// <summary>素手: 左ボタン（強）= 右手、右ボタン（弱）= 左手。押している間は打ち出さず、離すと出る。</summary>
    [TestMethod]
    public void Buttons_AreTheTwoHands_AndThePunchLeavesOnRelease()
    {
        foreach (var (light, hand) in new[] { (false, Hand.Right), (true, Hand.Left) })
        {
            var (game, control) = Bout(null);
            using var _ = game;
            var (held, released) = (0f, 0f);
            for (var i = 0; i < 360; i++)
            {
                var press = i is >= 120 and < 216;
                game.Step(new BoxingInput(control.Read(new FighterIntent(Vector2.Zero, Light: press && light, Heavy: press && !light, Lean: Vector2.Zero), game.PlayerSense, Dt), false), Dt);
                var sense = game.PlayerSense;
                var forward = sense.Self.WorldToLocal(game.CpuSense.Opponent(hand).Position).Z / sense.ArmReach;
                if (press) { held = MathF.Max(held, forward); }
                else if (i >= 216) { released = MathF.Max(released, forward); }
            }

            Assert.IsGreaterThan(held + 0.15f, released, $"{hand}: held {held:0.00}, released {released:0.00}");
        }
    }

    /// <summary>振りかぶった側に刃が上がり、離すと正面を通って反対の側へ抜ける。</summary>
    [TestMethod]
    [DataRow(0f, 1f)]
    [DataRow(0.7f, 0.7f)]
    [DataRow(-0.7f, 0.7f)]
    [DataRow(1f, 0f)]
    [DataRow(-1f, 0f)]
    [DataRow(0f, -1f)]
    public void Blade_WindsUpOnTheAimedSide_AndCutsToTheOther(float x, float y)
    {
        var side = Vector3.Normalize(new Vector3(-x, y, 0f)); // 画面の右 = 体の −X
        var (game, control) = Bout(WeaponKind.Katana);
        using var _ = game;
        var (raised, across, speed) = (0f, float.PositiveInfinity, 0f);
        var last = Vector3.Zero;
        for (var i = 0; i < 720; i++)
        {
            var press = i is >= 240 and < 384;
            game.Step(new BoxingInput(control.Read(new FighterIntent(Vector2.Zero, Heavy: press, Lean: press ? new Vector2(x, y) : Vector2.Zero), game.PlayerSense, Dt), false), Dt);
            var sense = game.PlayerSense;
            var blade = sense.Self.InverseRotate(sense.SelfWeapon.Blade);
            var tip = sense.Self.WorldToLocal(sense.SelfWeapon.Grip + (sense.SelfWeapon.Blade * sense.SelfWeapon.Reach));
            if (i == 383) { raised = Vector3.Dot(blade, side); }
            if (i >= 384 && blade.Z > 0.5f) { across = MathF.Min(across, Vector3.Dot(blade, side)); speed = MathF.Max(speed, Vector3.Distance(tip, last) / Dt); }
            last = tip;
        }

        Console.WriteLine($"cut test ({x},{y}): 振りかぶり {raised:0.00} 抜け {across:0.00} 先 {speed:0.0} m/s");
        Assert.IsGreaterThan(0.5f, raised, "wound up on the aimed side");
        // 真上からは、面の型と同じに刃が水平まで下りればよい（ほかの向きは反対の側へ抜ける）。
        Assert.IsLessThan(y == 1f ? 0.1f : -0.2f, across, $"cut through to the other side (tip {speed:0.0} m/s)");
    }

    /// <summary>斬っている間に押して離した二振り目も、振り抜いた後に出る。</summary>
    [TestMethod]
    public void Blade_KeepsASecondCutPressedDuringTheFirst()
    {
        var (game, control) = Bout(WeaponKind.Katana);
        using var _ = game;
        var strikes = new HashSet<object>(ReferenceEqualityComparer.Instance);
        for (var i = 0; i < 1200; i++)
        {
            var press = i is (>= 240 and < 384) or (>= 408 and < 430);
            game.Step(new BoxingInput(control.Read(new FighterIntent(Vector2.Zero, Heavy: press, Lean: press ? Vector2.UnitX : Vector2.Zero), game.PlayerSense, Dt), false), Dt);
            if (control.Blade!.Strike is { } strike) { strikes.Add(strike); }
        }

        Assert.AreEqual(2, strikes.Count);
    }

    /// <summary>受け: 上なら握りが上がって刃が横に寝る。Space は出しかけの型を捨てて受ける。</summary>
    [TestMethod]
    public void Parry_RaisesTheBladeOverhead_AndSpaceCancelsASwing()
    {
        var (game, control) = Bout(WeaponKind.Katana);
        using var _ = game;
        void Run(FighterIntent intent, int steps)
        {
            for (var i = 0; i < steps; i++) { game.Step(new BoxingInput(control.Read(intent, game.PlayerSense, Dt), false), Dt); }
        }

        Run(default, 240);
        float GripHeight() => game.PlayerSense.Self.WorldToLocal(game.PlayerSense.SelfWeapon.Grip).Y / game.PlayerSense.ArmReach;
        var rest = GripHeight();
        Run(new FighterIntent(Vector2.Zero, Light: true, Lean: Vector2.UnitY), 144);
        var up = GripHeight();
        Console.WriteLine($"guard test: 構え {rest:0.00} 上 {up:0.00} 刃 {game.PlayerSense.Self.InverseRotate(game.PlayerSense.SelfWeapon.Blade):0.00} 目標 {control.Blade!.Pose.Right:0.00} {control.Blade.Pose.Blade:0.00}");
        Assert.IsGreaterThan(rest + 0.3f, up, "the hands go up to meet an overhead blow");

        Run(default, 240);
        Run(new FighterIntent(Vector2.Zero, Heavy: true), 24); // キーボードの強 = 型が始まる
        Run(new FighterIntent(Vector2.Zero, Evade: true), 120);
        var guarded = GripHeight();
        Assert.IsGreaterThan(rest + 0.15f, guarded, "Space parries even though a swing had started");
    }

    /// <summary>決まった向きから繰り返し斬る相手（操作の部品は自分と同じ）。</summary>
    internal sealed class Cutter(Vector2 aim, float near = 1.9f) : IFighterControl
    {
        private readonly DesktopFighterControl _hand = new(WeaponKind.Katana);
        private float _t;

        public FighterCommand Read(in FighterSense sense, float dt)
        {
            _t += dt;
            var press = _t % 2f is > 0.6f and < 1.2f;
            var gap = Vector3.Distance(sense.Self.Origin, sense.OpponentChest) / sense.ArmReach;
            return _hand.Read(new FighterIntent(new Vector2(0f, gap > near + 0.4f ? 1f : gap < near ? -1f : 0f), Heavy: press, Lean: press ? aim : Vector2.Zero), sense, dt);
        }
    }

    internal static (int Hits, int Head, float Damage, int Fast) UnderCuts(Vector2 aim, FighterIntent intent, float near = 1.9f)
    {
        var match = new MatchSelection(MatchMode.Single, CharacterRoster.Get("jin"), CharacterRoster.Get("jin"), Competition: Competition.Practice(MiniRing.Arena.Organizations.Get("vkf")));
        using var game = new BoxingGame(corners: match.Corners with { Cpu = _ => new Cutter(aim, near), UseWeaponBots = false });
        var control = new DesktopFighterControl(WeaponKind.Katana);
        var (hits, head, damage, fast) = (0, 0, 0f, 0);
        for (var i = 0; i < 240 * 12; i++)
        {
            game.Step(new BoxingInput(control.Read(intent, game.PlayerSense, Dt), false), Dt);
            foreach (var hit in game.WeaponHits.Where(h => h.Victim == game.Player)) { hits++; head += hit.Part == BodyPartKind.Head ? 1 : 0; damage += hit.Damage; fast += hit.Speed > 5f ? 1 : 0; }
        }

        return (hits, head, damage, fast);
    }

    /// <summary>木刀で 5 つの向きから斬られ続けて、受けていれば（右ボタン + 向き、または Space）立っているだけより当たりが減る。</summary>
    /// <remarks>
    /// 7 つの間合い（1.65〜1.95）の合計で見る（2026-12-28）。間合い 1 つでは立つだけの当たりが 8 しか無く、1 打で割合が 12 % 動いた。
    /// 当たりの半分以上は、相手が刃を戻す・上げるときの 5 m/s 以下の触れ合い（得点 0）なので、割合 0.8 は効く速さ（5 m/s 超）の打ちに掛け、触れ合いも含む総数は増えないことを見る。
    /// 得点の合計は使わない: 数打の大当たりで決まり、65 試合の合計でも 11〜18 と揺れた。
    /// </remarks>
    [TestMethod]
    public void Warding_TakesFewerHitsThanStanding()
    {
        Vector2[] aims = [new(0f, 1f), new(0.7f, 0.7f), new(-0.7f, 0.7f), new(1f, 0f), new(-1f, 0f)];
        float[] nears = [1.65f, 1.7f, 1.75f, 1.8f, 1.85f, 1.9f, 1.95f];
        var runs = (from n in nears from a in aims select (n, a)).ToArray().AsParallel().AsOrdered().Select(j => (
            Idle: UnderCuts(j.a, default, j.n),
            Aimed: UnderCuts(j.a, new FighterIntent(Vector2.Zero, Light: true, Lean: new Vector2(-j.a.X, j.a.Y)), j.n), // 相手の右 = 自分の左
            Space: UnderCuts(j.a, new FighterIntent(Vector2.Zero, Evade: true), j.n))).ToList();
        var (fast, fastAimed, fastSpace) = (runs.Sum(r => r.Idle.Fast), runs.Sum(r => r.Aimed.Fast), runs.Sum(r => r.Space.Fast));
        var (idle, aimed, space) = (runs.Sum(r => r.Idle.Hits), runs.Sum(r => r.Aimed.Hits), runs.Sum(r => r.Space.Hits));
        Console.WriteLine($"guard test 当たり: 立つだけ {idle}（頭 {runs.Sum(r => r.Idle.Head)}） 向きの受け {aimed}（{runs.Sum(r => r.Aimed.Head)}） Space {space}（{runs.Sum(r => r.Space.Head)}） 5 m/s 超 {fast} / {fastAimed} / {fastSpace} 得点 {runs.Sum(r => r.Idle.Damage):0.0} / {runs.Sum(r => r.Aimed.Damage):0.0} / {runs.Sum(r => r.Space.Damage):0.0}");
        Assert.IsLessThan(idle, aimed);
        Assert.IsLessThan(idle, space);
        Assert.IsLessThan(0.8f * fast, fastAimed, "the fast blows");
        Assert.IsLessThan(0.8f * fast, fastSpace, "the fast blows");
    }

    /// <summary>Shift を方向より先に押しても、方向が入った瞬間に 1 回だけステップが出る（「ステップによる回避ができません」、2026-12-28）。</summary>
    [TestMethod]
    [DataRow(null)]
    [DataRow(WeaponKind.Katana)]
    public void Step_LeavesWhicheverKeyComesFirst(WeaponKind? weapon)
    {
        float Moved(bool step)
        {
            var (game, control) = Bout(weapon);
            using var _ = game;
            for (var i = 0; i < 240; i++) { game.Step(new BoxingInput(control.Read(default, game.PlayerSense, Dt), false), Dt); }
            for (var i = 0; i < 12; i++) { game.Step(new BoxingInput(control.Read(new FighterIntent(Vector2.Zero, Step: step), game.PlayerSense, Dt), false), Dt); }
            var from = game.PlayerSense.Self.Origin;
            for (var i = 0; i < 120; i++) { game.Step(new BoxingInput(control.Read(new FighterIntent(-Vector2.UnitY, Step: step), game.PlayerSense, Dt), false), Dt); }
            return Vector3.Distance(from, game.PlayerSense.Self.Origin);
        }

        var (walk, stepped) = (Moved(false), Moved(true));
        Assert.IsGreaterThan(walk + 0.3f, stepped, $"walk {walk:0.00} m, step {stepped:0.00} m");
    }

    [TestMethod]
    public void EventIntro_IsAboutTwoSeconds()
    {
        foreach (var org in Competition.Organizations())
        {
            Assert.AreEqual(2f, Competition.Event(org).Rules(null)!.IntroSeconds, 1e-3f, org.Id);
            Assert.AreEqual(0f, Competition.Practice(org).Rules(null)!.IntroSeconds, org.Id);
        }
    }
}
