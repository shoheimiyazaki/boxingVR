using System.Numerics;

namespace MiniRing.Weapons;

/// <summary>弾の込め方の形: 着脱する弾倉か、1 発ずつ込める筒か。</summary>
public enum FeedKind
{
    /// <summary>弾倉を抜いて、新しい弾倉を差す。</summary>
    Magazine,

    /// <summary>銃の下の口から筒へ 1 発ずつ込める。</summary>
    Tube,

    /// <summary>
    /// 薬室へ直に込める（回転弾倉・中折れ）: 開くと撃った薬莢が落ち、1 発ずつ差して閉じる。どの弾も初めから薬室にあり、次の弾は引き金を引く指が送る。
    /// 動く部品は後ろへ滑らず、軸のまわりに開く（<see cref="FirearmSpec.Hinge"/>）。
    /// </summary>
    Chambers,
}

/// <summary>
/// 銃の種類ごとの値（docs/FIREARMS.md）。実在の製品ではない架空の銃で、値は公開されている弾道の代表値の幅の中ほど。点は銃の格子のローカル
/// （握りが X、銃口が −Y、右が +Z）。
/// </summary>
/// <param name="Projectile">弾 1 粒の性質。</param>
/// <param name="Pellets">1 発で飛ぶ粒の数。</param>
/// <param name="MuzzleSpeed">銃口を出る速さ [m/s]。</param>
/// <param name="GasImpulse">火薬のガスが銃口から出て銃を押す力積 [N·s]。</param>
/// <param name="Spread">銃口の向きからの粒の散らばり（片軸の標準偏差）[rad]。</param>
/// <param name="Capacity">弾倉・筒に入る数。</param>
/// <param name="Feed">込め方。</param>
/// <param name="SelfLoading">撃った反動で次の弾が薬室へ入るか（入らなければ、先台を手で引いて戻す）。</param>
/// <param name="Automatic">引き金を引いている間、撃ち続けるか。</param>
/// <param name="CycleSeconds">撃ってから次の弾が薬室に入るまで [s]。</param>
/// <param name="Travel">動く部品（遊底・ボルト・先台）が後ろへ動く長さ [m]。</param>
/// <param name="Muzzle">銃口の中心。</param>
/// <param name="Grip">引き金を引く手が握る点（柄の芯）。</param>
/// <param name="HandleSpan">握りの範囲（ローカル X）。</param>
/// <param name="HandleRadius">握りの太さ（半径）。</param>
/// <param name="Support">添える手の点。</param>
/// <param name="SupportTurn">添える手が巻く柄の向き（縦の握りからの回転。先台は前後に伸びる柄を下から、拳銃は握った手の上から左前へ巻く）。</param>
/// <param name="Handle">空いた手が引く所（遊底の後ろ・ボルトのつまみ・先台）。</param>
/// <param name="LoadPort">弾倉・散弾が入る口。</param>
/// <param name="Butt">銃床の端の中心（拳銃は無い: null）。</param>
/// <param name="RearSight">照門。</param>
/// <param name="FrontSight">照星。</param>
/// <param name="EjectPort">薬莢が出る口。</param>
public sealed record FirearmSpec(ProjectileSpec Projectile, int Pellets, float MuzzleSpeed, float GasImpulse, float Spread, int Capacity, FeedKind Feed, bool SelfLoading,
    bool Automatic, float CycleSeconds, float Travel, Vector3 Muzzle, Vector3 Grip, (float Min, float Max) HandleSpan, float HandleRadius, Vector3 Support, Quaternion SupportTurn, Vector3 Handle,
    Vector3 LoadPort, Vector3? Butt, Vector3 RearSight, Vector3 FrontSight, Vector3 EjectPort)
{
    // ── 手で扱う所の近さ（手の大きさ: 掌の幅 8〜9 cm に、指の届く分を足した物）。
    /// <summary>空いた手が、つかむ所・込める口に届いたとみる距離 [m]。</summary>
    internal const float HandReachOfPart = 0.085f;

    /// <summary>口に届く距離からこれだけ離れれば、手は口から離れたとみる [m]。</summary>
    internal const float HandClearOfPart = 0.012f;

    /// <summary>ばらの弾を 1 度に握る数（掌に収まり、指先へ 1 発ずつ送れる数）。</summary>
    internal const int Handful = 3;

    /// <summary>空いた手が、腰の弾入れに届いたとみる距離 [m]（弾入れは掌より大きい）。</summary>
    internal const float HandReachOfPouch = 0.14f;

    /// <summary>肩のくぼみの中心（握る手の側の肩の関節から、体の中心へ・下へ・前へ [m]）。</summary>
    internal static Vector3 ShoulderPocketLocal(Hand hand) => new(-hand.LocalSide() * 0.045f, -0.045f, 0.075f);

    /// <summary>薬室の前から銃口までの銃身の長さ [m]（<see cref="FirearmShapes"/> の銃身の円柱）。</summary>
    public required float BarrelLength { get; init; }

    /// <summary>撃ち尽くすと、動く部品が後ろで止まるか（止まらない銃は、弾倉を替えた後に必ず手で引く）。</summary>
    public bool HoldsOpen { get; init; } = true;

    /// <summary>開く部品の軸: 通る点・向き・いっぱいに開いた角度 [rad]（<see cref="FeedKind.Chambers"/> だけ）。</summary>
    public (Vector3 Pivot, Vector3 Axis, float Angle)? Hinge { get; init; }

    /// <summary>開く部品を <paramref name="action"/>（0..1）だけ開いた動き（ローカル）。</summary>
    internal static Matrix4x4 Swung((Vector3 Pivot, Vector3 Axis, float Angle) hinge, float action) =>
        Matrix4x4.CreateTranslation(-hinge.Pivot) * Matrix4x4.CreateFromAxisAngle(hinge.Axis, hinge.Angle * action) * Matrix4x4.CreateTranslation(hinge.Pivot);

    /// <summary>込める物を口の外で構える所の、<see cref="LoadPort"/> からのずれ: 弾倉・筒は下、開いた薬室は後ろの口の先。</summary>
    internal Vector3 LoadFrom => Hinge is { } h ? Vector3.TransformNormal(new Vector3(0f, 0.12f, 0f), Swung(h, 1f)) : new Vector3(-0.13f, 0f, 0f);

    /// <summary>開いた部品を閉じる手の道（ローカル）: 開いた部品の外側（回転弾倉の横・銃身の下）へ拳と指の厚みだけ離れて当て、閉じた所まで押す。</summary>
    internal (Vector3 From, Vector3 To) Shut
    {
        get
        {
            if (Hinge is not { } h)
            {
                return (Handle, Handle);
            }

            var closed = Cylinder ?? Support;
            var open = Vector3.Transform(closed, Swung(h, 1f));
            var outside = Vector3.Normalize(open - closed) * 0.12f;
            return (open + outside, closed + outside);
        }
    }

    /// <summary>回転弾倉の芯の点（撃つたびに 1 発分回る。芯は前後の向き）。回らない銃は null。</summary>
    public Vector3? Cylinder { get; init; }

    /// <summary>次の弾が残っているときに使う銃身の、<see cref="Muzzle"/> からのずれ（上下二連の下の銃身。先に撃つ）。</summary>
    public Vector3 BarrelStep { get; init; }

    /// <summary>銃口の制退器がガスを横・後ろへ曲げて減らす反動の、ガスの力積に対する割合（0 = 無い。1 を越えると、ガスが銃を前へ引く）。</summary>
    public float Brake { get; init; }

    /// <summary>飛び出す薬莢の長さ [m]（見た目だけ）。</summary>
    public float CaseLength { get; init; } = 0.019f;

    /// <summary>空いた手でつかんで引く遊底・ボルトがあるか（先台は添えた手で、回転弾倉・中折れは開いて込める）。</summary>
    public bool HasBolt => SelfLoading && Feed != FeedKind.Chambers;

    /// <summary>次の 1 発が出る銃口（<paramref name="left"/> = 薬室の弾のほかに残っている数）。</summary>
    public Vector3 MuzzleFor(int left) => Muzzle + (BarrelStep * Math.Min(left, 1));

    /// <summary>銃口の向き（ローカル）。</summary>
    public static Vector3 Forward => -Vector3.UnitY;

    /// <summary>1 発が銃を押し返す力積 [N·s]: 飛んで行く粒とガスの運動量。</summary>
    public float RecoilImpulse => (Pellets * Projectile.Mass * MuzzleSpeed) + (GasImpulse * (1f - Brake));

    /// <summary>9 mm の被甲弾。</summary>
    private static readonly ProjectileSpec Bullet = new(0.0080f, 0.0090f, 120e6f, DenseDrag: 0.9f, AirDrag: 0.3f);

    /// <summary>8.4 mm の硬い鉛の粒。</summary>
    private static readonly ProjectileSpec Pellet = new(0.0035f, 0.0084f, 90e6f, DenseDrag: 0.6f, AirDrag: 0.47f);

    private static readonly FirearmSpec PistolSpec = Of(FirearmShapes.Pistol, new(Bullet, 1, 360f, 0.5f, 0.003f, 15, FeedKind.Magazine, SelfLoading: true, Automatic: false,
        CycleSeconds: 0.06f, Travel: 0.035f, Muzzle: new(0.034f, 0.142f, 0f), Grip: new(-0.045f, -0.012f, 0f), HandleSpan: (-0.1f, 0f), HandleRadius: 0.019f,
        Support: new(-0.05f, 0.022f, -0.012f), SupportTurn: AroundHandle(-50f), Handle: new(0.038f, -0.045f, 0f), LoadPort: new(-0.105f, -0.03f, 0f), Butt: null,
        RearSight: new(0.055f, -0.044f, 0f), FrontSight: new(0.055f, 0.126f, 0f), EjectPort: new(0.040f, 0.03f, 0.014f)) { BarrelLength = 0.138f });

    private static readonly FirearmSpec ShotgunSpec = Of(FirearmShapes.Shotgun, new(Pellet, 9, 400f, 2.4f, 0.014f, 6, FeedKind.Tube, SelfLoading: false, Automatic: false,
        CycleSeconds: 0f, Travel: 0.085f, Muzzle: new(0.043f, 0.622f, 0f), Grip: new(-0.045f, -0.012f, 0f), HandleSpan: (-0.1f, 0f), HandleRadius: 0.019f,
        Support: new(-0.002f, 0.335f, 0f), SupportTurn: UnderBarrel(40f), Handle: new(-0.002f, 0.335f, 0f), LoadPort: new(0f, 0.115f, 0f), Butt: new(-0.012f, -0.374f, 0f),
        RearSight: new(0.063f, 0.005f, 0f), FrontSight: new(0.059f, 0.605f, 0f), EjectPort: new(0.040f, 0.1f, 0.017f)) { BarrelLength = 0.472f });

    private static readonly FirearmSpec SubmachineGunSpec = Of(FirearmShapes.SubmachineGun, new(Bullet, 1, 390f, 0.55f, 0.004f, 30, FeedKind.Magazine, SelfLoading: true, Automatic: true,
        CycleSeconds: 0.075f, Travel: 0.05f, Muzzle: new(0.034f, 0.347f, 0f), Grip: new(-0.045f, -0.012f, 0f), HandleSpan: (-0.1f, 0f), HandleRadius: 0.019f,
        Support: new(0.002f, 0.255f, 0f), SupportTurn: UnderBarrel(40f), Handle: new(0.035f, 0.002f, -0.03f), LoadPort: new(-0.045f, 0.126f, 0f), Butt: new(-0.012f, -0.312f, 0f),
        RearSight: new(0.065f, -0.055f, 0f), FrontSight: new(0.065f, 0.19f, 0f), EjectPort: new(0.036f, 0.02f, 0.019f)) { BarrelLength = 0.317f });

    /// <summary>.45 口径の被甲弾（重く、太く、遅い）。</summary>
    private static readonly ProjectileSpec Bullet45 = new(0.0149f, 0.01143f, 120e6f, DenseDrag: 0.9f, AirDrag: 0.3f);

    /// <summary>.357 口径の、先の柔らかい弾（速く当たるので開きやすい）。</summary>
    private static readonly ProjectileSpec Bullet357 = new(0.0102f, 0.00907f, 100e6f, DenseDrag: 0.9f, AirDrag: 0.3f);

    /// <summary>7.62 mm の、鉄の芯の小銃弾（潰れにくい。DenseDrag は途中で横を向く分の平均: ゼラチンで 60〜75 cm）。</summary>
    private static readonly ProjectileSpec Bullet762 = new(0.0079f, 0.00792f, 400e6f, DenseDrag: 0.95f, AirDrag: 0.27f);

    /// <summary>12.7 mm の、先の柔らかい弾: 体の中で潰れて広がり、持っているエネルギーの多くを渡す（鋼の芯の弾は、ほとんど残したまま通り抜けた）。</summary>
    private static readonly ProjectileSpec Bullet127 = new(0.046f, 0.0127f, 300e6f, DenseDrag: 0.9f, AirDrag: 0.25f);

    private static readonly FirearmSpec Pistol45Spec = Of(FirearmShapes.Pistol45, new(Bullet45, 1, 253f, 0.6f, 0.003f, 7, FeedKind.Magazine, SelfLoading: true, Automatic: false,
        CycleSeconds: 0.065f, Travel: 0.04f, Muzzle: new(0.034f, 0.15f, 0f), Grip: new(-0.045f, -0.012f, 0f), HandleSpan: (-0.1f, 0f), HandleRadius: 0.018f,
        Support: new(-0.05f, 0.022f, -0.012f), SupportTurn: AroundHandle(-50f), Handle: new(0.038f, -0.05f, 0f), LoadPort: new(-0.105f, -0.03f, 0f), Butt: null,
        RearSight: new(0.053f, -0.048f, 0f), FrontSight: new(0.053f, 0.134f, 0f), EjectPort: new(0.040f, 0.03f, 0.014f)) { BarrelLength = 0.146f, CaseLength = 0.023f });

    private static readonly FirearmSpec Pistol9Spec = Of(FirearmShapes.Pistol9, new(Bullet, 1, 365f, 0.5f, 0.003f, 15, FeedKind.Magazine, SelfLoading: true, Automatic: false,
        CycleSeconds: 0.06f, Travel: 0.037f, Muzzle: new(0.036f, 0.136f, 0f), Grip: new(-0.045f, -0.012f, 0f), HandleSpan: (-0.1f, 0f), HandleRadius: 0.0195f,
        Support: new(-0.05f, 0.022f, -0.012f), SupportTurn: AroundHandle(-50f), Handle: new(0.040f, -0.045f, 0f), LoadPort: new(-0.105f, -0.03f, 0f), Butt: null,
        RearSight: new(0.057f, -0.044f, 0f), FrontSight: new(0.057f, 0.12f, 0f), EjectPort: new(0.042f, 0.03f, 0.014f)) { BarrelLength = 0.132f });

    // 回る弾倉が次の弾を送るのは引き金の指なので、CycleSeconds は 1 発分回る時間。
    private static readonly FirearmSpec RevolverSpec = Of(FirearmShapes.Revolver, new(Bullet357, 1, 390f, 1.1f, 0.0025f, 6, FeedKind.Chambers, SelfLoading: true, Automatic: false,
        CycleSeconds: 0.15f, Travel: 0f, Muzzle: new(0.041f, 0.212f, 0f), Grip: new(-0.045f, -0.016f, 0f), HandleSpan: (-0.1f, 0f), HandleRadius: 0.019f,
        Support: new(-0.05f, 0.018f, -0.012f), SupportTurn: AroundHandle(-50f), Handle: new(0.028f, 0.035f, 0f), LoadPort: new(0.028f, 0.0f, 0f), Butt: null,
        RearSight: new(0.058f, -0.02f, 0f), FrontSight: new(0.061f, 0.2f, 0f), EjectPort: new(0.0f, 0.005f, -0.04f))
    {
        BarrelLength = 0.148f, CaseLength = 0.033f, HoldsOpen = false, Cylinder = new(0.028f, 0.035f, 0f), Hinge = (new(-0.002f, 0.035f, -0.012f), Vector3.UnitY, 100f * MathF.PI / 180f),
    });

    // 絞った銃身なので、ポンプ式より粒が散らない。
    private static readonly FirearmSpec OverUnderSpec = Of(FirearmShapes.OverUnder, new(Pellet, 9, 400f, 2.4f, 0.010f, 2, FeedKind.Chambers, SelfLoading: true, Automatic: false,
        CycleSeconds: 0.08f, Travel: 0f, Muzzle: new(0.044f, 0.702f, 0f), Grip: new(-0.045f, -0.012f, 0f), HandleSpan: (-0.1f, 0f), HandleRadius: 0.019f,
        Support: new(-0.004f, 0.27f, 0f), SupportTurn: UnderBarrel(40f), Handle: new(-0.004f, 0.27f, 0f), LoadPort: new(0.032f, 0.06f, 0f), Butt: new(-0.012f, -0.374f, 0f),
        RearSight: new(0.062f, 0.08f, 0f), FrontSight: new(0.066f, 0.69f, 0f), EjectPort: new(0.065f, 0.05f, 0f))
    {
        BarrelLength = 0.63f, HoldsOpen = false, BarrelStep = new(-0.024f, 0f, 0f), Hinge = (new(0.004f, 0.075f, 0f), Vector3.UnitZ, -50f * MathF.PI / 180f),
    });

    private static readonly FirearmSpec AssaultRifleSpec = Of(FirearmShapes.AssaultRifle, new(Bullet762, 1, 715f, 2.4f, 0.0025f, 30, FeedKind.Magazine, SelfLoading: true, Automatic: true,
        CycleSeconds: 0.1f, Travel: 0.08f, Muzzle: new(0.034f, 0.562f, 0f), Grip: new(-0.045f, -0.012f, 0f), HandleSpan: (-0.1f, 0f), HandleRadius: 0.018f,
        Support: new(-0.006f, 0.285f, 0f), SupportTurn: UnderBarrel(40f), Handle: new(0.036f, 0.095f, 0.03f), LoadPort: new(-0.03f, 0.125f, 0f), Butt: new(-0.02f, -0.322f, 0f),
        RearSight: new(0.075f, 0.205f, 0f), FrontSight: new(0.082f, 0.52f, 0f), EjectPort: new(0.044f, 0.08f, 0.018f)) { BarrelLength = 0.41f, CaseLength = 0.039f, HoldsOpen = false });

    // 制退器: ガス 18 N·s を横と後ろへ曲げて、弾の運動量の一部も打ち消す。残る反動 35 N·s は、10.9 kg の銃を 3.3 m/s で押し戻す（同じ級の実物の公開の値は 13 kg で 2.7 m/s 前後）。
    private static readonly FirearmSpec AntiMaterielRifleSpec = Of(FirearmShapes.AntiMaterielRifle, new(Bullet127, 1, 850f, 18f, 0.001f, 10, FeedKind.Magazine, SelfLoading: true, Automatic: false,
        CycleSeconds: 0.18f, Travel: 0.11f, Muzzle: new(0.036f, 0.98f, 0f), Grip: new(-0.045f, -0.012f, 0f), HandleSpan: (-0.1f, 0f), HandleRadius: 0.019f,
        Support: new(-0.008f, 0.275f, 0f), SupportTurn: UnderBarrel(40f), Handle: new(0.036f, 0.05f, 0.036f), LoadPort: new(-0.045f, 0.165f, 0f), Butt: new(-0.012f, -0.352f, 0f),
        RearSight: new(0.1f, -0.02f, 0f), FrontSight: new(0.1f, 0.2f, 0f), EjectPort: new(0.044f, 0.12f, 0.024f)) { BarrelLength = 0.72f, CaseLength = 0.099f, Brake = 0.7f });

    /// <summary>種類 <paramref name="kind"/> の値（銃だけ）。</summary>
    public static FirearmSpec For(WeaponKind kind) => kind switch
    {
        WeaponKind.Pistol => PistolSpec,
        WeaponKind.Shotgun => ShotgunSpec,
        WeaponKind.SubmachineGun => SubmachineGunSpec,
        WeaponKind.Pistol45 => Pistol45Spec,
        WeaponKind.Pistol9 => Pistol9Spec,
        WeaponKind.Revolver => RevolverSpec,
        WeaponKind.OverUnder => OverUnderSpec,
        WeaponKind.AssaultRifle => AssaultRifleSpec,
        WeaponKind.AntiMaterielRifle => AntiMaterielRifleSpec,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "銃だけ。"),
    };

    /// <summary>縦の握りを、握りの軸のまわりに回した向き（負 = 手首が左へ）。</summary>
    private static Quaternion AroundHandle(float degrees) => Quaternion.CreateFromAxisAngle(Vector3.UnitX, degrees * MathF.PI / 180f);

    /// <summary>前後に伸びる柄を下から巻く向き: 親指が銃口の側、手首が下、そこから <paramref name="degrees"/> だけ手前へ引いた形（肘は体の側にある）。</summary>
    private static Quaternion UnderBarrel(float degrees) => Quaternion.Concatenate(
        Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(1f, -1f, 0f)), MathF.PI), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -degrees * MathF.PI / 180f));

    /// <summary>形の座標（上・前・右）で書いた点を、格子のローカルへ移す。</summary>
    private static FirearmSpec Of(FirearmShape shape, FirearmSpec s) => s with
    {
        Muzzle = shape.ToLocal(s.Muzzle),
        Grip = shape.ToLocal(s.Grip),
        HandleSpan = (shape.ToLocal(new Vector3(s.HandleSpan.Min, 0f, 0f)).X, shape.ToLocal(new Vector3(s.HandleSpan.Max, 0f, 0f)).X),
        Support = shape.ToLocal(s.Support),
        Handle = shape.ToLocal(s.Handle),
        LoadPort = s.Hinge is { } h ? Vector3.Transform(shape.ToLocal(s.LoadPort), Swung(h with { Pivot = shape.ToLocal(h.Pivot) }, 1f)) : shape.ToLocal(s.LoadPort), // 開いた位置の口
        Butt = s.Butt is { } butt ? shape.ToLocal(butt) : null,
        RearSight = shape.ToLocal(s.RearSight),
        FrontSight = shape.ToLocal(s.FrontSight),
        EjectPort = shape.ToLocal(s.EjectPort),
        Cylinder = s.Cylinder is { } core ? shape.ToLocal(core) : null,
        BarrelStep = new Vector3(s.BarrelStep.X, -s.BarrelStep.Y, s.BarrelStep.Z),
        Hinge = s.Hinge is { } hinge ? hinge with { Pivot = shape.ToLocal(hinge.Pivot) } : null,
    };
}
