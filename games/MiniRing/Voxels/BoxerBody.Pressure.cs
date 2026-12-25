using System.Numerics;
using Aigis.Foundation.Voxels;
using MiniRing.Materials;

namespace MiniRing.Voxels;

/// <summary>
/// 体を外から押す 1 発（拳・肘・蹴り・床）: 部位 <paramref name="Body"/> の <paramref name="Point"/> を、向き <paramref name="Direction"/> へ、
/// 半径 <paramref name="Radius"/> [m] の面で、エネルギー <paramref name="Energy"/> [J] を渡して押す。
/// </summary>
public readonly record struct PressingBlow(int Body, Vector3 Point, Vector3 Direction, float Energy, float Radius);

/// <summary>
/// 1 発の圧力が体の中でしたこと: 押した力 [N]・へこみ [m]・神経のある所ごとの (圧力 ÷ 強さ)² の平均（神経が感じる伸びの元。順は <see cref="BoxerBody.TrunkOrgans"/>、最後がみぞおちの神経の束）。
/// </summary>
public readonly record struct PressureReport(float Force, float Dent, IReadOnlyList<float> Strain);

/// <summary>
/// 皮膚の上からの 1 発の圧力を、体の中のセルへ 1 回だけ伝える（2026-12-25、docs/VOXEL_DAMAGE.md「体の中へ届く圧力」）。
/// <para>
/// 力: 当たった面の下の材質の層を直列のばねと見て（層のたわみ = <see cref="VoxelMechanics.Give"/> × 圧力 ÷ <see cref="VoxelMechanics.Strength"/>）、
/// E = ½ F² C（C = 1 N あたりのたわみ）を F について解く。
/// 広がり: 深さ d・軸からの距離 r の圧力は、弾性体の表面を押したときの応力の式 3 F z³ ÷ (2π (r² + z²)^(5/2))（Boussinesq）。z = d + 半径 × √1.5 は、
/// 表面の真ん中がちょうど F ÷ (π 半径²) になる深さのずらし。どの深さでも面で足せば F になる（力は湧かない・消えない）。
/// 骨の層（肋骨）は、下の柔らかい層に載った板として、荷重を曲げの長さ (D ÷ k)^¼ だけ横へ広げる。
/// 腕の上から打たれたときは、腕と胴の間の隙間をへこみが埋めた分だけが胴へ届く。
/// </para>
/// 同じ圧力から 2 つの量が出る: セルに残る傷み（<see cref="VoxelGrid.Bruise"/>、休みの再生でしか戻らない）と、神経の反射（<see cref="Feel"/>、数秒で抜ける）。
/// 傷みは (圧力 ÷ 強さ)²（組織に貯まるひずみのエネルギーの割合）× 材料の値: 臓器は強さに達したセルが 1 発で潰れ、筋肉は皮膚と同じだけ粘る（<see cref="MaterialTable.DeepMuscleWear"/>）。
/// </summary>
public sealed partial class BoxerBody
{
    /// <summary>当たった点の手前から列をたどり始める距離・たどる深さ [m]。体の厚み（約 25 cm）より深い。</summary>
    private const float PressBefore = 0.1f, PressDeep = 0.35f;

    /// <summary>骨の板の下で、床のばねとして数える柔らかい層の厚み [m]（曲げの長さと同じくらいの深さ）。</summary>
    private const float PlateBed = 0.1f;

    /// <summary>面を代表する列の数の、1 辺（この数 × この数の格子のうち円の中のもの）。</summary>
    private const int PressColumns = 5;

    /// <summary>部位ごとの、押されて傷んだ組織の集計（傷んだことの無い部位には無い）。</summary>
    private readonly Dictionary<VoxelPart, BruisedTissue> _bruisedParts = new(ReferenceEqualityComparer.Instance);

    /// <summary>傷みの集計: 材質ごとの、生きているセルの HP の割合の和と、潰れたセル（HP 0）の数。セルの数か傷みが変わったら数え直す。</summary>
    private sealed class BruisedTissue(int materials)
    {
        public readonly float[] Vigor = new float[materials];
        public readonly int[] Crushed = new int[materials];
        public readonly int[] CountedAt = new int[materials];
        public bool Stale = true;

