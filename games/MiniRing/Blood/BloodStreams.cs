using System.Numerics;
using Aigis.Render;

namespace MiniRing;

/// <summary>
/// 空中の血（描画だけ。試合に効かない）: 傷から出た血を「小さな塊（<see cref="Parcel"/>）」の列にして重力・空気抵抗で飛ばし、
/// 出たばかりの塊どうしは太い液体のひも（カプセル）でつなぐ。ひもには、粘い液体の波長（<see cref="BloodFluid.SegmentLength"/>）ごとに膨らみとくびれが育ち、
/// 切れる時間（<see cref="BloodFluid.BreakupTime(float, float)"/>）が来ると、くびれで切れた 1 区間が 1 つの塊（<see cref="Slug"/>）になる。
/// 塊は表面張力で両端が縮んで丸い 1 つの滴になる（細かい粒にばらけない）。小さな付随滴が出るのは粘性が小さいときだけ。
/// <para>
/// 1 つの傷口（<see cref="Wound"/>）から、裂けた縁のすき間ごとに 1 本の列（<see cref="Stream"/>）が出る。動脈は心拍で脈打つ噴流（速さ √(2P/ρ)、流れの太さ = 流量 / 速さ）、
/// 臓器・静脈は一定のにじみ出る流れ。傷から出る量が少なければ、滴が 1 つずつ離れる（タテの法則）ので糸にならず、ぽたぽた落ちる。
/// 同じ式が噴流・流れ・滴りを通る。種類で分岐しない。
/// </para>
/// </summary>
internal sealed class BloodStreams
{
    /// <summary>出てから体に当たるか調べ始めるまでの時間 [s]（傷の口の周りの壁に出た瞬間に付かないように）。</summary>
    public const float CatchAfter = 0.025f;

    /// <summary>筋が噴く向きへまとまる強さ（重み ((1 + cos θ) / 2) の指数）: 何にもぶつからない口（半分になる角が約 25°）と、肉にぶつかった口（約 65°）。</summary>
    private const float FreeFocus = 14f, StruckFocus = 2f;

    /// <summary>肉にぶつかった流れの、向きの揺れの増え方（傷の中で渦巻くので、筋がまっすぐでなくうねる）。</summary>
    private const float StruckSway = 9f;

    /// <summary>空中の塊の上限（超えたら新しく出さない）。</summary>
    public const int Capacity = 2600;

    /// <summary>臓器・静脈から出る血の速さ [m/s]（圧が下がれば遅くなる）。</summary>
    public const float WellSpeed = 0.12f;

    /// <summary>動脈の噴流の向きの揺らぎ。</summary>
    public const float JetSpread = 0.05f;

    /// <summary>にじみ出る流れの向きの揺らぎ。</summary>
    public const float WellSpread = 0.35f;

    /// <summary>つながった隣どうしの塊が、1 歩に速さの差を縮める割合。</summary>
    private const float ThreadCoupling = 0.3f;

    /// <summary>切れた区間が 1 つの塊のままでいられる長さ（見える半径の何倍か）。これより長ければ途中のくびれでも切れる。</summary>
    private const float SlenderPiece = 10f;

    /// <summary>一度に離れる帯 1 本の塊の数の上限（曲がりと太さの変化が見える数）。</summary>
    private const int RibbonParcels = 10;

    private readonly Dictionary<object, Wound> _wounds = [];
    private readonly List<Stream> _streams = []; // 全部の傷の筋
    private readonly List<Stream> _ribbons = []; // 飛沫の舌・刃から離れた帯（一度に出て、傷とはつながらない）
    private readonly Dictionary<object, Stream> _pours = []; // 体の先（裾・指先・ひじ）から垂れる糸
    private readonly Stream _loose = new();
    private readonly List<Parcel> _satellites = [];
    private readonly List<Slug> _slugs = [];
    private readonly List<Slug> _split = []; // この歩に切れた塊の後ろ半分
    private readonly BloodNoise _noise;
    private int _count;

    public BloodStreams(BloodNoise noise) => _noise = noise;

    /// <summary>空中の塊の数。</summary>
    public int Count => _count;

    /// <summary>空中にある血の体積の合計 [m³]（調べもの・テスト用）。</summary>
    public float AirborneVolume()
    {
        var sum = 0f;
        foreach (var stream in _streams.Concat(_ribbons).Concat(_pours.Values))
        {
            foreach (var p in stream.Items)
            {
                sum += p.Volume;
            }
        }

        foreach (var p in _loose.Items)
        {
            sum += p.Volume;
        }

        foreach (var p in _satellites)
        {
            sum += p.Volume;
        }

        foreach (var slug in _slugs)
        {
            sum += slug.Volume;
        }

        return sum;
    }

    /// <summary>離れて見える塊の数: つながった筋は何個の塊の列でも 1 つと数える（調べもの・テスト用）。</summary>
    public int Pieces() => _loose.Items.Count + _slugs.Count + _streams.Concat(_ribbons).Concat(_pours.Values).Sum(s => s.Items.Count(p => !p.Linked));

    /// <summary>体の先 <paramref name="key"/> から垂れて、まだつながっている糸の長さ [m]（調べもの・テスト用）。</summary>
    public float PourLength(object key) => _pours.TryGetValue(key, out var stream) && stream.Idle < 0.02f ? Unbroken(stream) : 0f;

    /// <summary>傷口 <paramref name="key"/> からつながったままの、いちばん長い筋の長さ [m]（調べもの・テスト用）。</summary>
    public float UnbrokenLength(object key)
    {
        var longest = 0f;
        foreach (var stream in _wounds.TryGetValue(key, out var wound) ? wound.Strands : [])
        {
            longest = MathF.Max(longest, Unbroken(stream));
        }

        return longest;
    }

