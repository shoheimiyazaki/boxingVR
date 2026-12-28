using System.Numerics;
using Aigis.Render;

namespace MiniRing.Presentation;

/// <summary>会場の作り。</summary>
public enum HallKind
{
    /// <summary>檻の夜興行: 黒い床と鉄骨、近い客席、赤とクリームの電光。</summary>
    Warehouse,

    /// <summary>大会場: 高くまで続く客席、上から吊った照明の枠、金と白の電光。</summary>
    GrandArena,

    /// <summary>数字の見せ場のある新しいアリーナ: 緑の光の線、客席は少し間を空けて並ぶ。</summary>
    ModernArena,

    /// <summary>昼の武道場: 板の間、白い壁と柱、障子越しの光、座って見る客。</summary>
    Dojo,
}

/// <summary>
/// 中継の会場（描画だけ。当たり判定は無く、試合の計算には入らない）: 箱庭の居間（<see cref="LivingRoom"/>）の代わりに、リング・檻の周りの床・客席・電光・照明の枠を描く。
/// 客の数・席・服の色は番号だけで決まる（乱数なし）。物理の空間 [m] で作る（リングと同じく、後で表示の空間へ移される）。
/// </summary>
public sealed class BroadcastHall
{
    /// <summary>会場の床の高さ [m]: リングの面（<see cref="BoxingGame.RingSurfaceHeight"/> 2.11 m）が客席の床から約 1.2 m になる所。リングの周りの台（天板 1.13 m）はこの床から 1 段上がる。</summary>
    private const float Floor = 0.9f;

    /// <summary>席の間 [m]（横・前後）と、1 段ごとに上がる高さ [m]。</summary>
    private const float SeatPitch = 0.66f;

    private const float RowPitch = 0.92f;

    /// <summary>沸いた客席が静まる時定数 [s]。</summary>
    private const float CalmSeconds = 2.2f;

    private static readonly Vector4[] Clothes =
    [
        new(0.10f, 0.11f, 0.14f, 1f), new(0.16f, 0.15f, 0.15f, 1f), new(0.22f, 0.20f, 0.19f, 1f), new(0.12f, 0.17f, 0.26f, 1f), new(0.30f, 0.27f, 0.24f, 1f),
        new(0.36f, 0.36f, 0.38f, 1f), new(0.24f, 0.10f, 0.10f, 1f), new(0.14f, 0.20f, 0.16f, 1f), new(0.48f, 0.46f, 0.43f, 1f), new(0.19f, 0.15f, 0.24f, 1f),
    ];

    private static readonly Vector4[] Skins = [new(0.82f, 0.62f, 0.48f, 1f), new(0.70f, 0.50f, 0.37f, 1f), new(0.50f, 0.34f, 0.24f, 1f), new(0.34f, 0.23f, 0.17f, 1f), new(0.88f, 0.70f, 0.57f, 1f)];

    private static readonly Vector4[] Hairs = [new(0.05f, 0.045f, 0.04f, 1f), new(0.14f, 0.09f, 0.06f, 1f), new(0.35f, 0.25f, 0.14f, 1f), new(0.45f, 0.45f, 0.46f, 1f)];

    private static readonly Vector4 WarehouseGlow = new(2.6f, 2.5f, 2.5f, 1f);

    private readonly record struct Seat(Vector3 At, float Yaw, int Id);

    private readonly HallKind _kind;
    private readonly Vector3 _centre;
    private readonly float _half;
    private readonly Vector4 _light;
    private readonly Vector4 _second;
    private readonly List<PrimitiveInstance> _still = [];
    private readonly List<Seat> _seats = [];
    private float _heat;

