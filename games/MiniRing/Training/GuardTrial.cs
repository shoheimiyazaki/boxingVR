using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Motion;
using MiniRing.Weapons;

namespace MiniRing.Training;

/// <summary>守りのドリルの 1 試行と、その結果の計測。</summary>
public static class GuardTrial
{
    private const float Dt = 1f / 240f;

    /// <summary>1 歩の長さ [s]（<c>afterStep</c> の時刻はその歩の始め。歩の終わりは + これ）。</summary>
    public const float StepSeconds = Dt;

    /// <summary>打ち手 1 つ: 名前・組（練習 / 確かめ）・武器・作り方。</summary>
    public sealed record Attack(string Name, bool Holdout, WeaponKind? Weapon, bool TwoHanded, Func<int, IFighterControl> Create, string Direction = "未分類", string? Technique = null);

    /// <summary>守りのドリルで使う、刀の型による標準の打ち手。</summary>
    public static Attack KatanaAttack(string technique, BodyPartKind target, AimTuning? aim = null)
    {
        if (target is not (BodyPartKind.Head or BodyPartKind.Chest))
        {
            throw new ArgumentOutOfRangeException(nameof(target));
        }

        var motion = SwordForms.Katana().Single(m => m.Name == technique);
        using var probe = new BoxingGame(SwordStance.Tuning);
        var strike = new MotionTechnique(motion.Name, WeaponKind.Katana, motion, 0f);
        strike = strike with { Range = StrikeDrill.ReachOf(strike, probe.Player.ArmReach) };
        return new Attack($"Katana {motion.Name} → {(target == BodyPartKind.Head ? "頭" : "胸")}", false, WeaponKind.Katana, true,
            seed => new SwordsmanBot([strike], motion.Frames[0], seed, SwordStance.Rate, rest: 1000f, exact: true,
                tuning: SwordStance.Tuning, aim: aim ?? new AimTuning()) { Aim = target }, Technique: motion.Name);
    }

    /// <summary>1 本の結果。</summary>
    public sealed record Trial(Attack Attack, int Seed, int Cells, int Severed, bool Killed, float Concussion, int ClashSteps, int Blocks, int Evasions, int SelfCells = 0, int BladeLost = 0, int TheirLost = 0, int BladeCarved = 0, int BladeSnaps = 0, int ShieldClashSteps = 0, int ShieldLost = 0, int Hits = 0, int HeadCells = 0, int TorsoCells = 0, int ArmCells = 0, int ClashEpisodes = 0, int CounterHits = 0, int TheirCarved = 0, int TheirSnaps = 0, int Attempted = 0, int Intercepted = 0, float CounterStart = -1f, float CounterHit = -1f)
    {
        /// <summary>失ったものの重さ: ボクセル / 60 + 切り落とし × 2 + 死 × 3 + 脳しんとう（<see cref="StrikeResult.Effect"/> と同じ物差し）。</summary>
        public float Harm => (Cells / 60f) + (2f * Severed) + (Killed ? 3f : 0f) + Concussion;

        /// <summary>打たれた（ボクセルを 6 つ以上失った・脳しんとう 0.05 以上）。</summary>
        public bool Struck => Cells > 5 || Concussion > 0.05f || Severed > 0 || Killed;
    }

    /// <summary>1 本: 打ち手が受け手へ打ち込み、<paramref name="seconds"/> 秒のうちに受け手が失ったものを数える。</summary>
    public static Trial Run(Attack attack, SwordsmanBot defender, bool shielded, bool counterAttack, FighterTuning tuning, int seed, float seconds, Action<BoxingGame, float, SwordsmanBot>? afterStep = null, WeaponKind defenderWeapon = WeaponKind.Katana, bool defenderOneHand = false)
    {
        ArgumentNullException.ThrowIfNull(attack);
        var corners = new BoxingCorners("受け手", _ => defender, _ => attack.Create(seed),
            CpuWeapon: shielded ? WeaponKind.IronSword : defenderWeapon, PlayerWeapon: attack.Weapon, CpuTwoHanded: !shielded && !defenderOneHand, PlayerTwoHanded: attack.TwoHanded,
            CpuWear: shielded ? HandWear.Shield : HandWear.Glove,
            // 比較では種が入力条件を変えるよう、開始間隔を技の間合いの許容幅（±8 cm）だけ揺らす。全ての守りに同じ間隔を使う。
            Ring: counterAttack ? RingLayout.Weapons with { StartGap = RingLayout.Weapons.StartGap + (((2f * new Random(seed).NextSingle()) - 1f) * MotionTechnique.Window) } : null);
        return Measure(attack, corners, defender, shielded, tuning, seed, seconds, afterStep);
    }

