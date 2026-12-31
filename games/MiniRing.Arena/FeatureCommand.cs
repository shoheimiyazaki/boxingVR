using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Aigis.Render;
using MiniRing.Audio;
using MiniRing.Arena.Ranking;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Crowd;
using MiniRing.Highlights;
using MiniRing.Presentation;
using MiniRing.Venues;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing.Arena;

/// <summary>
/// 番組の素材を撮る（<c>feature</c>、docs/TOOLS.md）: 1 試合を札（JSON）で決め、
/// <list type="bullet">
/// <item><c>--card x.json --seeds 1-100 --out x.jsonl</c>: （団体の試合は札の Rounds でラウンド数を決める。無ければ団体の値か 1）描かずに種ごとの試合を回し、決着と出来事を 1 行の JSON で書く（同じ組の多数の試合を数える）。</item>
/// <item><c>--card x.json --film dir</c>: その試合を 1 回だけ回し、札に並べた撮り（takes: 時刻の区間・速さ・カメラ）を、字も帯も無い絵と音で 1 本ずつ書く。</item>
/// </list>
/// 下見と撮影は同じ組み立て・同じ歩（1/240 s）なので、同じ種なら同じ試合（終わりのチェックサムを両方で出す）。読むだけで試合は変えない。
/// </summary>
internal static class FeatureCommand
{
    public static readonly string[] OptionNames = ["card", "seeds", "out", "film", "only", "width", "height", "fps", "supersample", "clinic", "treat"];

    /// <summary>試合の 1 歩 [s]。撮る速さを変えても歩は同じ（スローでも同じ試合）。</summary>
    internal const float Dt = 1f / 240f;

    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>
    /// 1 試合の札: 選手の名簿の id（3 人以上ならバトルロイヤル）、席ごとに持ち替える武器（null ならその選手の物）、会場か場（Starts があれば、会場の始めの立ち位置を替える。Without の番号の客・店員はいない、Unarmed の番号の客は銃を持たない）、照明を借りる団体、
    /// 服の場（Attire。null なら会場・団体の決まり、none なら着ない）、会場へ足す仕掛け（Add）、構えて立つだけの席（Still）、空いた手のグローブを外す（Bare）、Org の部門 Division（部門で決まりが違う団体だけ。wvc の boxing・mma）、Org の試合のラウンド数 Rounds・休み Break [s]・入場 Intro と終わり Outro [s]・団体がレフェリーを置くなら置く Referee（ボクシング。倒れた相手を打たない）、Org の試合の休み・入場・終わりの動作（水を飲む・汗を拭く・手を振る）をする Routines、Org の試合を居間でなく中継の会場で写す Hall（warehouse・grandArena・modernArena・dojo。描画だけ。電光の字と色は団体の物）、2 人の服をコーナーの色に染める Corners（描画だけ）、前の試合から持ち越す欠損のファイル Wounds（席ごと。--treat が書いた物。Org の 2 人の試合だけ）、時間切れの長さ [s]（Org があれば、その団体の試合場・決まり・渡す武器と防具で戦い、この長さは打ち切りの上限）、意識を失って倒れたまま負けになるまでの長さ [s]、撮り。
    /// </summary>
    internal sealed record Card(string[] Fighters, int Seed = 1, string?[]? Weapons = null, string? Venue = null, string? Ring = null, string Mood = "vfc", float Seconds = 90f, float OutCount = 6f, Take[]? Takes = null, ArenaMood? Light = null, string? Org = null, float[][]? Starts = null, int[]? Without = null, int[]? Unarmed = null, string? Attire = null, Placed[]? Add = null, int[]? Still = null, bool Bare = false, string? Cloth = null, int? Rounds = null, float Break = 10f, float Intro = 0f, float Outro = 0f, bool Referee = false, bool Routines = false, HallKind? Hall = null, string? Division = null, bool Corners = false, string? Overlay = null, string?[]? Wounds = null);

    /// <summary>会場へ足す仕掛け（gimmicks の名前・場所）。</summary>
    internal sealed record Placed(string Name, string Use, float[] At);

    /// <summary>
    /// 1 本の撮り（角度は度、距離は m、時刻は試合の秒）。On は写す相手（pair・all・red・blue・redHead・blueHand・seat2…、redEyes / blueEyes は本人の目から）。
    /// 会場の客・店員は crowd0…（crowd0Head・crowd0Eyes も）。Eye と Look（会場の部品と同じ座標 [m]。会場の無い試合は世界の座標）があれば、置いたカメラから写す（Look が無ければ On を目で追う。EyeTo・LookTo へ動く）。
    /// Az は水平の向きで、pair は 2 人の横（赤が左）から、1 人なら正面（相手の側）から測る。Zoom は Dist が無いときの、2 人が収まる距離への倍率。
    /// redCam / blueCam / seat2Cam は頭に付けたカメラ（頭の向きのまま。Gaze だけ相手へ目を向ける。倒れれば一緒に倒れる。Steady は揺れの収まりの速さ。Lift は頭の上へ持ち上げる高さ [m]。Tilt・Pan は下・左へ目を向ける角 [度]、To があればそこまで動かす）。Dim は会場の明るさの倍率、Lamp は手持ちの灯りの明るさ。
    /// Peel 1 は皮膚と服、2 は筋肉も外して描く（PeelSeat の席だけ、Ghost は外した物の薄さ）。Cut（redHead・blueLegs…）はその所を通る縦の面で切った断面（CutAz は面の向き、CutOff は面のずれ [m]）。
    /// Faces なら、両選手の顔に付けたカメラ（左が赤、右が青。<see cref="FaceCam"/>）を <c>&lt;名前&gt;.face.mp4</c> にも撮る。
    /// Hide（red・blue）はその選手の体を描かない（武器は残る。傷を隠す相手を外す）。referee は主審を旗ごと外す（回り込むカメラが主審の側へ行く撮り）。
    /// Spot（物理の座標 [m]。--clinic の記録の当たった点）があれば、向きは On のまま、その点を中心に写す。
    /// Path は 1 コマごとの行（試合の秒・カメラの場所 xyz・見る点 xyz・画角 [度]。物理の座標 [m]）。秒が同じ行が続く間は時間が止まり、カメラだけが動く。
    /// 速さもカメラもこの行のとおりで、From・To は行の始めと終わりの秒、Speed は音の消え方の目安にだけ使う。
    /// </summary>
    internal sealed record Take(string Name, float From, float To, float Speed = 1f, string On = "pair", float Az = 0f, float? AzTo = null, float El = 18f, float? ElTo = null,
        float? Dist = null, float? DistTo = null, float Zoom = 1f, float? ZoomTo = null, float Fov = 40f, float Rise = 0f, float Follow = 3f, float Shake = 1f, bool Fixed = false, float[]? Eye = null, float[]? Look = null, float[]? EyeTo = null, float[]? LookTo = null,
        float Dim = 1f, float Lamp = 0f, float LampAngle = 26f, float Gaze = 0.55f, float Steady = 9f, float Tilt = 0f, float? TiltTo = null, float Pan = 0f, float? PanTo = null, float Lift = 0f, int Peel = 0, int PeelSeat = -1, float Ghost = 0f, string? Cut = null, float CutAz = 0f, float CutOff = 0f, float[]? Spot = null, string? Hide = null, bool Faces = false, float[][]? Path = null);