    private static float Unbroken(Stream stream)
    {
        var length = 0f;
        for (var i = stream.Items.Count - 1; i > 0 && stream.Items[i].Linked; i--)
        {
            length += Vector3.Distance(stream.Items[i].Position, stream.Items[i - 1].Position);
        }

        return length;
    }

    /// <summary>傷口 <paramref name="key"/> から今出ている筋の、出る場所と向き（調べもの・テスト用）。</summary>
    public IEnumerable<(Vector3 Offset, Vector3 Direction)> Strands(object key) =>
        _wounds.TryGetValue(key, out var wound) ? wound.Strands.Where(s => s.Idle <= 0.02f).Select(s => (s.Offset, s.Direction)) : [];

    /// <summary>傷口 <paramref name="key"/> の筋ごとの、今の流れの割合（調べもの・テスト用）。</summary>
    public IReadOnlyList<float> StrandShares(object key) => _wounds.TryGetValue(key, out var wound) ? [.. wound.Strands.Select(s => s.Share)] : [];

    /// <summary>勝手に飛ぶ塊（飛沫・刃から飛んだ血・跳ね返り）を足す。</summary>
    public void AddLoose(Vector3 position, Vector3 velocity, float volume, BloodKind kind, float copper = 0f)
    {
        if (_count >= Capacity)
        {
            return;
        }

        _loose.Items.Add(new Parcel(position, velocity, volume, 0f, 0f, false, kind, Copper: copper));
        _count++;
    }

    /// <summary>
    /// 体の先 <paramref name="key"/> から垂れる血を 1 歩ぶん足す。続けて呼ぶ間は 1 本の糸で、落ちるほど速くなって引き伸ばされ、細くなって切れる
    /// （<paramref name="fresh"/> なら前の糸とはつながらない）。<paramref name="flow"/> は流量 [m³/s]、<paramref name="speed"/> は離れる速さ [m/s]。
    /// </summary>
    public void Pour(object key, Vector3 point, Vector3 velocity, float volume, float flow, float speed, float h, bool fresh, float copper, BloodLook look)
    {
        if (!_pours.TryGetValue(key, out var stream))
        {
            _pours[key] = stream = new Stream { Kind = BloodKind.BodyDrip };
        }

        stream.Cut |= fresh || _count >= Capacity;
        if (_count >= Capacity)
        {
            stream.Owed += volume; // 上限のときも血は捨てず、次に出す
            return;
        }

        volume += stream.Owed;
        stream.Owed = 0f;
        var linked = stream.Items.Count > 0 && !stream.Cut;
        stream.Cut = false;
        stream.Idle = 0f;
        var along = Segment(stream, linked, volume, MathF.Sqrt(flow / (MathF.PI * speed)), look.PourRoughness, look);
        stream.Items.Add(new Parcel(point, velocity - (Vector3.UnitY * speed), volume, 0f, stream.SegBreak, linked, stream.Kind, stream.Seg, along, copper, speed * h));
        _count++;
    }

    /// <summary>
    /// 一度に離れる血の帯（飛沫の舌・刃から離れた血）: 先が速く根が遅いので、飛ぶほど引き伸ばされ、細くなった所で切れて少数の塊になる。
    /// 体積は先へ寄る（表面張力で先が膨らむ）。
    /// </summary>
    public void AddRibbon(Vector3 from, Vector3 tipVelocity, Vector3 rootVelocity, float volume, BloodKind kind, float copper, BloodLook look)
    {
        // 帯の始めの太さ・長さは、この速さの差で 1 歩に伸びる分から始まり、先は運動だけで決まる。
        var count = Math.Clamp((int)(volume / look.MinDropVolume * 2f), 2, RibbonParcels);
        if (_count + count > Capacity)
        {
            AddLoose(from, tipVelocity, volume, kind, copper);
            return;
        }

        var ribbon = new Stream { Kind = kind };
        var radius = 0.5f * BloodFluid.SphereRadius(volume);
        var direction = tipVelocity - rootVelocity;
        direction = direction.LengthSquared() > 1e-8f ? Vector3.Normalize(direction) : Vector3.UnitY;
        var length = volume / (MathF.PI * radius * radius);
        for (var i = 0; i < count; i++)
        {
            var toRoot = (float)i / (count - 1);
            var share = volume / count * (1.5f - toRoot); // 平均 1（先 1.5 → 根 0.5）
            var linked = i > 0;
            var along = Segment(ribbon, linked, share, radius, look.JetRoughness, look);
            var at = from + (direction * (length * (1f - toRoot)));
            ribbon.Items.Add(new Parcel(at, Vector3.Lerp(tipVelocity, rootVelocity, toRoot), share, 0f, ribbon.SegBreak, linked, kind, ribbon.Seg, along, copper, length / (count - 1)));
            _count++;
        }

        ribbon.Idle = 1f; // もう足さない（最後の区間も閉じてよい）
        _ribbons.Add(ribbon);
    }

