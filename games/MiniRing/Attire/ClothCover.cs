using System.Numerics;
using Aigis.Foundation.Voxels;
using Aigis.Physics.Voxels;
using Aigis.Render.Voxels;
using MiniRing.Voxels;

namespace MiniRing.Attire;

/// <summary>
/// 部位 1 つの、体に沿う布（描画だけ）。体の表のセルごとに布の色を持ち、外側の空いたセルに布の殻を作る（<see cref="_thick"/> セル。0 なら表を染めるだけ）。
/// 布のセルは支えの体のセルを 1 つ持ち、支えが壊れる・材質が替わると裂ける。裂け目は傷より少し広く、ふちが不揃い。体が治っても布は戻らない。
/// 体の格子を読むだけで、書き換えない（試合・記録に響かない）。
/// </summary>
internal sealed class ClothCover
{
    /// <summary>傷のまわりに布が裂ける幅 [セル]（この後ろ半分は抽選でふちを不揃いにする）。</summary>
    private const float TearReach = 2.6f;

    /// <summary>傷のまわりに血が染みる広さ [セル]。</summary>
    private const int SoakReach = 6;

    private static readonly Vector3 FreshBlood = new(0.42f, 0.02f, 0.03f);

    private readonly Vector4[] _color;
    private readonly byte[] _material;
    private readonly bool[] _torn;
    private readonly float[] _soak;
    private readonly bool[] _painted;
    private readonly int _thick;
    private readonly int _pad;
    private readonly (int X, int Y, int Z) _size;
    private readonly (int Texel, int Support)[] _shell;
    private readonly byte[] _rgba;
    private readonly VoxelVolume? _volume;
    private int _seen = -1;

    private ClothCover(VoxelGrid grid, Vector4[] color, byte[] material, bool[] torn, float[] soak, bool[] painted, int thick, int brim)
    {
        (_color, _material, _torn, _soak, _painted, _thick) = (color, material, torn, soak, painted, thick);
        _pad = thick + brim;
        var (nx, ny, nz) = grid.Dimensions;
        _size = (nx + (2 * _pad), ny + (2 * _pad), nz + (2 * _pad));
        _shell = thick > 0 ? BuildShell(grid, brim) : [];
        _rgba = _shell.Length > 0 ? new byte[4 * _size.X * _size.Y * _size.Z] : [];
        _volume = _shell.Length > 0 ? new VoxelVolume(_size.X, _size.Y, _size.Z) : null;
    }

    /// <summary>布の見た目が変わるたびに上がる番号（体のテクスチャの塗り直しの鍵）。</summary>
    public int Revision { get; private set; }

    /// <summary>まだ裂けていない布のセル（体の表のセルの数）。</summary>
    public int Whole => _color.Where((c, i) => c.W > 0f && !_torn[i]).Count();

    /// <summary>着せる。覆うセルが無ければ null。</summary>
    public static ClothCover? For(VoxelPart part, Costume costume, bool faceLayer, bool shoesOnly = false)
    {
        var grid = part.Body.Grid;
        var kind = part.Kind;
        var head = kind == BodyPartKind.Head;
        if (head && (costume.Hat is null || !faceLayer))
        {
            return null;
        }

        var legs = kind is BodyPartKind.Pelvis or BodyPartKind.Thigh or BodyPartKind.Shin or BodyPartKind.Foot or BodyPartKind.Toe;
        var thick = head ? costume.Hat!.Thick : legs ? costume.LegThick : costume.TopThick;
        var color = new Vector4[grid.CellCount];
        var material = new byte[grid.CellCount];
        var painted = new bool[grid.CellCount];
        var any = false;
        for (var i = 0; i < grid.CellCount; i++)
        {
            var (x, y, z) = grid.Coordinates(i);
            material[i] = grid.AtIndex(i);
            if (material[i] == 0 || !grid.IsOriginalSurface(x, y, z))
            {
                continue;
            }

            var n = grid.CellCenter(x, y, z) / grid.HalfExtents;
            var shoe = material[i] == BoxerAnatomy.Boot;
            var cloth = head ? HatColor(costume.Hat!, n) : shoesOnly ? null : ColorAt(costume, kind, n, x, y, part.DistalHigh);
            if (cloth is null && shoe)
            {
                (cloth, painted[i]) = (Clothes.Rgb(costume.Clothes.Shoes), true);
            }

            if (cloth is { } c)
            {
                painted[i] |= thick == 0;
                color[i] = shoe && costume.Barefoot && painted[i] ? grid.Palette[BoxerAnatomy.Skin].SurfaceColor with { W = 1f } : new Vector4(NotIron(Weave(c, x, y, z)), 1f);
                any = true;
            }
        }

        return any ? new ClothCover(grid, color, material, new bool[grid.CellCount], new float[grid.CellCount], painted, thick, head ? costume.Hat!.Brim : 0) : null;
    }