    public static int Run(Options o)
    {
        ArgumentNullException.ThrowIfNull(o);
        var card = JsonSerializer.Deserialize<Card>(File.ReadAllText(o.Get("card") ?? throw new ArgumentException("--card <札.json> が要ります。")), Json)
            ?? throw new ArgumentException("札が空です。");
        if (o.Get("film") is { } directory)
        {
            Directory.CreateDirectory(directory);
            Film(card, directory, o);
            return 0;
        }

        if (o.Get("clinic") is { } clinic)
        {
            Clinic(card, clinic);
            return 0;
        }

        var range = (o.Get("seeds") ?? card.Seed.ToString(CultureInfo.InvariantCulture)).Split('-').Select(s => int.Parse(s, CultureInfo.InvariantCulture)).ToArray();
        using var writer = new StreamWriter(o.Get("out") ?? throw new ArgumentException("--out <x.jsonl> が要ります。"));
        for (var seed = range[0]; seed <= range[^1]; seed++)
        {
            writer.WriteLine(Scout(card with { Seed = seed }, o.Get("treat")));
            writer.Flush();
        }

        return 0;
    }

    /// <summary>団体（部門を指定すれば、その部門の決まりを重ねた団体: WVC の mma はダウンを数えない）。</summary>
    private static Organization OrgOf(string id, string? division)
    {
        var org = Organizations.Get(id);
        return division is null ? org : org.In(org.Division(division));
    }

    internal static BoxingGame Create(Card card, Func<BoxingCorners, BoxingCorners>? adjust = null)
    {
        var org = card.Org is { } id ? OrgOf(id, card.Division) : null;
        var fighters = card.Fighters.Select(f => f.Contains('@', StringComparison.Ordinal) ? WeaponExcitementLab.Named(f) : RankedPool.Find(f) ?? throw new ArgumentException($"選手 {f} がいません。"))
            .Select(f => WeaponExcitementLab.WithOverlay(f, card.Overlay)).Select(f => org is null ? f : OrgBouts.Equip(org, f)).ToArray(); // 候補の経路・教育を重ねて比べる（weaponexcitement の --overlay と同じファイル）
        var rules = MatchRules.Vfc with { Rounds = 1, RoundSeconds = card.Seconds, UnconsciousCountSeconds = card.OutCount, IntroSeconds = 0f, EndSeconds = 0f };
        var mood = card.Light ?? Organizations.Get(card.Mood).ArenaMood;
        if (fighters.Length > 2)
        {
            var seats = fighters.Select(RoyaleEntrant.From).ToList();
            return new BoxingGame(FighterTuning.Default, card.Seed, RoyaleCorners.From(seats) with { SettleSeconds = 0.5f, BreakActions = false, Packages = FighterPackageRef.Seats(fighters) }, rules, mood);
        }

        if (card.Wounds is not null && org is null)
        {
            throw new ArgumentException("wounds は団体（org）の試合でだけ使えます。");
        }

        var (red, blue) = (fighters[0], fighters[1]);
        var corners = CharacterBout.For(red, blue, card.Seed, referee: card.Referee) with { SettleSeconds = TvShowRules.SettleSeconds, BreakActions = false };
        if (org is not null)
        {
            var orgRules = TvShowRules.Rules(card.Rounds ?? org.Match.Rounds ?? 1, card.Break, org) with { IntroSeconds = card.Intro, EndSeconds = card.Outro };
            return new BoxingGame(seed: card.Seed, corners: (adjust ?? (c => c))(TvShowRules.Stage(corners, org) with { BreakActions = card.Routines, PlayerWounds = WoundsAt(card, 0), CpuWounds = WoundsAt(card, 1) }), rules: orgRules, mood: card.Light ?? org.ArenaMood);
        }

        if (WeaponAt(card, 0) is { } redWeapon)
        {
            corners = corners with { PlayerOffWeapon = null, PlayerWeapon = redWeapon, PlayerTwoHanded = WeaponCatalog.TwoHanded(redWeapon) || Weapon.IsFirearm(redWeapon), PlayerWeaponStyle = null, UseWeaponBots = true, RedBotStyle = red.Resolve(blue), RedControlStyle = null };
        }

        if (WeaponAt(card, 1) is { } blueWeapon)
        {
            corners = corners with { CpuOffWeapon = null, CpuWeapon = blueWeapon, CpuTwoHanded = WeaponCatalog.TwoHanded(blueWeapon) || Weapon.IsFirearm(blueWeapon), CpuWeaponStyle = null, UseWeaponBots = true, RedBotStyle = red.Resolve(blue), CpuControlStyle = null };
        }

        var ring = card.Ring switch
        {
            null => null,
            "boxing" => RingLayout.Boxing,
            "weapons" => RingLayout.Weapons,
            "cage" => RingLayout.Cage,
            "weaponscage" => RingLayout.WeaponsCage,
            "floor" => new RingLayout(10.1f, 2.817f, ArenaShape.OpenFloor) { Court = 7.5f }, // ロープも金網も無い板の間（剣の真剣勝負。刃を遮る物が無い）
            _ => throw new ArgumentException($"ring '{card.Ring}' は boxing|weapons|cage|weaponscage|floor のどれか。"),
        };
        corners = ring is null ? corners : corners with { Ring = ring.AtCorners() };
        corners = card.Still is null ? corners : corners with { RedBotStyle = card.Still.Contains(0) ? null : corners.RedBotStyle, UseWeaponBots = corners.UseWeaponBots && !card.Still.Contains(1), Player = card.Still.Contains(0) ? _ => new StandGuard() : corners.Player, Cpu = card.Still.Contains(1) ? _ => new StandGuard() : corners.Cpu };
        corners = card.Bare ? corners with { PlayerWear = BareHand(corners.PlayerWear), CpuWear = BareHand(corners.CpuWear) } : corners;
        corners = card.Venue is null ? corners : corners with { Venue = VenueFor(card) };
        return new BoxingGame(seed: card.Seed, corners: corners, rules: rules, mood: mood);
    }

    private static MiniRing.Weapons.HandWear BareHand(MiniRing.Weapons.HandWear wear) => wear == MiniRing.Weapons.HandWear.Glove ? MiniRing.Weapons.HandWear.None : wear;

    private static Venue VenueFor(Card card)
    {
        var venue = VenueCatalog.Load(card.Venue!);
        venue = card.Starts is { } starts ? venue with { Starts = starts } : venue;
        venue = card.Add is { } add ? venue with { Gimmicks = [.. venue.Gimmicks ?? [], .. add.Select(a => MiniRing.Gimmicks.PlacedGimmick.Resolve(new MiniRing.Gimmicks.GimmickPlacement(a.Name, a.Use, a.At)))] } : venue;
        return card.Without is null && card.Unarmed is null ? venue : venue with
        {
            Crowd = [.. (venue.Crowd ?? []).Select((c, i) => (Person: card.Unarmed?.Contains(i) == true ? c with { Weapon = null } : c, Index: i))
                .Where(c => card.Without?.Contains(c.Index) != true).Select(c => c.Person)],
        };
    }

    private static BodyWounds? WoundsAt(Card card, int seat) => card.Wounds is { } w && seat < w.Length && w[seat] is { } path
        ? JsonSerializer.Deserialize<BodyWounds>(File.ReadAllText(path), Json) ?? throw new ArgumentException($"欠損のファイル {path} が空です。")
        : null;

    private static WeaponKind? WeaponAt(Card card, int seat) => card.Weapons is { } w && seat < w.Length && w[seat] is { } name ? Enum.Parse<WeaponKind>(name, ignoreCase: true) : null;

    private static string Side(BoxingGame game, Fighter? fighter) => fighter is null ? "-" : CrowdIndex(game, fighter) is >= 0 and var i ? $"crowd{i}" : game.LabelOf(fighter);