    /// <param name="kind">会場の作り。</param>
    /// <param name="layout">リング・檻（客席はその外から始まる）。</param>
    /// <param name="sign">大きな電光に出す字（団体の略称。5 × 7 の点の字がある英大文字だけ。道場は電光でなく、連盟の印を染めた幕なので使わない）。</param>
    /// <param name="light">電光の色。</param>
    /// <param name="second">電光の 2 つ目の色。</param>
    public BroadcastHall(HallKind kind, RingLayout layout, string sign, Vector4 light, Vector4 second)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(sign);
        (_kind, _centre, _half, _light, _second) = (kind, layout.Center, layout.TableHalf, light, second);
        Apron(layout);
        if (kind == HallKind.Dojo)
        {
            BuildDojo();
        }
        else
        {
            BuildArena(sign);
        }
    }

    /// <summary>背景の色（壁より向こう）。</summary>
    public Vector4 Background => _kind == HallKind.Dojo ? new Vector4(0.86f, 0.85f, 0.80f, 1f) : new Vector4(0.008f, 0.008f, 0.012f, 1f);

    /// <summary>客の数（調べ用）。</summary>
    public int Spectators => _seats.Count;

    /// <summary>沸き具合（0..1）。</summary>
    public float Heat => _heat;

    /// <summary>見どころ（0..1 の大きさ）で客席が沸く。</summary>
    public void Cheer(float amount) => _heat = Math.Clamp(MathF.Max(_heat, amount), 0f, 1f);

    /// <summary>時間を進める（沸いた客席が静まる）。</summary>
    public void Advance(float dt) => _heat *= MathF.Exp(-dt / CalmSeconds);

    /// <summary>動かない物と、その時刻の客席・カメラの光を足す。</summary>
    internal void Write(List<PrimitiveInstance> instances, float time)
    {
        instances.AddRange(_still);
        foreach (var seat in _seats)
        {
            Person(instances, seat, time);
        }
    }

    private static PrimitiveInstance Box(Vector3 centre, Vector3 size, Vector4 color, float yaw = 0f, bool glow = false, SurfaceDetail detail = SurfaceDetail.None)
        => new(PrimitiveKind.Cube, Matrix4x4.CreateScale(size) * Matrix4x4.CreateRotationY(yaw) * Matrix4x4.CreateTranslation(centre), Vector3.Zero, color,
            glow ? MaterialKind.Emissive : MaterialKind.Standard, detail);

    private Vector3 At(float x, float y, float z) => new(_centre.X + x, y, _centre.Z + z);

    /// <summary>リングを載せる台と、縁を回る電光の帯。</summary>
    private void Apron(RingLayout layout)
    {
        var top = LivingRoom.TableTop / DisplaySpace.WorldScale;
        var plinth = LivingRoom.PhysicsStageBase;
        var wood = new Vector4(0.42f, 0.27f, 0.15f, 1f);
        var body = _kind == HallKind.Dojo ? wood : new Vector4(0.035f, 0.035f, 0.042f, 1f);
        _still.Add(Box(At(0f, (Floor + top) * 0.5f, 0f), new Vector3(_half * 2f, top - Floor, _half * 2f), body));
        _still.Add(Box(At(0f, (top + plinth) * 0.5f, 0f), new Vector3(layout.PlinthHalf * 2f, plinth - top, layout.PlinthHalf * 2f), body * new Vector4(1.4f, 1.4f, 1.4f, 1f)));
        if (_kind == HallKind.Dojo)
        {
            return;
        }

        foreach (var (x, z) in new[] { (0f, 1f), (0f, -1f), (1f, 0f), (-1f, 0f) })
        {
            var size = new Vector3(x == 0f ? _half * 2f : 0.02f, 0.05f, z == 0f ? _half * 2f : 0.02f);
            _still.Add(Box(At(x * _half, top - 0.05f, z * _half), size, _light, glow: true));
        }
    }

    // ── 興行の会場 ──

    private void BuildArena(string sign)
    {
        var (rows, first, rise) = _kind switch
        {
            HallKind.Warehouse => (6, 2.0f, 0.34f),
            HallKind.ModernArena => (8, 2.6f, 0.42f),
            _ => (11, 2.4f, 0.46f),
        };
        var ground = _kind == HallKind.ModernArena ? new Vector4(0.03f, 0.05f, 0.05f, 1f) : _kind == HallKind.GrandArena ? new Vector4(0.03f, 0.035f, 0.06f, 1f) : new Vector4(0.04f, 0.035f, 0.035f, 1f);
        _still.Add(Box(At(0f, Floor - 0.1f, 0f), new Vector3(70f, 0.2f, 70f), ground, detail: SurfaceDetail.Grain));
        for (var side = 0; side < 4; side++)
        {
            var yaw = side * MathF.PI * 0.5f;
            var (outward, along) = (new Vector3(MathF.Sin(yaw), 0f, MathF.Cos(yaw)), new Vector3(MathF.Cos(yaw), 0f, -MathF.Sin(yaw)));
            for (var row = 0; row < rows; row++)
            {
                var far = _half + first + (row * RowPitch);
                var height = Floor + (row < 2 ? 0f : (row - 1) * rise);
                if (row >= 2)
                {
                    var step = _centre + (outward * far) with { Y = height * 0.5f };
                    _still.Add(Box(step, new Vector3((far * 2f) + RowPitch, height, RowPitch), ground * new Vector4(1.5f, 1.5f, 1.5f, 1f), yaw));
                }

                // 2 列目までは床の椅子。3 列目との間が通路になる。
                var seats = (int)(far * 2f / SeatPitch);
                for (var i = 0; i < seats; i++)
                {
                    var id = (((side * 31) + row) * 211) + i;
                    var x = ((i + 0.5f) * SeatPitch) - (seats * SeatPitch * 0.5f);
                    if (Hash(id, 1) < (_kind == HallKind.ModernArena ? 0.14f : 0.07f) || (row >= 2 && MathF.Abs(MathF.Abs(x) - (far * 0.45f)) < 0.55f))
                    {
                        continue; // 空いた席・上り口
                    }

                    var at = _centre + (outward * (far + (0.12f * (Hash(id, 2) - 0.5f)))) + (along * (x + (0.1f * (Hash(id, 3) - 0.5f))));
                    _seats.Add(new Seat(at with { Y = height }, yaw + MathF.PI, id));
                }
            }

            Rail(outward, along, yaw);
            var back = _half + first + (rows * RowPitch) + 0.8f;
            var top = Floor + ((rows - 1) * rise);
            Wall(sign, outward, yaw, back, top);
        }

        Truss();
    }

    /// <summary>リングサイドの柵と、記者席の机（小さな明かり）。</summary>
    private void Rail(Vector3 outward, Vector3 along, float yaw)
    {
        var far = _half + 1.25f;
        _still.Add(Box(_centre + (outward * far) with { Y = Floor + 0.42f }, new Vector3(far * 1.5f, 0.62f, 0.05f), new Vector4(0.05f, 0.05f, 0.06f, 1f), yaw));
        _still.Add(Box(_centre + (outward * (far - 0.03f)) with { Y = Floor + 0.62f }, new Vector3(far * 1.5f, 0.06f, 0.05f), _second, yaw, glow: true));
        for (var i = -3; i <= 3; i++)
        {
            var lamp = _centre + (outward * (far - 0.35f)) + (along * (i * far * 0.2f));
            _still.Add(Box(lamp with { Y = Floor + 0.72f }, new Vector3(0.26f, 0.17f, 0.015f), new Vector4(0.35f, 0.42f, 0.5f, 1f), yaw, glow: true)); // 開いた画面
        }
    }

    /// <summary>奥の壁と、団体の名前の大きな電光、横に走る光の帯。</summary>
    private void Wall(string sign, Vector3 outward, float yaw, float back, float top)
    {
        const float Tall = 7.5f;
        var wall = _kind == HallKind.Warehouse ? new Vector4(0.05f, 0.04f, 0.04f, 1f) : new Vector4(0.03f, 0.04f, 0.055f, 1f);
        _still.Add(Box(_centre + (outward * (back + 0.2f)) with { Y = top + (Tall * 0.5f) }, new Vector3(back * 2.2f, Tall + 3f, 0.3f), wall, yaw));
        _still.Add(Box(_centre + (outward * back) with { Y = top + 1.75f }, new Vector3(back * 2f, 0.09f, 0.06f), _light, yaw, glow: true));
        if (_kind == HallKind.ModernArena)
        {
            _still.Add(Box(_centre + (outward * back) with { Y = top + 4.6f }, new Vector3(back * 2f, 0.05f, 0.06f), _second, yaw, glow: true));
            for (var i = -4; i <= 4; i++)
            {
                var x = i * back * 0.23f;
                var at = _centre + (outward * back) + (new Vector3(MathF.Cos(yaw), 0f, -MathF.Sin(yaw)) * x);
                _still.Add(Box(at with { Y = top + 3.2f }, new Vector3(0.05f, 2.8f, 0.05f), _second, yaw, glow: true));
            }
        }

        if (_kind == HallKind.Warehouse)
        {
            for (var i = -3; i <= 3; i++)
            {
                var at = _centre + (outward * (back - 0.1f)) + (new Vector3(MathF.Cos(yaw), 0f, -MathF.Sin(yaw)) * (i * back * 0.3f));
                _still.Add(Box(at with { Y = top + (Tall * 0.5f) }, new Vector3(0.28f, Tall + 3f, 0.28f), new Vector4(0.11f, 0.10f, 0.10f, 1f), yaw)); // 鉄骨の柱
            }
        }

        Letters(sign, _centre + (outward * (back - 0.05f)) with { Y = top + 2.4f }, yaw, _kind == HallKind.Warehouse ? 0.26f : 0.3f);
    }

    /// <summary>リングの上に吊った照明の枠と灯体。カメラは檻の中か客席の前なので、低い位置からの画に入る。</summary>
    private void Truss()
    {
        var y = BoxingGame.RingSurfaceHeight + 6.2f;
        var reach = _half + 0.8f;
        var steel = new Vector4(0.13f, 0.13f, 0.15f, 1f);
        foreach (var (x, z) in new[] { (0f, 1f), (0f, -1f), (1f, 0f), (-1f, 0f) })
        {
            var size = new Vector3(x == 0f ? reach * 2f : 0.18f, 0.3f, z == 0f ? reach * 2f : 0.18f);
            _still.Add(Box(At(x * reach, y, z * reach), size, steel));
            for (var i = -2; i <= 2; i++)
            {
                var lamp = At((x * reach) + (z * i * reach * 0.42f), y - 0.26f, (z * reach) + (x * i * reach * 0.42f));
                _still.Add(Box(lamp, new Vector3(0.34f, 0.16f, 0.34f), i % 2 == 0 ? new Vector4(1f, 0.96f, 0.88f, 1f) : _light, glow: true));
            }
        }
    }

    // ── 武道場 ──

    private void BuildDojo()
    {
        var wood = new Vector4(0.66f, 0.45f, 0.26f, 1f);
        var pillar = new Vector4(0.30f, 0.19f, 0.11f, 1f);
        var plaster = new Vector4(0.90f, 0.88f, 0.82f, 1f);
        var paper = new Vector4(0.93f, 0.93f, 0.88f, 1f);
        _still.Add(Box(At(0f, Floor - 0.1f, 0f), new Vector3(40f, 0.2f, 40f), wood));
        var back = _half + 6.2f;
        for (var i = -24; i <= 24; i++)
        {
            _still.Add(Box(At(i * 0.8f, Floor + 0.001f, 0f), new Vector3(0.015f, 0.004f, 40f), wood * new Vector4(0.6f, 0.6f, 0.6f, 1f))); // 板の継ぎ目
        }

        for (var side = 0; side < 4; side++)
        {
            var yaw = side * MathF.PI * 0.5f;
            var (outward, along) = (new Vector3(MathF.Sin(yaw), 0f, MathF.Cos(yaw)), new Vector3(MathF.Cos(yaw), 0f, -MathF.Sin(yaw)));
            _still.Add(Box(_centre + (outward * (back + 0.1f)) with { Y = Floor + 3f }, new Vector3(back * 2.1f, 6f, 0.2f), plaster, yaw));
            _still.Add(Box(_centre + (outward * (back - 0.05f)) with { Y = Floor + 0.55f }, new Vector3(back * 2f, 1.1f, 0.06f), wood * new Vector4(0.75f, 0.75f, 0.75f, 1f), yaw)); // 腰板
            _still.Add(Box(_centre + (outward * (back - 0.08f)) with { Y = Floor + 3.7f }, new Vector3(back * 2f, 0.22f, 0.16f), pillar, yaw)); // 長押
            for (var i = -5; i <= 5; i++)
            {
                var at = _centre + (outward * (back - 0.1f)) + (along * (i * back * 0.19f));
                _still.Add(Box(at with { Y = Floor + 3f }, new Vector3(0.22f, 6f, 0.2f), pillar, yaw));
                if (side is 1 or 3 && i < 5)
                {
                    var window = at + (along * (back * 0.095f));
                    _still.Add(Box(window with { Y = Floor + 2.35f }, new Vector3(back * 0.17f, 2.3f, 0.03f), paper, yaw, glow: true)); // 障子
                    for (var k = -1; k <= 1; k++)
                    {
                        _still.Add(Box((window - (outward * 0.04f)) with { Y = Floor + 2.35f + (k * 0.62f) }, new Vector3(back * 0.17f, 0.03f, 0.03f), pillar, yaw));
                        _still.Add(Box((window - (outward * 0.04f) + (along * (k * back * 0.045f))) with { Y = Floor + 2.35f }, new Vector3(0.03f, 2.3f, 0.03f), pillar, yaw));
                    }
                }
            }

            if (side is 0 or 2)
            {
                _still.Add(Box(_centre + (outward * (back - 0.2f)) with { Y = Floor + 2.45f }, new Vector3(3.6f, 1.5f, 0.05f), new Vector4(0.97f, 0.96f, 0.92f, 1f), yaw)); // 横断幕
                Crest(_centre + (outward * (back - 0.24f)) with { Y = Floor + 2.45f }, yaw, 0.62f);
            }

            // 座って見る客: 向かいと両脇に 3 列、間を空けて。
            for (var row = 0; row < 3; row++)
            {
                var far = _half + 2.3f + (row * 1.05f);
                var seats = (int)(far * 1.7f / 0.8f);
                for (var i = 0; i < seats; i++)
                {
                    var id = (((side * 17) + row) * 101) + i;
                    if (Hash(id, 1) < 0.22f)
                    {
                        continue;
                    }

                    var at = _centre + (outward * far) + (along * (((i + 0.5f) * 0.8f) - (seats * 0.4f)));
                    _seats.Add(new Seat(at with { Y = Floor }, yaw + MathF.PI, id));
                }
            }
        }
    }

    // ── 客 ──

    private void Person(List<PrimitiveInstance> into, Seat seat, float time)
    {
        var id = seat.Id;
        var dojo = _kind == HallKind.Dojo;
        var eager = Math.Clamp((_heat * 1.5f) - (0.8f * Hash(id, 4)), 0f, 1f);
        var sway = 0.012f * MathF.Sin((time * (0.8f + Hash(id, 5))) + (6.28f * Hash(id, 6)));
        var jump = dojo ? 0f : eager * ((0.34f * MathF.Min(1f, eager * 1.6f)) + (0.05f * MathF.Abs(MathF.Sin((time * (7f + (3f * Hash(id, 7)))) + (6.28f * Hash(id, 8))))));
        var forward = new Vector3(MathF.Sin(seat.Yaw), 0f, MathF.Cos(seat.Yaw));
        var side = new Vector3(forward.Z, 0f, -forward.X);
        var tall = 0.92f + (0.16f * Hash(id, 9));
        var sit = dojo ? 0.12f : 0.42f;
        var cloth = dojo ? (Hash(id, 10) < 0.6f ? new Vector4(0.10f, 0.13f, 0.24f, 1f) : new Vector4(0.62f, 0.61f, 0.58f, 1f)) : Hash(id, 10) < 0.06f ? _light * new Vector4(0.5f, 0.5f, 0.5f, 1f) : Clothes[(int)(Hash(id, 11) * Clothes.Length) % Clothes.Length];
        var skin = Skins[(int)(Hash(id, 12) * Skins.Length) % Skins.Length];
        if (_kind == HallKind.Warehouse)
        {
            (cloth, skin) = (cloth * WarehouseGlow, skin * WarehouseGlow); // 檻だけを照らす会場でも、客席が人の並びに見える
        }

        var lean = forward * ((0.05f * Hash(id, 13)) + (0.1f * eager)) + (side * sway);
        var hip = seat.At + new Vector3(0f, sit + jump, 0f);
        into.Add(Box(hip + new Vector3(0f, 0.29f * tall, 0f) + (lean * 0.5f), new Vector3(0.40f, 0.58f * tall, 0.24f), cloth with { W = 1f }, seat.Yaw));
        into.Add(Box(hip + new Vector3(0f, 0.02f, 0f) + (forward * 0.16f), new Vector3(0.38f, 0.17f, 0.42f), cloth * new Vector4(0.6f, 0.6f, 0.6f, 1f), seat.Yaw));
        var head = hip + new Vector3(0f, (0.58f * tall) + 0.14f, 0f) + lean;
        into.Add(Box(head, new Vector3(0.17f, 0.21f, 0.19f), skin, seat.Yaw));
        into.Add(Box(head + new Vector3(0f, 0.085f, 0f) - (forward * 0.02f), new Vector3(0.185f, 0.085f, 0.205f), Hairs[(int)(Hash(id, 14) * Hairs.Length) % Hairs.Length], seat.Yaw));
        if (dojo)
        {
            return;
        }

        if (eager > 0.35f)
        {
            foreach (var hand in new[] { -1f, 1f })
            {
                if (Hash(id, 15 + (int)hand) < 0.7f)
                {
                    into.Add(Box(head + (side * (hand * 0.24f)) + new Vector3(0f, 0.12f + (0.05f * MathF.Sin((time * 11f) + id)), 0f), new Vector3(0.08f, 0.5f, 0.09f), Hash(id, 17) < 0.5f ? skin : cloth with { W = 1f }, seat.Yaw)); // 上げた腕
                }
            }
        }

        // かざした電話の画面と、ときどき光るカメラ。沸くほど増える。
        var front = head + (forward * 0.24f) - new Vector3(0f, 0.1f - (0.22f * eager), 0f);
        if (Hash(id, 18) < 0.05f + (0.12f * _heat))
        {
            into.Add(Box(front, new Vector3(0.075f, 0.13f, 0.01f), new Vector4(0.55f, 0.65f, 0.8f, 1f), seat.Yaw, glow: true));
        }

        var tick = (int)(time * 14f);
        if (Hash((id * 977) + tick, 19) < 0.00035f + (0.006f * _heat))
        {
            into.Add(Box(front, new Vector3(0.09f, 0.09f, 0.09f), new Vector4(2.4f, 2.4f, 2.6f, 1f), seat.Yaw, glow: true));
        }
    }

    // ── 電光の字 ──

    private static readonly Dictionary<char, string[]> Glyphs = new()
    {
        ['V'] = ["1...1", "1...1", "1...1", ".1.1.", ".1.1.", "..1..", "..1.."], // 早めにすぼめる（下だけだと、遠くから U に読める）
        ['F'] = ["11111", "1....", "1....", "1111.", "1....", "1....", "1...."],
        ['C'] = [".1111", "1....", "1....", "1....", "1....", "1....", ".1111"],
        ['W'] = ["1...1", "1...1", "1...1", "1.1.1", "1.1.1", "11.11", "1...1"],
        ['I'] = ["11111", "..1..", "..1..", "..1..", "..1..", "..1..", "11111"],
        ['K'] = ["1...1", "1..1.", "1.1..", "11...", "1.1..", "1..1.", "1...1"],
    };

    /// <summary>点の字を、内側から読める向きに並べる（下の真ん中が <paramref name="foot"/>）。</summary>
    private void Letters(string sign, Vector3 foot, float yaw, float dot, bool glow = true)
    {
        // 客席の内側（リングの側）から見て左から右: 壁の外向きの軸に対して、見る人の右は −along。
        var right = new Vector3(-MathF.Cos(yaw), 0f, MathF.Sin(yaw));
        var width = (sign.Length * 6) - 1;
        for (var n = 0; n < sign.Length; n++)
        {
            if (!Glyphs.TryGetValue(sign[n], out var rows))
            {
                throw new ArgumentException($"電光の字 '{sign[n]}' の点の形がありません（{string.Concat(Glyphs.Keys)} だけ）。", nameof(sign));
            }

            for (var r = 0; r < rows.Length; r++)
            {
                for (var c = 0; c < rows[r].Length; c++)
                {
                    if (rows[r][c] == '1')
                    {
                        var x = (((n * 6) + c + 0.5f) - (width * 0.5f)) * dot;
                        _still.Add(Box(foot + (right * x) + new Vector3(0f, (6.5f - r) * dot, 0f), new Vector3(dot * 0.86f, dot * 0.86f, 0.05f), _light, yaw, glow));
                    }
                }
            }
        }
    }

    /// <summary>交わる木の刀の 1 本（切っ先 → 柄頭。印の半径を 1 とした右・上）。もう 1 本は左右の鏡。</summary>
    private static readonly Vector2[] CrestBlade = [new(-0.66f, 0.53f), new(-0.34f, 0.14f), new(0f, -0.15f), new(0.53f, -0.57f)];

    /// <summary>全日本撲刀連盟の印（丸に 2 本の木の刀。docs/concept/bokuto/logo.png）を、藍の染め抜きとして幕に置く。</summary>
    private void Crest(Vector3 middle, float yaw, float radius)
    {
        const int Dots = 27;
        var right = new Vector3(-MathF.Cos(yaw), 0f, MathF.Sin(yaw));
        var size = radius / Dots;
        for (var i = -Dots; i <= Dots; i++)
        {
            for (var j = -Dots; j <= Dots; j++)
            {
                var p = new Vector2(i, j) / Dots;
                if (p.Length() is >= 0.93f and <= 1.01f || OnBlade(p) || OnBlade(new Vector2(-p.X, p.Y)))
                {
                    _still.Add(Box(middle + (right * (i * size)) + new Vector3(0f, j * size, 0f), new Vector3(size, size, 0.012f), new Vector4(0.07f, 0.13f, 0.32f, 1f), yaw));
                }
            }
        }

        static bool OnBlade(Vector2 p)
        {
            for (var k = 1; k < CrestBlade.Length; k++)
            {
                var (a, b) = (CrestBlade[k - 1], CrestBlade[k]);
                var along = Math.Clamp(Vector2.Dot(p - a, b - a) / (b - a).LengthSquared(), 0f, 1f);
                if (Vector2.Distance(p, a + ((b - a) * along)) < 0.055f)
                {
                    return true;
                }
            }

            return false;
        }
    }

    private static float Hash(int i, int salt)
    {
        var h = (uint)((i * 374761393) + (salt * 668265263));
        h = (h ^ (h >> 13)) * 1274126177u;
        h ^= h >> 16;
        return (h & 0xFFFFFF) / (float)0x1000000;
    }
}
