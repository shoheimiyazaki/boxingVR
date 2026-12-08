using MiniRing.Body;
using System.Numerics;

namespace MiniRing;

public sealed partial class Fighter
{
    /// <summary>
    /// 関節の位置の拘束と止めのバネの固さ [Hz]（体の版 110）。体を作るときも、折れた骨の先・生え直した手足をつなぎ直すときも同じ値（一つの現象に一つのモデル）。
    /// 四足の体は背骨と前脚の付け根を段 4（N 本の足運び）で測り直すまで既定のまま。
    /// </summary>
    internal static float JointHz(FighterTuning tuning, HumanoidRagdoll.RagdollJoint kind) => kind switch
    {
        HumanoidRagdoll.RagdollJoint.LeftAnkle or HumanoidRagdoll.RagdollJoint.RightAnkle when !tuning.Build.Plan.TunedLimbJoints => HumanoidRagdoll.DefaultAnkleHz,
        _ when !tuning.Build.Plan.TunedLimbJoints && kind is not (HumanoidRagdoll.RagdollJoint.LeftElbow or HumanoidRagdoll.RagdollJoint.RightElbow or HumanoidRagdoll.RagdollJoint.Neck)
            => HumanoidRagdoll.DefaultHingeHz,
        HumanoidRagdoll.RagdollJoint.Spine or HumanoidRagdoll.RagdollJoint.Thoracolumbar => tuning.SpineJointHz,
        HumanoidRagdoll.RagdollJoint.LeftShoulder or HumanoidRagdoll.RagdollJoint.RightShoulder => tuning.ShoulderJointHz,
        HumanoidRagdoll.RagdollJoint.LeftElbow or HumanoidRagdoll.RagdollJoint.RightElbow => tuning.ElbowHingeHz,
        HumanoidRagdoll.RagdollJoint.Neck => tuning.NeckJointHz,
        HumanoidRagdoll.RagdollJoint.LeftHip or HumanoidRagdoll.RagdollJoint.RightHip when tuning.HipJointHz > 0f => tuning.HipJointHz,
        HumanoidRagdoll.RagdollJoint.LeftKnee or HumanoidRagdoll.RagdollJoint.RightKnee when tuning.KneeJointHz > 0f => tuning.KneeJointHz,
        HumanoidRagdoll.RagdollJoint.LeftAnkle or HumanoidRagdoll.RagdollJoint.RightAnkle when tuning.AnkleJointHz > 0f => tuning.AnkleJointHz,
        HumanoidRagdoll.RagdollJoint.LeftHip or HumanoidRagdoll.RagdollJoint.RightHip or HumanoidRagdoll.RagdollJoint.LeftKnee or HumanoidRagdoll.RagdollJoint.RightKnee
            or HumanoidRagdoll.RagdollJoint.LeftAnkle or HumanoidRagdoll.RagdollJoint.RightAnkle when tuning.LegJointHz > 0f => tuning.LegJointHz,
        HumanoidRagdoll.RagdollJoint.LeftAnkle or HumanoidRagdoll.RagdollJoint.RightAnkle => HumanoidRagdoll.DefaultAnkleHz,
        _ => HumanoidRagdoll.DefaultHingeHz,
    };

    private bool IsThoraxWeld(HumanoidRagdoll.JointGroup joint) =>
        Build.Plan.RigidThorax && joint.Joint == HumanoidRagdoll.RagdollJoint.Spine && joint.ChildPart == Parts.Pelvis;

    private Vector3? StructuralAnchor(HumanoidRagdoll.JointGroup joint)
    {
        if (IsThoraxWeld(joint) && joint.ParentPart == Parts.Chest && _world.HasConstraint(joint.PrimaryConstraintId))
        {
            var chest = _world.GetState(Parts.Chest);
            var seam = Vector3.UnitY * (-HalfExtents.Chest.Y + 0.5f * _tuning.JointOverlap);
            return chest.Position + Vector3.Transform(seam, chest.Orientation);
        }
        return _world.GetJointAnchors(joint.PrimaryConstraintId)?.AnchorA;
    }

    internal Vector3? StructuralAim(HumanoidRagdoll.RagdollJoint kind)
    {
        foreach (var joint in _joints)
        {
            if (joint.Joint == kind && joint.ParentPart >= 0 && Attached(joint.ParentPart, joint.ChildPart))
            {
                return StructuralAnchor(joint);
            }
        }
        return null;
    }

    /// <summary>
    /// 関節のつなぎ（<see cref="Voxels.JointBridge"/>）を作る材料: いまの関節の種類・親の部位・子の部位と、関節の中心（親の剛体の座標）。
    /// 体を作った直後（まだ何も切れていない）に呼ぶ。関節の種類で選ばない（足首も同じ）。
    /// </summary>
    internal IReadOnlyList<(HumanoidRagdoll.RagdollJoint Joint, int Parent, int Child, Vector3 AnchorOnParent)> BridgeJoints()
    {
        var result = new List<(HumanoidRagdoll.RagdollJoint, int, int, Vector3)>();
        foreach (var joint in _joints)
        {
            if (StructuralAnchor(joint) is not { } anchor)
            {
                continue;
            }

            var parent = _world.GetState(joint.ParentPart);
            result.Add((joint.Joint, joint.ParentPart, joint.ChildPart, Vector3.Transform(anchor - parent.Position, Quaternion.Conjugate(parent.Orientation))));
        }

        return result;
    }

    /// <summary>
    /// 親の部位 <paramref name="parent"/> と子の部位 <paramref name="child"/> が、いまも作ったときの関節でつながっているか
    /// （折れた・切れて付け替えられた・体から外れたなら false: そのつなぎはもう無い）。
    /// </summary>
    internal bool JointIntact(int parent, int child) =>
        !_detached.Contains(parent) && !_detached.Contains(child) && _joints.Exists(j => j.ParentPart == parent && j.ChildPart == child);
}