    /// <summary>
    /// 筋に <paramref name="volume"/> を足すとき、それが入る区間（くびれからくびれまで = 1 つの塊になる分）を決めて、区間の中の位置（0..1）を返す。
    /// 波長と切れる時間は<b>見えている太さ</b>（半径 × <see cref="BloodLook.ThreadGainAt"/>）から出す: 太らせて描いた筋を実物の細さの波長で切ると、
    /// 長さと直径が同じくらいの玉が数珠に並ぶ。
    /// </summary>
    private float Segment(Stream stream, bool linked, float volume, float radius, float roughness, BloodLook look)
    {
        if (!linked || stream.SegVolume >= stream.SegTarget)
        {
            var viscosity = BloodFluid.Viscosity * look.ThreadViscosityScale;
            var seen = radius * look.ThreadGainAt(radius);
            stream.Seg++;
            stream.SegVolume = 0f;
            // 大小の塊が混ざるように、体積は波長 1 つ分の 1/4〜4 倍（対数で一様）にばらつく。描く下限より細かい粒には切らない（霧に見せない）。
            stream.SegTarget = MathF.Max(look.MinDropVolume, MathF.PI * radius * radius * BloodFluid.SegmentLength(seen, viscosity) * MathF.Exp(1.4f * _noise.Signed()));
            // 切れる時間は区間ごとに 0.5〜1.5 倍ばらつく: 出口の近くはつながった流れ、離れるほど切れた塊が増える。
            stream.SegBreak = BloodFluid.BreakupTime(seen, viscosity) * BloodFluid.BreakupHaste(roughness) * (0.5f + _noise.Unit());
        }

        var along = Math.Clamp((stream.SegVolume + (0.5f * volume)) / MathF.Max(1e-12f, stream.SegTarget), 0f, 1f);
        stream.SegVolume += volume;
        return along;
    }

    /// <summary>傷口 <paramref name="key"/> から、この小さな歩（<paramref name="h"/>）に出る血を塊にして列へ足す。</summary>
    public float Emit(object key, in BleedOutlet outlet, float phase, float h, BloodLook look)
    {
        if (!_wounds.TryGetValue(key, out var wound))
        {
            wound = new Wound();
            _wounds[key] = wound;
        }

        var pressure = Math.Max(0f, outlet.Pressure);
        float pulse;
        float speed;
        if (outlet.Artery)
        {
            // 脈の深さ: 血圧が高いほど拍ごとの差が大きい（血を失って圧が下がれば、弱く細い脈になる）。
            var depth = Math.Clamp(0.25f + (0.4f * pressure), 0.25f, 0.65f) * look.PulseDepthScale * look.PulseRetention(outlet.BeatsPerSecond);
            pulse = outlet.BeatsPerSecond > 0f ? BloodFluid.Pulse(phase, depth) : 1f;
            // 傷の通り道で失う速さは、縮まず外へ開いた口ほど少ない（出血の量と同じ倍率。圧で決まる速さ √(2P/ρ) は越えない）。
            speed = MathF.Min(1f, look.JetSpeedScale * outlet.Release) * MathF.Sqrt(2f * FighterTuning.Default.MeanArterialPressure * pressure * pulse / BloodFluid.Density);
        }
        else
        {
            pulse = 1f;
            speed = WellSpeed * MathF.Sqrt(Math.Max(0.05f, pressure));
        }

        var flow = outlet.Rate * pulse; // 平均が Rate（脈は平均を保つ）
        speed = MathF.Max(0.05f, speed);
        wound.Age += h;
        // 切られた直後が最も強い。落ちるのは管が縮んで口が細る分なので、縮まない口ほど落ちない。
        var floor = MathF.Pow(look.JetFadeFloor, 1f / MathF.Max(1f, outlet.Release));
        speed *= floor + ((1f - floor) * MathF.Exp(-wound.Age / MathF.Max(0.01f, look.JetFadeSeconds)));
        speed *= MathF.Sqrt(Math.Clamp(outlet.Openness, 0f, 1f)); // 出口が開いていないほど、傷の壁に当たって速さを失う
        var struck = outlet.Mouth?.Struck ?? 0f;
        ShareOut(wound, outlet, struck, h, look);
        var surface = 0f;
        foreach (var strand in wound.Strands)
        {
            surface += EmitStrand(strand, outlet, flow * strand.Share, speed * strand.Slowing, struck, h, look);
        }

        return surface;
    }

    /// <summary>
    /// 流れを、裂けた口の縁のすき間ごとの筋に分ける。口の形（<see cref="WoundMouth"/>）の無い傷は 1 本。
    /// 管から出た血が肉にぶつかるほど（<paramref name="struck"/>）、筋は多く、広い向きへ割れ、速さがまちまちになる。何にもぶつからなければ、噴く向きの近くにまとまる。
    /// </summary>
    private void ShareOut(Wound wound, in BleedOutlet outlet, float struck, float h, BloodLook look)
    {
        var count = outlet.Mouth is { Lips.Length: > 0 }
            ? Math.Clamp((int)MathF.Round(MathF.Min(float.Lerp(look.FreeStrands, look.StruckStrands, struck), outlet.Rate / look.StrandFlow)), 1, 16)
            : 1;
        while (wound.Strands.Count < count)
        {
            var added = new Stream();
            wound.Strands.Add(added);
            _streams.Add(added);
        }

        var total = 0f;
        for (var i = 0; i < wound.Strands.Count; i++)
        {
            var strand = wound.Strands[i];
            strand.Share = 0f;
            if (i >= count)
            {
                continue;
            }

            strand.Left -= h;
            var lone = strand.Life == float.MaxValue; // 1 本だけの口の筋（消えずに続く）
            if (strand.Left <= 0f || !ReferenceEquals(strand.Mouth, outlet.Mouth) || lone != (count == 1))
            {
                Reroute(strand, outlet, struck, count, look);
            }

            // 膨らんで、細って消える（1 本だけの口では一定）。
            var life = count > 1 ? MathF.Sin(MathF.PI * Math.Clamp(strand.Left / strand.Life, 0f, 1f)) : 1f;
            strand.Share = strand.Weight * MathF.Max(0.02f, life);
            total += strand.Share;
        }

        foreach (var strand in wound.Strands)
        {
            strand.Share /= total;
        }
    }