    private static int CrowdIndex(BoxingGame game, Fighter fighter)
    {
        for (var i = 0; i < game.Crowd.Count; i++)
        {
            if (game.Crowd[i] == fighter)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>試合の出来事を集める（読むだけ）。</summary>
    private sealed class Ledger(BoxingGame game, float seconds)
    {
        private readonly MatchHighlights _highlights = new(matchSeconds: seconds);
        private readonly WeaponHighlights _weapons = new();
        private readonly bool[] _armed = [.. game.AllFighters.Select(f => f.Wields(BoxingGame.WeaponHand))];
        private readonly bool[] _down = new bool[game.AllFighters.Count];
        private readonly bool[] _dead = new bool[game.AllFighters.Count];
        private readonly CrowdAct[] _acts = new CrowdAct[game.Crowd.Count];
        private readonly bool[] _crowdDown = new bool[game.Crowd.Count];
        private readonly bool[] _crowdDead = new bool[game.Crowd.Count];

        private readonly string?[,] _moves = new string?[game.AllFighters.Count, 5];
        private readonly string[] _defenses = [.. game.AllFighters.Select(_ => "")];
        private int _round;
        private bool _break;

        public List<object[]> Events { get; } = [];

        /// <summary>握った武器の打撃 1 つごと: 時刻・打った席・部位・当たる速さ [m/s]・運んだ運動量 [kg·m/s]・頭の回り [rad/s]・壊れたセル・刃が斬ったセル。</summary>
        public List<object[]> Blows { get; } = [];

        /// <summary>意識が途切れた（立ち直りの線を割った）瞬間ごと: 時刻・席・足かせ（concussion / oxygen / tissue）・脳しんとう・脳の組織・脳の酸素の働き・失血の割合。</summary>
        public List<object[]> Outs { get; } = [];

        private readonly bool[] _out = new bool[game.AllFighters.Count];

        private int _calls;

        public int[] Hits { get; } = new int[game.AllFighters.Count];

        public void Observe(float t)
        {
            if (game.AllFighters.Count == 2)
            {
                _highlights.Observe(game, t, Dt);
                _weapons.Observe(game, t, Dt);
            }

            void Add(string kind, Fighter? who, float size, string note) => Events.Add([MathF.Round(t, 2), kind, Side(game, who), MathF.Round(size, 2), note]);
            if (_round != game.Round || _break != game.InBreak)
            {
                (_round, _break) = (game.Round, game.InBreak);
                Add(_break ? "break" : "round", null, _round, "");
            }

            Moves(Add);
            foreach (var hit in game.RecentHits)
            {
                Count(hit.Attacker);
                if (hit.Damage >= 8f)
                {
                    Add("hit", hit.Attacker, hit.Damage, $"{hit.Zone}{(hit.Kick ? " kick" : hit.Elbow ? " elbow" : "")} -> {Side(game, hit.Victim)}");
                }
            }

            foreach (var hit in game.WeaponHits)
            {
                Count(hit.Attacker);
                Blows.Add([MathF.Round(t, 2), game.SeatOf(hit.Attacker), hit.Part.ToString(), MathF.Round(hit.Speed, 2), MathF.Round(hit.Momentum, 2), MathF.Round(hit.HeadTwist, 1), hit.Cells, hit.CutCells]);
                if (hit.Damage >= 8f)
                {
                    Add("strike", hit.Attacker, hit.Damage, $"{hit.Part} -> {Side(game, hit.Victim)}");
                }
            }

            foreach (var sever in game.RecentSevers)
            {
                Add("sever", sever.Victim, sever.Strength, sever.Victim is { } v && sever.Body >= 0 ? v.KindOf(sever.Body).ToString() : "");
            }

            foreach (var broken in game.BrokenBones)
            {
                Add("bone", broken.Victim, 1f, $"{broken.Part} {broken.Source}");
            }

            foreach (var shatter in game.RecentShatters)
            {
                if (shatter.Break is { } snapped && WeaponBreakSound.Loudness(snapped) is > 0.1f and var loud)
                {
                    Add("broke", null, loud, $"material {snapped.Material}, {snapped.Piece.Length * 100f:0} cm off");
                }
            }

            foreach (var clash in game.PlasmaClashes.Where(c => c.Fresh))
            {
                Add("plasma", null, clash.ApproachSpeed, "");
            }

            for (; _calls < game.PointCalls.Count; _calls++)
            {
                var call = game.PointCalls[_calls];
                Add("call", call.Fighter, call.Point ? 1f : 0f, call.Name);
            }

            foreach (var shot in game.Shots)
            {
                Add("shot", shot.Shooter, 1f, "");
            }

            foreach (var bullet in game.BulletHits.Where(b => b.Victim is not null))
            {
                Add("bullet", bullet.Shooter, bullet.Speed, $"{bullet.Part} {bullet.Outcome} -> {Side(game, bullet.Victim)}");
            }

            for (var i = 0; i < game.Crowd.Count; i++)
            {
                var (npc, mind) = (game.Crowd[i], game.CrowdMinds[i]);
                if (_acts[i] != mind.Act)
                {
                    Add("act", npc, mind.Grudge, $"{mind.Act} at {(mind.Offender >= 0 ? Side(game, game.AllFighters[mind.Offender]) : "-")}");
                    _acts[i] = mind.Act;
                }

                var fallen = npc.State != FighterState.Standing;
                if (fallen != _crowdDown[i])
                {
                    Add(fallen ? "down" : "up", npc, npc.Consciousness, "");
                    _crowdDown[i] = fallen;
                }

                if (npc.IsDead && !_crowdDead[i])
                {
                    Add("dead", npc, 1f, npc.DeathCause ?? "");
                    _crowdDead[i] = true;
                }
            }

            foreach (var e in game.RecentEliminations)
            {
                Add("out", e.Fighter, 1f, $"{e.Cause} by {Side(game, e.By)}");
            }

            for (var i = 0; i < game.AllFighters.Count; i++)
            {
                var f = game.AllFighters[i];
                var armed = f.Wields(BoxingGame.WeaponHand);
                if (_armed[i] && !armed)
                {
                    Add("disarmed", f, 1f, "");
                }

                _armed[i] = armed;
                var mind = f.ConsciousnessBreakdown();
                var lost = !f.IsDead && mind.Limiter != "none";
                if (lost && !_out[i])
                {
                    Outs.Add([MathF.Round(t, 2), i, mind.Limiter, MathF.Round(mind.Concussion, 2), MathF.Round(mind.BrainTissue, 2), MathF.Round(mind.BrainWork, 2), MathF.Round(mind.BloodLoss, 3)]);
                }

                _out[i] = lost;
                var down = f.State != FighterState.Standing;
                if (down != _down[i])
                {
                    Add(down ? "down" : "up", f, f.Consciousness, "");
                }

                _down[i] = down;
                if (f.IsDead && !_dead[i])
                {
                    Add("dead", f, 1f, f.DeathCause?.ToString() ?? "");
                }

                _dead[i] = f.IsDead;
            }
        }

        /// <summary>選手が出した技と守りの始まり（ボットが出している物を読むだけ。語りで技の名前を言うため）。</summary>
        private void Moves(Action<string, Fighter?, float, string> add)
        {
            for (var i = 0; i < game.AllFighters.Count; i++)
            {
                var f = game.AllFighters[i];
                var control = Mind(game.ControlFor(f));
                void Slot(int slot, string? name)
                {
                    name ??= "";
                    if ((_moves[i, slot] ?? "") != name)
                    {
                        _moves[i, slot] = name;
                        if (name.Length > 0)
                        {
                            add("move", f, slot, name);
                        }
                    }
                }

                var defense = "";
                switch (control)
                {
                    case Bots.BoxerBot b:
                        Slot(0, b.CurrentTechnique(Hand.Left)?.ToString());
                        Slot(1, b.CurrentTechnique(Hand.Right)?.ToString());
                        Slot(2, b.CurrentKick is { } kick ? $"kick {kick}" : null);
                        Slot(3, b.CurrentElbow is { } elbow ? $"elbow {elbow}" : null);
                        defense = b.CurrentDefense == Bots.Defense.None ? "" : b.CurrentDefense.ToString();
                        break;
                    case Bots.SwordsmanBot s:
                        Slot(4, s.Current?.Name);
                        defense = s.PlanIsCurrent && s.Plan is { } plan ? plan.Blocked ? "Parry" : "Evade" : "";
                        break;
                }

                if (_defenses[i] != defense)
                {
                    _defenses[i] = defense;
                    if (defense.Length > 0)
                    {
                        add("defend", f, 0f, defense);
                    }
                }
            }
        }

        private static IFighterControl? Mind(IFighterControl? control) => control switch
        {
            Bots.GroundStriker g => Mind(g.Inner),
            Bots.DisarmedFallback d => Mind(d.Disarmed ? d.Fists : d.Armed),
            Bots.JujutsuBot j => Mind(j.Inner),
            _ => control,
        };

        private void Count(Fighter attacker)
        {
            if (game.SeatOf(attacker) is >= 0 and var seat)
            {
                Hits[seat]++;
            }
        }

        public object[] Finish()
        {
            _highlights.Finish();
            _weapons.Finish();
            return [.. Events, .. _highlights.Events.Concat(_weapons.Events).Where(e => e.Kind is not (HighlightKind.Graze or HighlightKind.VoxelLoss)).Select(e =>
                (object)new object[] { MathF.Round(e.Time, 2), $"*{e.Kind}", e.Red ? game.LabelOf(game.Player) : game.LabelOf(game.Cpu), MathF.Round(e.Intensity, 2), e.Note })];
        }
    }

    /// <summary>1 試合の体の記録: 当たり 1 つごとの速さ・力・圧力・削れた材質（<c>名前.hits.csv</c>）と、60 分の 1 秒ごとの両者の心拍・血圧・失った血・脳の血・脳しんとう・張り・頭と切っ先の速さ（<c>名前.body.csv</c>）。</summary>
    private static void Clinic(Card card, string path)
    {
        using var game = Create(card);
        var log = new Diagnostics.HitLog(game);
        using var record = new FeatureRecord(game, path, [.. card.Fighters.Select(f => RankedPool.Find(f)!)]);
        using var body = new StreamWriter(path + ".body.csv");
        body.WriteLine("t,seat,heart,pressure,blood_lost,brain_perfusion,concussion,consciousness,tone,stamina,core,head_x,head_y,head_z,head_spin,tip_speed,hip_y,state");
        using var official = new StreamWriter(path + ".official.csv"); // 主審の合図（いない試合では見出しだけ）
        official.WriteLine("t,word,lawless");
        var last = new Dictionary<int, (Vector3 Tip, Quaternion Head)>();
        var t = 0f;
        for (var i = 1; !game.MatchOver && t < card.Seconds + 3f; i++)
        {
            game.Step(default, Dt);
            t = i * Dt;
            log.Record(t);
            record.Record(i, t);
            foreach (var word in OfficialWhistle.Gather(game))
            {
                official.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{t:0.000},{word},{game.Lawless}"));
            }

            if (i % 4 != 0)
            {
                continue;
            }

            foreach (var f in game.AllFighters)
            {
                // 速さは 60 分の 1 秒の間の動きから。切っ先は、武器の格子の長い軸の、手から遠い方の端
                var head = Quaternion.CreateFromRotationMatrix(Matrix4x4.CreateWorld(Vector3.Zero, Axis(f.Voxels!.Layers.First(p => p.Kind == BodyPartKind.Head).Body.GridToWorld(), 2), Axis(f.Voxels!.Layers.First(p => p.Kind == BodyPartKind.Head).Body.GridToWorld(), 1)));
                var tip = game.WeaponOf(f) is { } weapon ? TipOf(weapon.Body, f.GloveCenter(Hand.Right)) : f.GloveCenter(Hand.Right);
                var seat = game.SeatOf(f);
                var (oldTip, oldHead) = last.GetValueOrDefault(seat, (tip, head));
                last[seat] = (tip, head);
                var spin = 2f * MathF.Acos(Math.Clamp(MathF.Abs(Quaternion.Dot(oldHead, head)), 0f, 1f)) * 60f;
                var tipSpeed = Vector3.Distance(tip, oldTip) * 60f;

                body.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{t:0.0000},{game.SeatOf(f)},{f.HeartRate:0.0},{f.ArterialPressure:0.000},{f.BloodLoss:0.0000},{f.BrainPerfusion:0.000},{f.Concussion:0.000},{f.Consciousness:0.000},{f.Tone:0.000},{f.Stamina:0.000},{f.Core:0.000},{f.HeadPosition.X:0.000},{f.HeadPosition.Y:0.000},{f.HeadPosition.Z:0.000},{spin:0.00},{tipSpeed:0.00},{f.PelvisPosition.Y:0.000},{f.State}"));
            }
        }

        File.WriteAllText(path + ".hits.csv", Diagnostics.HitLogReport.Csv(Diagnostics.HitLogReport.Filter(log.Events, 0f, t, ["hits", "cuts", "bones", "ko"], "both")));
        Console.WriteLine($"{path}: {t:0.00} s, {log.Events.Count} events");
    }

    private static Vector3 Axis(Matrix4x4 m, int row) => Vector3.Normalize(row == 1 ? new Vector3(m.M21, m.M22, m.M23) : new Vector3(m.M31, m.M32, m.M33));

    private static Vector3 TipOf(Aigis.Physics.Voxels.VoxelBody body, Vector3 hand)
    {
        var grid = body.Grid;
        var size = new Vector3(grid.Dimensions.X, grid.Dimensions.Y, grid.Dimensions.Z);
        var mid = new Vector3(0.5f); // GridToWorld は格子の箱を 0〜1 とする
        var axis = size.X >= size.Y && size.X >= size.Z ? new Vector3(mid.X, 0f, 0f) : size.Y >= size.Z ? new Vector3(0f, mid.Y, 0f) : new Vector3(0f, 0f, mid.Z);
        var (a, b) = (Vector3.Transform(mid + axis, body.GridToWorld()), Vector3.Transform(mid - axis, body.GridToWorld()));
        return Vector3.Distance(a, hand) > Vector3.Distance(b, hand) ? a : b;
    }

    /// <summary>
    /// 勝ち抜きの試合の間の治療（止血・輸血・新しい武器。失ったセルと折れた骨は戻らない）: 終わった試合の体から欠損を <paramref name="prefix"/>.&lt;種&gt;.&lt;席&gt;.json に書き、
    /// その欠損を負って始める体が次の試合に出られるか（立てる・武器を持てる）を、始めの体を作って見る。死んだ選手は null。
    /// </summary>
    private static object?[] Treat(BoxingGame game, Card card, string prefix)
    {
        var wounds = game.AllFighters.Select(f => f.IsDead ? null : game.WoundsOf(f)).ToArray();
        using var next = Create(card with { Wounds = null }, c => c with { PlayerWounds = wounds[0], CpuWounds = wounds[1] });
        return [.. wounds.Select((w, seat) =>
        {
            if (w is null)
            {
                return null;
            }

            File.WriteAllText(string.Create(CultureInfo.InvariantCulture, $"{prefix}.{card.Seed}.{seat}.json"), JsonSerializer.Serialize(w, Json));
            var (stands, holds) = next.Fitness(seat == 0 ? next.Player : next.Cpu);
            return (object)new { stands, holds, lost = w.LostCells, cuts = w.Cuts.Count };
        })];
    }

    private static string Scout(Card card, string? treat)
    {
        using var game = Create(card);
        var ledger = new Ledger(game, card.Seconds);
        var t = 0f;
        for (var i = 1; !game.MatchOver && t < card.Seconds + 3f; i++)
        {
            game.Step(default, Dt);
            t = i * Dt;
            ledger.Observe(t);
        }

        return JsonSerializer.Serialize(new
        {
            seed = card.Seed,
            winner = WinnerOf(game),
            seat = SeatOfWinner(game),
            finish = game.Decision ?? game.Message,
            time = MathF.Round(t, 2),
            hits = ledger.Hits,
            blows = ledger.Blows,
            outs = ledger.Outs,
            lost = game.AllFighters.Select(f => MathF.Round(f.BloodLoss, 3)).ToArray(),
            left = game.AllFighters.Select(f => MathF.Round(f.Consciousness, 2)).ToArray(),
            checksum = game.StateChecksum().ToString("x16", CultureInfo.InvariantCulture),
            events = ledger.Finish(),
            fit = treat is null ? null : Treat(game, card, treat),
        }, Json);
    }

    /// <summary>勝った席（同じ選手どうしの試合でも分かるように。引き分けは -1）。</summary>
    private static int SeatOfWinner(BoxingGame game) => game.AllFighters.Count > 2
        ? game.Winner is { } w ? game.SeatOf(w) : -1
        : game.PlayerWins > game.CpuWins ? 0 : game.CpuWins > game.PlayerWins ? 1 : -1;

    private static string WinnerOf(BoxingGame game) => game.AllFighters.Count > 2
        ? game.Winner is { } w ? game.LabelOf(w) : "draw"
        : game.PlayerWins > game.CpuWins ? game.LabelOf(game.Player) : game.CpuWins > game.PlayerWins ? game.LabelOf(game.Cpu) : "draw";

    /// <summary>1 本の撮りの書き出し先とカメラの状態。</summary>
    private sealed class Reel : IDisposable
    {
        private readonly string _silent;
        private readonly string _path;
        private readonly Process _ffmpeg;
        private readonly Process? _faces;
        private readonly StreamWriter _track;
        private readonly StreamWriter _camera;
        private readonly float[] _audio;
        private readonly SiteStem _site;
        private readonly int _fps;
        private int _frames;
        private Vector3 _mid;
        private float _reach;
        private float _yaw;
        private float _lift;
        private float _jolt;

        public Reel(Take take, string directory, int width, int height, int fps)
        {
            (Take, _fps) = (take, fps);
            _path = Path.Combine(directory, take.Name + ".mp4");
            _silent = Path.Combine(directory, take.Name + ".silent.mp4");
            _ffmpeg = Process.Start(new ProcessStartInfo("ffmpeg", $"-y -loglevel error -f rawvideo -pix_fmt rgba -s {width}x{height} -r {fps} -i - -c:v libx264 -pix_fmt yuv420p -crf 15 -preset veryfast \"{_silent}\"")
            { RedirectStandardInput = true, UseShellExecute = false }) ?? throw new IOException("ffmpeg を起動できません。");
            _faces = !take.Faces ? null : Process.Start(new ProcessStartInfo("ffmpeg", $"-y -loglevel error -f rawvideo -pix_fmt rgba -s {FacePixels}x{2 * FacePixels} -r {fps} -i - -c:v libx264 -pix_fmt yuv420p -crf 15 -preset veryfast \"{Path.Combine(directory, take.Name + ".face.mp4")}\"")
            { RedirectStandardInput = true, UseShellExecute = false }) ?? throw new IOException("ffmpeg を起動できません。");
            _track = new StreamWriter(Path.Combine(directory, take.Name + ".track.csv"));
            _camera = new StreamWriter(Path.Combine(directory, take.Name + ".cam.csv"));
            _camera.WriteLine(FeatureRecord.CameraHeader);
            if (take.Path is { } path && (path.Length == 0 || path.Any(row => row.Length != 8 || !row.All(float.IsFinite)) || path.Zip(path.Skip(1)).Any(p => p.Second[0] < p.First[0])))
            {
                throw new ArgumentException($"撮り {take.Name} の path は、秒の順の [秒, 場所 xyz, 見る点 xyz, 画角] の行です。");
            }

            _audio = new float[(int)(((take.Path is { } rows ? rows.Length / (float)fps : (take.To - take.From) / take.Speed) + 3f) * HitSound.SampleRate)];
            _site = new SiteStem(_audio, live: false);
        }

        public Take Take { get; }

        public Vector3 EarRight { get; private set; }

        /// <summary>試合の秒 <paramref name="t"/> が、撮りの何秒目か（<see cref="Take.Path"/> なら、その秒に届いた最初のコマ）。</summary>
        private float At(float t)
        {
            if (Take.Path is not { } path)
            {
                return (t - Take.From) / Take.Speed;
            }

            if (t < path[0][0])
            {
                return -1f;
            }

            var (lo, hi) = (0, path.Length);
            while (lo < hi)
            {
                var mid = (lo + hi) / 2;
                (lo, hi) = path[mid][0] < t ? (mid + 1, hi) : (lo, mid);
            }

            return lo / (float)_fps;
        }

        /// <summary>時刻 <paramref name="t"/>（試合の秒）の音。撮りの始めより前の音は入れない。</summary>
        public void Sound(float t, byte[] pcm)
        {
            if (At(t) is >= 0f and var at)
            {
                VideoMaker.Mix(_audio, pcm, at, 1f);
            }
        }

        public void SiteSound(float t, byte[] stereo)
        {
            if (At(t) is >= 0f and var at)
            {
                _site.Add(stereo, at);
            }
        }

        public void Strike(float loudness) => _site.Strike(loudness);

        public void Jolt(float damage) => _jolt = MathF.Min(1f, _jolt + (damage / 60f));

        public void Advance(float t) => _site.Advance(MathF.Max(0f, At(t)), Dt / Take.Speed);

        public bool Wants(float t) => Take.Path is { } path ? _frames < path.Length && path[_frames][0] <= t + 1e-4f : _frames / (float)_fps <= At(t) + 1e-4f && t < Take.To;

        /// <summary>顔のカメラの 1 枚の一辺 [px]（赤が上、青が下の 2 枚を縦に並べて 1 本にする）。</summary>
        internal const int FacePixels = 360;

        public void Write(BoxingGame game, float t, HeadlessRenderer renderer, HeadlessRenderer? faces, float aspect, int width, int height)
        {
            var (vp, eye) = Camera(game, aspect);
            EarRight = SceneAcoustics.RightOf(vp);
            ShowAs(game, eye);
            var instances = new List<PrimitiveInstance>();
            var lines = new List<DebugLine>();
            BoxingRenderer.Fill(game, showTargetGhosts: false, instances, lines);
            _ffmpeg.StandardInput.BaseStream.Write(renderer.RenderPrimitiveScene(ArenaLook.BackgroundOf(game), vp, instances, lines, [], particles: game.BuildParticles(), decals: game.BuildDecals(),
                lighting: game.BuildLighting(), shadow: game.BuildShadow(), cameraPosition: eye, postProcess: game.BuildPostProcess(), voxels: game.BuildVoxelVolumes()));
            if (_faces is { } film)
            {
                foreach (var fighter in new[] { game.Player, game.Cpu })
                {
                    var (faceVp, faceEye) = FaceCam.Default.Camera(game, fighter, 1f);
                    film.StandardInput.BaseStream.Write((faces ?? throw new InvalidOperationException("顔のカメラの描き手がありません。")).RenderPrimitiveScene(ArenaLook.BackgroundOf(game), faceVp, instances, lines, [], particles: game.BuildParticles(), decals: game.BuildDecals(),
                        lighting: game.BuildLighting(), shadow: game.BuildShadow(), cameraPosition: faceEye, postProcess: game.BuildPostProcess(), voxels: game.BuildVoxelVolumes()));
                }
            }

            _track.Write(string.Create(CultureInfo.InvariantCulture, $"{_frames},{t:0.000}"));
            foreach (var f in game.AllFighters)
            {
                var clip = Vector4.Transform(new Vector4(DisplaySpace.Standard.Point(f.HeadPosition + new Vector3(0f, 0.2f, 0f)), 1f), vp);
                var (x, y) = clip.W > 1e-4f ? (((clip.X / clip.W) + 1f) * 0.5f * width, ((clip.Y / clip.W) + 1f) * 0.5f * height) : (-1f, -1f);
                _track.Write(string.Create(CultureInfo.InvariantCulture, $",{x:0},{y:0},{f.Consciousness:0.00},{f.Stamina:0.00},{f.BloodLoss:0.00},{f.State}"));
            }

            _track.WriteLine();
            _camera.WriteLine(FeatureRecord.CameraLine(_frames, t, vp));
            _frames++;
        }

        private Quaternion _turn = Quaternion.Identity;
        private Vector3 _head;
        private Vector3 _forward;

        /// <summary>この撮りの見せ方（本人の頭を消す・暗さと灯り・体の中）を、描く直前に決める。</summary>
        private void ShowAs(BoxingGame game, Vector3 eye)
        {
            var cam = Take.On.EndsWith("Cam", StringComparison.Ordinal);
            game.EyesOf = cam ? Subject(game, Take.On).Self : null;
            game.Unseen = Take.Hide switch { null => null, "referee" => game.Official, var hidden => Subject(game, hidden).Self };
            game.StageDim = Take.Dim;
            game.ViewLamp = Take.Lamp > 0f ? (cam ? _head + (_forward * 0.4f) + new Vector3(0f, 0.12f, 0f) : DisplaySpace.Standard.ToPhysics(eye), cam ? _forward : Vector3.Normalize(_mid - DisplaySpace.Standard.ToPhysics(eye)), Take.Lamp, Take.LampAngle) : null;
            (Vector3, Vector3)? cut = null;
            if (Take.Cut is { } where)
            {
                var (self, other) = Subject(game, where);
                var facing = Vector3.Normalize(((other.ChestPosition - self.ChestPosition) with { Y = 0f }) + new Vector3(0f, 0f, 1e-4f));
                var normal = Vector3.Transform(facing, Quaternion.CreateFromAxisAngle(Vector3.UnitY, Take.CutAz * MathF.PI / 180f));
                var at = where.EndsWith("Head", StringComparison.Ordinal) ? self.HeadPosition : where.EndsWith("Legs", StringComparison.Ordinal) ? self.PelvisPosition - new Vector3(0f, 0.4f, 0f) : self.ChestPosition;
                cut = (at + (normal * Take.CutOff), normal);
            }

            game.Anatomy = Take.Peel > 0 || cut is not null ? (_anatomy ??= new MiniRing.Voxels.AnatomyView { Depth = Take.Peel, Seat = Take.PeelSeat, Ghost = Take.Ghost }) : null;
            if (_anatomy is not null)
            {
                _anatomy.Cut = cut;
            }
        }

        private MiniRing.Voxels.AnatomyView? _anatomy;

        /// <summary>頭に付けたカメラ: 頭の姿勢を追い、意識があるほど相手へ目を向ける。気を失えば頭のままに転がる。</summary>
        private (Matrix4x4 ViewProjection, Vector3 Eye) HeadCamera(BoxingGame game, float aspect, float dt, bool first)
        {
            var (self, other) = Subject(game, Take.On);
            var head = self.Voxels!.Layers.First(p => p.Kind == BodyPartKind.Head).Body.GridToWorld();
            var (right, up, forward) = (Vector3.Normalize(new Vector3(head.M11, head.M12, head.M13)), Vector3.Normalize(new Vector3(head.M21, head.M22, head.M23)), Vector3.Normalize(new Vector3(head.M31, head.M32, head.M33)));
            _ = right;
            var target = other.ChestPosition + new Vector3(0f, 0.15f, 0f) - self.HeadPosition;
            var gaze = self.IsDead ? 0f : Take.Gaze * Math.Clamp(self.Consciousness, 0f, 1f);
            var dir = Vector3.Normalize(Vector3.Lerp(forward, Vector3.Normalize(target), gaze));
            var turned = Math.Clamp(_frames * Take.Speed / (_fps * MathF.Max(0.01f, Take.To - Take.From)), 0f, 1f);
            var (tilt, pan) = (float.Lerp(Take.Tilt, Take.TiltTo ?? Take.Tilt, turned), float.Lerp(Take.Pan, Take.PanTo ?? Take.Pan, turned));
            var side = Vector3.Cross(dir, Vector3.UnitY);
            if (side.LengthSquared() > 1e-4f && (tilt != 0f || pan != 0f))
            {
                dir = Vector3.Transform(dir, Quaternion.CreateFromAxisAngle(Vector3.UnitY, pan * MathF.PI / 180f) * Quaternion.CreateFromAxisAngle(Vector3.Normalize(side), -tilt * MathF.PI / 180f));
            }

            var turn = Quaternion.CreateFromRotationMatrix(Matrix4x4.CreateWorld(Vector3.Zero, dir, Vector3.Normalize(Vector3.Lerp(up, Vector3.UnitY, 0.6f * gaze))));
            var rate = 1f - MathF.Exp(-Take.Steady * dt);
            _turn = first ? turn : Quaternion.Slerp(_turn, turn, rate);
            _head = first ? self.HeadPosition : Vector3.Lerp(_head, self.HeadPosition, 1f - MathF.Exp(-26f * dt));
            _forward = Vector3.Transform(-Vector3.UnitZ, _turn);
            var top = Vector3.Transform(Vector3.UnitY, _turn);
            var from = _head + (_forward * 0.05f) + (top * (0.03f + Take.Lift));
            return DisplaySpace.Standard.Camera(from, from + _forward, top, Take.Fov * MathF.PI / 180f, aspect, 0.01f, 160f);
        }

        private static (Fighter Self, Fighter Other) Subject(BoxingGame game, string on)
        {
            if (on.StartsWith("crowd", StringComparison.Ordinal))
            {
                var npc = game.Crowd[int.Parse(on.AsSpan(5, 1), CultureInfo.InvariantCulture)];
                return (npc, Vector3.Distance(npc.ChestPosition, game.Player.ChestPosition) < Vector3.Distance(npc.ChestPosition, game.Cpu.ChestPosition) ? game.Player : game.Cpu);
            }

            if (on.StartsWith("seat", StringComparison.Ordinal))
            {
                var self = game.AllFighters[int.Parse(on.AsSpan(4, 1), CultureInfo.InvariantCulture)];
                return (self, game.TargetOf(self));
            }

            return on.StartsWith("red", StringComparison.Ordinal) ? (game.Player, game.Cpu) : (game.Cpu, game.Player);
        }

        private (Matrix4x4 ViewProjection, Vector3 Eye) Camera(BoxingGame game, float aspect)
        {
            var span = MathF.Max(1e-3f, (Take.To - Take.From) / Take.Speed);
            var p = Math.Clamp(_frames / (span * _fps), 0f, 1f);
            var ease = p * p * (3f - (2f * p));
            float Lerp(float from, float? to) => from + (((to ?? from) - from) * ease);
            var dt = 1f / _fps;
            var first = _frames == 0;
            if (Take.Path is { } path)
            {
                var row = path[Math.Min(_frames, path.Length - 1)];
                _mid = new Vector3(row[4], row[5], row[6]);
                return DisplaySpace.Standard.Camera(TvDirector.InsideCage(game.Layout, new Vector3(row[1], row[2], row[3])), _mid, Vector3.UnitY, row[7] * MathF.PI / 180f, aspect, 0.02f, 30f, TvDirector.CameraMargin);
            }

            if (Take.On.EndsWith("Cam", StringComparison.Ordinal))
            {
                return HeadCamera(game, aspect, dt, first);
            }

            Vector3 mid;
            float reach, yaw;
            if (Take.Eye is { } placed)
            {
                Vector3 Point(float[] from, float[]? to) => Vector3.Lerp(new(from[0], from[1], from[2]), to is null ? new(from[0], from[1], from[2]) : new(to[0], to[1], to[2]), ease);
                var target = Take.Look is { } fixedLook ? Point(fixedLook, Take.LookTo)
                    : Take.On is "pair" or "all" ? (game.Player.ChestPosition + game.Cpu.ChestPosition) * 0.5f : Subject(game, Take.On).Self.ChestPosition;
                _mid = first || Take.Look is not null ? target : CameraFollow.DampTarget(_mid, target, Take.Follow, dt);
                var origin = game.Venue is null || Take.Look is null ? Vector3.Zero : new Vector3(0f, game.Ring.SurfaceHeight, 0f);
                return DisplaySpace.Standard.Camera(Point(placed, Take.EyeTo) + new Vector3(0f, game.Venue is null ? 0f : game.Ring.SurfaceHeight, 0f), _mid + origin + new Vector3(0f, Take.Rise, 0f), Vector3.UnitY, Take.Fov * MathF.PI / 180f, aspect, 0.03f, 160f);
            }

            if (Take.On is "pair" or "all")
            {
                var people = Take.On == "all" ? game.AllFighters.Where(game.InPlay).DefaultIfEmpty(game.Player) : [game.Player, game.Cpu];
                var points = people.SelectMany(f => new[] { f.HeadPosition, f.PelvisPosition }).Select(v => v with { Y = MathF.Max(v.Y, game.Ring.SurfaceHeight - 4f) }).ToArray();
                var (min, max) = (points.Aggregate(Vector3.Min), points.Aggregate(Vector3.Max));
                mid = (min + max) * 0.5f;
                var axis = (game.Cpu.ChestPosition - game.Player.ChestPosition) with { Y = 0f };
                var side = axis.LengthSquared() > 1e-6f ? Vector3.Normalize(Vector3.Cross(axis, Vector3.UnitY)) : -Vector3.UnitX;
                side = game.Venue?.ViewDirection is { } view ? CameraFollow.SideStageDirection(view, axis, 0.52f) : Take.On == "all" ? -Vector3.UnitZ : side;
                yaw = MathF.Atan2(side.X, side.Z);
                if (!first && MathF.Abs(MathF.IEEERemainder(yaw - _yaw, 2f * MathF.PI)) > 1.745f)
                {
                    yaw += MathF.PI; // 入れ替わったら反対の側から撮り続ける（半周まわらない）
                }

                var spread = MathF.Max(MathF.Max(max.X - min.X, max.Z - min.Z), (max.Y - min.Y) * 1.5f);
                reach = Take.Dist is { } fixedReach ? Lerp(fixedReach, Take.DistTo) : MathF.Max(2.6f, (spread + 1.5f) / 1.3f) * Lerp(Take.Zoom, Take.ZoomTo);
            }
            else
            {
                var (self, other) = Subject(game, Take.On);
                var facing = (other.ChestPosition - self.ChestPosition) with { Y = 0f };
                yaw = MathF.Atan2(facing.X, facing.Z);
                if (Take.On.EndsWith("Eyes", StringComparison.Ordinal))
                {
                    var forward = Vector3.Normalize(other.ChestPosition - self.HeadPosition + new Vector3(0f, 0.1f, 1e-4f));
                    _mid = first ? self.HeadPosition : CameraFollow.DampTarget(_mid, self.HeadPosition, 14f, dt);
                    var from = _mid + (forward * 0.17f) + new Vector3(0f, 0.04f, 0f);
                    return DisplaySpace.Standard.Camera(from, from + forward, Vector3.UnitY, Take.Fov * MathF.PI / 180f, aspect, 0.01f, 160f);
                }

                mid = Take.On.EndsWith("Head", StringComparison.Ordinal) ? self.HeadPosition
                    : Take.On.EndsWith("Hand", StringComparison.Ordinal) ? self.GloveCenter(Hand.Right)
                    : Take.On.EndsWith("Legs", StringComparison.Ordinal) ? self.PelvisPosition - new Vector3(0f, 0.45f, 0f) : (self.ChestPosition + self.PelvisPosition) * 0.5f;
                reach = Lerp(Take.Dist ?? 2.6f, Take.DistTo);
            }

            mid = Take.Spot is { } spot ? new Vector3(spot[0], spot[1], spot[2]) : mid;
            if (first)
            {
                (_mid, _reach, _yaw) = (mid, reach, yaw);
            }
            else if (!Take.Fixed)
            {
                _mid = CameraFollow.DampTarget(_mid, mid, Take.Follow, dt);
                _yaw = CameraFollow.DampYaw(_yaw, yaw, 0.5f, dt);
                _reach = Take.Dist is null ? _reach + ((reach - _reach) * CameraFollow.Blend(reach > _reach ? 3f : 0.7f, dt)) : reach;
            }

            var (az, el) = (_yaw + (Lerp(Take.Az, Take.AzTo) * MathF.PI / 180f), Lerp(Take.El, Take.ElTo) * MathF.PI / 180f);
            var look = _mid + new Vector3(0f, Take.Rise, 0f);
            var eye = look + (new Vector3(MathF.Sin(az) * MathF.Cos(el), MathF.Sin(el), MathF.Cos(az) * MathF.Cos(el)) * _reach);
            eye.Y = MathF.Max(eye.Y, game.Venue is null ? game.Ring.SurfaceHeight + 0.12f : eye.Y);
            if (game.Venue is not null)
            {
                var need = CameraFollow.OcclusionLift(eye, [look], VideoMaker.OccludersOf(game), 0.25f, 0.6f * _reach);
                _lift = first ? need : _lift + ((need - _lift) * CameraFollow.Blend(need > _lift ? 4f : 0.8f, dt));
                eye.Y += _lift;
            }
            else
            {
                eye = TvDirector.InsideCage(game.Layout, eye);
            }

            if (Take.Shake > 0f && _jolt > 1e-3f)
            {
                var s = _jolt * _jolt * Take.Shake * 0.02f * _reach;
                look += new Vector3(MathF.Sin(_frames * 2.1f), MathF.Sin((_frames * 2.7f) + 1f), MathF.Sin((_frames * 1.7f) + 2f)) * s;
                _jolt *= MathF.Exp(-5f * dt);
            }

            var fov = Take.Fov * MathF.PI / 180f;
            return game.Venue is null
                ? DisplaySpace.Standard.Camera(eye, look, Vector3.UnitY, fov, aspect, 0.02f, 30f, TvDirector.CameraMargin)
                : DisplaySpace.Standard.Camera(eye, look, Vector3.UnitY, fov, aspect, 0.05f, 160f);
        }

        public void Dispose()
        {
            _ffmpeg.StandardInput.Close();
            _ffmpeg.WaitForExit();
            _ffmpeg.Dispose();
            _faces?.StandardInput.Close();
            _faces?.WaitForExit();
            _faces?.Dispose();
            _track.Dispose();
            _camera.Dispose();
            _site.Finish();
            var wav = Path.ChangeExtension(_path, ".wav");
            VideoMaker.WriteWav(wav, _audio, _frames / (float)_fps, _site.Side);
            using var mux = Process.Start("ffmpeg", $"-y -loglevel error -i \"{_silent}\" -i \"{wav}\" -c:v copy -c:a aac -b:a 256k \"{_path}\"");
            mux.WaitForExit();
            File.Delete(_silent);
            Console.WriteLine($"{_path}: {_frames} frames");
        }
    }

    private static void Film(Card card, string directory, Options o)
    {
        var (width, height, fps) = (o.Int("width", 1920, min: 64), o.Int("height", 1080, min: 64), o.Int("fps", 60, min: 1));
        var only = o.Get("only")?.Split(',');
        var waiting = new Queue<Take>((card.Takes ?? []).Where(t => only is null || only.Contains(t.Name)).OrderBy(t => t.From));
        var end = waiting.Count == 0 ? card.Seconds + 6f : waiting.Max(t => t.To);
        var watch = Stopwatch.StartNew();
        using var game = Create(card);
        game.CornerColors = card.Corners;
        game.StageSupersample = o.Float("supersample", 1f, min: 0.25f);
        VideoMaker.Dress(game, card.Attire, card.Org is { } host ? Organizations.Get(host) : Organization.Default, VideoMaker.PbdCloth(card.Cloth));
        game.Hall = HallOf(card, game.Layout);
        using var renderer = new HeadlessRenderer((uint)width, (uint)height);
        using var faces = waiting.Any(t => t.Faces) ? new HeadlessRenderer(Reel.FacePixels, Reel.FacePixels) : null;
        var ledger = new Ledger(game, card.Seconds);
        var reels = new List<Reel>();
        var impacts = new ImpactAudio();
        var plasma = new PlasmaAudio();
        var site = new SiteAudio();
        var earRight = Vector3.Zero;
        ulong? checksum = null;
        try
        {
            for (var i = 1; i * Dt <= end; i++)
            {
                var t = i * Dt;
                while (waiting.Count > 0 && waiting.Peek().From <= t)
                {
                    reels.Add(new Reel(waiting.Dequeue(), directory, width, height, fps));
                }

                game.Step(default, Dt);
                ledger.Observe(t);
                if (game.MatchOver && checksum is null)
                {
                    checksum = game.StateChecksum();
                    Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"over at {t:0.00}: {WinnerOf(game)} {game.Decision ?? game.Message} {checksum:x16}"));
                }

                Cheer(game);
                Sounds(game, t, i, impacts, plasma, site, earRight, reels);
                foreach (var hit in game.RecentHits)
                {
                    reels.ForEach(r => r.Jolt(hit.Damage));
                }

                foreach (var hit in game.WeaponHits)
                {
                    reels.ForEach(r => r.Jolt(hit.Damage));
                }

                foreach (var reel in reels)
                {
                    while (reel.Wants(t))
                    {
                        reel.Write(game, t, renderer, faces, (float)width / height, width, height);
                        earRight = reel.EarRight;
                    }

                    reel.Advance(t);
                }

                foreach (var done in reels.Where(r => t >= r.Take.To + 0.3f).ToArray())
                {
                    reels.Remove(done);
                    done.Dispose();
                }
            }
        }
        finally
        {
            reels.ForEach(r => r.Dispose());
        }

        Console.WriteLine($"filmed in {watch.Elapsed.TotalSeconds:0} s");
    }

