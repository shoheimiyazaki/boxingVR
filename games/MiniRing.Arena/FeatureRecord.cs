using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Aigis.Foundation.Voxels;
using MiniRing.Characters;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing.Arena;

/// <summary>
/// 番組の解析の材料（<c>feature --clinic 名前</c> と撮りの <c>.cam.csv</c>、docs/TV_BROADCAST.md「解析の材料」）。1 歩ごとに試合の値を写すだけで、試合の計算には入らない。
/// <list type="bullet">
/// <item><c>名前.motion.csv</c>: 歩（1/240 s）ごとの、頭・胸・腰・両手・切っ先・柄の端・両足首の場所 [m]（物理の座標。撮りの <c>.cam.csv</c> の行列で画面へ写せる）。</item>
/// <item><c>名前.vitals.csv</c>: 60 分の 1 秒ごとの、意識の内訳（脳の組織・脳の酸素・脳しんとう）・出血の速さと量・息・臓器の働き・武器の有無。</item>
/// <item><c>名前.wounds.csv</c>: 部位ごとに、残っている組織の数か出血が変わったときだけの行（部位は本人の左右。cell_ml は 1 つの体積 [ml]）。</item>
/// <item><c>名前.strikes.csv</c>: 握った武器の当たりごとの、切っ先からの長さ・刃筋・突きの角・運んだ運動量・振りの向きと、有効打突の的（決まりのある団体だけ）。</item>
/// <item><c>名前.aid.csv</c>: 休みの応急処置（包帯・添え木）。</item>
/// <item><c>名前.info.json</c>: 両者の体（身長・体重・血の量）と武器（全長・質量・重心・材質）、ラウンドの決まり。</item>
/// </list>
/// </summary>
internal sealed class FeatureRecord : IDisposable
{
    /// <summary>体の中の値を書く間隔 [歩]（60 分の 1 秒）。</summary>
    private const int VitalsEvery = 4;

    /// <summary>部位の傷を調べる間隔 [歩]（8 分の 1 秒。格子を数える調べなので毎歩はしない）。</summary>
    private const int WoundsEvery = 30;

    private const float Millilitres = 1e6f;

    private static readonly string[] Points = ["head", "chest", "pelvis", "left", "right", "tip", "butt", "left_foot", "right_foot"];

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly BoxingGame _game;
    private readonly StreamWriter _motion;
    private readonly StreamWriter _vitals;
    private readonly StreamWriter _wounds;
    private readonly StreamWriter _strikes;
    private readonly StreamWriter _aid;
    private readonly StreamWriter _gear;
    private readonly Dictionary<int, (Weapon Weapon, int Version)> _lastGear = [];
    private readonly Dictionary<(int Seat, int Body), string> _lastWound = [];

    /// <param name="game">試合（見るだけ）。</param>
    /// <param name="path">書き出す名前（拡張子なし）。</param>
    /// <param name="people">席の順の選手（名簿・ランキング）。いれば <c>info.json</c> に名前・体格・戦績・癖の紹介を書く。</param>
    public FeatureRecord(BoxingGame game, string path, IReadOnlyList<FighterCharacter>? people = null)
    {
        _game = game;
        _motion = Open(path + ".motion.csv", "t,seat," + string.Join(',', Points.SelectMany(n => new[] { n + "_x", n + "_y", n + "_z" })));
        _vitals = Open(path + ".vitals.csv", "t,seat,consciousness,limiter,brain_tissue,brain_work,brain_oxygen,brain_supply,concussion,bleed_ml_s,blood_lost_ml,blood_lost,pressure,winded,blood_oxygen,heart,lung,liver,gut,armed,state");
        _wounds = Open(path + ".wounds.csv", "t,seat,part,side,skin,skin0,muscle,muscle0,bone,bone0,organ,organ0,cell_ml,bleed_ml_s,attached");
        _strikes = Open(path + ".strikes.csv", "t,seat,victim,part,side,zone,speed,momentum,head_twist,damage,cells,cut_cells,from_tip,edge_deg,axis_deg,flank_deg,down_deg,swing_x,swing_y,swing_z,x,y,z,target");
        _aid = Open(path + ".aid.csv", "t,seat,part,side,kind");
        _gear = Open(path + ".gear.csv", "t,seat,kind,mass_kg,cells,reach_m,grip_gap_m");
        File.WriteAllText(path + ".info.json", JsonSerializer.Serialize(Describe(game, people), Json));
    }

