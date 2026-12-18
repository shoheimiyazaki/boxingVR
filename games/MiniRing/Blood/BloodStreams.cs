using System.Numerics;
using Aigis.Render;

namespace MiniRing;

/// <summary>
/// 空中の血（描画だけ。試合に効かない）: 傷から出た血を「小さな塊（<see cref="Parcel"/>）」の列にして重力・空気抵抗で飛ばし、
/// 出たばかりの塊どうしは細い液体の糸（カプセル）でつなぎ、レイリー・プラトーの不安定で糸が切れる時間（<see cref="BloodFluid.BreakupTime"/>）が来たら
/// 別々の滴にする。滴は速さに応じて進む向きに伸ばして描く（球を並べない）。
/// <para>
/// 1 つの傷口が 1 本の列（<see cref="Stream"/>）。動脈は心拍で脈打つ噴流（速さ √(2P/ρ)、流れの太さ = 流量 / 速さ）、
/// 臓器・静脈は一定のにじみ出る流れ。傷から出る量が少なければ、滴が 1 つずつ離れる（タテの法則）ので糸にならず、ぽたぽた落ちる。
/// 同じ式が噴流・流れ・滴りを通る。種類で分岐しない。
/// </para>
/// </summary>
internal sealed class BloodStreams
{
    /// <summary>出てから体に当たるか調べ始めるまでの時間 [s]（傷の口の周りの壁に出た瞬間に付かないように）。</summary>
    public const float CatchAfter = 0.025f;

    /// <summary>空中の塊の上限（超えたら新しく出さない）。</summary>
    public const int Capacity = 2600;

    /// <summary>臓器・静脈から出る血の速さ [m/s]（圧が下がれば遅くなる）。</summary>
    public const float WellSpeed = 0.12f;

    /// <summary>動脈の噴流の向きの揺らぎ。</summary>
    public const float JetSpread = 0.05f;

    /// <summary>にじみ出る流れの向きの揺らぎ。</summary>
    public const float WellSpread = 0.35f;

    private readonly Dictionary<object, Stream> _streams = [];
    private readonly Stream _loose = new();
    private readonly List<Parcel> _satellites = [];
    private readonly BloodNoise _noise;
    private int _count;

    public BloodStreams(BloodNoise noise) => _noise = noise;

    /// <summary>空中の塊の数。</summary>
    public int Count => _count;

    /// <summary>勝手に飛ぶ塊（飛沫・刃から飛んだ血・跳ね返り）を足す。</summary>
    public void AddLoose(Vector3 position, Vector3 velocity, float volume, BloodKind kind)
    {
        if (_count >= Capacity)
        {
            return;
        }

        _loose.Items.Add(new Parcel(position, velocity, volume, 0f, 0f, false, kind));
        _count++;
    }

    /// <summary>傷口 <paramref name="key"/> から、この小さな歩（<paramref name="h"/>）に出る血を塊にして列へ足す。</summary>
    public float Emit(object key, in BleedOutlet outlet, float phase, float h, BloodLook look)
    {
        if (!_streams.TryGetValue(key, out var stream))
        {
            stream = new Stream();
            _streams[key] = stream;
        }

        stream.Gap += h;
        var pressure = Math.Max(0f, outlet.Pressure);
        float pulse;
        float speed;
        if (outlet.Artery)
        {
            // 脈の深さ: 血圧が高いほど拍ごとの差が大きい（血を失って圧が下がれば、弱く細い脈になる）。
            var depth = Math.Clamp(0.25f + (0.4f * pressure), 0.25f, 0.65f) * look.PulseDepthScale * look.PulseRetention(outlet.BeatsPerSecond);
            pulse = BloodFluid.Pulse(phase, depth);
            speed = look.JetSpeedScale * MathF.Sqrt(2f * FighterTuning.Default.MeanArterialPressure * pressure * pulse / BloodFluid.Density);
        }
        else
        {
            pulse = 1f;
            speed = WellSpeed * MathF.Sqrt(Math.Max(0.05f, pressure));
        }

        var flow = outlet.Rate * pulse; // 平均が Rate（脈は平均を保つ）
        speed = MathF.Max(0.05f, speed);
        stream.Age += h;
        speed *= look.JetFadeFloor + ((1f - look.JetFadeFloor) * MathF.Exp(-stream.Age / MathF.Max(0.01f, look.JetFadeSeconds))); // 切られた直後が最も強い
        speed *= MathF.Sqrt(Math.Clamp(outlet.Openness, 0f, 1f)); // 出口が開いていないほど、傷の壁に当たって速さを失う
        stream.Owed += flow * h;
        // 空中へ出る分と、表面を伝う分に分ける（出血量・初速度・方向・粒の大きさは別々の値）:
        // 出る速さのウェーバー数が境（JetWeber）を超えた分だけが噴流になり、超えない分は粘性・表面張力に負けて傷の周りの面を濡らす。
        // 境から 1.6 倍の速さまでなめらかに移るので、拍動は噴射の ON/OFF でなく、流れの強弱になる。
        // 噴くかどうかは、血圧（血の残り × 心臓）・傷の口の太さ・出口の開きで決まる（血を失って圧が下がる・傷が塞がって細くなる・口が埋まれば、噴流は流れと滴りに変わる）。
        var onset = look.JetOnsetSpeed(outlet.MouthRadius > 0f ? outlet.MouthRadius : BloodFluid.WoundMouthRadius);
        var share = Smooth((speed - onset) / (0.6f * onset));
        var volume = stream.Owed * share;
        var surface = stream.Owed - volume;
        stream.Owed = 0f;
        if (volume <= 0f || _count >= Capacity)
        {
            return surface;
        }

        var radius = MathF.Sqrt(flow * share / (MathF.PI * speed)); // 筋の太さ = 噴く流量 / 速さ

        stream.Wobble = Vector3.Lerp(stream.Wobble, _noise.Jitter(), 0.12f); // ゆっくり揺れる向き（毎歩ばらばらだと糸がちぎれて見える）
        var spread = outlet.Artery ? JetSpread : WellSpread;
        var direction = Vector3.Normalize(outlet.Outward + (stream.Wobble * spread));
        speed *= 1f + (0.02f * _noise.Signed());
        var linked = stream.Items.Count > 0 && stream.Gap <= 1.5f * h;
        stream.Gap = 0f;
        var breakAge = BloodFluid.BreakupTime(radius) * (0.75f + (0.5f * _noise.Unit()));
        stream.Items.Add(new Parcel(outlet.Point, outlet.PartVelocity + (direction * speed), volume, 0f, breakAge, linked, BloodKind.Body));
        _count++;
        return surface;
    }