    /// <summary>札の会場（描画だけ）。電光の字と色は団体の物。</summary>
    internal static BroadcastHall? HallOf(Card card, RingLayout layout)
    {
        if (card.Hall is not { } kind)
        {
            return null;
        }

        var org = Organizations.Get(card.Org ?? throw new ArgumentException("hall は org のある試合だけに使えます。"));
        return new BroadcastHall(kind, layout, org.LogoText, org.Colors.Accent, new Vector4(org.Colors.VoxelTop, 1f));
    }

    /// <summary>1 歩ぶん: 当たりの大きさ・ダウン・決着で客席が沸き、時間で静まる。</summary>
    private static void Cheer(BoxingGame game)
    {
        if (game.Hall is not { } hall)
        {
            return;
        }

        const float FullCheerDamage = 30f; // この得点の 1 発で、客席がいちばん沸く
        hall.Advance(Dt);
        foreach (var damage in game.RecentHits.Select(h => h.Damage).Concat(game.WeaponHits.Select(h => h.Damage)))
        {
            hall.Cheer(damage / FullCheerDamage);
        }

        if (game.MatchOver || game.BrokenBones.Count > 0 || game.RecentSevers.Count > 0 || game.PointCalls.Count > 0 && game.InReset)
        {
            hall.Cheer(game.MatchOver ? 0.9f : 0.75f);
        }
    }