    /// <summary>体が分かれた破片へ、同じ場所の布を写す（分かれた直後に呼ぶ: 2 つの格子はまだ重なっている）。</summary>
    public ClothCover? Carry(VoxelBody from, VoxelBody piece)
    {
        var (source, target) = (from.Grid, piece.Grid);
        if (!Matrix4x4.Invert(from.GridToWorld(), out var toSource))
        {
            return null;
        }

        var transform = piece.GridToWorld() * toSource;
        var (color, material, torn, soak, painted) = (new Vector4[target.CellCount], new byte[target.CellCount], new bool[target.CellCount], new float[target.CellCount], new bool[target.CellCount]);
        for (var i = 0; i < target.CellCount; i++)
        {
            var (x, y, z) = target.Coordinates(i);
            if (target.AtIndex(i) != 0 && source.CellAt(Vector3.Transform(target.CellCenter(x, y, z), transform)) is var j and >= 0 && _color[j].W > 0f)
            {
                (color[i], material[i], torn[i], soak[i], painted[i]) = (_color[j], _material[j], _torn[j], _soak[j], _painted[j]);
            }
        }

        return new ClothCover(target, color, material, torn, soak, painted, _thick, 0);
    }

    /// <summary>体のセルの今の状態から、裂け目と血の染みを進める。</summary>
    public void Update(VoxelGrid grid)
    {
        if (grid.Version == _seen)
        {
            return;
        }

        _seen = grid.Version;
        for (var i = 0; i < _color.Length; i++)
        {
            if (_color[i].W > 0f && !_torn[i] && grid.AtIndex(i) != _material[i])
            {
                Tear(grid, i);
            }
        }

        Revision++;
        if (_volume is null)
        {
            return;
        }

        foreach (var (texel, support) in _shell)
        {
            var t = 4 * texel;
            if (_torn[support])
            {
                _rgba[t + 3] = 0;
                continue;
            }

            var (x, y, z) = grid.Coordinates(support);
            var c = Vector3.Lerp(new Vector3(_color[support].X, _color[support].Y, _color[support].Z), FreshBlood, Math.Clamp(MathF.Max(_soak[support], grid.Stain(x, y, z)), 0f, 0.92f));
            (_rgba[t], _rgba[t + 1], _rgba[t + 2], _rgba[t + 3]) = ((byte)(c.X * 255f), (byte)(c.Y * 255f), (byte)(c.Z * 255f), 255);
        }

        _volume.SetTexels(_rgba);
    }

    /// <summary>布の下の体の表に見せる色: 染めた薄い布・靴はその色、殻のある布は少し暗い同じ色（殻のセルの角の隙間から肌が見えない）。裂けた所は null（体の色）。</summary>
    public Vector4? Painted(int cell) => At(cell) is { } cloth ? new Vector4(cloth.Color.AsVector3() * (cloth.Shell ? 0.9f : 1f), 1f) : null;

    /// <summary>関節のつなぎを包む布の色（裂けていれば null）。</summary>
    public (Vector4 Color, bool Shell)? At(int cell) => cell >= 0 && cell < _color.Length && _color[cell].W > 0f && !_torn[cell]
        ? (new Vector4(Vector3.Lerp(new Vector3(_color[cell].X, _color[cell].Y, _color[cell].Z), FreshBlood, Math.Min(0.92f, _soak[cell])), 1f), !_painted[cell]) : null;

    /// <summary>布の殻を描く指示（殻が無ければ null）。先に <see cref="Update"/> を呼ぶ。</summary>
    public VoxelVolumeDraw? Draw(VoxelBody body) => _volume is null ? null
        : new VoxelVolumeDraw(_volume, Matrix4x4.CreateTranslation(new Vector3(-_pad)) * VoxelVolume.CellToWorld(body.Grid, body.GridToWorld()));