    /// <summary>筋 <paramref name="strand"/> を、口の縁の別のすき間へ移す。</summary>
    private void Reroute(Stream strand, in BleedOutlet outlet, float struck, int count, BloodLook look)
    {
        strand.Mouth = outlet.Mouth;
        strand.Cut = true;
        strand.Life = strand.Left = count > 1 ? look.StrandSeconds * (0.4f + (1.2f * _noise.Unit())) : float.MaxValue;
        (strand.Offset, strand.Direction, strand.Weight, strand.Slowing) = (Vector3.Zero, Vector3.Zero, 1f, 1f);
        if (count <= 1 || outlet.Mouth is not { } mouth)
        {
            return;
        }

        // 壁に斜めに当たった噴流は、元の向きに近い側へ多く流れる（角 θ の側へ (1 + cos θ) / 2）。ぶつからない噴流ほど、噴く向きの近くにまとまる。
        var focus = float.Lerp(FreeFocus, StruckFocus, struck);
        var best = float.NegativeInfinity;
        foreach (var lip in mouth.Lips)
        {
            var direction = Vector3.Normalize(Vector3.TransformNormal(lip.Direction, outlet.ToWorld));
            var toward = MathF.Max(1e-4f, 0.5f * (1f + Vector3.Dot(direction, outlet.Outward)));
            var score = (focus * MathF.Log(toward)) - MathF.Log(-MathF.Log(Math.Clamp(_noise.Unit(), 1e-6f, 0.999999f))); // 重みに比例した抽選（ガンベル）
            if (score > best)
            {
                best = score;
                // 縁の凹凸で、向きは視線の間隔（約 20°）の半分ほどずれる。曲がるほど、ぶつかった分の勢いを失う。
                strand.Direction = Vector3.Normalize(direction + (0.17f * _noise.Jitter()));
                strand.Offset = Vector3.TransformNormal(lip.Offset, outlet.ToWorld) * 0.8f;
                strand.Slowing = MathF.Sqrt(toward);
            }
        }

        strand.Slowing *= 1f - (0.6f * struck * _noise.Unit()); // 強くぶつかった分は遅く、同じ量なら太い
        strand.Weight = MathF.Exp(1.4f * _noise.Signed()); // すき間の広さはまちまち（太さが 3 倍ほど違う）
    }

    /// <summary>1 本の筋から、この歩に出る血（流量 <paramref name="flow"/>、速さ <paramref name="speed"/>）を塊にして足す。返すのは体の表面を伝う分 [m³]。</summary>
    private float EmitStrand(Stream stream, in BleedOutlet outlet, float flow, float speed, float struck, float h, BloodLook look)
    {
        stream.Gap += h;
        speed = MathF.Max(0.05f, speed);
        stream.Owed += flow * h;
        // 空中へ出る分と、表面を伝う分に分ける（出血量・初速度・方向・粒の大きさは別々の値）:
        // 出る速さのウェーバー数が境（JetWeber）を超えた分だけが噴流になり、超えない分は粘性・表面張力に負けて傷の周りの面を濡らす。
        // 境から 1.6 倍の速さまでなめらかに移るので、拍動は噴射の ON/OFF でなく、流れの強弱になる。
        // 噴くかどうかは、血圧（血の残り × 心臓）・傷の口の太さ・出口の開きで決まる（血を失って圧が下がる・傷が塞がって細くなる・口が埋まれば、噴流は流れと滴りに変わる）。
        var onset = look.JetOnsetSpeed(outlet.MouthRadius > 0f ? outlet.MouthRadius : BloodFluid.WoundMouthRadius);
        var share = Smooth((speed - onset) / (0.6f * onset));
        // 噴いている間も、傷の縁を濡らした分は体の表面を伝う（BloodLook.WoundCling）。
        var volume = stream.Owed * share * (1f - Math.Clamp(look.WoundCling * (1f + struck), 0f, 1f)); // 肉にぶつかった血は、そのぶん多く縁に付く
        var surface = stream.Owed - volume;
        stream.Owed = 0f;
        if (volume <= 0f || _count >= Capacity)
        {
            return surface;
        }

        var radius = MathF.Sqrt(flow * share / (MathF.PI * speed)); // 筋の太さ = 噴く流量 / 速さ

        stream.Wobble = Vector3.Lerp(stream.Wobble, _noise.Jitter(), 0.05f); // ゆっくり揺れる向き（毎歩ばらばらだと糸がちぎれて見える）
        var spread = (outlet.Artery ? JetSpread : WellSpread) * (1f + (StruckSway * struck));
        var direction = Vector3.Normalize((stream.Direction == Vector3.Zero ? outlet.Outward : stream.Direction) + (stream.Wobble * spread));
        var linked = stream.Items.Count > 0 && !stream.Cut && stream.Gap <= 1.5f * h;
        stream.Cut = false;
        stream.Gap = 0f;
        stream.Idle = 0f;
        var segment = stream.Seg;
        var along = Segment(stream, linked, volume, radius, look.JetRoughness, look);
        if (stream.Seg != segment)
        {
            // 傷の口の乱れ: 速さと向きのむらを区間の端で決め、間はなめらかにつなぐ（塊ごとに飛び方が違い、間の筋が引き伸ばされて切れる）。
            (stream.PuffFrom, stream.PuffTo) = (linked ? stream.PuffTo : Puff(look, struck), Puff(look, struck));
        }

        var puff = Vector4.Lerp(stream.PuffFrom, stream.PuffTo, Smooth(along));
        var velocity = ((direction * (1f + puff.W)) + new Vector3(puff.X, puff.Y, puff.Z)) * speed;
        stream.Items.Add(new Parcel(outlet.Point + stream.Offset, outlet.PartVelocity + velocity, volume, 0f, stream.SegBreak, linked, BloodKind.Body, stream.Seg, along, outlet.Part?.BloodCopper ?? 0f, speed * h));
        _count++;
        return surface;
    }