        public void Count(VoxelGrid grid)
        {
            Array.Clear(Vigor);
            Array.Clear(Crushed);
            for (var i = 0; i < grid.CellCount; i++)
            {
                if (grid.AtIndex(i) is not (var m and not 0))
                {
                    continue;
                }

                var left = MathF.Min(1f, grid.HealthAt(i) / MathF.Max(1e-6f, grid.Palette[m].Toughness));
                Vigor[m] += left;
                Crushed[m] += left <= 0f ? 1 : 0;
            }

            for (var m = 1; m < CountedAt.Length; m++)
            {
                CountedAt[m] = grid.Remaining((byte)m);
            }

            Stale = false;
        }
    }

    /// <summary>部位 <paramref name="part"/> の材質 <paramref name="material"/> の、残っているセルの HP の割合の和と、潰れたセルの数。</summary>
    private (float Vigor, int Crushed) TissueOf(VoxelPart part, byte material)
    {
        var grid = part.Body.Grid;
        if (!_bruisedParts.TryGetValue(part, out var bruised))
        {
            return (grid.Remaining(material), 0);
        }

        if (bruised.Stale || bruised.CountedAt[material] != grid.Remaining(material))
        {
            bruised.Count(grid);
        }

        return (bruised.Vigor[material], bruised.Crushed[material]);
    }

    /// <summary>
    /// 臓器の残った組織の張り（0..1）: 残っているセル（潰れた物を除く）の HP の割合の平均。打たれるたびに落ち、休みの再生でしか戻らない（遅い効き）。
    /// </summary>
    public float OrganVigor(byte organ)
    {
        var (vigor, alive) = (0f, 0);
        foreach (var part in _parts)
        {
            var (v, crushed) = TissueOf(part, organ);
            vigor += v;
            alive += part.Body.Grid.Remaining(organ) - crushed;
        }

        return alive <= 0 ? 0f : Math.Clamp(vigor / alive, 0f, 1f);
    }

    /// <summary>臓器の、押し潰されたセルの数（体の中に残っているが、もう働かない）。</summary>
    private int CrushedCells(byte organ)
    {
        if (_bruisedParts.Count == 0)
        {
            return 0;
        }

        var crushed = 0;
        foreach (var part in _parts)
        {
            crushed += TissueOf(part, organ).Crushed;
        }

        return crushed;
    }

    /// <summary>部位の、残っている筋肉の張り（0..1、押されて傷んだ分だけ下がる。削れた分は入らない）。知らない剛体なら 1。</summary>
    public float MuscleVigorOf(int bodyId) => _byBody.TryGetValue(bodyId, out var part) ? MuscleVigor(part) : 1f;

    /// <summary>部位の筋肉のセルの HP の割合の平均（0..1）。傷んでいなければ 1。</summary>
    private float MuscleVigor(VoxelPart part)
        => part.Body.Grid.Remaining(BoxerAnatomy.Muscle) is > 0 and var n && _bruisedParts.ContainsKey(part) ? TissueOf(part, BoxerAnatomy.Muscle).Vigor / n : 1f;

    /// <summary>神経のある所: 胴の臓器（<see cref="TrunkOrgans"/> の順）と、最後にみぞおちの神経の束（横隔膜を動かす）。</summary>
    private static readonly int SolarPlexus = TrunkOrgans.Count, NerveCount = TrunkOrgans.Count + 1;

    /// <summary>神経のある所ごとの、今の反射の強さ（0..1、一時的）: 伸ばされた神経のうち、まだ鎮まっていない割合。</summary>
    private readonly float[] _reflex = new float[NerveCount];

    /// <summary>
    /// 打たれた臓器の神経が反射を起こす（速い効き）: 組織が伸びきる強さに対する圧力の割合 <paramref name="threshold"/> で神経が鳴り、臓器の中で鳴った神経の割合 1 − exp(−伸びの 2 乗の平均 ÷
    /// <paramref name="threshold"/>²) が、まだ鳴っていない残りに足される（1 を越えない）。
    /// </summary>
    public void Feel(IReadOnlyList<float> strain, float threshold)
    {
        ArgumentNullException.ThrowIfNull(strain);
        var scale = 1f / MathF.Max(1e-6f, threshold * threshold);
        for (var k = 0; k < _reflex.Length; k++)
        {
            _reflex[k] += (1f - _reflex[k]) * (1f - MathF.Exp(-strain[k] * scale));
        }
    }

