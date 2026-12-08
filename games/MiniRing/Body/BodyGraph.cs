using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using Aigis.Physics;

namespace MiniRing.Body;

/// <summary>体の部位 1 つ（剛体）。質量と慣性の対角（剛体のローカル）は物理の世界が持つ値そのもの（PHYSICS_FOUNDATION_PLAN §3.1）。</summary>
/// <param name="Id">剛体の番号。</param>
/// <param name="Mass">質量 [kg]。</param>
/// <param name="InertiaDiagonal">ローカルの慣性の対角 [kg·m²]。</param>
public readonly record struct BodyPart(int Id, float Mass, Vector3 InertiaDiagonal);

/// <summary>部位 2 つの接続（根に近い方が親）。同じ対に掛かる拘束（球・蝶番・振りの止め・ねじれの止め・サーボ…）は 1 つにまとめる。</summary>
/// <param name="Parent">根に近い側の剛体の番号。</param>
/// <param name="Child">根から遠い側の剛体の番号。</param>
/// <param name="Constraints">この対に掛かる拘束の種類（番号の昇順）。</param>
public readonly record struct BodyLink(int Parent, int Child, IReadOnlyList<JointType> Constraints);

/// <summary>
/// 体のグラフ（L2、計画 §3.1・段 2 の S2-1）: 部位（質量・慣性）・接続・根・末端を、今の体の生成結果（剛体と拘束）から導く、読むだけの記述。
/// 物理は変えない。体の種類（人型・四足・多足・尾つき）を問わず同じ作り方で、体の名前（腕・脚・左右）は持たない。
/// 根 = 質量が最も大きい部位（同じなら番号の小さい方）。制御の基準にするだけで特別扱いしない。末端 = 根でなく、子を持たない部位（作者の印は無い: 計画 §3.1 の「末端の印」は .vox の段）。
/// </summary>
public sealed class BodyGraph
{
    private readonly Dictionary<int, BodyPart> _parts;

    private BodyGraph(IReadOnlyList<BodyPart> parts, IReadOnlyList<BodyLink> links, int root, IReadOnlyList<int> leaves, int unreached, int pairCount)
    {
        Parts = parts;
        Links = links;
        Root = root;
        Leaves = leaves;
        UnreachedParts = unreached;
        PairCount = pairCount;
        _parts = parts.ToDictionary(p => p.Id);
    }

    /// <summary>部位（番号の昇順）。</summary>
    public IReadOnlyList<BodyPart> Parts { get; }

    /// <summary>接続（根から幅優先で見つけた順。同じ段では番号の昇順）。</summary>
    public IReadOnlyList<BodyLink> Links { get; }

    /// <summary>根の部位の番号。</summary>
    public int Root { get; }

    /// <summary>末端の部位の番号（昇順）。</summary>
    public IReadOnlyList<int> Leaves { get; }

    /// <summary>根から接続でたどり着けなかった部位の数（0 なら 1 つの体）。</summary>
    public int UnreachedParts { get; }

    /// <summary>部位の質量の合計 [kg]。</summary>
    public float TotalMass => Parts.Sum(p => p.Mass);

    /// <summary>接続が輪を作っていない（木: 接続の数 = 部位の数 − 1 で、全部がつながる）。</summary>
    public bool IsTree => UnreachedParts == 0 && PairCount == Parts.Count - 1;

    /// <summary>接続している部位の対の数（輪があれば部位の数 − 1 より多い）。<see cref="Links"/> は根から見つけた木の枝だけ。</summary>
    public int PairCount { get; }

    public BodyPart Part(int id) => _parts[id];

    /// <summary>部位の質量・慣性・接続の形を 1 つの文字列にした指紋（体の生成を移す前後で同じビルドの中で比べる。固定の値の写しは持たない）。</summary>
    public string Signature()
    {
        var sb = new StringBuilder();
        foreach (var p in Parts)
        {
            sb.Append(p.Id).Append(':').Append(BitConverter.SingleToInt32Bits(p.Mass)).Append(':')
              .Append(BitConverter.SingleToInt32Bits(p.InertiaDiagonal.X)).Append(',').Append(BitConverter.SingleToInt32Bits(p.InertiaDiagonal.Y)).Append(',')
              .Append(BitConverter.SingleToInt32Bits(p.InertiaDiagonal.Z)).Append(';');
        }

        foreach (var l in Links)
        {
            sb.Append(l.Parent).Append('>').Append(l.Child).Append('[').AppendJoin(',', l.Constraints.Select(c => (int)c)).Append("];");
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString())));
    }

    /// <summary>世界の剛体と拘束から作る。<paramref name="partIds"/> の外の剛体と、壊れた拘束は数えない。</summary>
    public static BodyGraph From(PhysicsWorld world, IEnumerable<int> partIds)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(partIds);
        var ids = partIds.Distinct().OrderBy(i => i).ToArray();
        var set = ids.ToHashSet();
        var parts = ids.Select(i => new BodyPart(i, world.GetMass(i), world.GetLocalInertiaDiagonal(i))).ToArray();
        if (parts.Length == 0)
        {
            return new BodyGraph([], [], -1, [], 0, 0);
        }

        var root = parts.OrderByDescending(p => p.Mass).ThenBy(p => p.Id).First().Id;

        // 同じ対（向きを問わない）に掛かる拘束をまとめる。
        var pairs = new Dictionary<(int, int), List<JointType>>();
        foreach (var j in world.JointStates())
        {
            if (j.Broken || j.BodyA == j.BodyB || !set.Contains(j.BodyA) || !set.Contains(j.BodyB))
            {
                continue;
            }

            var key = j.BodyA < j.BodyB ? (j.BodyA, j.BodyB) : (j.BodyB, j.BodyA);
            if (!pairs.TryGetValue(key, out var list))
            {
                pairs[key] = list = [];
            }

            list.Add(j.Type);
        }

        var neighbors = ids.ToDictionary(i => i, _ => new List<int>());
        foreach (var (a, b) in pairs.Keys)
        {
            neighbors[a].Add(b);
            neighbors[b].Add(a);
        }

        var links = new List<BodyLink>();
        var seen = new HashSet<int> { root };
        var queue = new Queue<int>();
        queue.Enqueue(root);
        var hasChild = new HashSet<int>();
        while (queue.Count > 0)
        {
            var parent = queue.Dequeue();
            foreach (var child in neighbors[parent].OrderBy(i => i))
            {
                if (!seen.Add(child))
                {
                    continue;
                }

                var key = parent < child ? (parent, child) : (child, parent);
                links.Add(new BodyLink(parent, child, [.. pairs[key].OrderBy(t => (int)t)]));
                hasChild.Add(parent);
                queue.Enqueue(child);
            }
        }

        var leaves = ids.Where(i => i != root && !hasChild.Contains(i) && seen.Contains(i)).ToArray();
        return new BodyGraph(parts, links, root, leaves, ids.Length - seen.Count, pairs.Count);
    }

    /// <summary>ファイターの体から作る（全部位 <see cref="Fighter.AllParts"/>）。</summary>
    public static BodyGraph From(Fighter fighter)
    {
        ArgumentNullException.ThrowIfNull(fighter);
        return From(fighter.World, fighter.AllParts);
    }
}
