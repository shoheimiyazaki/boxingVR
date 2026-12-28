using System.Globalization;
using System.Numerics;
using Aigis.Render;
using Aigis.Render.Cinematic;
using Aigis.Render.Voxels;

namespace MiniRing;

/// <summary>描画・HUD の組み立て（viewer。試合の計算に入らない。BoxingGame.cs から移しただけで挙動は変えない）。</summary>
public sealed partial class BoxingGame
{
    /// <summary>
    /// このフレームの描画データ。返すリストは使い回しで、次の呼び出しで中身が入れ替わる
    /// （Triage の <c>BuildRenderables</c> と同じ。受け取ったらそのフレームのうちに描くこと）。
    /// </summary>
    public (IReadOnlyList<PrimitiveInstance> Instances, IReadOnlyList<DebugLine> Lines) BuildRenderables()
    {
        BoxingRenderer.Fill(this, showTargetGhosts: true, _renderInstances, _renderLines);
        return (_renderInstances, _renderLines);
    }

    /// <summary>
    /// このフレームのボクセルの体（3D テクスチャと置き場所）。返すリストは使い回し（<see cref="BuildRenderables"/> と同じ）。
    /// </summary>
    public IReadOnlyList<VoxelVolumeDraw> BuildVoxelVolumes()
    {
        BoxingRenderer.FillVoxels(this, _renderVoxels);
        if (HasLightsaber && Staging is null)
        {
            // ボクセルは固定の舞台の光で描かれ、部屋の明るさ（会場の照明）を受けない。暗い部屋の体が明るいままにならないよう、受ける光を絞る
            // （刃・目の白目は明るい面なので自分の色のまま光る）。
            for (var i = 0; i < _renderVoxels.Count; i++)
            {
                _renderVoxels[i] = _renderVoxels[i] with { Shade = SaberBodyShade };
            }
        }

        return _renderVoxels;
    }

    /// <summary>中継の会場（描画だけ。null なら今までの居間）。リングのある試合で、会場（<see cref="Venue"/>）の無いときに使う。</summary>
    public Presentation.BroadcastHall? Hall { get; set; }

    /// <summary>中継の会場を、物理の空間で足す。解析の映像（<see cref="StageDim"/> を下げた撮り）では、客席を暗く沈めて体だけを読ませる。</summary>
    internal void WriteHall(List<PrimitiveInstance> instances)
    {
        if (!HasRing || FlatBodies || Hall is null)
        {
            return;
        }

        var first = instances.Count;
        Hall.Write(instances, _lookTime);
        for (var i = first; StageDim < 1f && i < instances.Count; i++)
        {
            var c = instances[i].Color;
            instances[i] = instances[i] with { Color = new System.Numerics.Vector4(c.X * StageDim, c.Y * StageDim, c.Z * StageDim, c.W) };
        }
    }

    /// <summary>当たった瞬間の光と会場の空気の粒（返すリストは使い回し）。</summary>
    public IReadOnlyList<ParticleInstance> BuildParticles()
    {
        _renderParticles.Clear();
        ArenaLook.WriteAtmosphere(Display.Point(Layout.Center), Display.Length(Layout.Size), Display.Length(RingSurfaceHeight), _lookTime, _renderParticles); // 表示の空間
        var arena = _renderParticles.Count;
        _impacts.WriteParticles(_renderParticles);
        _debris.WriteTrails(_renderParticles);
        _wounds.WriteHalos(_renderParticles);
        WriteBladeHalos(_renderParticles);
        WriteDust(_renderParticles);
        if (Staging is { } staging)
        {
            Venues.VenueStage.WriteParticles(staging, _ring.SurfaceCenter, _lookTime, _renderParticles);
        }

        WriteFirearmParticles(_renderParticles);
        Display.Particles(_renderParticles, arena); // 物理の空間 → 表示の空間
        return _renderParticles;
    }

    /// <summary>床に落ちた血の染み（表示の空間。布は試合ごとに 1 枚を使い回す）。</summary>
    public IReadOnlyList<DecalQuadDraw> BuildDecals()
    {
        _renderDecals.Clear();
        _blood.WriteDecals(_renderDecals, Display);
        return _renderDecals;
    }

    private readonly List<DecalQuadDraw> _renderDecals = [];

    /// <summary>会場の照明（<see cref="ArenaLook"/>）に、出ているライトセーバーの刃の光（刃に沿った点光源）を足した物。</summary>
    public SceneLighting BuildLighting() => Staging is { } staging
        ? RoomLighting() with { Environment = ForViewer(Venues.VenueStage.Environment(staging, _ring.SurfaceCenter, _lookTime, MovingLights(), StageSupersample)) }
        : RoomLighting();