    /// <summary>キャラクターの体・装備・教育を使う受け手。</summary>
    public static Trial Run(Attack attack, FighterCharacter character, FighterTuning tuning, int seed, float seconds)
    {
        ArgumentNullException.ThrowIfNull(attack);
        ArgumentNullException.ThrowIfNull(character);
        var (game, swordsman) = CreateScene(attack, character, tuning, seed);
        using (game) { return MeasureGame(attack, game, swordsman, character.Wear == HandWear.Shield, seed, seconds, null); }
    }

    public static (BoxingGame Game, SwordsmanBot? Defender) CreateScene(Attack attack, FighterCharacter character, FighterTuning tuning, int seed)
    {
        using var probe = new BoxingGame(tuning, seed, new BoxingCorners("probe", _ => new StandGuard(), CpuBody: character.Build));
        var armReach = probe.Cpu.ArmReach;
        IFighterControl control = character.Weapon is { } weapon && FormSwordsman.HasForms(weapon)
            ? FormSwordsman.Bot(weapon, seed, armReach, tuning, character.WeaponStyle!, Weapon.CoverRadiusOf(HandWears.Kind(character.Wear)) / armReach)
            : BotCatalog.Bot(character.Style, seed);
        var swordsman = control as SwordsmanBot ?? (control as DisarmedFallback)?.Armed as SwordsmanBot;
        var corners = new BoxingCorners(character.Name, _ => control, _ => attack.Create(seed),
            CpuWeapon: character.Weapon, PlayerWeapon: attack.Weapon, CpuTwoHanded: FormSwordsman.Handles(character.Weapon), PlayerTwoHanded: attack.TwoHanded,
            CpuWear: character.Wear, CpuBody: character.Build);
        corners = CharacterBout.WithCharacters(corners, null, character);
        return (new BoxingGame(tuning, seed, corners), swordsman);
    }

    private static Trial Measure(Attack attack, BoxingCorners corners, SwordsmanBot? defender, bool shielded, FighterTuning tuning, int seed, float seconds, Action<BoxingGame, float, SwordsmanBot>? afterStep)
    {
        using var game = new BoxingGame(tuning, seed, corners);
        return MeasureGame(attack, game, defender, shielded, seed, seconds, afterStep);
    }

