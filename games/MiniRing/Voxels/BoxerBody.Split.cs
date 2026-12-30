using System.Numerics;
using Aigis.Foundation.Voxels;
using Aigis.Physics.Voxels;

namespace MiniRing.Voxels;

/// <summary>
/// 見えているボクセルのつながりで体を分ける（docs/VOXEL_DAMAGE.md「つながりで分かれる体」）: 1 つの部位の格子の中で物質がつながっていない
/// （面で接するセルの連結成分が 2 つ以上）なら、それぞれ別の剛体。2 つの部位の間は、作ったときに関節で接していたセルの組が 1 つも残って
/// いなければ、関節でつながっていない。どちらも部位の種類では分けない（腕・脚の骨の断ち・折れ <see cref="BreakIfSevered"/> は同じ体を
/// 先に梁として分ける道で、そちらで分かれなかった残りをここが見る）。
/// </summary>
public sealed partial class BoxerBody
{
    private readonly float _contactSlack;
    private readonly int _looseCellLimit;

    /// <summary>つながりで分かれた破片（骨の断ちで落ちた破片と違い、元の部位の治りを止めない: <see cref="Regrow"/>）。</summary>
    private readonly HashSet<VoxelPart> _splitPieces = new(ReferenceEqualityComparer.Instance);

    /// <summary>作ったときに関節で接していた親と子のセルの組（<see cref="JointHeld"/>）。キーは (親の剛体, 子の剛体)。</summary>
    private readonly Dictionary<(int Parent, int Child), ContactPair[]> _jointContacts = [];

    /// <summary>関節で接していた 2 つのセル: どの格子（層）の、どのセルか。</summary>
    private readonly record struct ContactPair(VoxelBody ParentLayer, int ParentCell, VoxelBody ChildLayer, int ChildCell)
    {
        public bool Held => ParentLayer.Grid.MaterialAt(ParentCell) != 0 && ChildLayer.Grid.MaterialAt(ChildCell) != 0;
    }

    /// <summary>
    /// 関節（親 <paramref name="parent"/>・子 <paramref name="child"/>、関節の中心は親の剛体の座標で <paramref name="anchorOnParent"/>）で、
    /// 作ったときに接していた親と子のセルの組を拾う。関節の中心から、細い方の部位の断面の幅（<see cref="JointBridge.SizeFor"/> と同じ幅）以内の
    /// 子のセルだけを見る（腕が胴の脇に沿って触れている所は、関節のつなぎではない）。顔の層のように同じ剛体に重ねた層も、その部位の物質として数える。
    /// </summary>
    private void AddJointContact(VoxelPart parent, VoxelPart child, Vector3 anchorOnParent)
    {
        var parentLayers = LayersOf(parent);
        var childLayers = LayersOf(child);
        var anchor = Vector3.Transform(anchorOnParent - parent.Body.GridCenterLocal, parent.Body.GridToWorld());
        var reach = MathF.Min(CrossWidth(parent.Body.Grid), CrossWidth(child.Body.Grid));
        var pairs = new List<ContactPair>();
        foreach (var childLayer in childLayers)
        {
            var cg = childLayer.Body.Grid;
            var cCell = MaxCell(cg);
            var toWorld = childLayer.Body.GridToWorld();
            var parentFrames = parentLayers.Select(p =>
            {
                Matrix4x4.Invert(p.Body.GridToWorld(), out var inverse);
                return (Layer: p, ToWorld: p.Body.GridToWorld(), ToLocal: inverse);
            }).ToArray();
            for (var i = 0; i < cg.CellCount; i++)
            {
                if (cg.MaterialAt(i) == 0)
                {
                    continue;
                }

                var (x, y, z) = cg.Coordinates(i);
                var at = Vector3.Transform(cg.CellCenter(x, y, z), toWorld);
                if (Vector3.Distance(at, anchor) > reach)
                {
                    continue;
                }

                foreach (var (layer, parentToWorld, toLocal) in parentFrames)
                {
                    var pg = layer.Body.Grid;
                    var pCell = MaxCell(pg);
                    var touch = (0.5f * (pCell + cCell)) + (_contactSlack * MathF.Max(pCell, cCell));
                    var local = Vector3.Transform(at, toLocal);
                    var span = (int)MathF.Ceiling(touch / MathF.Min(pg.CellSize.X, MathF.Min(pg.CellSize.Y, pg.CellSize.Z)));
                    var c = (local + pg.HalfExtents) / pg.CellSize;
                    var (cx, cy, cz) = ((int)MathF.Floor(c.X), (int)MathF.Floor(c.Y), (int)MathF.Floor(c.Z));
                    var (nx, ny, nz) = pg.Dimensions;
                    for (var dz = -span; dz <= span; dz++)
                    {
                        for (var dy = -span; dy <= span; dy++)
                        {
                            for (var dx = -span; dx <= span; dx++)
                            {
                                var (px, py, pz) = (cx + dx, cy + dy, cz + dz);
                                if (px < 0 || py < 0 || pz < 0 || px >= nx || py >= ny || pz >= nz)
                                {
                                    continue;
                                }

                                var j = pg.Index(px, py, pz);
                                if (pg.MaterialAt(j) != 0 && Vector3.Distance(Vector3.Transform(pg.CellCenter(px, py, pz), parentToWorld), at) <= touch)
                                {
                                    pairs.Add(new ContactPair(layer.Body, j, childLayer.Body, i));
                                }
                            }
                        }
                    }
                }
            }
        }

        var key = (parent.Body.BodyId, child.Body.BodyId);
        _jointContacts[key] = [.. pairs];
        if (HoldsByFlesh(key.Item1, child))
        {
            foreach (var pair in pairs)
            {
                LayCapsule(pair.ParentLayer, pair.ParentCell);
                LayCapsule(pair.ChildLayer, pair.ChildCell);
            }
        }

        // 作ったときの保持力（傷む前）。遠い側の関節を受ける部位の子（肘・膝・足首）と、肩。
        _holdCache.Remove(key);
        if (HoldsByFlesh(key.Item1, child))
        {
            _holdFull[key] = JointHold(key.Item1, key.Item2);
            _holdParent[key.Item2] = key.Item1;
        }
    }