    /// <summary>会場の見せ方（描画だけ。docs/STAGE_LOOK.md）。無い会場・単色の体・<see cref="CinematicStage"/> を切ったときは null = 今までの絵。</summary>
    public Venues.VenueStaging? Staging => CinematicStage && !FlatBodies && Venue is { } venue ? Venues.StagingCatalog.For(venue.Id) : null;

    /// <summary>会場の見せ方を使うか（既定 真。VR は 1 コマの予算が短いので切る）。</summary>
    public bool CinematicStage { get; set; } = true;

    /// <summary>会場の見せ方の内部の解像度（出力の 1〜2 倍。動画は時間があるので上げられる）。</summary>
    public float StageSupersample { get; set; } = 1f;

    /// <summary>動く物の灯り（物理の空間）: 刃の光・当たりの閃光・会場の仕掛けの灯り（電車の前照灯・プレスの予告のランプ…）。</summary>
    private IEnumerable<EnvironmentLight> MovingLights()
    {
        var flicker = BladeFlicker();
        foreach (var blade in PlasmaBlades())
        {
            for (var k = 0; k < SaberLightsPerBlade; k++)
            {
                yield return new EnvironmentLight(Vector3.Lerp(blade.Root, blade.End, (k + 0.5f) / SaberLightsPerBlade), blade.Weapon.Plasma?.Hue ?? SaberLightColor, StageSaberLight * flicker, 6f, Scatter: 0.6f);
            }
        }

        foreach (var (position, strength, color, age) in _plasmaFlashes)
        {
            var fade = 1f - (age / PlasmaFlashSeconds);
            yield return new EnvironmentLight(position, color, StageSaberLight * strength * fade * fade * 3f, 6f, Scatter: 0f);
        }

        foreach (var (view, look) in GimmickViews)
        {
            foreach (var light in MiniRing.Gimmicks.GimmickStage.Lights(view, look))
            {
                yield return light;
            }
        }
    }

    private const float StageSaberLight = 1.4f;

    private SceneLighting RoomLighting()
    {
        var blades = PlasmaBlades();
        var room = HasLightsaber ? DimmedForSaber(_lighting) : _lighting;
        if (blades.Count == 0 && _plasmaFlashes.Count == 0)
        {
            return room;
        }

        var lights = room.PointLights.ToBuilder();
        var flicker = BladeFlicker();
        foreach (var blade in blades)
        {
            for (var k = 0; k < SaberLightsPerBlade; k++)
            {
                var at = Vector3.Lerp(blade.Root, blade.End, (k + 0.5f) / SaberLightsPerBlade);
                lights.Add(new PointLight(Display.Point(at), blade.Weapon.Plasma?.Hue ?? SaberLightColor, SaberLightIntensity * flicker, Display.Length(SaberLightRange)));
            }
        }

        // 当たった所の一瞬の光（焼き切り・刃どうしのぶつかり）。強く始まり、すばやく消える。
        foreach (var (position, strength, color, age) in _plasmaFlashes)
        {
            var fade = 1f - (age / PlasmaFlashSeconds);
            lights.Add(new PointLight(Display.Point(position), color, strength * fade * fade * 0.7f, Display.Length(PlasmaFlashRange)));
        }

        return room with { PointLights = lights.ToImmutable() };
    }

    // 刃の光（見た目だけ。試合に響かない）: 刃 1 本に点光源 3 つ（根元・中・先）。色は刃のプラズマの表の色、届く距離 1.6 m（リングの床と近くの物を照らす）。
    private const int SaberLightsPerBlade = 5;
    private const float SaberLightIntensity = 0.35f;
    private const float SaberLightRange = 1.5f;

    /// <summary>当たった所の一瞬の光の届く距離 [m]。</summary>
    private const float PlasmaFlashRange = 2f;

    /// <summary>刃の光のゆらぎ（1 前後。閉じ込めの場の脈動: 試合の時計から出す、描くだけ）。</summary>
    private float BladeFlicker() => 1f + (0.12f * MathF.Sin(_plasmaClock * 83f)) + (0.08f * MathF.Sin((_plasmaClock * 37f) + 1.3f)) + (0.05f * MathF.Sin(_plasmaClock * 151f));

    /// <summary>ライトセーバーを持つ試合か（刃が消えても部屋は暗いまま。照明が途中で変わらないように、持っているかだけで決める）。</summary>
    private bool HasLightsaber => _weapons.Exists(w => w.Plasma is not null);