    /// <summary>
    /// 弾が通り道に残したエネルギーの、臓器の伸び（<see cref="PressureReport.Strain"/> と同じ量: ひずみのエネルギーの密度の、組織が壊れる密度に対する割合の平均）。芯から放射状に押すので、密度は距離の 4 乗で減る。
    /// w = E a ÷ (4π r⁴)、組織が壊れる密度 w₀ = ½ × 強さ × ひずみ、芯の半径 a はちょうど壊れる所（a³ = E ÷ (4π w₀)）。千切れた分は弾の穴と空洞が別に削るので、ここでは傷みを書かない。
    /// </summary>
    public float[] BurstStrain(IReadOnlyList<(Vector3 Point, float Energy)> deposits, Func<int, bool> attached)
    {
        ArgumentNullException.ThrowIfNull(deposits);
        ArgumentNullException.ThrowIfNull(attached);
        var strain = new float[NerveCount];
        var cells = new int[NerveCount];
        var energy = deposits.Sum(d => d.Energy);
        if (energy <= 0f)
        {
            return strain;
        }

        foreach (var part in _parts)
        {
            if (!IsTrunk(part.Kind) || !attached(part.Body.BodyId))
            {
                continue;
            }

            var grid = part.Body.Grid;
            var toLocal = Matrix4x4.Invert(part.Body.GridToWorld(), out var inverse) ? inverse : default;
            var points = deposits.Select(d => (At: Vector3.Transform(d.Point, toLocal), Share: d.Energy / energy)).ToArray();
            for (var i = 0; i < grid.CellCount; i++)
            {
                var m = grid.AtIndex(i);
                if (m == 0)
                {
                    continue;
                }

                var (x, y, z) = grid.Coordinates(i);
                var center = grid.CellCenter(x, y, z);
                var organ = OrganSlot(m);
                var plexus = part.Kind == BodyPartKind.Chest && BoxerAnatomy.IsSolarPlexus(center / grid.HalfExtents);
                if (organ < 0 && !plexus)
                {
                    continue;
                }

                var falloff = 0f; // Σ 割合 ÷ r⁴
                foreach (var (at, share) in points)
                {
                    var square = MathF.Max(1e-6f, Vector3.DistanceSquared(at, center));
                    falloff += share / (square * square);
                }

                void Add(int nerve, byte material)
                {
                    var mechanics = grid.Palette[material].MechanicsOrDefault;
                    var core = MathF.Cbrt(energy / (2f * MathF.PI * mechanics.Strength * mechanics.Give / grid.CellSize.X));
                    strain[nerve] += MathF.Min(1f, core * core * core * core * falloff);
                    cells[nerve]++;
                }

                if (organ >= 0)
                {
                    Add(organ, m);
                }

                if (plexus)
                {
                    Add(SolarPlexus, BoxerAnatomy.Gut);
                }
            }
        }

        for (var k = 0; k < strain.Length; k++)
        {
            strain[k] = cells[k] == 0 ? 0f : strain[k] / cells[k];
        }

        return strain;
    }

    /// <summary>腹の神経の反射の強さ（0..1）: 肝臓と腸の大きい方。体を丸める反射（<see cref="Fighter"/>）が使う。</summary>
    public float BellyReflex => MathF.Max(_reflex[OrganSlot(BoxerAnatomy.Liver)], _reflex[OrganSlot(BoxerAnatomy.Gut)]);

    /// <summary>横隔膜の痙攣の強さ（0..1）。</summary>
    public float DiaphragmSpasm => _reflex[SolarPlexus];

    /// <summary>
    /// 反射が残した臓器の働き（0..1）: 肝臓・腸は神経が張りを抜く分。肺は横隔膜が動く幅の分で、1 息のうち気道に残って肺胞へ届かない分（死腔 <see cref="DeadSpace"/>）は、
    /// 浅い息でも減らないので、動く幅がそこまで落ちれば空気は届かない。心臓は無い。
    /// </summary>
    private float ReflexShare(byte organ)
        => organ == BoxerAnatomy.Lung ? MathF.Max(0f, 1f - _reflex[SolarPlexus] - DeadSpace) / (1f - DeadSpace)
            : organ == BoxerAnatomy.Liver || organ == BoxerAnatomy.Gut ? 1f - _reflex[OrganSlot(organ)]
            : 1f;

    /// <summary>1 息の量のうち、気道に残って肺胞へ届かない割合（生理学の死腔 ÷ 1 回換気量 ≈ 0.3）。</summary>
    private const float DeadSpace = 0.3f;

