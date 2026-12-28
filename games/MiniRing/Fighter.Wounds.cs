using System.Numerics;
using MiniRing.Voxels;

namespace MiniRing;

/// <summary>勝ち抜きの大会の、試合をまたいで持ち越す欠損（<see cref="BodyWounds"/>）。</summary>
public sealed partial class Fighter
{
    /// <summary>治療で止血した体（<see cref="Bear"/>）: 持ち越した傷の口は、出血する所を作ったときに全部塞ぐ。</summary>
    private bool _dressedBefore;

    /// <summary>体に付いている剛体（骨が折れて肉でぶら下がる先を含む）か。</summary>
    internal bool Bears(int bodyId) => Owns(bodyId) || _fleshLinks.Exists(l => HangingFrom(l.Fragment).Contains(bodyId));

    /// <summary>
    /// 前の試合から持ち越した欠損を、作ったばかりの体に負わせる: 失ったセルは無く、骨の切れ目は折れたときと同じ道（<see cref="Break"/>）で効くので、
    /// 失った働きは体の物理からそのまま出る。傷の口は塞がっている。外れた部位（前の試合で落ちた手足）は片付ける。
    /// </summary>
    internal void Bear(BodyWounds wounds, Vector3 retiredAt)
    {
        ArgumentNullException.ThrowIfNull(wounds);
        var body = Voxels ?? throw new InvalidOperationException("ボクセルの体がありません。");
        if (wounds.LostCells == 0 && wounds.Cuts.Count == 0)
        {
            return;
        }

        body.Lose(wounds.Layers);
        foreach (var cut in wounds.Cuts)
        {
            Break(body.Cut(cut));
        }

        RefreshVoxelMass();
        _dressedBefore = true;
        foreach (var id in _all.Concat(body.Fragments.Select(f => f.Body.BodyId)).Where(id => !Bears(id)).ToList())
        {
            _world.MakeKinematic(id);
            _world.SetKinematicPose(id, retiredAt);
        }

        foreach (var arm in _arms.Where(a => a.Severed && !Bears(a.GloveBody)))
        {
            arm.HandGone = true; // 手は落ちた腕と一緒に去った
        }
    }
}