    /// <summary>傷の口の乱れの 1 つ（X・Y・Z = 向きのむら、W = 速さのむら。噴く速さに対する割合）。</summary>
    private Vector4 Puff(BloodLook look, float struck) =>
        new Vector4(_noise.Jitter() * look.JetAngleScatter, _noise.Signed() * look.JetSpeedScatter) * (1f + (1.5f * struck)); // ぶつかった流れほど乱れる

    private static float Smooth(float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        return x * x * (3f - (2f * x));
    }

    /// <summary>
    /// 塊を 1 歩進める。床（<paramref name="floor"/>）に着いたものを <paramref name="landed"/> に入れて列から外す
    /// （床の染みにするのは呼ぶ側）。
    /// </summary>
    public void Step(float h, float floor, List<Parcel> landed, BodyBlood? body, BloodLook look)
    {
        foreach (var stream in _streams)
        {
            stream.Idle += h;
            Advance(stream, h, floor, landed, body, look, true);
        }

        foreach (var stream in _ribbons)
        {
            Advance(stream, h, floor, landed, body, look, true);
        }

        _ribbons.RemoveAll(r => r.Items.Count == 0);
        foreach (var stream in _pours.Values)
        {
            stream.Idle += h;
            Advance(stream, h, floor, landed, body, look, true);
        }

        Advance(_loose, h, floor, landed, body, look, false);
        AdvanceSlugs(h, floor, landed, body, look);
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

    private void Advance(Stream stream, float h, float floor, List<Parcel> landed, BodyBlood? body, BloodLook look, bool threaded)
    {
        var items = stream.Items;
        var write = 0;
        var previousKept = false;
        var previousSeg = -1;
        for (var i = 0; i < items.Count; i++)
        {
            var p = items[i];
            var radius = BloodFluid.SphereRadius(p.Volume);
            var speed = p.Velocity.Length();
            var drag = 0.375f * BloodFluid.DragCoefficient * BloodFluid.AirDensity / (BloodFluid.Density * MathF.Max(radius, 1e-4f)) * speed;
            var velocity = p.Velocity + (((Vector3.UnitY * -BloodFluid.Gravity) - (p.Velocity * drag)) * h);
            var position = p.Position + (velocity * h);
            var age = p.Age + h;
            if (body is not null && age > CatchAfter && body.Catch(position, p.Volume, p.Copper))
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

            // 区間の中のひもはつながったまま。区間の境（くびれ）は、切れる時間が来たら切れる。引き伸ばされて細くなった筋ほど早い（時間 ∝ 半径^1.5、体積は同じなので 半径² ∝ 1 / 長さ）。
            var linked = p.Linked && previousKept;
            if (linked && p.Seg != previousSeg)
            {
                var stretched = Vector3.Distance(position, items[write - 1].Position) / MathF.Max(1e-5f, p.Rest);
                linked = age < p.BreakAge * MathF.Pow(MathF.Max(1f, stretched), -0.75f);
            }

            if (linked)
            {
                // つながった液体は、粘性で隣との速さの差をならす（運動量は保つ）: 出口の細かな揺れで折れ線にならず、なめらかに曲がる。
                var before = items[write - 1];
                var exchange = (velocity - before.Velocity) * ThreadCoupling;
                velocity -= exchange * (before.Volume / (before.Volume + p.Volume));
                items[write - 1] = before with { Velocity = before.Velocity + (exchange * (p.Volume / (before.Volume + p.Volume))) };
            }

            items[write++] = p with { Position = position, Velocity = velocity, Age = age, Linked = linked };
            previousKept = true;
            previousSeg = p.Seg;
        }

        items.RemoveRange(write, items.Count - write);
        if (threaded)
        {
            FormSlugs(stream, look);
        }
    }

    /// <summary>両端のくびれで切れた区間（前後とつながっていない、2 つ以上の塊の並び）を、1 つの液体の塊（<see cref="Slug"/>）にする。</summary>
    private void FormSlugs(Stream stream, BloodLook look)
    {
        var items = stream.Items;
        var closed = stream.Idle > 0.05f; // 血が出なくなれば、最後の区間も閉じる
        var write = 0;
        var i = 0;
        while (i < items.Count)
        {
            var first = i;
            var last = i;
            while (last + 1 < items.Count && items[last + 1].Seg == items[first].Seg && items[last + 1].Linked)
            {
                last++;
            }

            var frontCut = !items[first].Linked;
            var backCut = last + 1 < items.Count ? !items[last + 1].Linked : (closed || items[first].Seg != stream.Seg);
            if (last > first && frontCut && backCut)
            {
                BreakUp(items, first, last, look);
            }
            else
            {
                for (var k = first; k <= last; k++)
                {
                    items[write++] = items[k];
                }
            }

            i = last + 1;
        }

        items.RemoveRange(write, items.Count - write);
    }

    /// <summary>
    /// 両端の切れた区間を塊にする。引き伸ばされて波長の何倍も長くなった細い区間は、1 本の棒のまま縮まずに、途中のくびれでも切れて滴の並びになる
    /// （描く下限より細かくは割らない）。
    /// </summary>
    private void BreakUp(List<Parcel> items, int first, int last, BloodLook look)
    {
        var volume = 0f;
        var length = 0f;
        for (var k = first; k <= last; k++)
        {
            volume += items[k].Volume;
            length += k > first ? Vector3.Distance(items[k].Position, items[k - 1].Position) : 0f;
        }

        var thread = MathF.Sqrt(volume / (MathF.PI * MathF.Max(length, 1e-4f)));
        var seen = thread * look.ThreadGainAt(thread);
        var waves = length / MathF.Max(1.5f * BloodFluid.SegmentLength(seen, BloodFluid.Viscosity * look.ThreadViscosityScale), SlenderPiece * seen);
        var pieces = Math.Clamp((int)MathF.Min(waves, volume / look.MinDropVolume), 1, last - first + 1);
        var from = first;
        for (var piece = 1; piece <= pieces; piece++)
        {
            var share = piece == pieces ? 1f : (piece + (0.35f * _noise.Signed())) / pieces;
            var to = Math.Clamp(first + (int)MathF.Round(share * (last - first + 1)) - 1, from, last - (pieces - piece));
            MakeSlug(items, from, to, look);
            from = to + 1;
        }
    }

    private void MakeSlug(List<Parcel> items, int first, int last, BloodLook look)
    {
        var volume = 0f;
        var center = Vector3.Zero;
        var momentum = Vector3.Zero;
        for (var k = first; k <= last; k++)
        {
            volume += items[k].Volume;
            center += items[k].Position * items[k].Volume;
            momentum += items[k].Velocity * items[k].Volume;
        }

        center /= volume;
        var velocity = momentum / volume;
        var viscosity = BloodFluid.Viscosity * look.ThreadViscosityScale;
        var radius = BloodFluid.SphereRadius(volume);
        // 粘性が小さいときだけ、くびれから小さな付随滴が離れる（粘い液体はくびれがそのまま塊へ縮む）。小さすぎる付随滴は塊に混ぜる。
        var satellite = volume * SatelliteShare / (1f + BloodFluid.Ohnesorge(radius, viscosity)) * (0.4f + _noise.Unit());
        if (satellite >= look.MinDropVolume && volume - satellite >= look.MinDropVolume)
        {
            volume -= satellite;
            radius = BloodFluid.SphereRadius(volume);
            var spread = velocity.Length() * BreakScatter;
            _satellites.Add(new Parcel(center, velocity + (_noise.Jitter() * spread * 2.5f), satellite, 0f, 0f, false, items[first].Kind, Copper: items[first].Copper)); // 数えるのは Step で列へ移すとき
        }

        var head = items[first].Position;
        var tail = items[last].Position;
        _count -= last - first; // n 個の塊が 1 つになる
        if (Vector3.Distance(head, tail) <= radius)
        {
            _loose.Items.Add(new Parcel(center, velocity, volume, 0f, 0f, false, items[first].Kind, Copper: items[first].Copper)); // もう丸い
            return;
        }

        _slugs.Add(new Slug { Head = head, HeadVelocity = items[first].Velocity, Tail = tail, TailVelocity = items[last].Velocity, Volume = volume, Radius = radius, Copper = items[first].Copper, Kind = items[first].Kind });
    }

    private void AdvanceSlugs(float h, float floor, List<Parcel> landed, BodyBlood? body, BloodLook look)
    {
        var settle = 1f - MathF.Exp(-h / MathF.Max(0.005f, look.SlugSettleSeconds));
        var write = 0;
        for (var i = 0; i < _slugs.Count; i++)
        {
            var s = _slugs[i];
            var drag = 0.375f * BloodFluid.DragCoefficient * BloodFluid.AirDensity / (BloodFluid.Density * MathF.Max(s.Radius, 1e-4f));
            var gravity = Vector3.UnitY * -BloodFluid.Gravity;
            s.HeadVelocity += (gravity - (s.HeadVelocity * (drag * s.HeadVelocity.Length()))) * h;
            s.TailVelocity += (gravity - (s.TailVelocity * (drag * s.TailVelocity.Length()))) * h;
            var mean = 0.5f * (s.HeadVelocity + s.TailVelocity);
            s.HeadVelocity = Vector3.Lerp(s.HeadVelocity, mean, settle); // 粘性で塊の中の速さの差がならされる
            s.TailVelocity = Vector3.Lerp(s.TailVelocity, mean, settle);
            s.Head += s.HeadVelocity * h;
            s.Tail += s.TailVelocity * h;
            var axis = s.Head - s.Tail;
            var length = axis.Length();
            if (length > 1e-5f)
            {
                // 表面張力で両端がそれぞれこの速さで縮み合う（細いひもほど速い）。切れた後は血そのものの粘度: くびれを遅らせる見かけの粘度で縮めると、細い棒のまま床まで飛ぶ。
                var thread = MathF.Sqrt(s.Volume / (MathF.PI * MathF.Max(length, 2f * s.Radius)));
                var shift = MathF.Min(BloodFluid.RetractionSpeed(thread, BloodFluid.Viscosity) * h, 0.5f * length);
                var unit = axis / length;
                s.Head -= unit * shift;
                s.Tail += unit * shift;
                length -= 2f * shift;
            }

            var middle = 0.5f * (s.Head + s.Tail);
            if (body is not null && (body.Catch(middle, s.Volume, s.Copper) || body.Catch(s.Head, s.Volume, s.Copper)))
            {
                _count--;
                continue;
            }

            if (MathF.Min(s.Head.Y, s.Tail.Y) <= floor)
            {
                landed.Add(new Parcel(middle with { Y = floor }, mean, s.Volume, 0f, 0f, false, s.Kind, Copper: s.Copper));
                _count--;
                continue;
            }

            if (length <= 0.4f * s.Radius)
            {
                _loose.Items.Add(new Parcel(middle, mean, s.Volume, 0f, 0f, false, s.Kind, Copper: s.Copper)); // 縮みきって丸い滴になった
                continue;
            }

            // 縮むより速く引き伸ばされた塊は、途中のくびれでもう一度切れる（細い棒のまま飛ばない）。
            var slim = MathF.Sqrt(s.Volume / (MathF.PI * length));
            slim *= look.ThreadGainAt(slim);
            if (length > 2f * SlenderPiece * slim && s.Volume > 3f * look.MinDropVolume && _count < Capacity)
            {
                var least = look.MinDropVolume / s.Volume;
                var share = Math.Clamp(0.5f + (0.35f * _noise.Signed()), least, 1f - least); // くびれの位置は揃わない（大小に分かれる）
                var cut = Vector3.Lerp(s.Tail, s.Head, share);
                var cutVelocity = Vector3.Lerp(s.TailVelocity, s.HeadVelocity, share);
                var rear = share * s.Volume;
                _split.Add(new Slug { Head = cut, HeadVelocity = cutVelocity, Tail = s.Tail, TailVelocity = s.TailVelocity, Volume = rear, Radius = BloodFluid.SphereRadius(rear), Copper = s.Copper, Kind = s.Kind });
                (s.Tail, s.TailVelocity, s.Volume, s.Radius) = (cut, cutVelocity, s.Volume - rear, BloodFluid.SphereRadius(s.Volume - rear));
                _count++;
            }

            _slugs[write++] = s;
        }

        _slugs.RemoveRange(write, _slugs.Count - write);
        _slugs.AddRange(_split);
        _split.Clear();
    }

    /// <summary>切れた区間が丸まる間、体積の一部が小さな付随滴になる割合の目安（粘性が小さいときだけ。粘い血では出にくい）。</summary>
    public const float SatelliteShare = 0.18f;

    /// <summary>付随滴の速さ・向きの揺らぎ（元の速さに対する割合）。</summary>
    public const float BreakScatter = 0.07f;

    /// <summary>空中の血を描く（物理の空間。表示の空間へは呼ぶ側が直す）。</summary>
    public void WriteInstances(ICollection<PrimitiveInstance> into, BloodLook look)
    {
        foreach (var stream in _streams.Concat(_ribbons).Concat(_pours.Values))
        {
            Write(stream.Items, into, look);
        }

        Write(_loose.Items, into, look);
        var finish = new SurfaceFinish(look.WetRoughness, look.Metallic);
        foreach (var slug in _slugs)
        {
            WriteSlug(slug, into, look, finish);
        }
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
            else if (i + 1 < items.Count && items[i + 1].Linked)
            {
                continue; // ひもの先端: 次のカプセルが丸い先で覆う（小さな滴を別に描かない）
            }
            else
            {
                WriteDrop(p, into, look, finish);
            }
        }
    }