    private static StreamWriter Open(string path, string header)
    {
        var writer = new StreamWriter(path);
        writer.WriteLine(header);
        return writer;
    }

    /// <summary>直前の歩 <paramref name="step"/>（終わりの時刻 <paramref name="t"/>）を写す。</summary>
    public void Record(int step, float t)
    {
        foreach (var hit in _game.WeaponHits)
        {
            Strike(t, hit);
        }

        foreach (var aid in _game.RecentFirstAid)
        {
            _aid.WriteLine(Line($"{t:0.000},{_game.SeatOf(aid.Fighter)},{aid.Part},{SideOf(aid.Fighter, aid.Body)},{(aid.Splinted ? "splint" : "bandage")}"));
        }

        for (var seat = 0; seat < _game.AllFighters.Count; seat++)
        {
            var f = _game.AllFighters[seat];
            var (tip, butt) = Ends(_game, f);
            _motion.WriteLine(Line($"{t:0.0000},{seat},{P(f.HeadPosition)},{P(f.ChestPosition)},{P(f.PelvisPosition)},{P(f.GloveCenter(Hand.Left))},{P(f.GloveCenter(Hand.Right))},{P(tip)},{P(butt)},{P(f.AnklePosition(Hand.Left))},{P(f.AnklePosition(Hand.Right))}"));
            if (step % VitalsEvery == 0)
            {
                Vitals(t, seat, f);
            }

            if (step % WoundsEvery == 0)
            {
                Gear(t, seat, f);
                Wounds(t, seat, f);
            }
        }
    }

    private static string Line(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);

    private static string P(Vector3 v) => Line($"{v.X:0.0000},{v.Y:0.0000},{v.Z:0.0000}");

    /// <summary>握った武器の打つ端と反対の端（武器の無い手は、右の拳の中心を両方に）。</summary>
    internal static (Vector3 Tip, Vector3 Butt) Ends(BoxingGame game, Fighter f)
    {
        if (game.WeaponOf(f) is not { } weapon)
        {
            var hand = f.GloveCenter(Hand.Right);
            return (hand, hand);
        }

        var state = weapon.Body.World.GetState(weapon.Body.BodyId);
        var tip = Weapon.TipOf(weapon.Kind);
        var length = weapon.Body.Grid.HalfExtents.X * 2f;
        return (state.Position + Vector3.Transform(tip, state.Orientation), state.Position + Vector3.Transform(tip - new Vector3(length, tip.Y, 0f), state.Orientation));
    }