    /// <summary>ライトセーバーの試合の部屋の明るさの倍率（主光・環境光・天井の灯り・窓の光）。刃の光が映えるよう控えめにする。ほかの試合・会場は変えない。</summary>
    private const float SaberRoomDim = 0.42f;

    /// <summary>ライトセーバーの試合でボクセル（体・武器）が受ける固定の舞台の光の割合（部屋の暗さに合わせる。0.4 で顔や肌の色の違いは読める）。</summary>
    private const float SaberBodyShade = 0.52f;

    private static SceneLighting DimmedForSaber(SceneLighting lighting) => lighting with
    {
        Sun = lighting.Sun with { Intensity = lighting.Sun.Intensity * SaberRoomDim },
        Ambient = lighting.Ambient with { Intensity = lighting.Ambient.Intensity * SaberRoomDim },
        PointLights = [.. lighting.PointLights.Select(p => p with { Intensity = p.Intensity * SaberRoomDim })],
        SpotLights = [.. lighting.SpotLights.Select(s => s with { Intensity = s.Intensity * SaberRoomDim })],
    };

    /// <summary>ライトセーバーの試合の画面の仕上げ: 明るい所のにじみ（ブルーム）を強く・広くして、刃の暈を出す。</summary>
    private PostProcessSettings? SaberFinish(PostProcessSettings? finish) =>
        finish is { } f && HasLightsaber ? f with { BloomIntensity = f.BloomIntensity * 2.8f, BloomRadiusPixels = f.BloomRadiusPixels * 1.7f, BloomThreshold = f.BloomThreshold * 1.15f, Exposure = f.Exposure * 0.85f } : finish;

    /// <summary>刃のまわりの熱いにじみ（加算の光の玉を刃に沿って並べる）: 根元から先まで、先ほど大きく、脈動する。触れたら焼かれそうな熱を見せる。</summary>
    private void WriteBladeHalos(List<ParticleInstance> into)
    {
        var flicker = BladeFlicker();
        foreach (var blade in PlasmaBlades())
        {
            var hue = blade.Weapon.Plasma?.Hue ?? SaberLightColor;
            const int count = 12;
            for (var k = 0; k < count; k++)
            {
                var u = (k + 0.5f) / count;
                var at = Vector3.Lerp(blade.Root, blade.End, u);
                into.Add(new ParticleInstance(at, 0.30f + (0.08f * u), new Vector4(hue, 0.10f * flicker), Blend: ParticleBlend.Additive)); // 外の広い暈（刃の色）
                into.Add(new ParticleInstance(at, 0.11f + (0.04f * u), new Vector4(hue, 0.28f * flicker), Blend: ParticleBlend.Additive)); // 中のにじみ（刃の色）
                into.Add(new ParticleInstance(at, 0.045f, new Vector4(0.95f, 0.98f, 1f, 0.4f * flicker), Blend: ParticleBlend.Additive)); // 白い芯
            }

            into.Add(new ParticleInstance(blade.End, 0.14f, new Vector4(Vector3.Lerp(hue, Vector3.One, 0.5f), 0.22f * flicker), Blend: ParticleBlend.Additive)); // 先の熱い玉
            into.Add(new ParticleInstance(blade.Root, 0.11f, new Vector4(Vector3.Lerp(hue, Vector3.One, 0.6f), 0.2f * flicker), Blend: ParticleBlend.Additive)); // 口の白熱
        }
    }
    private static readonly Vector3 SaberLightColor = new(0.45f, 0.82f, 1f);

    /// <summary>リングに落ちる影。</summary>
    public ShadowMapConfig? BuildShadow() => HasRing
        ? ArenaLook.Shadow(Display.Point(Layout.Center), Display.Length(Layout.Size), Display.Length(RingSurfaceHeight))
        : StageShadow();

    /// <summary>
    /// 足場だけの会場の影の範囲（表示の空間）: 基準の面の中心から水平に ±<see cref="StageShadowHalf"/>、上下は面の 5 m 下（下の足場・ネット）から 2.5 m 上まで。
    /// 地上までは覆わない（影の地図の細かさを足場に使う）。見た目だけ。
    /// </summary>
    private ShadowMapConfig StageShadow()
    {
        var c = Display.Point(_ring.SurfaceCenter);
        var half = Display.Length(StageShadowHalf);
        return new ShadowMapConfig(new Vector3(c.X - half, c.Y - Display.Length(5f), c.Z - half), new Vector3(c.X + half, c.Y + Display.Length(2.5f), c.Z + half));
    }

