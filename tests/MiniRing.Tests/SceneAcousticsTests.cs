using System.Numerics;
using MiniRing.Audio;
using MiniRing.Venues;
using MiniRing.Voxels;

namespace MiniRing.Tests;

/// <summary>背景の音の置き方（<see cref="SceneAcoustics"/>・<see cref="BackgroundDuck"/>）: 距離・部屋・左右・打撃の優先の関係。釣り合いの良し悪しは耳で見る。</summary>
[TestClass]
public sealed class SceneAcousticsTests
{
    private const float Dt = 1f / 240f;
    private static readonly StageAcoustics Room = new() { Center = [0f, 2f, 0f], Size = [12f, 4f, 10f], Absorption = 0.5f };

    private static byte[] Click()
    {
        var pcm = new byte[2 * 441];
        for (var i = 0; i < 441; i++)
        {
            BitConverter.TryWriteBytes(pcm.AsSpan(2 * i, 2), (short)(20000f * MathF.Exp(-i / 60f) * (i % 2 == 0 ? 1f : -0.6f)));
        }

        return pcm;
    }

    private static SoundPlace At(float x, float pan = 0f, StageAcoustics? room = null) => new(new Vector3(x, 1.2f, 0f), new Vector3(0f, 1.2f, 0f), pan, room);

    private static (float Left, float Right) Energy(byte[] stereo, float from = 0f, float to = 100f)
    {
        var (left, right) = (0f, 0f);
        for (var i = (int)(from * HitSound.SampleRate); (4 * i) + 3 < stereo.Length && i < to * HitSound.SampleRate; i++)
        {
            var (l, r) = (BitConverter.ToInt16(stereo, 4 * i) / 32768f, BitConverter.ToInt16(stereo, (4 * i) + 2) / 32768f);
            (left, right) = (left + (l * l), right + (r * r));
        }

        return (left, right);
    }

    [TestMethod]
    public void FartherSound_IsQuieter_AndRelativelyMoreReverberant()
    {
        var near = SceneAcoustics.Render(Click(), At(1f, room: Room));
        var far = SceneAcoustics.Render(Click(), At(5.5f, room: Room));
        Assert.IsLessThan(0.3f * Energy(near).Left, Energy(far).Left);
        float Wet(byte[] s) => Energy(s, 0.03f).Left / Energy(s, 0f, 0.01f).Left;
        Assert.IsGreaterThan(2f * Wet(near), Wet(far));
    }

    /// <summary>残響は式どおりの長さで消える（発散しない）。返る面が無ければ、音の後は無音。</summary>
    [TestMethod]
    public void Reverb_DiesAway_AndOpenAirHasNone()
    {
        var s = SceneAcoustics.Render(Click(), At(3f, room: Room));
        Assert.IsLessThan(1e-3f * Energy(s, 0.03f, 0.1f).Left, Energy(s, 0.9f * Room.ReverbSeconds).Left);
        Assert.AreEqual(0f, Energy(SceneAcoustics.Render(Click(), At(3f)), 0.02f).Left);
    }

    [TestMethod]
    public void Pan_MovesTheSound_AndKeepsItsEnergy()
    {
        var (left, right) = Energy(SceneAcoustics.Render(Click(), At(3f, pan: 0.7f)));
        var centre = Energy(SceneAcoustics.Render(Click(), At(3f)));
        Assert.IsGreaterThan(5f * left, right);
        Assert.AreEqual(centre.Left + centre.Right, left + right, 0.05f * (left + right));
    }

    /// <summary>左右は見ているカメラで決まる: 同じ音が、反対側から見れば反対に、向きが無ければ真ん中に鳴る。</summary>
    [TestMethod]
    public void Pan_FollowsTheViewer()
    {
        var place = At(3f);
        Assert.IsGreaterThan(0.2f, place.Seen(Vector3.UnitX).Pan);
        Assert.AreEqual(-place.Seen(Vector3.UnitX).Pan, place.Seen(-Vector3.UnitX).Pan, 1e-6f);
        Assert.AreEqual(0f, place.Seen(Vector3.Zero).Pan);
        var camera = Matrix4x4.CreateLookAt(new Vector3(0f, 1f, 5f), Vector3.Zero, Vector3.UnitY) * Matrix4x4.CreatePerspectiveFieldOfView(1f, 1.5f, 0.1f, 50f);
        Assert.IsGreaterThan(0.99f, SceneAcoustics.RightOf(camera).X, "手前（+Z）から見れば +X が右");
    }

    /// <summary>打撃が鳴ると背景が下がり、1 秒のうちに戻る。弱い打撃ほど下げない。</summary>
    [TestMethod]
    public void Strike_DucksTheBackground_ThenItComesBack()
    {
        float After(float loudness, float seconds)
        {
            var duck = new BackgroundDuck();
            duck.Strike(loudness);
            for (var t = 0f; t < seconds; t += Dt)
            {
                duck.Step(Dt);
            }

            return duck.Gain;
        }

        Assert.IsLessThan(After(0.3f, 0.02f), After(1f, 0.02f));
        Assert.IsLessThan(0.5f, After(1f, 0.02f));
        Assert.IsGreaterThan(0.95f, After(1f, 1f));
    }

    /// <summary>選手から遠い小さい衝突は鳴らさない。同じ衝突が足元なら鳴る。</summary>
    [TestMethod]
    public void SmallFarKnock_IsLeftOut()
    {
        int Heard(float distance)
        {
            var audio = new SiteAudio();
            var knock = new StructureSound(StructureSoundKind.Impact, 1, new Vector3(distance, 0f, 0f), BoxerAnatomy.Concrete, 10f, 0.3f, 0.15f, 60f);
            return Enumerable.Range(0, 20).Sum(i => audio.Gather(i == 0 ? [knock] : [], Dt, p => new SoundPlace(p, Vector3.Zero, 0f, null)).Count);
        }

        Assert.AreEqual(1, Heard(1f));
        Assert.AreEqual(0, Heard(8f));
    }

    [TestMethod]
    public void DemolitionSite_HasShortReverb() => Assert.IsLessThan(0.5f, StagingCatalog.For("demolition")!.Acoustics!.ReverbSeconds);
}