    private readonly List<Vector3> _tears = [];

    /// <summary>前に聞いてから新しく裂けた所（格子のローカル）。揺れる布・血の染みへ渡す。</summary>
    public IReadOnlyList<Vector3> TakeTears()
    {
        if (_tears.Count == 0)
        {
            return [];
        }

        var taken = _tears.ToArray();
        _tears.Clear();
        return taken;
    }

    private void Tear(VoxelGrid grid, int at)
    {
        if (_tears.Count < 24)
        {
            var (tx, ty, tz) = grid.Coordinates(at);
            _tears.Add(grid.CellCenter(tx, ty, tz)); // 大きく失ったときも、まわりの布が落ちるのに足りる数だけ
        }

        var (cx, cy, cz) = grid.Coordinates(at);
        var (nx, ny, nz) = grid.Dimensions;
        for (var z = Math.Max(0, cz - SoakReach); z <= Math.Min(nz - 1, cz + SoakReach); z++)
        {
            for (var y = Math.Max(0, cy - SoakReach); y <= Math.Min(ny - 1, cy + SoakReach); y++)
            {
                for (var x = Math.Max(0, cx - SoakReach); x <= Math.Min(nx - 1, cx + SoakReach); x++)
                {
                    var i = grid.Index(x, y, z);
                    if (_color[i].W == 0f)
                    {
                        continue;
                    }

                    var d = MathF.Sqrt(((x - cx) * (x - cx)) + ((y - cy) * (y - cy)) + ((z - cz) * (z - cz)));
                    if (d < TearReach * (0.4f + (0.6f * Noise(x, y, z))))
                    {
                        _torn[i] = true;
                    }

                    _soak[i] = MathF.Max(_soak[i], 1.15f * (1f - (d / (SoakReach * (0.55f + (0.45f * Noise(z, x, y)))))));
                }
            }
        }

        _torn[at] = true;
    }

    /// <summary>外側の空いたセルを 1 層ずつ布で埋める。つば（<paramref name="brim"/>）は前の縁から前へ伸ばす。</summary>
    private (int Texel, int Support)[] BuildShell(VoxelGrid grid, int brim)
    {
        var (nx, ny, nz) = grid.Dimensions;
        var support = new int[_size.X * _size.Y * _size.Z];
        Array.Fill(support, -1);
        int Texel(int x, int y, int z) => x + (_size.X * (y + (_size.Y * z)));
        bool Solid(int x, int y, int z) => x >= _pad && y >= _pad && z >= _pad && x < nx + _pad && y < ny + _pad && z < nz + _pad && grid.At(x - _pad, y - _pad, z - _pad) != 0;
        var front = new List<(int X, int Y, int Z, int Support)>();
        for (var i = 0; i < _color.Length; i++)
        {
            if (_color[i].W > 0f && !_painted[i] && !_torn[i])
            {
                var (x, y, z) = grid.Coordinates(i);
                front.Add((x + _pad, y + _pad, z + _pad, i));
            }
        }

        var shell = new List<(int, int)>();
        for (var layer = 0; layer < _thick; layer++)
        {
            var next = new List<(int X, int Y, int Z, int Support)>();
            foreach (var (x, y, z, from) in front)
            {
                foreach (var (dx, dy, dz) in Around)
                {
                    var (px, py, pz) = (x + dx, y + dy, z + dz);
                    if (px < 0 || py < 0 || pz < 0 || px >= _size.X || py >= _size.Y || pz >= _size.Z || Solid(px, py, pz) || support[Texel(px, py, pz)] >= 0)
                    {
                        continue;
                    }

                    support[Texel(px, py, pz)] = from;
                    shell.Add((Texel(px, py, pz), from));
                    next.Add((px, py, pz, from));
                }
            }

            front = next;
        }

        // 布は体の小さなくぼみをまたいで張る: 六方のうち四方以上が体か布で囲まれた空きを埋める（埋めないと、くぼみの陰が点々と穴に見える）。
        for (var pass = 0; pass < 2 && _thick > 0; pass++)
        {
            var filled = new List<(int Texel, int Support)>();
            for (var z = 1; z < _size.Z - 1; z++)
            {
                for (var y = 1; y < _size.Y - 1; y++)
                {
                    for (var x = 1; x < _size.X - 1; x++)
                    {
                        if (support[Texel(x, y, z)] >= 0 || Solid(x, y, z))
                        {
                            continue;
                        }

                        var (walls, from) = (0, -1);
                        for (var k = 0; k < 6; k++)
                        {
                            var (px, py, pz) = (x + Around[k].X, y + Around[k].Y, z + Around[k].Z);
                            var cloth = support[Texel(px, py, pz)];
                            from = Math.Max(from, cloth);
                            walls += cloth >= 0 || Solid(px, py, pz) ? 1 : 0;
                        }

                        if (walls >= 4 && from >= 0)
                        {
                            filled.Add((Texel(x, y, z), from));
                        }
                    }
                }
            }

            foreach (var cell in filled)
            {
                support[cell.Texel] = cell.Support;
                shell.Add(cell);
            }
        }

        if (brim > 0 && shell.Count > 0)
        {
            AddBrim(support, shell, brim);
        }

        return [.. shell];
    }