    /// <summary>
    /// 握っている武器の、いま残っている形（形が変わったときだけ 1 行）: 重さ、セルの数、握りから先端までの長さ、握る点から最も近いセルまでの隙間。
    /// 隙間が柄の太さより大きければ、握りの所の柄が無くなっていて、残りは手に触れていない。
    /// </summary>
    private void Gear(float t, int seat, Fighter f)
    {
        if (_game.WeaponOf(f) is not { } weapon)
        {
            if (_lastGear.Remove(seat))
            {
                _gear.WriteLine(Line($"{t:0.000},{seat},,0,0,0,"));
            }

            return;
        }

        var body = weapon.Body;
        var version = body.Grid.GeometryVersion;
        if (_lastGear.TryGetValue(seat, out var last) && last == (weapon, version))
        {
            return;
        }

        _lastGear[seat] = (weapon, version);
        var hand = f.WieldedBody(Hand.Right) == body.BodyId ? Hand.Right : Hand.Left;
        var grip = (f.WieldedGrip(hand) ?? Weapon.GripOf(weapon.Kind)) - body.GridCenterLocal;
        var (cells, gap, tip) = (0, float.MaxValue, float.MinValue);
        for (var i = 0; i < body.Grid.CellCount; i++)
        {
            if (body.Grid.AtIndex(i) == 0)
            {
                continue;
            }

            var (x, y, z) = body.Grid.Coordinates(i);
            var center = body.Grid.CellCenter(x, y, z);
            (cells, gap, tip) = (cells + 1, MathF.Min(gap, Vector3.Distance(center, grip)), MathF.Max(tip, center.X));
        }

        _gear.WriteLine(Line($"{t:0.000},{seat},{weapon.Kind},{body.World.GetMass(body.BodyId):0.000},{cells},{tip - grip.X:0.000},{gap:0.0000}"));
    }

    private void Vitals(float t, int seat, Fighter f)
    {
        var mind = f.ConsciousnessBreakdown();
        float Works(byte organ) => f.Voxels is { } body ? 1f - body.BruiseOf(organ) : 1f;
        _vitals.WriteLine(Line($"{t:0.000},{seat},{mind.Consciousness:0.000},{mind.Limiter},{mind.BrainTissue:0.000},{mind.BrainWork:0.000},{f.BrainOxygen:0.000},{f.BrainSupply:0.000},{f.Concussion:0.000},{f.BleedRate * Millilitres:0.00},{f.BloodLost * Millilitres:0},{f.BloodLoss:0.0000},{f.ArterialPressure:0.000},{f.Winded:0.000},{f.BloodOxygen:0.000},{Works(BoxerAnatomy.Heart):0.000},{Works(BoxerAnatomy.Lung):0.000},{Works(BoxerAnatomy.Liver):0.000},{Works(BoxerAnatomy.Gut):0.000},{(f.Wields(BoxingGame.WeaponHand) ? 1 : 0)},{(f.IsDead ? "Dead" : f.State.ToString())}"));
    }

    private void Wounds(float t, int seat, Fighter f)
    {
        if (f.Voxels is not { } body)
        {
            return;
        }

        var bleeding = f.BleedingByPart();
        foreach (var part in body.Parts)
        {
            var grid = part.Body.Grid;
            int[] left = new int[4], start = new int[4];
            for (var m = 1; m < grid.Palette.Count; m++)
            {
                if (KindIndex((byte)m, grid.Palette[(byte)m].Tissue) is >= 0 and var kind)
                {
                    left[kind] += grid.Remaining((byte)m);
                    start[kind] += grid.Initial((byte)m);
                }
            }

            var line = Line($"{part.Kind},{SideOf(f, part.Body.BodyId)},{left[0]},{start[0]},{left[1]},{start[1]},{left[2]},{start[2]},{left[3]},{start[3]},{grid.CellSize.X * grid.CellSize.Y * grid.CellSize.Z * Millilitres:0.0000},{bleeding.GetValueOrDefault(part.Body.BodyId) * Millilitres:0.0},{(f.Owns(part.Body.BodyId) ? 1 : 0)}");
            if (_lastWound.GetValueOrDefault((seat, part.Body.BodyId)) != line)
            {
                _lastWound[(seat, part.Body.BodyId)] = line;
                _wounds.WriteLine(Line($"{t:0.000},{seat},{line}"));
            }
        }
    }

    /// <summary>傷の表の列: 皮膚 0・筋肉 1・骨 2・臓器 3（髪・服・グローブなどは数えない）。</summary>
    private static int KindIndex(byte material, VoxelTissue tissue) => material switch
    {
        BoxerAnatomy.Skin or BoxerAnatomy.JointSkin or BoxerAnatomy.HandSkin => 0,
        BoxerAnatomy.Muscle or BoxerAnatomy.HandMuscle => 1,
        _ => tissue switch { VoxelTissue.Bone => 2, VoxelTissue.Organ => 3, _ => -1 },
    };