    /// <summary>
    /// ひも: 前の塊から今の塊までの、体積を保つ太さ（半径 = √(体積 / (π 長さ))）のカプセル。区間の真ん中が膨らみ、境がくびれる
    /// （レイリー・プラトーの揺らぎが切れる時間へ向けて指数的に育つ）ので、切れる前から数珠のようなふくらみになる。
    /// </summary>
    private static void WriteThread(Vector3 from, Parcel p, ICollection<PrimitiveInstance> into, BloodLook look, SurfaceFinish finish)
    {
        var span = p.Position - from;
        var length = span.Length();
        if (length < 1e-4f)
        {
            return;
        }

        var x = p.BreakAge > 0f ? MathF.Min(1f, p.Age / p.BreakAge) : 0f;
        var amplitude = 0.88f * (0.3f + (0.7f * MathF.Exp(-3.4f * (1f - x)))); // 噴く脈の強弱が元の揺らぎになり、切れるまで指数的に育つ
        var bead = (1f + (amplitude * MathF.Cos(MathF.Tau * (p.Phase - 0.5f)))) / MathF.Sqrt(1f + (0.5f * amplitude * amplitude));
        var real = MathF.Sqrt(p.Volume / (MathF.PI * length));
        var radius = MathF.Max(look.MinRadius, real * look.ThreadGainAt(real));
        radius = MathF.Max(0.5f * look.MinRadius, radius * bead);
        var half = MathF.Max(0f, (length * 0.5f) - radius + (radius * 0.5f)); // 隣のカプセルと少し重ねて、切れ目を見せない
        var color = AirColor(real * bead, p.Copper, look);
        into.Add(new PrimitiveInstance(PrimitiveKind.Capsule, Along((from + p.Position) * 0.5f, span / length), new Vector3(radius, half, 0f), color, Finish: finish));
    }