    /// <summary>1 発の圧力を体の中へ伝え、セルを傷め、臓器の伸びを返す。当たった部位に物質が無ければ null。</summary>
    /// <param name="blow">押した所・向き・エネルギー・面の半径。</param>
    /// <param name="attached">体に付いている剛体か（切れた・落ちた部位へは伝わらない）。</param>
    /// <param name="wear">傷みを残すか（false = 測るだけ）。</param>
    public PressureReport? Press(in PressingBlow blow, Func<int, bool> attached, bool wear = true)
    {
        ArgumentNullException.ThrowIfNull(attached);
        if (!_byBody.TryGetValue(blow.Body, out var struck) || !(blow.Energy > 0f) || !(blow.Radius > 0f) || !(blow.Direction.LengthSquared() > 1e-12f))
        {
            return null;
        }

        var along = Vector3.Normalize(blow.Direction);
        var near = new List<PressedPart>();
        foreach (var part in _parts)
        {
            if (part == struck || attached(part.Body.BodyId))
            {
                var toWorld = part.Body.GridToWorld();
                var off = toWorld.Translation - blow.Point;
                var side = (off - (along * Vector3.Dot(off, along))).Length();
                if (part == struck || side <= blow.Radius + part.Body.Grid.HalfExtents.Length())
                {
                    near.Add(new PressedPart(part, toWorld, Matrix4x4.Invert(toWorld, out var inverse) ? inverse : default));
                }
            }
        }

        if (Sound(blow, along, struck, near) is not { } column)
        {
            return null;
        }

        var force = MathF.Sqrt(2f * blow.Energy / column.Compliance);
        var dent = force * column.Compliance;
        var behind = column.Gap <= 0f ? 1f : MathF.Max(0f, 1f - (column.Gap / dent)); // 隙間を埋めるまでは、その先へ力が掛からない
        var strain = new float[NerveCount];
        var cells = new int[NerveCount];
        foreach (var pressed in near)
        {
            // 列が通った部位と、列が胴へ届いたなら胴の部位の全部（胸・腹・腰は 1 つながりの体）。
            if (!column.Reached.Contains(pressed.Part) && !(IsTrunk(pressed.Part.Kind) && column.Reached.Any(p => IsTrunk(p.Kind))))
            {
                continue;
            }

            var across = column.Gap > 0f && pressed.Part != struck;
            PressCells(pressed, blow, along, column, across ? force * behind : force, across ? column.Gap : 0f, strain, cells, wear);
        }

        for (var o = 0; o < strain.Length; o++)
        {
            strain[o] = cells[o] == 0 ? 0f : strain[o] / cells[o];
        }

        return new PressureReport(force, dent, strain);
    }

    /// <summary>傷みの集計へ「数え直し」の印を付ける（再生がセルの HP を戻したとき）。</summary>
    private void RecountBruises(VoxelPart part)
    {
        if (_bruisedParts.TryGetValue(part, out var bruised))
        {
            bruised.Stale = true;
        }
    }

    private static bool IsTrunk(BodyPartKind kind) => kind is BodyPartKind.Chest or BodyPartKind.Abdomen or BodyPartKind.Pelvis;

    private readonly record struct PressedPart(VoxelPart Part, Matrix4x4 ToWorld, Matrix4x4 ToLocal);

    /// <summary>
    /// 当たった面の下の列の平均: 1 N あたりのたわみ [m/N]・面の位置（当たった点から向きに沿って [m]）・骨の板までの深さと、板が荷重を広げる長さ [m]・
    /// 部位の間の隙間 [m]・列が通った部位。
    /// </summary>
    private readonly record struct PressedColumn(float Compliance, float Face, float Plate, float Spread, float Gap, HashSet<VoxelPart> Reached);

    /// <summary>圧力の式の、表面の真ん中が F ÷ (π 半径²) になる深さのずらし（半径に対する比 √1.5）。</summary>
    private static readonly float SurfaceShift = MathF.Sqrt(1.5f);

    /// <summary>力 1 N が、荷重の広がりの深さ <paramref name="z"/>・軸からの距離 <paramref name="side"/> に作る圧力 [1/m²]（弾性体の表面を押す点の荷重の応力）。</summary>
    internal static float PressurePerNewton(float z, float side)
    {
        var s = (side * side) + (z * z);
        return 3f * z * z * z / (2f * MathF.PI * s * s * MathF.Sqrt(s));
    }