    private void Strike(float t, in WeaponHitEvent hit)
    {
        var target = "";
        StrikeReading? reading = null;
        if (_game.WeaponOf(hit.Attacker) is { } weapon)
        {
            reading = BoxingGame.ReadStrike(hit, weapon);
            target = _game.Rules?.PointRules?.Judge(reading.Value)?.Name ?? "";
        }

        var r = reading ?? new StrikeReading(hit.Zone, hit.Part, hit.Speed, float.NaN, float.NaN, float.NaN, float.NaN, float.NaN);
        _strikes.WriteLine(Line($"{t:0.000},{_game.SeatOf(hit.Attacker)},{_game.SeatOf(hit.Victim)},{hit.Part},{SideAt(hit.Victim, hit.Part, hit.Point)},{hit.Zone},{hit.Speed:0.00},{hit.Momentum:0.00},{hit.HeadTwist:0.0},{hit.Damage:0.00},{hit.Cells},{hit.CutCells},{r.FromTip:0.000},{r.EdgeDegrees:0},{r.AxisDegrees:0},{r.FlankDegrees:0},{r.DownDegrees:0},{P(hit.Swing)},{P(hit.Point)},{target}"));
    }

    /// <summary>剛体の側（本人の左 <c>L</c>・右 <c>R</c>・胴は空）。Aigis の "Right" の部位は本人の左（<see cref="Fighter.KindOf"/> の注）。</summary>
    internal static string SideOf(Fighter f, int body)
    {
        var p = f.Parts;
        return body == p.RightUpperArm || body == p.RightForearm || body == p.RightThigh || body == p.RightShin || body == p.RightFoot ? "L"
            : body == p.LeftUpperArm || body == p.LeftForearm || body == p.LeftThigh || body == p.LeftShin || body == p.LeftFoot ? "R" : "";
    }

    /// <summary>当たった点に近い方の側（手足だけ）。</summary>
    internal static string SideAt(Fighter f, BodyPartKind part, Vector3 point)
    {
        Func<Hand, Vector3>? at = part switch
        {
            BodyPartKind.UpperArm => h => (f.ShoulderPosition(h) + f.ElbowPosition(h)) * 0.5f,
            BodyPartKind.Forearm => h => (f.ElbowPosition(h) + f.GloveCenter(h)) * 0.5f,
            BodyPartKind.Thigh => h => (f.HipPosition(h) + f.KneePosition(h)) * 0.5f,
            BodyPartKind.Shin => h => (f.KneePosition(h) + f.AnklePosition(h)) * 0.5f,
            BodyPartKind.Foot or BodyPartKind.Toe => f.AnklePosition,
            _ => null,
        };
        return at is null ? "" : Vector3.Distance(at(Hand.Left), point) <= Vector3.Distance(at(Hand.Right), point) ? "L" : "R";
    }

    private static object Describe(BoxingGame game, IReadOnlyList<FighterCharacter>? people) => new
    {
        roundSeconds = game.Rules?.RoundSeconds,
        rounds = game.Rules?.Rounds,
        breakSeconds = game.Rules?.BreakSeconds,
        countSeconds = game.Rules?.UnconsciousCountSeconds,
        countsDowns = game.Rules?.CountsDowns,
        fighters = game.AllFighters.Select(f => new
        {
            seat = game.SeatOf(f),
            label = game.LabelOf(f),
            person = people?.ElementAtOrDefault(game.SeatOf(f)) is { } p ? Describe(p) : null,
            massKg = MathF.Round(f.Voxels!.Parts.Sum(p => p.Body.World.GetMass(p.Body.BodyId)), 1),
            bloodMl = MathF.Round(f.BloodVolume * Millilitres),
            headY = MathF.Round(f.HeadPosition.Y - game.Ring.SurfaceHeight, 2),
            weapon = game.WeaponOf(f) is { } w ? Describe(w) : null,
        }).ToArray(),
    };

