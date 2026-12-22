using System.Numerics;
using System.Runtime.CompilerServices;
using Aigis.Physics;
using Aigis.Render;
using MiniRing.LowPoly;

namespace MiniRing;

/// <summary>
/// 試合の描画データ（Aigis の PrimitiveInstance / DebugLine）。すべてワールド空間に置くので、
/// スクリーン HUD が使えない VR でもそのまま見える。
/// </summary>
public static class BoxingRenderer
{
    private const float EyeRadius = 0.01408f;

    /// <summary>手の目標の玉の半径 [m]（物理の空間。60cm の人形の大きさに縮めて見ても分かり、拳より小さい）。</summary>
    private const float TargetMarkerRadius = 0.03099f;

    private static readonly Vector4 PlayerGlove = new(0.85f, 0.1f, 0.1f, 1f);
    private static readonly Vector4 CpuGlove = new(0.1f, 0.25f, 0.85f, 1f);

    /// <summary>グローブを外した素手の拳（肌の色、グローブの約半分の大きさ）。</summary>
    private static readonly Vector4 BareFist = new(0.86f, 0.6f, 0.42f, 1f);

    private const float BareFistScale = 0.55f;

    /// <summary>
    /// 一人称の自分の体の不透明度（<see cref="BoxingGame.PlayerBodyOpacity"/>）。腕・胴の形と傷（色）は分かり、その向こうの相手の拳・体が
    /// 見える値（2026-11-24、ユーザーの要望「自分の身体がちょっと邪魔なので半透明に」。<c>--first-person-selftest</c> の画像で選んだ）。
    /// </summary>
    public const float FirstPersonBodyOpacity = 0.35f;

    /// <summary>
    /// 部屋（ローテーブルに載った箱庭のリングの周り）と会場の飾り（表示の空間）。リングも部屋も動かないので、リングの大きさごとに 1 度だけ作る。
    /// </summary>
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(RingLayout, float), PrimitiveInstance[]> Dressings = new();

    private static PrimitiveInstance[] Dressing(RingLayout layout, float windowLight) => Dressings.GetOrAdd((layout, windowLight), key =>
    {
        var display = DisplaySpace.Standard;
        return [.. LivingRoom.Visuals(key.Item1, RoomAssets.Instance, key.Item2),
            .. ArenaLook.Dressing(display.Point(key.Item1.Center), display.Length(key.Item1.Size), display.Length(BoxingGame.RingSurfaceHeight))];
    });

    /// <summary>
    /// 呼び出し側のリストを空にして詰め直す。へこんだ体は 1 万インスタンス近くになるので、毎フレーム新しいリストを
    /// 伸ばしながら作ると確保とコピーだけで数 ms かかる（計測: 新規 ≈ 5ms、使い回し ≈ 0.8ms）。
    /// リング・体・武器・破片は物理の空間で作り、最後に表示の空間（<see cref="DisplaySpace"/>）へ移す。部屋と会場の飾りは初めから表示の空間。
    /// </summary>
    public static void Fill(BoxingGame game, bool showTargetGhosts, List<PrimitiveInstance> instances, List<DebugLine> lines)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(instances);
        ArgumentNullException.ThrowIfNull(lines);
        instances.Clear();
        lines.Clear();
        instances.AddRange(game.Ring.Visuals);
        // 会場の部品と景色（物理の空間。リングと同じく後で表示の空間へ移す）: 材質の面を貼り、当たりの無い景色を足す（Venues.VenueLook、描画だけ）。
        // 見せ方（Venues.VenueStaging）のある会場は、そちらの見た目と飾りを使う。
        var staging = game.Staging;
        instances.AddRange(game.Venue is { } venue && !game.FlatBodies
            ? staging is not null
                ? Venues.VenueStage.Dress(venue, staging, game.VenueVisuals, game.Ring.SurfaceCenter)
                : Venues.VenueLook.Dress(venue, game.VenueVisuals, game.Ring.SurfaceCenter, ArenaLook.BackgroundOf(game))
            : game.VenueVisuals);
        AddBelts(game, instances); // 動くベルトの桟
        AddPresses(game, instances); // 動くプレスの板と予告のランプ
        AddTrains(game, instances); // 線路を走る電車とホームの警報灯（段 S2）
        AddCraneArms(game, instances);
        AddSwingCables(game, instances); // 鉄球の吊り具（球そのものはボクセルの物として描く）
        var roomStart = instances.Count;
        if (game.HasRing && !game.FlatBodies)
        {
            instances.AddRange(Dressing(game.Layout, game.Mood.Window)); // 単色の見た目・足場だけの会場では部屋を描かない
        }