    /// <summary>保持力を数える関節か（遠い側の関節 = 肘・膝・足首と、肩）。</summary>
    private bool HoldsByFlesh(int parent, VoxelPart child) => _holdsFarEnd.Contains(parent) || child.Kind == BodyPartKind.UpperArm;

    /// <summary>
    /// 関節の面のセルが皮膚なら、皮膚と関節包・靭帯の材質（<see cref="BoxerAnatomy.JointSkin"/>）にする。骨と骨をつなぐ膜は、面では皮膚のすぐ下にあり、
    /// 皮膚の 1 セルの厚みに入る（肘の面は皮膚のセルが骨に直に乗っていて、別のセルを置く隙間が無い）。傷み・染みはそのまま。生え直すときも同じ材質に戻る。
    /// </summary>
    private void LayCapsule(VoxelBody layer, int cell)
    {
        var state = layer.Grid.CellState(cell);
        if (state.Material != BoxerAnatomy.Skin)
        {
            return;
        }

        layer.Grid.SetCellState(cell, state with { Material = BoxerAnatomy.JointSkin });
        foreach (var (part, original) in _originals)
        {
            if (part.Body == layer && original.Materials[cell] == BoxerAnatomy.Skin)
            {
                original.Materials[cell] = BoxerAnatomy.JointSkin;
            }
        }
    }

    private readonly Dictionary<(int Parent, int Child), float> _holdFull = [];
    private readonly Dictionary<int, int> _holdParent = [];
    private readonly Dictionary<(int Parent, int Child), (long Stamp, float Hold, float Section)> _holdCache = [];

    /// <summary>部位 <paramref name="bodyId"/> が、遠い側の関節（肘・膝・足首）を受けているか。</summary>
    public bool HoldsFarEnd(int bodyId) => _holdsFarEnd.Contains(bodyId);

    /// <summary>
    /// 肉の保持力で引きちぎれる関節か（今は腕の関節 = 肩と肘だけ）。膝・足首は、蹴りの振りが関節に掛ける引き（すね＋足 4 kg が先端 15 m/s で振れて 2 kN 超）が、
    /// 材質の強さ（圧縮の降伏）から出した保持力（約 700 N）を越えて、健康な脚が蹴りで外れた（回し蹴りの試験）。脚の関節の引張の値が材質に無い間は、脚は骨の断ちでだけ外れる（docs/DEBT.md「関節の保持力」）。
    /// </summary>
    public bool TearsByFlesh(int parent, int child) => _byBody.TryGetValue(parent, out var p) && _byBody.TryGetValue(child, out var c)
        && (c.Kind == BodyPartKind.UpperArm || (p.Kind == BodyPartKind.UpperArm && _holdsFarEnd.Contains(parent)));