    private static object Describe(FighterCharacter p) => new
    {
        id = p.Id,
        name = p.Name,
        hudName = p.HudName,
        country = p.Country.Name,
        tagline = p.Tagline,
        style = p.StyleName,
        heightCm = p.Profile?.HeightCm ?? CharacterProfile.HeightOf(p.Build),
        weightKg = p.Profile?.WeightKg ?? CharacterProfile.WeightOf(p.Build),
        age = p.Profile?.Age,
        wins = p.Profile?.FightRecord.Wins,
        losses = p.Profile?.FightRecord.Losses,
        kos = p.Profile?.FightRecord.Kos,
    };

    private static object Describe(Weapon weapon)
    {
        var grid = weapon.Body.Grid;
        var x = grid.HalfExtents.X * 2f;
        var tip = Weapon.TipOf(weapon.Kind).X;
        var grip = Weapon.GripOf(weapon.Kind).X;
        return new
        {
            kind = weapon.Kind.ToString(),
            name = Weapon.NameOf(weapon.Kind),
            massKg = MathF.Round(weapon.Body.World.GetMass(weapon.Body.BodyId), 3),
            lengthM = MathF.Round(x, 3),
            reachM = MathF.Round(tip - grip, 3),
            balanceM = MathF.Round(CentreX(grid) - grip, 3), // 握り（利き手）から重心まで
            blunt = Weapon.IsBlunt(weapon.Kind),
            materials = Enumerable.Range(1, grid.Palette.Count - 1).Select(m => (grid.Palette[(byte)m].Name, Cells: grid.Remaining((byte)m))).Where(m => m.Cells > 0).ToDictionary(m => m.Name, m => m.Cells),
        };
    }

    /// <summary>格子の重心の、長い軸（X）の場所 [m]（材質の密度で重みを付ける）。</summary>
    private static float CentreX(VoxelGrid grid)
    {
        double sum = 0, mass = 0;
        for (var i = 0; i < grid.CellCount; i++)
        {
            if (grid.AtIndex(i) is not 0 and var material)
            {
                var (x, y, z) = grid.Coordinates(i);
                var density = grid.Palette[material].MechanicsOrDefault.Density;
                sum += density * grid.CellCenter(x, y, z).X;
                mass += density;
            }
        }

        return mass > 0 ? (float)(sum / mass) : 0f;
    }

    public void Dispose()
    {
        foreach (var writer in new[] { _motion, _vitals, _wounds, _strikes, _aid, _gear })
        {
            writer.Dispose();
        }
    }

    // ── 撮りのカメラ ──

    internal const string CameraHeader = "frame,t,m11,m12,m13,m14,m21,m22,m23,m24,m31,m32,m33,m34,m41,m42,m43,m44";

    /// <summary>
    /// 1 コマのカメラの行: 物理の点 (x, y, z, 1) に右から掛けると画面の同次座標（行ベクトル。画面の横 = (x/w + 1)/2、縦 = (y/w + 1)/2、w が正なら前）になる行列。
    /// 当たった点・切っ先の軌跡・力の向きを、後から画面の上に重ねるために使う。
    /// </summary>
    internal static string CameraLine(int frame, float t, Matrix4x4 viewProjection)
    {
        var m = DisplaySpace.Standard.Matrix * viewProjection;
        return string.Create(CultureInfo.InvariantCulture, $"{frame},{t:0.0000},{m.M11:G7},{m.M12:G7},{m.M13:G7},{m.M14:G7},{m.M21:G7},{m.M22:G7},{m.M23:G7},{m.M24:G7},{m.M31:G7},{m.M32:G7},{m.M33:G7},{m.M34:G7},{m.M41:G7},{m.M42:G7},{m.M43:G7},{m.M44:G7}");
    }
}