        var roomEnd = instances.Count;
        FillArena(game, showTargetGhosts, instances, lines);
        var display = DisplaySpace.Standard;
        display.Instances(instances, 0, roomStart);
        display.Instances(instances, roomEnd, instances.Count);
        display.Lines(lines);
    }

    /// <summary>物理の空間の描画（体・武器・破片・傷・息・手の目標）。</summary>
    private static void FillArena(BoxingGame game, bool showTargetGhosts, List<PrimitiveInstance> instances, List<DebugLine> lines)
    {
        var voxelHands = game.InitialCorners.VoxelGloves;
        AddFighter(instances, game.World, game.Player, game.Model, game.PlayerSkin, PlayerGlove, voxelHands);
        AddFighter(instances, game.World, game.Cpu, game.Model, game.CpuSkin, CpuGlove, voxelHands);
        for (var seat = 2; seat < game.AllFighters.Count; seat++)
        {
            var other = game.AllFighters[seat];
            AddFighter(instances, game.World, other, game.Model, game.SkinOf(other), game.InitialCorners.RedKit(seat) ? PlayerGlove : CpuGlove, voxelHands); // バトルロイヤルの追加の席
        }

        foreach (var npc in game.Crowd)
        {
            AddFighter(instances, game.World, npc, game.Model, game.CrowdSkinOf(npc), CpuGlove, voxelHands); // 会場の NPC（店員・野次馬）
        }

        foreach (var weapon in game.Weapons)
        {
            // 武器もボクセルなので影の計算に入らない: 残っているボクセルを囲む見えない箱で影だけ落とす。
            for (var i = 0; i < weapon.Grids.Count; i++)
            {
                if (ShadowBox(weapon.Grids[i]) is { } shadow)
                {
                    instances.Add(new PrimitiveInstance(PrimitiveKind.Cube, shadow, Vector3.Zero, Vector4.One, MaterialKind.ShadowCastOnly));
                }
            }
        }

        if (game.Bag is { } bag)
        {
            AddHeavyBag(instances, bag); // 練習の場面だけ
        }

        game.Debris.WriteInstances(instances);
        game.Wounds.WriteInstances(instances);
        game.Spill.WriteInstances(instances); // 空中の血: 液体の糸と伸びた滴（光沢のある立体）
        TiredLook.WriteInstances(game, instances); // 息が上がった側の口から白い息（見た目だけ）
        Break.BreakVaporLook.WriteInstances(game, instances); // たばこの煙・口に含んで吐いた水の飛沫（見た目だけ）

        if (showTargetGhosts)
        {
            // 手の目標（バネの引っ張り先）を常に見せる: 「自分の手がここへ引っ張っている」ことが分かる。
            // 線も玉も深度テストなし（XRayFill）で、グローブや体の中に入っても隠れない。
            foreach (var hand in new[] { Hand.Left, Hand.Right })
            {
                var color = game.Player.IsHolding(hand) ? new Vector4(1f, 0.55f, 0.15f, 1f)
                    : game.Player.LastCommand.For(hand).Grip ? new Vector4(1f, 0.85f, 0.2f, 1f)
                    : new Vector4(0.4f, 0.9f, 1f, 1f);
                lines.Add(new DebugLine(game.Player.GloveCenter(hand), game.Player.HandTargetWorld(hand), color));
                instances.Add(new PrimitiveInstance(PrimitiveKind.Sphere, Matrix4x4.CreateTranslation(game.Player.HandTargetWorld(hand)),
                    new Vector3(TargetMarkerRadius, 0f, 0f), color, MaterialKind.XRayFill));
            }
        }
    }

    private static readonly Vector4 PressRod = new(0.55f, 0.56f, 0.6f, 1f);
    private static readonly Vector4 LampOn = new(1f, 0.15f, 0.05f, 1f);
    private static readonly Vector4 LampOff = new(0.25f, 0.04f, 0.03f, 1f);

    /// <summary>
    /// 会場のプレス（物理の空間）: 動く板、板から上へ伸びるピストンの棒（上がりきった高さまで）、板の横の予告のランプ（予告の間だけ赤く光る）。描画だけ。
    /// </summary>
    /// <summary>プレスの予告のランプの位置。</summary>
    internal static Vector3 PressLamp(BoxingGame game, PressView view) =>
        view.Center with { Y = view.Press.CenterVector.Y + game.Ring.SurfaceCenter.Y + view.Half.Y + 0.25f } + new Vector3(view.Half.X + 0.25f, 0f, 0f);

    /// <summary>電車から見たホームの側（水平の単位の向き）。</summary>
    internal static Vector3 PlatformSide(BoxingGame game, TrainView view)
    {
        var direction = view.Train.Direction;
        var toSurface = game.Ring.SurfaceCenter - view.Gate;
        toSurface -= direction * Vector3.Dot(toSurface, direction);
        toSurface.Y = 0f;
        return toSurface.LengthSquared() > 1e-6f ? Vector3.Normalize(toSurface) : Vector3.UnitZ;
    }

    /// <summary>ベルトの桟の間隔 [m] と、桟の厚み・幅の半分 [m]（ゴムのベルトに貼った低い滑り止め。見た目だけで、当たりは平らなベルトの面）。</summary>
    private const float CleatPitch = 0.4f;

    private static readonly Vector3 CleatHalf = new(0.02f, 0.004f, 0.02f);

    private static readonly Vector4 CleatColor = new(0.2f, 0.19f, 0.2f, 1f);

    /// <summary>
    /// 会場のベルト: 上面の速さで進む桟（<see cref="BeltView.Seconds"/> × 速さ）。見え方のファイルに部品の名前の動く物（Movers）があればそれを 1 本ぶんの見た目に使う。描画だけ。
    /// 桟はベルトの進む向きに直角に、箱の幅いっぱい（進む向きは箱の辺に沿うとみなす）。
    /// </summary>
    private static void AddBelts(BoxingGame game, List<PrimitiveInstance> instances)
    {
        foreach (var belt in game.Belts)
        {
            var speed = belt.Velocity.Length();
            if (speed < 1e-6f)
            {
                continue;
            }

            var along = belt.Velocity / speed;
            var local = Vector3.Transform(along, Quaternion.Conjugate(belt.Orientation));
            var (length, width) = MathF.Abs(local.X) >= MathF.Abs(local.Z) ? (belt.Half.X, belt.Half.Z) : (belt.Half.Z, belt.Half.X);
            var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(-along.Z, along.X)); // 桟の局所の +X を進む向きへ
            var shift = speed * belt.Seconds % CleatPitch;
            for (var at = -length + shift; at < length; at += CleatPitch)
            {
                var center = belt.Center + (along * at) + new Vector3(0f, belt.Half.Y, 0f);
                if (Venues.VenueStage.Move(game.Staging, belt.Name, center, turn, instances))
                {
                    continue;
                }

                instances.Add(new PrimitiveInstance(PrimitiveKind.Cube,
                    Matrix4x4.CreateScale(CleatHalf with { Z = width } * 2f) * Matrix4x4.CreateFromQuaternion(turn) * Matrix4x4.CreateTranslation(center), Vector3.Zero, CleatColor));
            }
        }
    }

    private static Vector4 ColorOf(Gimmicks.GimmickLook look) => look.Color is { } c ? new Vector4(c[0], c[1], c[2], 1f) : new Vector4(0.75f, 0.78f, 0.8f, 1f);

    private static void AddPresses(BoxingGame game, List<PrimitiveInstance> instances)
    {
        foreach (var view in game.Presses)
        {
            var half = view.Half;
            var lamp = PressLamp(game, view);
            instances.Add(new PrimitiveInstance(PrimitiveKind.Cube, Matrix4x4.CreateScale(0.22f) * Matrix4x4.CreateTranslation(lamp), Vector3.Zero,
                view.Lamp ? LampOn : LampOff, view.Lamp ? MaterialKind.Emissive : MaterialKind.Standard));
            if (Venues.VenueStage.Move(game.Staging, view.Press.Name, view.Center, Quaternion.Identity, instances))
            {
                continue;
            }

            instances.Add(new PrimitiveInstance(PrimitiveKind.Cube,
                Matrix4x4.CreateScale(half * 2f) * Matrix4x4.CreateTranslation(view.Center), Vector3.Zero, ColorOf(game.Venue!.LookOf(view.Press.Name))));
            var rodHalf = new Vector3(MathF.Min(half.X, half.Z) * 0.18f, 4f, MathF.Min(half.X, half.Z) * 0.18f);
            var rodCenter = view.Center + new Vector3(0f, half.Y + rodHalf.Y, 0f);
            instances.Add(new PrimitiveInstance(PrimitiveKind.Cube, Matrix4x4.CreateScale(rodHalf * 2f) * Matrix4x4.CreateTranslation(rodCenter), Vector3.Zero, PressRod));
        }
    }

    private static readonly Vector4 TrainWindow = new(1f, 0.74f, 0.36f, 1f); // 車内の明かり（コンセプトアート: 窓が暖色に光る）
    private static readonly Vector4 TrainStripe = new(0.1f, 0.35f, 0.75f, 1f);
    private static readonly Vector4 HeadLight = new(1f, 0.96f, 0.8f, 1f);
    private static readonly Vector4 Beacon = new(1f, 0.55f, 0.05f, 1f);

    /// <summary>
    /// 会場の電車（物理の空間）: 箱の車体・窓の帯・色の帯・先頭の前照灯（接近の間だけ光る）、ホームの縁の警報灯（接近の手がかりが出ている間だけ赤く光る）。描画だけ。
    /// 走っていない間の箱は地下深くにあるので描かない。
    /// </summary>
    private static void AddTrains(BoxingGame game, List<PrimitiveInstance> instances)
    {
        foreach (var view in game.Trains)
        {
            var look = game.Venue!.LookOf(view.Train.Name);
            var direction = view.Train.Direction;
            var platformSide = PlatformSide(game, view);
            var rotation = Matrix4x4.CreateFromQuaternion(view.Orientation);
            if (view.Running && !Venues.VenueStage.Move(game.Staging, view.Train.Name, view.Center, view.Orientation, instances))
            {
                var half = view.Half;
                Matrix4x4 Box(Vector3 size, Vector3 offset) => Matrix4x4.CreateScale(size * 2f) * Matrix4x4.CreateTranslation(offset) * rotation * Matrix4x4.CreateTranslation(view.Center);
                var cars = look.Model == "city";
                if (cars)
                {
                    AddCityCars(instances, view, rotation);
                }
                else
                {
                    instances.Add(new PrimitiveInstance(PrimitiveKind.Cube, Matrix4x4.CreateScale(half * 2f) * rotation * Matrix4x4.CreateTranslation(view.Center), Vector3.Zero, ColorOf(look)));
                }

                if (!cars) // モデルの電車は窓・色の帯を持つ
                {
                    // 窓の帯と色の帯は、ホームの側の面（箱の局所の ±Z のうちホームへ向く側）に、車体より 1 cm 外へ貼る。
                    var sideSign = Vector3.Dot(Vector3.Transform(Vector3.UnitZ, view.Orientation), platformSide) >= 0f ? 1f : -1f;
                    instances.Add(new PrimitiveInstance(PrimitiveKind.Cube, Box(new Vector3(half.X - 0.4f, 0.55f, 0.01f), new Vector3(0f, 0.55f, sideSign * (half.Z + 0.01f))), Vector3.Zero, TrainWindow, MaterialKind.Emissive));
                    instances.Add(new PrimitiveInstance(PrimitiveKind.Cube, Box(new Vector3(half.X, 0.12f, 0.01f), new Vector3(0f, -0.25f, sideSign * (half.Z + 0.011f))), Vector3.Zero, TrainStripe));
                    var light = Box(new Vector3(0.05f, 0.18f, 0.18f), new Vector3(half.X + 0.05f, -0.3f, 0f));
                    instances.Add(new PrimitiveInstance(PrimitiveKind.Cube, light, Vector3.Zero, HeadLight, MaterialKind.Emissive));
                }
            }

            var lampOn = view.Cue;
            foreach (var along in (ReadOnlySpan<float>)[-5f, 5f])
            {
                var pole = view.Gate + (platformSide * (view.Half.Z + (look.Gap ?? 0.15f) + 0.2f)) + (direction * along); // ホームの縁の上（車体の側面 + すき間の先）
                pole.Y = game.Ring.SurfaceCenter.Y + 0.9f;
                instances.Add(new PrimitiveInstance(PrimitiveKind.Cube, Matrix4x4.CreateScale(new Vector3(0.08f, 1.8f, 0.08f)) * Matrix4x4.CreateTranslation(pole), Vector3.Zero, PressRod));
                var lamp = pole + new Vector3(0f, 1.0f, 0f);
                instances.Add(new PrimitiveInstance(PrimitiveKind.Cube, Matrix4x4.CreateScale(0.24f) * Matrix4x4.CreateTranslation(lamp), Vector3.Zero,
                    lampOn ? (along < 0f ? LampOn : Beacon) : LampOff, lampOn ? MaterialKind.Emissive : MaterialKind.Standard));
            }
        }
    }

    /// <summary>
    /// 通勤電車のモデル（Kenney Train Kit、CC0）を箱の長さいっぱいに並べる（先頭と後ろが先頭車、間が中間車）。描画だけ（当たりは箱のまま）。
    /// 倍率は箱の高さに合わせ、モデルの底を箱の底に合わせる。
    /// </summary>
    private static void AddCityCars(List<PrimitiveInstance> instances, TrainView view, Matrix4x4 rotation)
    {
        var assets = RoomAssets.Instance;
        var head = assets.Scenery("train-city-a");
        var middle = assets.Scenery("train-city-c");
        var (min, max) = head.Bounds;
        var scale = (view.Half.Y * 2f) / (max.Y - min.Y);
        var carLength = (max.Z - min.Z) * scale;
        var count = Math.Max(2, (int)MathF.Round(view.Half.X * 2f / carLength));
        var step = view.Half.X * 2f / count;
        var fit = step / carLength; // 長さを箱にぴったり合わせる（横・高さは変えない）
        for (var i = 0; i < count; i++)
        {
            var model = i == 0 || i == count - 1 ? head : middle;
            var (lo, hi) = model.Bounds;
            var pivot = new Vector3((lo.X + hi.X) * 0.5f, lo.Y, (lo.Z + hi.Z) * 0.5f);
            // モデルの長さは Z（正面が +Z）。箱の長さは局所の X なので、Y 軸まわりに 90° 回す。先頭車の鼻は進む向き（+X）、後ろの先頭車は逆向き。
            var yaw = i == count - 1 ? -MathF.PI / 2f : MathF.PI / 2f;
            var local = Matrix4x4.CreateTranslation(-pivot)
                * Matrix4x4.CreateScale(scale, scale, scale * fit)
                * Matrix4x4.CreateRotationY(yaw)
                * Matrix4x4.CreateTranslation(-view.Half.X + ((i + 0.5f) * step), -view.Half.Y, 0f);
            var world = local * rotation * Matrix4x4.CreateTranslation(view.Center);
            foreach (var part in model.Parts)
            {
                instances.Add(new PrimitiveInstance(PrimitiveKind.Cube, world, Vector3.Zero, part.Color, Mesh: part.Mesh));
            }
        }
    }

    private static readonly Vector4 CableColor = new(0.12f, 0.12f, 0.13f, 1f);
    private static readonly Vector4 CraneColor = new(0.95f, 0.75f, 0.15f, 1f);

    /// <summary>
    /// 旋回するクレーンの腕（<see cref="Venues.VenueSlew"/>）: 旋回の軸から吊り点の上まで。見せ方の Movers に鉄球の名前があればその形（軸の真下・リングの面の高さが原点、向きは旋回の角）、
    /// 無ければ箱 1 本。描画だけ。
    /// </summary>
    private static void AddCraneArms(BoxingGame game, List<PrimitiveInstance> instances)
    {
        foreach (var view in game.Swings)
        {
            if (view.Swing.Slew is not { } slew)
            {
                continue;
            }

            var axis = game.Ring.SurfaceCenter + new Vector3(slew.Center[0], 0f, slew.Center[1]);
            var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, view.Yaw * (MathF.PI / 180f));
            if (Venues.VenueStage.Move(game.Staging, view.Swing.Name, axis, turn, instances))
            {
                continue;
            }

            var top = axis with { Y = view.Pivot.Y + 0.6f };
            var tip = view.Pivot with { Y = top.Y };
            var arm = tip - top;
            instances.Add(new PrimitiveInstance(PrimitiveKind.Cube,
                Matrix4x4.CreateScale(new Vector3(0.6f, 0.6f, arm.Length())) * Matrix4x4.CreateRotationY(MathF.Atan2(arm.X, arm.Z)) * Matrix4x4.CreateTranslation((top + tip) * 0.5f), Vector3.Zero, CraneColor));
        }
    }

    /// <summary>鉄球の吊り具（吊り点から球の上の面までのワイヤー、太さ 3 cm）。描画だけ。</summary>
    private static void AddSwingCables(BoxingGame game, List<PrimitiveInstance> instances)
    {
        foreach (var view in game.Swings)
        {
            var toBall = view.Center - view.Pivot;
            var length = toBall.Length() - view.Radius;
            if (length <= 0.01f)
            {
                continue;
            }

            var dir = toBall / toBall.Length();
            var axis = Vector3.Cross(-Vector3.UnitY, dir);
            var turn = axis.LengthSquared() < 1e-10f ? Quaternion.Identity : Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis), MathF.Acos(Math.Clamp(Vector3.Dot(-Vector3.UnitY, dir), -1f, 1f)));
            var middle = view.Pivot + (dir * (0.5f * length));
            instances.Add(new PrimitiveInstance(PrimitiveKind.Cube,
                Matrix4x4.CreateScale(new Vector3(0.03f, length, 0.03f)) * Matrix4x4.CreateFromQuaternion(turn) * Matrix4x4.CreateTranslation(middle), Vector3.Zero, CableColor));
        }
    }

    private static readonly Vector4 BagLeather =new(0.42f, 0.07f, 0.06f, 1f);
    private static readonly Vector4 BagBand = new(0.12f, 0.11f, 0.11f, 1f);
    private static readonly Vector4 BagChain = new(0.55f, 0.56f, 0.6f, 1f);

    /// <summary>
    /// サンドバッグ（練習の場面）: 革の円柱と上下の黒い帯、吊りの点から袋の上へ鎖、吊りの点の上に天井の梁（梁は描くだけ。当たりは無い）。
    /// </summary>
    private static void AddHeavyBag(List<PrimitiveInstance> instances, Training.HeavyBag bag)
    {
        var s = bag.State;
        var spec = bag.Spec;
        var rotation = Matrix4x4.CreateFromQuaternion(s.Orientation);
        Matrix4x4 Cylinder(float radius, float length, float along) =>
            Matrix4x4.CreateScale(radius * 2f, length, radius * 2f) * Matrix4x4.CreateTranslation(0f, along, 0f) * rotation * Matrix4x4.CreateTranslation(s.Position);
        instances.Add(new PrimitiveInstance(PrimitiveKind.Cylinder, Cylinder(spec.Radius, spec.Length, 0f), Vector3.Zero, BagLeather));
        var band = spec.Length * 0.06f;
        instances.Add(new PrimitiveInstance(PrimitiveKind.Cylinder, Cylinder(spec.Radius * 1.02f, band, (spec.Length - band) * 0.5f), Vector3.Zero, BagBand));
        instances.Add(new PrimitiveInstance(PrimitiveKind.Cylinder, Cylinder(spec.Radius * 1.02f, band, -(spec.Length - band) * 0.5f), Vector3.Zero, BagBand));
        // 鎖: 袋の上の端の中心から吊りの点へ（細い円柱）。
        var top = bag.Top;
        var chain = bag.Pivot - top;
        if (chain.LengthSquared() > 1e-8f)
        {
            var length = chain.Length();
            var up = chain / length;
            var axis = Vector3.Cross(Vector3.UnitY, up);
            var turn = axis.LengthSquared() > 1e-10f ? Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis), MathF.Acos(Math.Clamp(up.Y, -1f, 1f))) : Quaternion.Identity;
            instances.Add(new PrimitiveInstance(PrimitiveKind.Cylinder,
                Matrix4x4.CreateScale(0.016f, length, 0.016f) * Matrix4x4.CreateFromQuaternion(turn) * Matrix4x4.CreateTranslation((top + bag.Pivot) * 0.5f), Vector3.Zero, BagChain));
        }

        instances.Add(new PrimitiveInstance(PrimitiveKind.Cube,
            Matrix4x4.CreateScale(1.6f, 0.1f, 0.12f) * Matrix4x4.CreateTranslation(bag.Pivot + new Vector3(0f, 0.05f, 0f)), Vector3.Zero, BagBand));
    }

    /// <summary>
    /// ボクセルの体の、ボクセル以外: グローブ（付いている剛体の先 — 前腕、切れたらその破片）。体そのものは
    /// <see cref="FillVoxels"/> の 3D テクスチャから GPU が描く。目は頭のボクセルにある。
    /// </summary>
    private static void AddVoxelFighter(List<PrimitiveInstance> instances, Fighter fighter, Voxels.BoxerBody voxels, Vector4 glove, bool voxelHands)
    {
        // ボクセルの体は影の計算に入らないので、部位と切り落とされた破片ごとに、残っているボクセルを囲む見えない箱で影だけ落とす
        // （キャンバスに立つ人の影。切れた腕の付け根は短い影、床に落ちた腕にも影）。
        foreach (var part in voxels.Layers.Concat(voxels.Fragments))
        {
            if (ShadowBox(part.Body) is { } model)
            {
                instances.Add(new PrimitiveInstance(PrimitiveKind.Cube, model, Vector3.Zero, Vector4.One, MaterialKind.ShadowCastOnly));
            }
        }

        foreach (var hand in new[] { Hand.Left, Hand.Right })
        {
            // ボクセルの手の試合（BoxingCorners.VoxelGloves）では、手はいつもボクセルの物（はめた物・握る拳・切られた手にはめた素手の拳）で、
            // 球は描かない: 何にも覆われないのは、放した歩から素手の拳をはめる歩までの 1〜2 歩だけ（手の組織は台帳にある）。
            // 球（グローブ・肌色の小さな拳）は、はめる物の無い古い試合のためだけ。
            if (voxelHands || fighter.FistCovered(hand))
            {
                continue; // ボクセルのグローブ（武器と同じに描く。腕が折れた後もぶら下がる）か、手が無い
            }

            var wields = fighter.BareFist(hand); // 武器を放した後も素手のまま
            instances.Add(new PrimitiveInstance(PrimitiveKind.Sphere, Matrix4x4.CreateTranslation(fighter.GloveCenter(hand)),
                new Vector3(fighter.GloveRadius * (wields ? BareFistScale : 1f), 0f, 0f), wields ? BareFist : glove));
        }
    }

    /// <summary>格子ごとの「残っているボクセルを囲む箱」（格子が変わったときだけ数え直す。全セルを見るので毎フレームは重い）。</summary>
    private static readonly ConditionalWeakTable<Aigis.Foundation.Voxels.VoxelGrid, StrongBox<(int Version, (Vector3 Center, Vector3 HalfExtents)? Bounds)>> OccupiedCache = new();

    /// <summary>影だけを落とす箱（ワールド）。少し細めにして、体より太い影にしない。空の格子は null。</summary>
    private static Matrix4x4? ShadowBox(Aigis.Physics.Voxels.VoxelBody body)
    {
        var grid = body.Grid;
        var cached = OccupiedCache.GetValue(grid, static g => new StrongBox<(int, (Vector3, Vector3)?)>((g.Version, g.OccupiedBounds())));
        if (cached.Value.Version != grid.Version)
        {
            cached.Value = (grid.Version, grid.OccupiedBounds());
        }

        return cached.Value.Bounds is { } b
            ? Matrix4x4.CreateScale(b.HalfExtents * 2f * 0.85f) * Matrix4x4.CreateTranslation(b.Center) * body.GridToWorld()
            : null;
    }

    /// <summary>
    /// ボクセルの体（部位と切り落とされた破片）を描く指示を、呼び出し側のリストへ詰め直す。各部位の 3D テクスチャは
    /// 格子が変わったときだけ書き直され、GPU はそこから表面（空のボクセルとの境目の面）を作る。
    /// </summary>
    public static void FillVoxels(BoxingGame game, List<Aigis.Render.Voxels.VoxelVolumeDraw> voxels)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(voxels);
        voxels.Clear();
        var staging = game.Staging;
        foreach (var fighter in game.AllFighters.Concat(game.Crowd)) // 選手と会場の NPC
        {
            if (fighter.Voxels is not { } body)
            {
                continue;
            }

            // 目: 相手（バトルロイヤルでは狙っている相手）を見る黒目とまばたき（見た目だけ）。
            var other = game.TargetOf(fighter);
            // The angled eye pairs carry their pupils in their own voxel sockets.
            MiniRing.Voxels.EyePose? eyes = !fighter.Build.Plan.Anatomy.HasFaceLayer
                ? null
                : new MiniRing.Voxels.EyePose(fighter.Eyes.Closure, MiniRing.Voxels.EyeGaze.TargetOf(fighter, other));
            var partsStart = Aigis.Foundation.Voxels.StepProfile.Begin();
            foreach (var part in body.Layers)
            {
                if (game.HidePlayerHead && ReferenceEquals(fighter, game.Player) && part.Kind == BodyPartKind.Head)
                {
                    continue; // 一人称: 自分の頭は目の描画に入れない（カメラが頭の中にある）
                }

                var draw = Flatten(game, fighter, part, part.Draw(fighter.Cyanosis, eyes, fighter.Pallor, fighter.Lividity)); // 血の酸素が減ると青紫に、心臓が送りきれないと青白く（見た目だけ）。顔の層も同じ
                voxels.Add(ReferenceEquals(fighter, game.Player) ? draw with { Opacity = game.PlayerBodyOpacity } : draw); // 一人称: 自分の体は半透明
            }

            Aigis.Foundation.Voxels.StepProfile.End(Aigis.Foundation.Voxels.StepProfile.Slot.RenderParts, partsStart);
            var fragmentsStart = Aigis.Foundation.Voxels.StepProfile.Begin();
            foreach (var fragment in body.Fragments)
            {
                voxels.Add(Flatten(game, fighter, fragment, fragment.Draw()));
            }

            Aigis.Foundation.Voxels.StepProfile.End(Aigis.Foundation.Voxels.StepProfile.Slot.RenderFragments, fragmentsStart);
            var bridgesStart = Aigis.Foundation.Voxels.StepProfile.Begin();

            // 関節のつなぎ（関節を曲げて開いた隙間を埋める肉・骨）: 関節がまだつながっている間だけ、今の両側の物質から作って描く（見た目だけ）。
            // 両側が削れればつなぎも細り、関節が外れれば描かない: 見えている首がつながっていれば、首はつながっている。
            foreach (var bridge in body.Bridges)
            {
                var (parent, child) = (bridge.Parent.Body.BodyId, bridge.Child.Body.BodyId);
                if (fighter.JointIntact(parent, child) && body.JointHeld(parent, child)
                    && !(game.HidePlayerHead && ReferenceEquals(fighter, game.Player) && bridge.Child.Kind == BodyPartKind.Head))
                {
                    var view = bridge.View();
                    var draw = Flatten(game, fighter, view, view.Draw());
                    voxels.Add(ReferenceEquals(fighter, game.Player) ? draw with { Opacity = game.PlayerBodyOpacity } : draw);
                }
            }

            Aigis.Foundation.Voxels.StepProfile.End(Aigis.Foundation.Voxels.StepProfile.Slot.RenderBridges, bridgesStart);
        }

        foreach (var weapon in game.Weapons)
        {
            var first = voxels.Count;
            weapon.AddDraws(voxels, game.WielderOf(weapon)?.Voxels?.SkinColor); // 素手の拳は持ち主の肌の色で
            if (staging is not null && staging.Solids.TryGetValue(weapon.Kind, out var shade))
            {
                for (var i = first; i < voxels.Count; i++)
                {
                    voxels[i] = voxels[i] with { Shade = shade }; // 会場の見せ方が決める明るさ（煤けた鉄球・汚れた壁）
                }
            }
        }

        foreach (var prop in game.BreakProps)
        {
            voxels.Add(prop.Draw()); // 休みの小物（ボトル・タオル・スマホ。持っている手の前腕に付いて描く）
        }

        DisplaySpace.Standard.Voxels(voxels); // 物理の空間 → 表示の空間
    }

    /// <summary>単色の見た目（<see cref="BoxingGame.FlatBodies"/>）の体の色: 赤の側・青の側（元の表面）と、傷で出た面（両者同じ）。見た目だけ。</summary>
    public static readonly Vector4 FlatRed = new(0.85f, 0.18f, 0.16f, 1f);

    /// <inheritdoc cref="FlatRed"/>
    public static readonly Vector4 FlatBlue = new(0.16f, 0.32f, 0.88f, 1f);

    /// <inheritdoc cref="FlatRed"/>
    public static readonly Vector4 FlatWound = new(1f, 0.92f, 0.1f, 1f);

    /// <summary>単色の見た目なら、部位の 3D テクスチャを「表面 = 選手の色・傷で出た面 = 黄」に塗り替えた描く指示（そうでなければそのまま）。</summary>
    private static Aigis.Render.Voxels.VoxelVolumeDraw Flatten(BoxingGame game, Fighter fighter, Voxels.VoxelPart part, Aigis.Render.Voxels.VoxelVolumeDraw draw)
    {
        if (!game.FlatBodies)
        {
            return draw;
        }

        var red = game.InitialCorners.RedKit(game.AllFighters.ToList().IndexOf(fighter));
        part.Volume.Paint(part.Body.Grid, red ? FlatRed : FlatBlue, FlatWound);
        return draw;
    }

    /// <summary>
    /// 体はローポリのメッシュ（<see cref="BoxerModel"/>）。へこんでいない部位は静的メッシュ 1 個、
    /// へこんだ部位は三角形ごとに直角三角形のインスタンスへ分解して、変形した形と変形量の色（白 → 赤）で描く。
    /// 体が白一色なので、どちらのファイターかはグローブの色で見分ける。
    /// </summary>
    private static void AddFighter(List<PrimitiveInstance> instances, PhysicsWorld world, Fighter fighter, BoxerModel model, BoxerSkin skin, Vector4 glove, bool voxelHands)
    {
        if (fighter.Voxels is { } voxels)
        {
            AddVoxelFighter(instances, fighter, voxels, glove, voxelHands);
            return;
        }

        foreach (var id in fighter.AllParts)
        {
            var s = world.GetState(id);
            var body = Matrix4x4.CreateFromQuaternion(s.Orientation) * Matrix4x4.CreateTranslation(s.Position);
            var dented = skin.Part(id);
            if (!dented.IsDented)
            {
                instances.Add(new PrimitiveInstance(PrimitiveKind.Cube, body, Vector3.Zero, DentedMesh.Undamaged, Mesh: model.RestMesh(fighter.KindOf(id))));
                continue;
            }

            var (locals, colors) = dented.Triangles();
            for (var i = 0; i < locals.Count; i++)
            {
                instances.Add(new PrimitiveInstance(PrimitiveKind.Cube, locals[i] * body, Vector3.Zero, colors[i], Mesh: RightTriangles.UnitMesh));
            }
        }

        foreach (var hand in new[] { Hand.Left, Hand.Right })
        {
            // ボクセルの手の試合（BoxingCorners.VoxelGloves）では、手はいつもボクセルの物（はめた物・握る拳・切られた手にはめた素手の拳）で、
            // 球は描かない: 何にも覆われないのは、放した歩から素手の拳をはめる歩までの 1〜2 歩だけ（手の組織は台帳にある）。
            // 球（グローブ・肌色の小さな拳）は、はめる物の無い古い試合のためだけ。
            if (voxelHands || fighter.FistCovered(hand))
            {
                continue; // ボクセルのグローブ（武器と同じに描く。腕が折れた後もぶら下がる）か、手が無い
            }

            var wields = fighter.BareFist(hand); // 武器を放した後も素手のまま
            instances.Add(new PrimitiveInstance(PrimitiveKind.Sphere, Matrix4x4.CreateTranslation(fighter.GloveCenter(hand)),
                new Vector3(fighter.GloveRadius * (wields ? BareFistScale : 1f), 0f, 0f), wields ? BareFist : glove));
        }

        // 顔の向きが分かるよう、眼窩のノードに目を 2 つ（へこめば目も一緒に動く）。
        var head = world.GetState(fighter.Parts.Head);
        var face = skin.Part(fighter.Parts.Head);
        foreach (var socket in new[] { BoxerShapes.EyeSockets.Left, BoxerShapes.EyeSockets.Right })
        {
            instances.Add(new PrimitiveInstance(PrimitiveKind.Sphere,
                Matrix4x4.CreateTranslation(head.Position + Vector3.Transform(face.Position(socket), head.Orientation)),
                new Vector3(EyeRadius, 0f, 0f), new Vector4(0.05f, 0.05f, 0.05f, 1f)));
        }
    }
}