    private void AddBrim(int[] support, List<(int, int)> shell, int brim)
    {
        int Texel(int x, int y, int z) => x + (_size.X * (y + (_size.Y * z)));
        // 前の縁の高さ: 真ん中の列の、いちばん前の布のいちばん低い所。
        var middle = _size.X / 2;
        var (rimY, rimZ) = (-1, -1);
        for (var z = _size.Z - 1; z >= 0 && rimY < 0; z--)
        {
            for (var y = 0; y < _size.Y && rimY < 0; y++)
            {
                if (support[Texel(middle, y, z)] >= 0)
                {
                    (rimY, rimZ) = (y, z);
                }
            }
        }

        var half = 0.42f * (_size.X - (2 * _pad));
        for (var x = 0; x < _size.X; x++)
        {
            var side = MathF.Abs(x - middle) / half;
            if (side >= 1f)
            {
                continue;
            }

            var reach = rimZ + (int)(brim * MathF.Sqrt(1f - (side * side)));
            var from = support[Texel(middle, rimY, rimZ)];
            for (var z = rimZ - 6; z <= Math.Min(_size.Z - 1, reach); z++)
            {
                if (z >= 0 && support[Texel(x, rimY, z)] < 0)
                {
                    support[Texel(x, rimY, z)] = from;
                    shell.Add((Texel(x, rimY, z), from));
                }
            }
        }
    }

    private static readonly (int X, int Y, int Z)[] Around = [
        (1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1),
        (1, 1, 0), (1, -1, 0), (-1, 1, 0), (-1, -1, 0), (1, 0, 1), (1, 0, -1), (-1, 0, 1), (-1, 0, -1), (0, 1, 1), (0, 1, -1), (0, -1, 1), (0, -1, -1), // 辺でつながる角もふさぐ
        (1, 1, 1), (1, 1, -1), (1, -1, 1), (1, -1, -1), (-1, 1, 1), (-1, 1, -1), (-1, -1, 1), (-1, -1, -1), // 頂点でつながる角も（二方向に丸い腿で、点々と穴が空いて見えた）
    ];

    private static Vector3? HatColor(Hat hat, Vector3 n) => n.Y > hat.Back + ((hat.Front - hat.Back) * 0.5f * (n.Z + 1f)) ? Clothes.Rgb(hat.Color) : null;