    /// <summary>足場だけの会場で影を落とす水平の半分の幅 [m]（建設中のビルの床と橋 ≈ 13 m が入る）。</summary>
    private const float StageShadowHalf = 8f;

    /// <summary>物理の空間 → 表示の空間の変換（描画・カメラ・HUD が通す。試合の計算には入らない）。</summary>
    public DisplaySpace Display { get; } = DisplaySpace.Standard;

    /// <summary>画面用の仕上げ（光のにじみ・陰り・コントラスト）。</summary>
    public PostProcessSettings? BuildPostProcess() => Staging is { } staging
        ? ArenaLook.StageFinish(staging.Grade.Vignette)
        : SaberFinish(_screenFinish);

    /// <summary>
    /// 両ボクサーの顔の窓（<see cref="MiniRing.FaceCam"/>）を出すか。描画だけの設定で、試合の計算・記録には響かない。
    /// ここでは窓の縁（HUD の図形）だけを描く。窓の中身はホストが <see cref="FaceCam.Views"/> で重ねる。
    /// </summary>
    public FaceCam? FaceCam { get; set; }

    /// <summary>
    /// 一人称（VR の <c>--first-person</c>）の目の描画で、自分の頭（付いている頭の部位のボクセル。髪・顔・目はその格子の中）を描かない。カメラが頭の中に入り、
    /// 目の前に自分の頭が来て邪魔になるのを避ける描画だけの設定: 物理・当たり・相手から見た姿・試合の計算・記録には響かない。切り落とされた頭（破片）は描く。
    /// </summary>
    public bool HidePlayerHead { get; set; }

    /// <summary>
    /// 見る AI（tools/vlm）向けの単色の見た目: 体は選手ごとに 1 色（赤の側・青の側）、傷で出た面だけ黄、部屋を描かない。
    /// 描画だけの設定で、物理・当たり・試合の計算・記録には響かない。
    /// </summary>
    public bool FlatBodies { get; set; }

    /// <summary>
    /// 自分の体（プレイヤーの付いている部位のボクセル）を描く不透明度（1 = 不透明、既定）。一人称（VR の <c>--first-person</c>）では
    /// <see cref="BoxingRenderer.FirstPersonBodyOpacity"/> にして、目の前の自分の腕・胴越しに相手が見えるようにする。描画だけの設定で、
    /// 物理・当たり・相手から見た姿・試合の計算・記録には響かない。手（グローブ・素手の拳）・握った武器・切り落とされた部位は不透明のまま。
    /// </summary>
    public float PlayerBodyOpacity { get; set; } = 1f;

    /// <summary>ホストが試合を進めている速さ（<see cref="GameSpeed"/>）。HUD に出すだけで、試合の計算には響かない（速さはホストが 1 歩の時間で決める）。</summary>
    public GameSpeed? Speed { get; set; }

    /// <summary>HUD の図形: スタミナのメーター（テレビ中継なら得点表と時計）、10 カウントの目盛り、潰れた目の側を暗くする帯（<see cref="BlindHud"/>）、顔の窓の縁（<see cref="FaceCam"/> があるときだけ）。</summary>
    public IReadOnlyList<UiShapeDraw> BuildOverlayShapes(Matrix4x4 viewProjection, Vector2 screenSizePixels)
        => [
            .. Rules is not null
                ? TvHud.Shapes(this, screenSizePixels)
                : [.. TvHud.StaminaBar(new Vector2(24f, 102f), StaminaBarWidth, 8f, Player),
                   .. TvHud.StaminaBar(new Vector2(screenSizePixels.X - 24f - StaminaBarWidth, 102f), StaminaBarWidth, 8f, Cpu)],
            .. DownCountHud.Shapes(this, viewProjection, screenSizePixels),
            .. BlindHud.Shapes(this, screenSizePixels),
            .. FaceCam?.Frames(this, screenSizePixels) ?? [],
            .. FadeHud.Shapes(this, screenSizePixels),
        ];

    /// <summary>有効打突の審判の宣告の言葉（団体ごと。<see cref="PointCallHud.Word"/>。表示だけ）。</summary>
    public IReadOnlyDictionary<string, string>? PointWords { get; init; }

    /// <summary>名前の下のスタミナのメーターの幅 [px]。</summary>
    private const float StaminaBarWidth = 130f;