    private static PressedColumn? Sound(in PressingBlow blow, Vector3 along, VoxelPart struck, List<PressedPart> near)
    {
        var u = Vector3.Normalize(Vector3.Cross(along, MathF.Abs(along.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX));
        var w = Vector3.Cross(along, u);
        var cell = struck.Body.Grid.CellSize.X;
        var step = 0.5f * cell;
        var spacing = 2f * blow.Radius / PressColumns;
        var steps = (int)MathF.Ceiling((PressBefore + PressDeep) / step);
        var reached = new HashSet<VoxelPart>(ReferenceEqualityComparer.Instance);
        var rays = new (Vector3 From, Vector3 Step)[near.Count];
        var columns = new List<List<(byte Material, VoxelMechanics Mechanics)>>();
        var (face, gap) = (0f, 0f);
        for (var a = 0; a < PressColumns; a++)
        {
            for (var b = 0; b < PressColumns; b++)
            {
                var (x, y) = ((a + 0.5f) * spacing - blow.Radius, (b + 0.5f) * spacing - blow.Radius);
                if ((x * x) + (y * y) > blow.Radius * blow.Radius)
                {
                    continue;
                }

                var from = blow.Point + (u * x) + (w * y) - (along * PressBefore);
                for (var n = 0; n < near.Count; n++)
                {
                    rays[n] = (Vector3.Transform(from, near[n].ToLocal), Vector3.TransformNormal(along * step, near[n].ToLocal));
                }

                var filled = new List<(byte, VoxelMechanics)>(steps);
                var (front, empty, open) = (-1f, 0, 0);
                VoxelPart? last = null;
                for (var k = 0; k < steps; k++)
                {
                    var (part, material) = MaterialAt(near, rays, k, front < 0f ? struck : null);
                    if (material == 0)
                    {
                        empty += front >= 0f ? 1 : 0;
                        continue;
                    }

                    front = front < 0f ? k * step : front;
                    open += last is null || part == last || (IsTrunk(part!.Kind) && IsTrunk(last.Kind)) ? 0 : empty; // 部位の中の空洞（前の傷）と、胴の箱の継ぎ目は隙間に数えない
                    (empty, last) = (0, part);
                    reached.Add(part!);
                    filled.Add((material, part!.Body.Grid.Palette[material].MechanicsOrDefault));
                }

                if (front >= 0f)
                {
                    columns.Add(filled);
                    face += front - PressBefore;
                    gap += open * step;
                }
            }
        }

        if (columns.Count == 0)
        {
            return null;
        }

        // 骨の板: 最初の骨の層の深さ・厚みの平均と、下の柔らかい層のばね。骨に当たる列の割合だけ板が通る（肋骨の間は肉）。
        var (plate, bend, bed, boned) = (0f, 0f, 0f, 0);
        foreach (var filled in columns)
        {
            var first = filled.FindIndex(l => l.Material == BoxerAnatomy.Bone);
            if (first < 0)
            {
                continue;
            }

            var end = first;
            while (end < filled.Count && filled[end].Material == BoxerAnatomy.Bone)
            {
                end++;
            }

            var soft = 0f;
            for (var k = end; k < Math.Min(filled.Count, end + (int)(PlateBed / step)); k++)
            {
                soft += filled[k].Material == BoxerAnatomy.Bone ? 0f : filled[k].Mechanics.Give * 0.5f / filled[k].Mechanics.Strength;
            }

            var thick = (end - first) * step;
            boned++;
            plate += first * step;
            bend += (filled[first].Mechanics.Stiffness ?? 0f) * thick * thick * thick / 12f;
            bed += soft;
        }

        var spread = bed > 0f ? MathF.Pow(MaterialTable.RibBending * bend / columns.Count * (bed / boned), 0.25f) : 0f;
        var plateDepth = boned > 0 ? plate / boned : float.MaxValue;

        // 列の層を直列のばねとして足す（軸の上の圧力で）。
        var compliance = 0f;
        foreach (var filled in columns)
        {
            for (var k = 0; k < filled.Count; k++)
            {
                var d = (k + 0.5f) * step;
                compliance += filled[k].Mechanics.Give * 0.5f / filled[k].Mechanics.Strength * PressurePerNewton(d + ((blow.Radius + (d > plateDepth ? spread : 0f)) * SurfaceShift), 0f);
            }
        }

        compliance /= columns.Count;
        return compliance > 0f ? new PressedColumn(compliance, face / columns.Count, plateDepth, spread, gap / columns.Count, reached) : null;
    }

    /// <summary>列の <paramref name="k"/> 番目の点にある材質と部位（<paramref name="rays"/> は部位ごとの格子の座標での列）。</summary>
    private static (VoxelPart? Part, byte Material) MaterialAt(List<PressedPart> near, (Vector3 From, Vector3 Step)[] rays, int k, VoxelPart? only)
    {
        for (var n = 0; n < near.Count; n++)
        {
            var part = near[n].Part;
            if (only is not null && part != only && !(IsTrunk(part.Kind) && IsTrunk(only.Kind)))
            {
                continue;
            }

            var grid = part.Body.Grid;
            var cell = grid.CellAt(rays[n].From + (rays[n].Step * k));
            if (cell >= 0 && grid.AtIndex(cell) is var m and not 0)
            {
                return (part, m);
            }
        }

        return (null, 0);
    }

    private void PressCells(in PressedPart pressed, in PressingBlow blow, Vector3 along, in PressedColumn column, float force, float gap, float[] strain, int[] cells, bool wear)
    {
        var grid = pressed.Part.Body.Grid;
        var changed = false;
        // 格子の座標のまま数える（当たった点と向きを部位の座標へ直す）。
        var point = Vector3.Transform(blow.Point, pressed.ToLocal);
        var axis = Vector3.TransformNormal(along, pressed.ToLocal);
        Span<float> perStrength = stackalloc float[grid.Palette.Count];
        for (var m = 1; m < perStrength.Length; m++)
        {
            perStrength[m] = m == BoxerAnatomy.Muscle || OrganSlot((byte)m) >= 0 ? force / grid.Palette[(byte)m].MechanicsOrDefault.Strength : 0f;
        }

        var chest = pressed.Part.Kind == BodyPartKind.Chest;
        var perPlexus = force / grid.Palette[BoxerAnatomy.Gut].MechanicsOrDefault.Strength; // 神経の束は腹の臓器と同じ柔らかい組織に包まれている

        var (nx, ny, nz) = grid.Dimensions;
        var i = 0;
        for (var z = 0; z < nz; z++)
        {
            for (var y = 0; y < ny; y++)
            {
                for (var x = 0; x < nx; x++, i++)
                {
                    var m = grid.AtIndex(i);
                    if (m == 0 || perStrength[m] == 0f)
                    {
                        continue;
                    }

                    var at = grid.CellCenter(x, y, z) - point;
                    var ahead = Vector3.Dot(at, axis);
                    var depth = MathF.Max(0f, ahead - column.Face - gap);
                    var pressure = PressurePerNewton(depth + ((blow.Radius + (depth > column.Plate ? column.Spread : 0f)) * SurfaceShift), (at - (axis * ahead)).Length());
                    var square = perStrength[m] * perStrength[m] * pressure * pressure;
                    if (chest && BoxerAnatomy.IsSolarPlexus(grid.CellCenter(x, y, z) / grid.HalfExtents))
                    {
                        strain[SolarPlexus] += perPlexus * perPlexus * pressure * pressure;
                        cells[SolarPlexus]++;
                    }

                    if (OrganSlot(m) is >= 0 and var organ)
                    {
                        strain[organ] += square;
                        cells[organ]++;
                    }

                    var share = square * (m == BoxerAnatomy.Muscle ? MaterialTable.DeepMuscleWear : MaterialTable.DeepOrganWear);
                    if (wear && share > LeastBruise)
                    {
                        grid.Bruise(i, share);
                        changed = true;
                    }
                }
            }
        }

        if (changed)
        {
            if (!_bruisedParts.TryGetValue(pressed.Part, out var bruised))
            {
                _bruisedParts[pressed.Part] = bruised = new BruisedTissue(grid.Palette.Count);
            }

            bruised.Stale = true;
        }
    }

    /// <summary>これより小さい傷み（1 発あたりの HP の割合）はセルに書かない（計算の手間だけの切り捨て: 1 万発でも 1 割に届かない）。</summary>
    private const float LeastBruise = 1e-5f;

    private static int OrganSlot(byte material)
    {
        for (var o = 0; o < TrunkOrgans.Count; o++)
        {
            if (TrunkOrgans[o] == material)
            {
                return o;
            }
        }

        return -1;
    }
}