    /// <summary>部位の箱の −1〜1 の場所 <paramref name="n"/> の布の色（覆わない所は null）。</summary>
    internal static Vector3? ColorAt(Costume costume, BodyPartKind kind, Vector3 n, int column, int row, bool distalHigh)
    {
        var clothes = costume.Clothes;
        if (costume.Tasuki is { } tasuki && kind == BodyPartKind.Chest && OnTasuki(n))
        {
            return Clothes.Rgb(tasuki);
        }

        var distal = distalHigh ? n.X : -n.X; // 腕の手の側が +1
        var down = -n.Y; // 脚の足の側が +1
        var (covered, along) = kind switch
        {
            BodyPartKind.Chest => (costume.Sleeve >= 0f && !(n.Y > 0.86f && MathF.Abs(n.X) < 0.4f), 0f),
            BodyPartKind.Abdomen => (costume.Sleeve >= 0f, 0f),
            BodyPartKind.UpperArm => (0.5f * (distal + 1f) < costume.Sleeve, distal),
            BodyPartKind.Forearm => (0.5f * (distal + 1f) < costume.Sleeve - 1f, distal),
            BodyPartKind.Pelvis => (true, 0f),
            BodyPartKind.Thigh => (0.5f * (down + 1f) < costume.Leg, down),
            BodyPartKind.Shin => (0.5f * (down + 1f) < MathF.Min(costume.Leg - 1f, 0.9f), down),
            _ => (false, 0f),
        };
        if (!covered)
        {
            return null;
        }

        if (costume.Bands is { } bands && kind switch
            {
                BodyPartKind.Chest => n.Y is > -0.25f and < 0.05f,
                BodyPartKind.Abdomen => n.Y is > -0.35f and < 0.35f,
                BodyPartKind.UpperArm or BodyPartKind.Forearm or BodyPartKind.Shin => along is > -0.12f and < 0.2f,
                _ => false,
            })
        {
            return Clothes.Rgb(bands);
        }

        return clothes.Pattern(kind, n, column, distalHigh) ?? (kind is BodyPartKind.Pelvis or BodyPartKind.Thigh or BodyPartKind.Shin ? Clothes.Rgb(clothes.Trousers) : clothes.TopColor);
    }

    /// <summary>たすきの帯の幅の半分（胸の箱の −1〜1。胸の幅の約 1/7 の帯）。</summary>
    private const float TasukiHalfWidth = 0.14f;

    /// <summary>
    /// 胸の箱の場所 <paramref name="n"/> がたすきの上か: 前は肩から脇の下へ外に下り、脇は横へ回り、背中では反対の肩へ上って真ん中で交わる。
    /// </summary>
    private static bool OnTasuki(Vector3 n)
    {
        const float shoulder = 0.5f;
        const float underArm = -0.45f;
        var down = Math.Clamp((1f - n.Y) / (1f - underArm), 0f, 1f); // 肩 0 → 脇の下 1
        if (n.Y < underArm - TasukiHalfWidth)
        {
            return false;
        }

        if (n.Z >= 0f)
        {
            return MathF.Abs(MathF.Abs(n.X) - float.Lerp(shoulder, 0.95f, down * down)) < TasukiHalfWidth;
        }

        // 背中: 左の肩 → 右の脇、右の肩 → 左の脇の 2 本。
        var across = float.Lerp(shoulder, -0.95f, down);
        return MathF.Abs(n.X - across) < TasukiHalfWidth || MathF.Abs(n.X + across) < TasukiHalfWidth;
    }

    /// <summary>布の目: セルごとのわずかな明るさの揺らぎと、縦のゆるいしわ。</summary>
    /// <summary>
    /// 布の色を、鉄に見えない範囲へ寄せる。セルは色だけを持ち、描画は青みの灰色（青 − 赤 が 0.03 より大きく、色の幅が 0.12 より小さい）を鉄として描く
    /// （<c>CinematicShaders.VoxelFragment</c>）ので、紺や濃い灰色のスーツが黒い金属になっていた。
    /// </summary>
    internal static Vector3 NotIron(Vector3 color)
    {
        const float mostBlue = 0.028f;
        const float vivid = 0.12f;
        var spread = MathF.Max(color.X, MathF.Max(color.Y, color.Z)) - MathF.Min(color.X, MathF.Min(color.Y, color.Z));
        return spread < vivid && color.Z - color.X > mostBlue ? color with { Z = color.X + mostBlue, Y = MathF.Min(color.Y, color.X + mostBlue) } : color;
    }

    private static Vector3 Weave(Vector3 color, int x, int y, int z)
    {
        var fold = MathF.Sin((0.9f * x) + (0.35f * y) + (0.7f * z)) * MathF.Sin((0.23f * y) - (0.4f * x));
        return Vector3.Clamp(color * (1f + (0.07f * (Noise(x, y, z) - 0.5f)) + (0.07f * fold)), Vector3.Zero, Vector3.One);
    }

    internal static float Noise(int x, int y, int z)
    {
        var h = unchecked((uint)((x * 73856093) ^ (y * 19349663) ^ (z * 83492791)));
        h ^= h >> 13;
        h *= 0x5bd1e995;
        h ^= h >> 15;
        return (h & 0xffff) / 65535f;
    }
}
