using System.Numerics;
using MiniRing.Arena;
using MiniRing.Arena.Ranking;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>落とした木刀の代わりは場外から投げられ、生きている手が空中で受け取る（2026-12-29）。右手が使えなければ左手で受け、左利きとして戦う。</summary>
[TestClass]
public sealed class WeaponTossTests
{
    private const float Dt = 1f / 240f;
    private static readonly Organization Vkf = Organizations.Get("vkf");

    private static BoxingGame Bout(string red = "ren-kazama", float seconds = 60f, int seed = 1, bool shinken = false)
    {
        var (r, b, division) = OrgBouts.Enter(Vkf, RankedPool.Find(red)!, RankedPool.Find("dongwook-park")!);
        var corners = TvShowRules.Stage(CharacterBout.For(r, b, seed), Vkf.In(division));
        corners = shinken ? corners with { PlayerWeapon = WeaponKind.Katana, CpuWeapon = WeaponKind.Katana } : corners;
        return new BoxingGame(seed: seed, corners: corners, rules: TvShowRules.Rules(1, seconds, Vkf));
    }

    private static void Until(BoxingGame game, Func<bool> done, float seconds, string what)
    {
        for (var i = 0; i < seconds * 240f && !done(); i++)
        {
            game.Step(default, Dt);
        }

        Assert.IsTrue(done(), $"{what}（宣告: {string.Join(", ", game.PointCalls.Select(c => c.Name))}、決着: {game.Decision}）");
    }

    private static bool Holds(BoxingGame game) => game.WeaponOf(game.Player) is { } w && game.HolderOf(w) == game.Player;

    /// <summary>落とした木刀の代わりが場外から飛び、床に着かずに手へ入る。飛ぶ間は重力だけで、受けた選手は傷つかない。両手持ちなら左手も添える。</summary>
    [TestMethod]
    [TestCategory("slow")]
    [DataRow("ren-kazama", false)]
    [DataRow("tsuyoshi-iwaki", false)]
    [DataRow("haruki-miyagi", false)]
    [DataRow("shun-nikaido", false)]
    [DataRow("ren-kazama", true)]
    [DataRow("haruki-miyagi", true)]
    public void ADroppedSwordIsReplacedByOneCaughtInTheAir(string id, bool shinken)
    {
        using var game = Bout(id, shinken: shinken);
        Until(game, () => !game.InIntro && Holds(game), 60f, "始まる");
        game.Step(default, Dt);
        var lost = game.WeaponOf(game.Player)!;
        game.LetGo(game.Player, Hand.Right, otherLetsGoToo: true);
        Until(game, () => game.TossedTo(game.Player) is not null, 20f, "投げられる");
        var tossed = game.TossedTo(game.Player)!;
        var start = game.World.GetState(tossed.Body.BodyId).Position;
        var cells = game.Player.Voxels!.Parts.Sum(p => p.Body.Grid.FilledCount);
        Until(game, () => Holds(game), 5f, "受け取る");
        var caught = game.WeaponOf(game.Player)!;
        var hand = game.Player.GloveCenter(Hand.Right);
        Console.WriteLine($"{id}: 投げた数 {game.WeaponTosses}、飛んだ距離 {Vector3.Distance(start, hand):0.00} m、受けた高さ {hand.Y - game.Player.PelvisPosition.Y:0.00} m（腰から）");
        Assert.AreNotSame(lost, caught);
        Assert.AreSame(tossed, caught, "1 投目を受け取る");
        Assert.IsGreaterThan(1f, Vector3.Distance(start, hand), "手元に湧くのではなく、離れた所から飛んでくる");
        Assert.IsGreaterThan(game.Player.PelvisPosition.Y, hand.Y, "床からでなく空中で受ける");
        Assert.IsLessThan(10, cells - game.Player.Voxels!.Parts.Sum(p => p.Body.Grid.FilledCount), "受け取って傷つかない（約 2 万セルのうち、前の打ち合いの欠けかけが 1〜2 落ちることはある）");
        Until(game, () => !game.InReset, 12f, "始め直す");
        Assert.IsTrue(Holds(game) && game.Player.Wields(Hand.Left), "両手（二刀は 2 本）がそろって始める");
        Assert.IsFalse(game.FightsLeftHanded(game.Player));
    }

    /// <summary>右腕を失った選手には左手へ投げられ（二刀なら左の小太刀がそのまま主の武器になり）、続けられなくならずに左手で戦って打つ。</summary>
    [TestMethod]
    [TestCategory("slow")]
    [DataRow("ren-kazama")]
    [DataRow("shun-nikaido")]
    public void WithoutARightArmTheLeftHandCatchesAndFights(string id)
    {
        using var game = Bout(id);
        Until(game, () => !game.InIntro && Holds(game), 60f, "始まる");
        game.Step(default, Dt);
        GameWarmup.Sever(game, game.Player, game.Player.ForearmId(Hand.Right), boneOnly: false);
        Until(game, () => game.FightsLeftHanded(game.Player) && !game.InReset, 40f, "左手で持って始め直す");
        var peak = 0f;
        var before = game.PointCalls.Count;
        for (var i = 0; i < 240 * 8 && !game.MatchOver && !game.InReset; i++)
        {
            game.Step(default, Dt);
            if (game.FightsLeftHanded(game.Player) && game.WeaponOf(game.Player) is { } w)
            {
                var s = game.World.GetState(w.Body.BodyId);
                var tip = Vector3.Transform(Weapon.TipOf(w.Kind), s.Orientation);
                peak = MathF.Max(peak, (s.LinearVelocity + Vector3.Cross(s.AngularVelocity, tip)).Length());
            }
        }

        Console.WriteLine($"{id}: 投げた数 {game.WeaponTosses}、左手の切っ先の最高 {peak:0.0} m/s、宣告 {string.Join(", ", game.PointCalls.Skip(before).Select(c => c.Name))}、決着 {game.Decision}");
        Assert.IsGreaterThan(8f, peak, "左手で一本になる速さの振りを出す");
    }