    private static float Smooth(float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        return x * x * (3f - (2f * x));
    }

    /// <summary>
    /// 塊を 1 歩進める。床（<paramref name="floor"/>）に着いたものを <paramref name="landed"/> に入れて列から外す
    /// （床の染みにするのは呼ぶ側）。
    /// </summary>
    public void Step(float h, float floor, List<Parcel> landed, BodyBlood? body)
    {
        foreach (var stream in _streams.Values)
        {
            Advance(stream, h, floor, landed, body);
        }

        Advance(_loose, h, floor, landed, body);
        if (_satellites.Count > 0)
        {
            var room = Math.Max(0, Capacity - _count);
            for (var i = 0; i < Math.Min(room, _satellites.Count); i++)
            {
                _loose.Items.Add(_satellites[i]);
                _count++;
            }

            _satellites.Clear();
        }
    }

    private void Advance(Stream stream, float h, float floor, List<Parcel> landed, BodyBlood? body)
    {
        var items = stream.Items;
        var write = 0;
        var previousKept = false;
        for (var i = 0; i < items.Count; i++)
        {
            var p = items[i];
            var radius = BloodFluid.SphereRadius(p.Volume);
            var speed = p.Velocity.Length();
            var drag = 0.375f * BloodFluid.DragCoefficient * BloodFluid.AirDensity / (BloodFluid.Density * MathF.Max(radius, 1e-4f)) * speed;
            var velocity = p.Velocity + (((Vector3.UnitY * -BloodFluid.Gravity) - (p.Velocity * drag)) * h);
            var position = p.Position + (velocity * h);
            var age = p.Age + h;
            if (body is not null && age > CatchAfter && body.Catch(position, p.Volume))
            {
                _count--; // 体に当たって付いた（体の表面の血になる）
                previousKept = false;
                continue;
            }

            if (position.Y <= floor)
            {
                landed.Add(p with { Position = position with { Y = floor }, Velocity = velocity });
                _count--;
                previousKept = false;
                continue;
            }

            var linked = p.Linked && previousKept && age < p.BreakAge;
            var volume = p.Volume;
            if (p.Linked && !linked && previousKept)
            {
                // 糸が切れた瞬間: 表面張力で滴になる。滴ごとに速さ・向きが少しずつずれて散らばり（一列の数珠にならない）、
                // 体積の一部は小さな付随滴（サテライト）になって別の速さで離れる。
                var spread = velocity.Length() * BreakScatter;
                velocity += _noise.Jitter() * spread;
                var satellite = volume * SatelliteShare * (0.4f + _noise.Unit());
                volume -= satellite;
                _satellites.Add(new Parcel(position, velocity + (_noise.Jitter() * spread * 2.5f), satellite, 0f, 0f, false, BloodKind.Body));
            }

            items[write++] = p with { Position = position, Velocity = velocity, Volume = volume, Age = age, Linked = linked };
            previousKept = true;
        }

        items.RemoveRange(write, items.Count - write);
    }

    /// <summary>糸が切れるとき、滴の速さ・向きに加える揺らぎ（元の速さに対する割合）。</summary>
    public const float BreakScatter = 0.07f;

    /// <summary>糸が切れるとき、体積のうち小さな付随滴（サテライト）になる割合の目安。</summary>
    public const float SatelliteShare = 0.18f;

    /// <summary>空中の血を描く（物理の空間。表示の空間へは呼ぶ側が直す）。</summary>
    public void WriteInstances(ICollection<PrimitiveInstance> into, BloodLook look)
    {
        foreach (var stream in _streams.Values)
        {
            Write(stream.Items, into, look);
        }

        Write(_loose.Items, into, look);
    }