    /// <summary>
    /// 関節（肩・肘・膝・足首）の今の保持力 [N]（<see cref="JointHold"/>。両側の格子が削れも擦り減りもしない間は前の値を返す: 毎歩の確認が割り当てを起こさない）。
    /// 知らない関節・作ったときに肉の組が無かった関節（保持力を数えられない）は <see cref="float.PositiveInfinity"/>（ちぎれない）。
    /// </summary>
    public float JointHoldNow(int parent, int child) => HoldNow(parent, child).Hold * _holdScale.GetValueOrDefault(child, 1f);

    private readonly Dictionary<int, float> _holdScale = [];

    /// <summary>
    /// 腕の関節の保持力を、同じ体を細かいセルで表した <paramref name="fine"/> の同じ関節に合わせる。
    /// 関節の面に触れるセルは粗いほど数え落とし（1 辺 2 倍で肩の組が 60 → 5〜10、保持力が 3190 → 740〜1110 N）、その分だけ同じ転び方で腕が落ちた。
    /// 傷んで減る割合は、今まで通りこの体のセルの残りから。
    /// </summary>
    internal void HoldJointsLike(BoxerBody fine)
    {
        ArgumentNullException.ThrowIfNull(fine);
        foreach (var ((parent, child), own) in _holdFull)
        {
            if (own <= 0f || !TearsByFlesh(parent, child))
            {
                continue;
            }

            var (p, c) = (_byBody[parent].Kind, _byBody[child].Kind);
            var same = fine._holdFull.Where(f => f.Value > 0f && fine._byBody.TryGetValue(f.Key.Parent, out var fp) && fine._byBody.TryGetValue(f.Key.Child, out var fc) && fp.Kind == p && fc.Kind == c)
                .Select(f => f.Value).ToList(); // 左右の平均（左右は鏡で、同じ値）
            if (same.Count > 0)
            {
                _holdScale[child] = same.Average() / own;
            }
        }
    }

    /// <summary><see cref="JointHoldNow"/> と、セルの擦り減りを数えない（残ったセルの断面だけの）保持力。</summary>
    private (float Hold, float Section) HoldNow(int parent, int child)
    {
        var key = (parent, child);
        if (!_holdFull.TryGetValue(key, out var full) || full <= 0f || !_byBody.TryGetValue(parent, out var p) || !_byBody.TryGetValue(child, out var c))
        {
            return (float.PositiveInfinity, float.PositiveInfinity);
        }

        // 形だけでなく、セルが削れかけた（丈夫さが減った）ときも数え直す。
        long stamp = p.Body.Grid.Version;
        stamp = (stamp << 32) + c.Body.Grid.Version;
        if (_holdCache.TryGetValue(key, out var cached) && cached.Stamp == stamp)
        {
            return (cached.Hold, cached.Section);
        }

        var now = HoldOf(parent, child);
        _holdCache[key] = (stamp, now.Hold, now.Section);
        return now;
    }

    /// <summary>
    /// 部位 <paramref name="child"/>（上腕・前腕・すね・足）を親の側の関節で受ける肉の、残りの割合（残ったセルの保持力 ÷ 作ったときの保持力、0..1）。
    /// 削れかけたセルも 1 セルに数える: 打たれて擦り減った皮膚は裂けやすくはなるが、筋の力は落ちない（数えると、グローブの試合で受けるダメージが 7 % 増えた）。
    /// 先の部位の筋を動かす神経と血は手前の関節も通るので、手前の関節の残りを掛ける（肩がほぼ断たれた腕は、肘が無傷でも前腕に力が入らない。
    /// 脊髄の働きを上から下へ掛けるのと同じ形: <see cref="Fighter.Strength"/>）。
    /// 受ける関節の無い部位は 1。傷んだつなぎの先の腕・脚は、見えている断面の分だけ力が落ちる（<see cref="Fighter.Strength"/>）。
    /// </summary>
    public float JointHoldRatio(int child)
    {
        if (!_holdParent.TryGetValue(child, out var parent) || !_holdFull.TryGetValue((parent, child), out var full) || full <= 0f)
        {
            return 1f;
        }

        var now = HoldNow(parent, child).Section;
        return (float.IsPositiveInfinity(now) ? 1f : Math.Clamp(now / full, 0f, 1f)) * JointHoldRatio(parent);
    }