    private static Trial MeasureGame(Attack attack, BoxingGame game, SwordsmanBot? defender, bool shielded, int seed, float seconds, Action<BoxingGame, float, SwordsmanBot>? afterStep)
    {
        var victim = game.Cpu.Voxels!;
        var start = victim.Parts.Sum(p => p.Body.Grid.FilledCount);
        var partStart = victim.Parts.GroupBy(p => p.Kind).ToDictionary(g => g.Key, g => g.Sum(p => p.Body.Grid.FilledCount));
        var katana = game.WeaponOf(game.Cpu);
        var shield = shielded ? game.GloveOf(game.Cpu, Hand.Left) : null;
        var shieldStart = shield?.Body.Grid.FilledCount ?? 0;
        var shieldClashes = 0;
        var bladeStart = katana?.Body.Grid.FilledCount ?? 0;
        var theirWeapon = game.WeaponOf(game.Player);
        var theirStart = theirWeapon?.Body.Grid.FilledCount ?? 0;
        // 相手の持ち物と、その破片だけ。自分のグローブとの接触を受けと数えない。
        var theirs = new[] { theirWeapon, game.GloveOf(game.Player, Hand.Left), game.GloveOf(game.Player, Hand.Right) }
            .Where(w => w is not null).Select(w => w!.Body).ToHashSet();
        var clashes = 0;
        var selfCells = 0;
        var bladeCarved = 0;
        var bladeSnaps = 0;
        int hits = 0, episodes = 0, counterHits = 0, theirCarved = 0, theirSnaps = 0;
        var wasClashing = false;
        int step = 0, firstClash = -1, firstHit = -1;
        float counterStart = -1f, counterHit = -1f; // 返しの技を出し始めた時刻と、そのあとの最初の当たり [s]（無ければ -1）
        var parts = victim.Parts.Select(p => p.Body).ToHashSet();
        for (var t = 0f; t < seconds; t += Dt)
        {
            game.Step(default, Dt);
            foreach (var body in theirs.ToArray())
            {
                foreach (var cut in game.RecentCuts)
                {
                    if (cut.SnappedFor(body) is { } fragment)
                    {
                        theirs.Add(fragment);
                    }
                }
            }
            shieldClashes += shield is not null && game.RecentCuts.Any(c => (c.A == shield.Body && theirs.Contains(c.B)) || (c.B == shield.Body && theirs.Contains(c.A))) ? 1 : 0;
            var clashing = katana is not null && game.RecentCuts.Any(c => (c.A == katana.Body && theirs.Contains(c.B)) || (c.B == katana.Body && theirs.Contains(c.A)));
            firstClash = clashing && firstClash < 0 ? step : firstClash;
            clashes += clashing ? 1 : 0;
            episodes += clashing && !wasClashing ? 1 : 0;
            wasClashing = clashing;
            var stepHits = game.WeaponHits.Count(h => h.Attacker == game.Player) + game.RecentHits.Count(h => h.Attacker == game.Player);
            firstHit = stepHits > 0 && firstHit < 0 ? step : firstHit;
            hits += stepHits;
            step++;
            var counterNow = game.WeaponHits.Count(h => h.Attacker == game.Cpu);
            counterHits += defender?.Countering == true ? counterNow : 0;
            counterStart = counterStart < 0f && defender?.Countering == true ? t : counterStart;
            counterHit = counterHit < 0f && counterStart >= 0f && counterNow > 0 ? t : counterHit;
            if (theirWeapon is not null)
            {
                theirCarved += game.RecentCuts.Sum(c => c.RemovedFor(theirWeapon.Body).Count);
                theirSnaps += game.RecentCuts.Count(c => c.SnappedFor(theirWeapon.Body) is not null);
            }
            if (katana is not null)
            {
                selfCells += game.RecentCuts.Where(c => c.A == katana.Body && parts.Contains(c.B)).Sum(c => c.RemovedB.Count);
                bladeCarved += game.RecentCuts.Sum(c => c.RemovedFor(katana.Body).Count);
                bladeSnaps += game.RecentCuts.Count(c => c.SnappedFor(katana.Body) is not null);
            }
            if (defender is not null)
            {
                afterStep?.Invoke(game, t, defender);
            }
            if (game.Cpu.IsDead)
            {
                break;
            }
        }

        var lost = start - victim.Parts.Sum(p => p.Body.Grid.FilledCount);
        // 受けを試みた本のうち、相手の武器との接触が体への当たりより先（同じ歩を含む）に起きた本 = 来る線を遮った。
        var attempted = defender?.Blocks > 0 ? 1 : 0;
        var intercepted = attempted == 1 && firstClash >= 0 && (firstHit < 0 || firstClash <= firstHit) ? 1 : 0;
        int Lost(BodyPartKind kind) => partStart.GetValueOrDefault(kind) - victim.Parts.Where(p => p.Kind == kind).Sum(p => p.Body.Grid.FilledCount);
        return new Trial(attack, seed, lost, victim.Fragments.Count, game.Cpu.IsDead, game.Cpu.Concussion, clashes, defender?.Blocks ?? 0, defender?.Evasions ?? 0, selfCells, bladeStart - (katana?.Body.Grid.FilledCount ?? 0), theirStart - (theirWeapon?.Body.Grid.FilledCount ?? 0), bladeCarved, bladeSnaps,
            shieldClashes, shield is null ? 0 : shieldStart - shield.Body.Grid.FilledCount, hits, Lost(BodyPartKind.Head),
            Lost(BodyPartKind.Chest) + Lost(BodyPartKind.Pelvis), Lost(BodyPartKind.UpperArm) + Lost(BodyPartKind.Forearm), episodes, counterHits, theirCarved, theirSnaps, attempted, intercepted, counterStart, counterHit);
    }


}