    /// <summary>切れた区間の塊: 両端の間の、体積を保つカプセル（長いうちは細いひも、縮むほど太く丸くなる）。</summary>
    private static void WriteSlug(Slug s, ICollection<PrimitiveInstance> into, BloodLook look, SurfaceFinish finish)
    {
        var span = s.Head - s.Tail;
        var length = span.Length();
        var radius = s.Radius;
        for (var k = 0; k < 4; k++)
        {
            radius = MathF.Sqrt(s.Volume / (MathF.PI * (length + (4f / 3f * radius)))); // V = π r² (L + 4r/3)
        }

        var round = 1f / (1f + (length / (2f * s.Radius)));
        var gain = float.Lerp(look.ThreadGainAt(radius), look.DropGainAt(s.Radius), round); // 細長いうちはひもの倍率、丸くなれば滴の倍率
        var drawn = MathF.Max(look.MinRadius, radius * gain);
        var color = AirColor(radius, s.Copper, look);
        WriteTapered(0.5f * (s.Head + s.Tail), length < 1e-4f ? Vector3.UnitY : span / length, length, drawn, into, color, finish);
    }

    /// <summary>滴: 速さに応じて進む向きに伸びる（体積は同じ）。</summary>
    private static void WriteDrop(Parcel p, ICollection<PrimitiveInstance> into, BloodLook look, SurfaceFinish finish)
    {
        var real = BloodFluid.SphereRadius(p.Volume);
        var r0 = MathF.Max(look.MinRadius, real * look.DropGainAt(real));
        var speed = p.Velocity.Length();
        var stretch = Math.Min(look.MaxStretch, 1f + (speed * look.StretchPerSpeed));
        var color = AirColor(real, p.Copper, look);
        // 丸まり終えた滴に尾は無い: 進む向きへ伸びた楕円体 1 つ。
        Ellipsoid(p.Position, speed < 1e-3f ? Vector3.UnitY : p.Velocity / speed, r0 * MathF.Pow(stretch, 2f / 3f), r0 * MathF.Pow(stretch, -1f / 3f), into, color, finish);
    }