    /// <summary>この歩の音を、開いている撮りの全部へ入れる（<see cref="VideoMaker"/> と同じ音の組み立て）。</summary>
    private static void Sounds(BoxingGame game, float t, int step, ImpactAudio impacts, PlasmaAudio plasma, SiteAudio site, Vector3 earRight, List<Reel> reels)
    {
        void All(byte[] pcm) => reels.ForEach(r => r.Sound(t, pcm));
        var listener = SoundListener.Of(game, earRight);
        foreach (var voice in impacts.Push(t, ImpactAudio.Gather(game.RecentHits, game.RecentContacts, game.RecentShatters, true, [.. game.WeaponHits, .. game.SelfWeaponHits])))
        {
            var place = listener.Place(voice.Cue.Position);
            foreach (var reel in reels)
            {
                if (voice.Cue.IsPrimary)
                {
                    reel.Strike(voice.Cue.Weight);
                }

                if (listener.Room is null || voice.Cue.IsPrimary)
                {
                    reel.Sound((float)voice.OccurredAt, voice.Pcm);
                }

                if (listener.Room is not null)
                {
                    reel.SiteSound((float)voice.OccurredAt, voice.Cue.IsPrimary ? SceneAcoustics.Answer(voice.Pcm, place)! : SceneAcoustics.Render(voice.Pcm, place, 1f));
                }
            }
        }

        foreach (var sever in game.RecentSevers)
        {
            All(SeverSound.Synthesize(sever.Strength, step));
        }

        foreach (var word in OfficialWhistle.Gather(game))
        {
            if (OfficialWhistle.Synthesize(word) is { } whistle)
            {
                reels.Where(r => r.Take.Speed >= 1f).ToList().ForEach(r => r.Sound(t, whistle)); // スローの撮りは後から見直す画なので、笛は入れない
            }
        }

        foreach (var pcm in plasma.Step(game, Dt, step))
        {
            All(pcm);
        }

        foreach (var cue in site.Gather(game, Dt, earRight))
        {
            var pcm = cue.Render();
            reels.ForEach(r => r.SiteSound(t, pcm));
        }

        foreach (var cue in GunAudio.Gather(game))
        {
            All(cue.Synthesize(step));
        }

        if (VoxelBreakSound.Landings(game.RecentLandings, step) is { } landingPcm && impacts.LimitBackground(t, landingPcm) is { } landed)
        {
            if (listener.Room is null)
            {
                All(landed);
            }
            else
            {
                var pcm = SceneAcoustics.Render(landed, listener.Place(game.RecentLandings[0].Position), 1f);
                reels.ForEach(r => r.SiteSound(t, pcm));
            }
        }

        foreach (var swing in game.RecentSwings)
        {
            if (SwingSound.Synthesize(swing.Speed, step) is { } whoosh)
            {
                All(whoosh);
            }
        }

        if (game.RecentShatters.Any(s => s.Fatal))
        {
            All(VoxelBreakSound.Fatal(seed: 7));
        }
    }
}