    /// <summary>「やめ」の上限まで受け取れなくても（飛んでいる途中・開始線に着けない）、手があれば負けにも片手にもならず、武器を持って始め直す。右を失った二刀の選手も同じ。</summary>
    [TestMethod]
    [TestCategory("slow")]
    [DataRow("ren-kazama", false, false)]
    [DataRow("ren-kazama", false, true)]
    [DataRow("ren-kazama", true, true)]
    [DataRow("shun-nikaido", true, true)]
    public void WhenTheTimeForTheTossRunsOutTheFighterIsStillArmed(string id, bool severed, bool neverOnTheLine)
    {
        var (r, b, division) = OrgBouts.Enter(Vkf, RankedPool.Find(id)!, RankedPool.Find("dongwook-park")!);
        var rules = TvShowRules.Rules(1, 60f, Vkf);
        rules = rules with { CornerArrive = neverOnTheLine ? 1e-5f : rules.CornerArrive };
        var corners = TvShowRules.Stage(CharacterBout.For(r, b, 1), Vkf.In(division));
        using var game = new BoxingGame(seed: 1, tuning: FighterTuning.Default with { SupplyTossSeconds = 14f }, corners: corners, rules: rules);
        Until(game, () => !game.InIntro && Holds(game), 60f, "始まる");
        game.Step(default, Dt);
        if (severed)
        {
            GameWarmup.Sever(game, game.Player, game.Player.ForearmId(Hand.Right), boneOnly: false);
        }
        else
        {
            game.LetGo(game.Player, Hand.Right, otherLetsGoToo: true);
        }

        Until(game, () => game.InReset, 5f, "やめ");
        Until(game, () => !game.InReset, 20f, "始め直す");
        Assert.IsFalse(game.MatchOver, game.Decision);
        Assert.IsTrue(Holds(game), "武器を持っている");
        Assert.AreEqual(severed, game.FightsLeftHanded(game.Player));
        Until(game, () => severed || game.Player.Wields(Hand.Left), 1f, "両手で握る");
    }

    /// <summary>投げ渡しのある試合も、記録から同じ試合が再生される。</summary>
    [TestMethod]
    [TestCategory("slow")]
    public void TheTossIsDeterministic()
    {
        ulong Run()
        {
            using var game = Bout(seconds: 20f, seed: 3);
            Until(game, () => !game.InIntro && Holds(game), 60f, "始まる");
            game.Step(default, Dt);
            game.LetGo(game.Player, Hand.Right, otherLetsGoToo: true);
            for (var i = 0; i < 240 * 9; i++)
            {
                game.Step(default, Dt);
            }

            Assert.IsGreaterThan(0, game.WeaponTosses);
            return game.StateChecksum();
        }

        Assert.AreEqual(Run(), Run());
    }

    /// <summary>左利きの鏡: 2 回写せば元どおりで、写した刀の切っ先と刃は、元の向きの左右を反転した向きを指す。</summary>
    [TestMethod]
    public void TheLeftHandedMirrorIsAnExactReflection()
    {
        var q = Quaternion.Normalize(new Quaternion(0.3f, -0.5f, 0.2f, 0.7f));
        var m = LeftHanded.Flip(q);
        Assert.IsLessThan(1e-5f, Vector3.Distance(Vector3.Transform(Vector3.UnitX, m), LeftHanded.Flip(Vector3.Transform(Vector3.UnitX, q))), "切っ先");
        Assert.IsLessThan(1e-5f, Vector3.Distance(Vector3.Transform(-Vector3.UnitY, m), LeftHanded.Flip(Vector3.Transform(-Vector3.UnitY, q))), "刃");
        Assert.IsGreaterThan(0.9999f, MathF.Abs(Quaternion.Dot(q, LeftHanded.Flip(m))));

        var frame = new BodyFrame(new Vector3(0.4f, 1.3f, -0.8f), 0.6f);
        var sense = new FighterSense(frame, 0.7f, new Vector3(0.2f, 1.6f, 1f), new Vector3(0.1f, 1.2f, 1f), true) { SelfLeftHanded = true };
        var seen = LeftHanded.Sense(sense);
        var a = frame.WorldToLocal(sense.OpponentHead);
        Assert.IsLessThan(1e-5f, Vector3.Distance(LeftHanded.Flip(a), seen.Self.WorldToLocal(seen.OpponentHead)), "体から見た相手の位置も左右だけが変わる");

        var command = new FighterCommand(new Vector3(0.3f, 0f, 1f), Vector3.UnitZ, new HandCommand(new Vector3(0.1f, 0f, 0.4f), false),
            new HandCommand(new Vector3(-0.2f, 0.1f, 0.5f), false, Orientation: q), new Vector3(0.1f, 0f, 0f), 0.2f, Stance: new FootStance(-0.3f, 0.2f, 20f, -5f));
        var back = LeftHanded.Command(LeftHanded.Command(command));
        Assert.AreEqual(command.Right.TargetLocal, back.Right.TargetLocal);
        Assert.AreEqual(command.Stance, back.Stance);
        Assert.AreEqual(command with { Left = default, Right = default }, back with { Left = default, Right = default });
        Assert.AreEqual(LeftHanded.Flip(command.Right.TargetLocal), LeftHanded.Command(command).Left.TargetLocal, "右手の目標は左手へ");
    }
}