    private static void Ellipsoid(Vector3 center, Vector3 direction, float along, float across, ICollection<PrimitiveInstance> into, Vector4 color, SurfaceFinish finish) =>
        into.Add(new PrimitiveInstance(PrimitiveKind.Sphere, Matrix4x4.CreateScale(across, along, across) * Along(center, direction), new Vector3(1f, 0f, 0f), color, Finish: finish));

    /// <summary>空中の血の色。丸い塊は四方から光が入るので、膜の厚さとしては半径の 1/4 と見る（半分では、寄りの大きな滴が黒い玉に見えた）（床の膜は片側からだけ）。</summary>
    internal static Vector4 AirColor(float radius, float copper, BloodLook look) => new(BloodLook.Metal(look.WetColor(0.25f * radius), copper), 1f);

    /// <summary>
    /// 飛んでいる塊の形: 進む側（<paramref name="direction"/>）が膨らみ、後ろへ細い尾を引く（楕円体 2 つ）。
    /// 縮んで短くなるほど、ただの球に近づく。
    /// </summary>
    internal static void WriteTapered(Vector3 center, Vector3 direction, float length, float radius, ICollection<PrimitiveInstance> into, Vector4 color, SurfaceFinish finish)
    {
        var slender = length / (2f * radius);
        // 前の太い楕円体と、後ろの細い楕円体。両端は円筒＋半球と同じ所まで。細長いほど尾がはっきりする。
        var half = (0.5f * length) + radius;
        var tail = Smooth((slender - 0.6f) / 2.4f); // 丸に近い塊は卵形のまま（柄の付いた玉にしない）
        var front = half * (1f - (0.35f * tail));
        Ellipsoid(center + (direction * (half - front)), direction, front, radius * 1.15f, into, color, finish);
        if (tail > 0f)
        {
            Ellipsoid(center - (direction * (half * 0.28f)), direction, half * 0.72f, radius * (1f - (0.45f * tail)), into, color, finish);
        }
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
        _wounds.Clear();
        _streams.Clear();
        _ribbons.Clear();
        _pours.Clear();
        _loose.Items.Clear();
        _slugs.Clear();
        _satellites.Clear();
        _count = 0;
    }

    /// <summary>空中の 1 つの塊。<paramref name="Linked"/> のとき、列の 1 つ前の塊と液体の糸でつながっている（<paramref name="Rest"/> は出たときの糸の長さ）。</summary>
    internal readonly record struct Parcel(Vector3 Position, Vector3 Velocity, float Volume, float Age, float BreakAge, bool Linked, BloodKind Kind, int Seg = 0, float Phase = 0f, float Copper = 0f, float Rest = 0f);

    /// <summary>1 つの傷口: 縁のすき間ごとの筋。</summary>
    private sealed class Wound
    {
        public readonly List<Stream> Strands = [];
        public float Age; // この傷が出血を始めてからの時間（噴流の勢いが落ちていく: BloodLook.JetFadeSeconds）
    }

    private sealed class Stream
    {
        public WoundMouth? Mouth; // この筋を選んだときの口の形（変われば選び直す）
        public Vector3 Offset, Direction; // 縁の場所（管の口からのずれ）と向き（世界。向きがゼロなら口の向き）
        public float Life, Left; // 筋が続く時間と、その残り
        public float Weight, Slowing = 1f, Share; // すき間の広さ・ぶつかって残った速さの割合・今の流れの割合
        public bool Cut; // すき間を移ったので、前の筋とはつながらない
        public readonly List<Parcel> Items = [];
        public BloodKind Kind = BloodKind.Body;
        public float Owed;
        public float Gap;
        public Vector3 Wobble;
        public int Seg; // 今の区間の番号（波長ごとに 1 つ）
        public float SegVolume; // 今の区間に入った体積
        public float SegTarget; // 今の区間の体積（π r² × 波長）
        public float SegBreak; // 今の区間の筋が切れる時間
        public Vector4 PuffFrom, PuffTo; // 今の区間の始めと終わりの、速さと向きのむら
        public float Idle; // 最後に血を出してからの時間（出なくなれば、最後の区間も閉じる）
    }

    /// <summary>筋から切れた 1 区間の液体の塊: 両端の点（<see cref="Head"/> が前）が表面張力で縮み合って、丸い滴になる。</summary>
    private sealed class Slug
    {
        public Vector3 Head, HeadVelocity, Tail, TailVelocity;
        public float Volume;
        public float Radius; // 同じ体積の球の半径
        public float Copper; // 銅の血の割合（色だけ）
        public BloodKind Kind;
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
