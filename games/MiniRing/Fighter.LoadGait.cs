using System.Numerics;

namespace MiniRing;

public sealed partial class Fighter
{
    /// <summary>診断: 直前に測った足ごとの荷重の割合（両足の垂直抗力に対する割合）。測っていない・どちらの足も床に着いていなければ null。</summary>
    internal (float Lead, float Rear)? FootLoadShares { get; private set; }

    /// <summary>
    /// 足の荷重を測る（<see cref="FighterTuning.LoadGait"/>）: 直前の物理の歩で、足（かかと・つま先）が床から受けた垂直抗力を、前足・後ろ足ごとに足し合わせ、
    /// 両足の合計に対する割合にする。推定でなく、ソルバーが接触の拘束で出した力積を読む（<c>PhysicsWorld.ContactForcesOn</c>。読むだけで試合は変わらない）。
    /// どちらの足も床に着いていなければ null（荷重の門は使わない）。
    /// </summary>
    private (float Lead, float Rear)? MeasureFootLoads()
    {
        if (_legParts.Length != 2)
        {
            FootLoadShares = null;
            return null;
        }

        var bodies = new List<int>(4);
        foreach (var leg in _legParts)
        {
            bodies.Add(leg.Heel);
            bodies.Add(leg.Toe);
        }

        var normal = new float[2];
        foreach (var contact in _world.ContactForcesOn(bodies))
        {
            if (!contact.StaticB || contact.Normal.Y < 0.5f)
            {
                continue;
            }

            for (var i = 0; i < 2; i++)
            {
                if (contact.A == _legParts[i].Heel || contact.A == _legParts[i].Toe)
                {
                    normal[i] += MathF.Max(0f, Vector3.Dot(contact.Impulse, contact.Normal));
                }
            }
        }

        var total = normal[0] + normal[1];
        if (total <= 1e-6f)
        {
            FootLoadShares = null;
            return null;
        }

        var shares = (normal[Footwork.Lead] / total, normal[Footwork.Rear] / total);
        FootLoadShares = shares;
        return shares;
    }
}