    private static void Write(List<Parcel> items, ICollection<PrimitiveInstance> into, BloodLook look)
    {
        var finish = new SurfaceFinish(look.WetRoughness, look.Metallic);
        for (var i = 0; i < items.Count; i++)
        {
            var p = items[i];
            if (p.Linked && i > 0)
            {
                WriteThread(items[i - 1].Position, p, into, look, finish);
            }
            else
            {
                WriteDrop(p, into, look, finish);
            }
        }
    }

    /// <summary>糸: 前の塊から今の塊までの、体積を保つ太さ（半径 = √(体積 / (π 長さ))）のカプセル。</summary>
    private static void WriteThread(Vector3 from, Parcel p, ICollection<PrimitiveInstance> into, BloodLook look, SurfaceFinish finish)
    {
        var span = p.Position - from;
        var length = span.Length();
        if (length < 1e-4f)
        {
            return;
        }

        var radius = MathF.Max(look.MinRadius, MathF.Sqrt(p.Volume / (MathF.PI * length)) * look.RadiusGain);
        var half = MathF.Max(0f, (length * 0.5f) - radius + (radius * 0.5f)); // 隣のカプセルと少し重ねて、切れ目を見せない
        var color = new Vector4(look.WetColor(radius / look.RadiusGain), 1f);
        into.Add(new PrimitiveInstance(PrimitiveKind.Capsule, Along((from + p.Position) * 0.5f, span / length), new Vector3(radius, half, 0f), color, Finish: finish));
    }

    /// <summary>滴: 速さに応じて進む向きに伸びる（体積は同じ）。</summary>
    private static void WriteDrop(Parcel p, ICollection<PrimitiveInstance> into, BloodLook look, SurfaceFinish finish)
    {
        var r0 = MathF.Max(look.MinRadius, BloodFluid.SphereRadius(p.Volume) * look.DropGain);
        var speed = p.Velocity.Length();
        var stretch = Math.Min(look.MaxStretch, 1f + (speed * look.StretchPerSpeed));
        var color = new Vector4(look.WetColor(r0 / look.DropGain), 1f);
        if (stretch < 1.05f || speed < 1e-3f)
        {
            into.Add(new PrimitiveInstance(PrimitiveKind.Sphere, Matrix4x4.CreateTranslation(p.Position), new Vector3(r0, 0f, 0f), color, Finish: finish));
            return;
        }

        var radius = r0 / MathF.Sqrt(stretch);
        var half = 2f / 3f * r0 * stretch * (1f - MathF.Pow(stretch, -1.5f)); // 体積を保つ円筒部の半分の長さ
        into.Add(new PrimitiveInstance(PrimitiveKind.Capsule, Along(p.Position, p.Velocity / speed), new Vector3(radius, half, 0f), color, Finish: finish));
    }

    /// <summary>カプセル（局所の +Y が軸）を <paramref name="direction"/> へ向けて <paramref name="center"/> に置く行列。</summary>
    private static Matrix4x4 Along(Vector3 center, Vector3 direction)
    {
        var axis = Vector3.Cross(Vector3.UnitY, direction);
        var sine = axis.Length();
        var turn = sine < 1e-5f
            ? (direction.Y >= 0f ? Quaternion.Identity : Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI))
            : Quaternion.CreateFromAxisAngle(axis / sine, MathF.Atan2(sine, direction.Y));
        var model = Matrix4x4.CreateFromQuaternion(turn);
        model.Translation = center;
        return model;
    }

    /// <summary>空中の塊を全部消す（ラウンドの作り直し）。</summary>
    public void Clear()
    {
        _streams.Clear();
        _loose.Items.Clear();
        _count = 0;
    }

    /// <summary>空中の 1 つの塊。<paramref name="Linked"/> のとき、列の 1 つ前の塊と液体の糸でつながっている。</summary>
    internal readonly record struct Parcel(Vector3 Position, Vector3 Velocity, float Volume, float Age, float BreakAge, bool Linked, BloodKind Kind);

    private sealed class Stream
    {
        public readonly List<Parcel> Items = [];
        public float Owed;
        public float Gap;
        public float Age; // この傷が出血を始めてからの時間（噴流の勢いが落ちていく: BloodLook.JetFadeSeconds）
        public Vector3 Wobble;
    }
}

/// <summary>描画だけの揺らぎの乱数（試合の乱数とは別。同じ種なら同じ絵）。</summary>
internal sealed class BloodNoise
{
    private uint _state = 0x9E3779B9u;

    /// <summary>0 以上 1 未満。</summary>
    public float Unit()
    {
        _state ^= _state << 13;
        _state ^= _state >> 17;
        _state ^= _state << 5;
        return (_state & 0xFFFFFF) / 16777216f;
    }

    /// <summary>-1 以上 1 未満。</summary>
    public float Signed() => (Unit() * 2f) - 1f;

    /// <summary>各軸 -1〜1 の向き。</summary>
    public Vector3 Jitter() => new(Signed(), Signed(), Signed());
}