    /// <summary>
    /// 関節（親 <paramref name="parent"/>・子 <paramref name="child"/>）を作り直した（生え直した芽をつないだ: <see cref="Fighter.Rebud"/>）: 接しているセルの組を、
    /// いまの両側の格子から拾い直す（作ったときの組は、移って空になった古いセルを指している）。
    /// </summary>
    internal void RebuildJointContact(int parent, int child, Vector3 anchorOnParent)
    {
        if (_byBody.TryGetValue(parent, out var p) && _byBody.TryGetValue(child, out var c))
        {
            AddJointContact(p, c, anchorOnParent);
        }
    }

    private static float MaxCell(VoxelGrid grid) => MathF.Max(grid.CellSize.X, MathF.Max(grid.CellSize.Y, grid.CellSize.Z));

    /// <summary>部位の格子の断面の幅 [m]（箱の体積 ÷ いちばん長い辺 の平方根。<see cref="JointBridge.SizeFor"/> と同じ）。</summary>
    private static float CrossWidth(VoxelGrid grid)
    {
        var h = grid.HalfExtents;
        return 2f * MathF.Sqrt(h.X * h.Y * h.Z / MathF.Max(h.X, MathF.Max(h.Y, h.Z)));
    }

    /// <summary>
    /// 親の部位 <paramref name="parent"/> と子の部位 <paramref name="child"/> が、関節でまだ物質によってつながっているか: 作ったときに接していた
    /// セルの組のうち、両方が残っている組が 1 つでもあれば true。刃が関節の面をまるごと断ち切った（どの組も片方が無い）なら false。
    /// 知らない関節・作ったときに接するセルが無かった関節は true（物質のつながりを数えられない関節は、ここでは分けない）。
    /// </summary>
    public bool JointHeld(int parent, int child)
    {
        if (!_jointContacts.TryGetValue((parent, child), out var pairs) || pairs.Length == 0)
        {
            return true;
        }

        foreach (var pair in pairs)
        {
            if (pair.Held)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>計測用（結果には響かない）: <see cref="JointHeld"/> の組の数と、残っている組・親の側のセルが無い組・子の側のセルが無い組・残っている組の子の側のセルの材質と丈夫さの残り・番号。</summary>
    internal (int Total, int Held, int ParentGone, int ChildGone, (byte Material, float Health)[] Holding, int[] Cells) JointPairs(int parent, int child) =>
        _jointContacts.TryGetValue((parent, child), out var pairs)
            ? (pairs.Length, pairs.Count(p => p.Held), pairs.Count(p => p.ParentLayer.Grid.MaterialAt(p.ParentCell) == 0), pairs.Count(p => p.ChildLayer.Grid.MaterialAt(p.ChildCell) == 0),
                [.. pairs.Where(p => p.Held).Select(p => (p.ChildLayer, p.ChildCell)).Distinct().Select(c => (c.ChildLayer.Grid.MaterialAt(c.ChildCell), c.ChildLayer.Grid.HealthAt(c.ChildCell)))],
                [.. pairs.Where(p => p.Held).Select(p => p.ChildCell).Distinct()])
            : (0, 0, 0, 0, [], []);

    /// <summary>
    /// 関節（親 <paramref name="parent"/>・子 <paramref name="child"/>）を、組織がちぎれずに耐える力 [N]（保持力）: 作ったときに関節で接していた
    /// セルの組のうち、両方が残っている**肉**（皮膚・筋肉・靭帯。骨の端どうしは関節をつなぐ物ではない）のセルが、関節をまたいで持つ断面の
    /// 強さの和。親の側と子の側を別々に数え（それぞれ、残った相手が 1 つでもあるセルだけ。1 つの先端のセルが多くの組に入っていても、その
    /// 1 セル分しか数えない）、弱い方を採る（直列: つなぎは細い側で切れる）。セルの断面積は体積の 2/3 乗（立方のセルの面積）。強さは
    /// 材質が引っぱられてちぎれる応力（<c>Rupture</c>。持たない材質は <c>Strength</c>）に、セルの丈夫さの残りの割合を掛ける。知らない関節・組の無い関節は 0。
    /// </summary>
    public float JointHold(int parent, int child) => HoldOf(parent, child).Hold;

    /// <summary><see cref="JointHold"/> と、セルの擦り減りを数えない保持力。</summary>
    private (float Hold, float Section) HoldOf(int parent, int child)
    {
        if (!_jointContacts.TryGetValue((parent, child), out var pairs) || pairs.Length == 0)
        {
            return (0f, 0f);
        }

        var parentCells = new Dictionary<(VoxelBody, int), (float Hold, float Section)>();
        var childCells = new Dictionary<(VoxelBody, int), (float Hold, float Section)>();
        foreach (var pair in pairs)
        {
            if (!pair.Held || !IsFlesh(pair.ParentLayer, pair.ParentCell) || !IsFlesh(pair.ChildLayer, pair.ChildCell))
            {
                continue;
            }

            parentCells[(pair.ParentLayer, pair.ParentCell)] = CellHold(pair.ParentLayer, pair.ParentCell);
            childCells[(pair.ChildLayer, pair.ChildCell)] = CellHold(pair.ChildLayer, pair.ChildCell);
        }

        return (MathF.Min(parentCells.Values.Sum(c => c.Hold), childCells.Values.Sum(c => c.Hold)),
            MathF.Min(parentCells.Values.Sum(c => c.Section), childCells.Values.Sum(c => c.Section)));
    }

    private static bool IsFlesh(VoxelBody layer, int cell)
    {
        var grid = layer.Grid;
        return HoldingMaterial(grid, cell).Tissue == VoxelTissue.Flesh;
    }

    /// <summary>関節をつなぐ力を出す材質: 防具・道着のセルは、その下に着ている関節の皮膚（<see cref="Armor"/> は皮膚 1 層の材質を替えて着せるので、着ても関節は弱くならない）。</summary>
    private static VoxelMaterial HoldingMaterial(VoxelGrid grid, int cell)
        => grid.Palette[grid.MaterialAt(cell) is var m && BoxerAnatomy.IsArmor(m) ? BoxerAnatomy.JointSkin : m];

    private static (float Hold, float Section) CellHold(VoxelBody layer, int cell)
    {
        var grid = layer.Grid;
        var mechanics = HoldingMaterial(grid, cell).MechanicsOrDefault;
        // 削れかけたセルは、丈夫さの残りの分だけの断面（削り切る手前の皮 1 枚が、無傷のセルと同じ力で腕を支えないように）。
        var whole = Math.Clamp(grid.HealthAt(cell) / grid.Palette[grid.MaterialAt(cell)].Toughness, 0f, 1f);
        var section = (mechanics.Rupture ?? mechanics.Strength) * MathF.Pow(grid.CellVolume, 2f / 3f);
        return (whole * section, section);
    }

    /// <summary>計測用: 関節の面の組のセルを、側・材質ごとに、数・骨に接する数・外の面の数・1 セルの保持力で並べる。</summary>
    internal IEnumerable<string> DescribeJoint(int parent, int child)
    {
        var pairs = _jointContacts[(parent, child)];
        foreach (var (side, cells) in new[] { ("parent", pairs.Select(p => (Layer: p.ParentLayer, Cell: p.ParentCell))), ("child ", pairs.Select(p => (Layer: p.ChildLayer, Cell: p.ChildCell))) })
        {
            foreach (var group in cells.Distinct().GroupBy(c => c.Layer.Grid.Palette[c.Layer.Grid.MaterialAt(c.Cell)].Name))
            {
                var (bone, surface) = (0, 0);
                foreach (var (layer, cell) in group)
                {
                    var grid = layer.Grid;
                    var (x, y, z) = grid.Coordinates(cell);
                    var (nx, ny, nz) = grid.Dimensions;
                    var near = false;
                    for (var d = 0; d < 27; d++)
                    {
                        var (px, py, pz) = (x + (d % 3) - 1, y + (d / 3 % 3) - 1, z + (d / 9) - 1);
                        near |= px >= 0 && py >= 0 && pz >= 0 && px < nx && py < ny && pz < nz && grid.Palette[grid.At(px, py, pz)].Tissue == VoxelTissue.Bone;
                    }

                    bone += near ? 1 : 0;
                    surface += grid.IsOriginalSurfaceAt(cell) ? 1 : 0;
                }

                var first = group.First();
                yield return $"{side} {group.Key,-12} cells {group.Count(),3}, touching bone {bone,3}, outer {surface,3}, {CellHold(first.Layer, first.Cell).Hold:0} N each, cell {first.Layer.Grid.CellSize * 1000f:0.0} mm";
            }
        }

        yield return $"pairs {pairs.Length}, bone-bone {pairs.Count(p => p.ParentLayer.Grid.Palette[p.ParentLayer.Grid.MaterialAt(p.ParentCell)].Tissue == VoxelTissue.Bone && p.ChildLayer.Grid.Palette[p.ChildLayer.Grid.MaterialAt(p.ChildCell)].Tissue == VoxelTissue.Bone)}";
    }

    /// <summary>関節で作ったときに接していたセルの組の数と、そのうち両方が残っている数（調べもの・テスト用）。</summary>
    public (int Total, int Held) JointContactCount(int parent, int child)
        => _jointContacts.TryGetValue((parent, child), out var pairs) ? (pairs.Length, pairs.Count(p => p.Held)) : (0, 0);

    /// <summary>
    /// 部位（または破片）<paramref name="part"/> の格子のセルが、面で接するつながりで 2 つ以上に分かれていれば、それぞれを別の剛体に分ける。
    /// 残すのは <paramref name="keepNearWorld"/>（ワールド。関節の中心など、体の頭の側へつながる所）にいちばん近いセルを持つつながり
    /// （null ならいちばん大きいつながり）。ほかのつながりは、それぞれ新しい破片（<see cref="Fragments"/>）になる: 剛体の質量はセルの数に
    /// 比例し（分ける前と後の和は同じ）、速度は分ける前の剛体のその点の速度（<see cref="VoxelBody.SplitOff"/>）。脊髄のセルは移った先の格子へ
    /// 付け替える。重ねた層（顔の層）は剛体を借りているだけなので分けない。分かれた破片を返す（分かれなければ空）。
    /// </summary>
    public IReadOnlyList<VoxelPart> SplitDisconnected(VoxelPart part, Vector3? keepNearWorld)
    {
        ArgumentNullException.ThrowIfNull(part);
        var body = part.Body;
        var grid = body.Grid;
        if (body.Massless || body.Owner is not null || grid.IsConnected())
        {
            return [];
        }

        var components = grid.ConnectedComponents();
        if (components.Count < 2)
        {
            return [];
        }

        var toWorld = body.GridToWorld();
        var keep = 0;
        var best = keepNearWorld is null ? -1f : float.MaxValue;
        for (var c = 0; c < components.Count; c++)
        {
            if (keepNearWorld is { } point)
            {
                foreach (var i in components[c])
                {
                    var (x, y, z) = grid.Coordinates(i);
                    var d = Vector3.DistanceSquared(Vector3.Transform(grid.CellCenter(x, y, z), toWorld), point);
                    if (d < best)
                    {
                        (best, keep) = (d, c);
                    }
                }
            }
            else if (components[c].Length > best)
            {
                (best, keep) = (components[c].Length, c);
            }
        }

        // 移る脊髄のセル（分ける前のワールドの位置を覚えておく）。
        var cords = new Dictionary<int, CordCell>();
        foreach (var cordCell in _cordSlices.Values.SelectMany(s => s).SelectMany(s => s))
        {
            if (cordCell.Part == part && cordCell.Index >= 0)
            {
                cords[cordCell.Index] = cordCell;
            }
        }

        var origin = part.FragmentOf ?? body.BodyId;
        var made = new List<VoxelPart>(components.Count - 1);
        for (var c = 0; c < components.Count; c++)
        {
            if (c == keep)
            {
                continue;
            }

            if (components[c].Length < _looseCellLimit)
            {
                // 削れて飛ぶ破片ほどの小さな欠片: 剛体にせず、削れたセルと同じに落とす（臓器のセルなら失った分として数える）。
                var lost = new List<RemovedVoxel>();
                foreach (var i in components[c])
                {
                    grid.Break(i, lost);
                }

                body.UpdateMass();
                continue;
            }

            var moving = new List<(CordCell Cell, Vector3 World)>();
            foreach (var i in components[c])
            {
                if (cords.TryGetValue(i, out var cordCell))
                {
                    var (x, y, z) = grid.Coordinates(i);
                    moving.Add((cordCell, Vector3.Transform(grid.CellCenter(x, y, z), toWorld)));
                }
            }

            if (body.SplitOff(components[c]) is not { } piece)
            {
                continue;
            }

            // 分かれて出て行った物質は、元の部位の形からも外す: 治る・生える（Regrow）ときに元の格子へ同じ物質を作り直さない。
            if (_originals.TryGetValue(part, out var original))
            {
                foreach (var i in components[c])
                {
                    original.Materials[i] = 0;
                    original.Surface[i] = false;
                }
            }

            var fragment = part.Piece(piece, null, origin);
            _fragments.Add(fragment);
            _splitPieces.Add(fragment);
            made.Add(fragment);
            Matrix4x4.Invert(piece.GridToWorld(), out var toPiece);
            foreach (var (cordCell, world) in moving)
            {
                cordCell.Part = fragment;
                cordCell.Index = piece.Grid.CellAt(Vector3.Transform(world, toPiece));
            }
        }

        return made;
    }
}
