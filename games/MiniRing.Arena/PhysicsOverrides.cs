using System.Globalization;
using Aigis.Physics.Voxels;

namespace MiniRing.Arena;

/// <summary>
/// 簡素化の測定（docs/PERFORMANCE.md §7）: どのコマンドにも、物理の既定を環境変数で渡せる（この処理と、その後に始める並列の流れに効く）。
/// 値は <see cref="AsyncLocal{T}"/> に入るので、同期のメソッドのまま、試合を作る前に呼ぶ（async のメソッドの中で書いた値は、呼んだ側に残らない）。
/// </summary>
internal static class PhysicsOverrides
{
    public static void FromEnvironment()
    {
        if (Environment.GetEnvironmentVariable("MINIRING_SAMPLE") is { Length: > 0 } sampleText)
        {
            VoxelContact.SampleSpacingScale = float.Parse(sampleText, CultureInfo.InvariantCulture);
        }

        if (Environment.GetEnvironmentVariable("MINIRING_SCAN") is { Length: > 0 } scanText)
        {
            VoxelContact.ScanStride = int.Parse(scanText, CultureInfo.InvariantCulture);
        }

        if (Environment.GetEnvironmentVariable("MINIRING_PASSES") is { Length: > 0 } passesText)
        {
            BoxingGame.DefaultMaxContactPasses = int.Parse(passesText, CultureInfo.InvariantCulture);
        }

        if (Environment.GetEnvironmentVariable("MINIRING_SELF_EVERY") is { Length: > 0 } selfEveryText)
        {
            BoxingGame.DefaultSelfContactEvery = int.Parse(selfEveryText, CultureInfo.InvariantCulture);
        }

        if (Environment.GetEnvironmentVariable("MINIRING_HOLDER_PUSH") is "0")
        {
            BoxingGame.DefaultHolderPushOnSelf = false;
        }

        if (Environment.GetEnvironmentVariable("MINIRING_SELF_SAMPLE") is { Length: > 0 } selfSampleText)
        {
            BoxingGame.DefaultSelfSampleFactor = float.Parse(selfSampleText, CultureInfo.InvariantCulture);
        }

        if (Environment.GetEnvironmentVariable("MINIRING_OTHER_SAMPLE") is { Length: > 0 } otherSampleText)
        {
            BoxingGame.DefaultOtherSampleFactor = float.Parse(otherSampleText, CultureInfo.InvariantCulture);
        }

        if (Environment.GetEnvironmentVariable("MINIRING_SAMPLE_BASE") is { Length: > 0 } sampleBaseText)
        {
            VoxelContact.SampleSpacingBase = Enum.Parse<VoxelContact.SampleBasis>(sampleBaseText, ignoreCase: true);
        }

        if (Environment.GetEnvironmentVariable("MINIRING_CONTACT_EVERY") is { Length: > 0 } contactEveryText)
        {
            BoxingGame.DefaultWeaponContactEvery = int.Parse(contactEveryText, CultureInfo.InvariantCulture);
        }

        if (Environment.GetEnvironmentVariable("MINIRING_BRIDGES") is "0")
        {
            BoxingGame.DefaultJointBridges = false;
        }

        if (Environment.GetEnvironmentVariable("MINIRING_HZ") is { Length: > 0 } hzText)
        {
            BoxingGame.DefaultSubstepRate = float.Parse(hzText, CultureInfo.InvariantCulture);
        }
    }
}