    public IReadOnlyList<ScreenTextDraw> BuildOverlayText(Matrix4x4 viewProjection, Vector2 screenSizePixels)
    {
        var white = new Vector4(1f, 1f, 1f, 1f);
        var list = new List<ScreenTextDraw>();
        if (Rules is not null)
        {
            list.AddRange(TvHud.Text(this, screenSizePixels, RedLabel, BlueLabel)); // テレビ中継: 得点表と時計
        }
        else
        {
            list.Add(UiFont.Text($"{PlayerWins} - {CpuWins}", new Vector2(screenSizePixels.X * 0.5f, 20f), 32f, white, TextAnchor.Center));
            AddCondition(list, RedLabel, Cpu, new Vector2(24f, 20f), TextAnchor.Left, new Vector4(1f, 0.45f, 0.4f, 1f));
            AddCondition(list, BlueLabel, Player, new Vector2(screenSizePixels.X - 24f, 20f), TextAnchor.Right, new Vector4(0.5f, 0.65f, 1f, 1f));
        }

        if (LastHit is { } hit)
        {
            var who = hit.Attacker == Player ? RedLabel : hit.Attacker == Cpu ? BlueLabel : hit.Attacker.Name; // 会場の NPC の当たりはその名前で
            var text = $"{who} {(hit.Hand == Hand.Left ? "L" : "R")} > {HitZones.Label(hit.Zone)}  {hit.Damage:0}  " +
                $"{hit.ImpactMass:0.0}kg x {hit.Speed:0.0}m/s  BODY {Percent(hit.BodyShare)}";
            list.Add(HudText(text, new Vector2(screenSizePixels.X * 0.5f, screenSizePixels.Y - 56f), 32f, white, TextAnchor.Center));
        }

        list.AddRange(DownCountHud.Text(this, viewProjection, screenSizePixels, f => f == Player ? RedLabel : BlueLabel,
            f => f == Player ? new Vector4(1f, 0.45f, 0.4f, 1f) : new Vector4(0.5f, 0.65f, 1f, 1f), HudFont));

        if (Speed is { } speed)
        {
            list.Add(HudText($"{speed.Label}  [1] 0.5x  [2] 0.75x  [3] 1.0x", new Vector2(24f, screenSizePixels.Y - 24f), 16f,
                new Vector4(0.85f, 0.85f, 0.85f, 0.8f), TextAnchor.Left));
        }

        // 審判の宣告（団体の言葉）。言葉の無いホストでは、下の知らせがそのまま出る。
        var calling = PointWords is not null && SincePointCall <= PointCallHud.ShowSeconds;
        if (calling)
        {
            list.AddRange(PointCallHud.Text(this, screenSizePixels, f => f == Player ? RedLabel : BlueLabel, f => f == Player ? new Vector4(1f, 0.45f, 0.4f, 1f) : SecondTint(new Vector4(0.5f, 0.65f, 1f, 1f)), PointWords));
        }

        if (Message.Length > 0 && !calling)
        {
            list.Add(HudText(Message, new Vector2(screenSizePixels.X * 0.5f, screenSizePixels.Y * 0.3f), 64f, white, TextAnchor.Center));
        }

        return list;
    }

    /// <summary>試合の HUD の字形: デスクトップの HUD は DotGothic16（<see cref="UiFont"/>、16 px の整数倍）、テレビ中継（<see cref="Rules"/> あり）は OS のフォントのまま。</summary>
    private TextFont HudFont => Rules is null ? TextFont.Pixel : TextFont.System;

    private ScreenTextDraw HudText(string text, Vector2 at, float pixelHeight, Vector4 color, TextAnchor anchor) =>
        HudFont == TextFont.Pixel ? UiFont.Text(text, at, pixelHeight, color, anchor) : new ScreenTextDraw(text, at, pixelHeight, color, anchor);

    private void AddCondition(List<ScreenTextDraw> list, string name, Fighter opponent, Vector2 at, TextAnchor anchor, Vector4 color)
    {
        // 得点 = 相手に与えたダメージとクリーンヒット数（ダメージは動きに影響しない）。
        string[] lines =
        [
            name,
            string.Create(CultureInfo.InvariantCulture, $"DAMAGE {ScoredAgainst(opponent):0}"),
            string.Create(CultureInfo.InvariantCulture, $"CLEAN HITS {CleanHitsAgainst(opponent)}"),
        ];
        for (var i = 0; i < lines.Length; i++)
        {
            var y = i == 0 ? 0f : 18f + (i * 20f); // 名前 32 px、下の 2 行 16 px（UiFont の 2 倍・1 倍）。メーター（y = 102）の上に収まる
            list.Add(UiFont.Text(lines[i], at + new Vector2(0f, y), i == 0 ? 32f : 16f, color, anchor));
        }
    }

    private static string Percent(float value) => (value * 100f).ToString("0", CultureInfo.InvariantCulture) + "%";
}
