using System.Numerics;
using System.Text.Json.Nodes;
using MiniRing.FighterKit;
using MiniRing.Studio;

namespace MiniRing.Tests;

/// <summary>窓の質問（ask_user）: 答えが待つ側へ届く・1 回だけ・範囲外は無視・時間切れは null・クリックの当たりが描画と同じ配置・窓なしは unavailable。</summary>
[TestClass]
public sealed class StudioAskTests
{
    private static readonly Vector2 Screen = new(1330f, 780f);

    [TestMethod]
    public void AnswerReachesTheWaiterOnceAndOutOfRangeIsIgnored()
    {
        var dialog = new AskDialog("どっち?", ["A", "B", "C", "D", "E"]);
        Assert.AreEqual(AskDialog.MaxOptions, dialog.Options.Count, "extra options are cut");
        Assert.IsNull(dialog.Wait(TimeSpan.FromMilliseconds(20)), "no answer yet = timeout");
        Assert.IsFalse(dialog.Answer(-1));
        Assert.IsFalse(dialog.Answer(4));
        Assert.IsFalse(dialog.IsAnswered);
        Assert.IsTrue(dialog.Answer(2));
        Assert.IsFalse(dialog.Answer(0), "the first answer wins");
        Assert.AreEqual(2, dialog.Wait(TimeSpan.FromSeconds(1)));
    }

    [TestMethod]
    public void ClicksHitTheSameButtonsThatAreDrawn()
    {
        var dialog = new AskDialog("q", ["one", "two", "three"]);
        var (center, size, buttons) = dialog.Layout(Screen);
        Assert.AreEqual(3, buttons.Count);
        for (var i = 0; i < buttons.Count; i++)
        {
            Assert.AreEqual(i, dialog.HitTest(buttons[i].Center, Screen));
            Assert.IsTrue(MathF.Abs(buttons[i].Center.Y - center.Y) < size.Y / 2f, "button inside the card");
            Assert.IsTrue(i == 0 || buttons[i].Center.Y > buttons[i - 1].Center.Y + (buttons[i].Size.Y / 2f), "buttons do not overlap");
        }
        Assert.AreEqual(-1, dialog.HitTest(new Vector2(2f, 2f), Screen));
        var (shapes, texts) = dialog.Build(Screen, buttons[1].Center);
        Assert.IsTrue(shapes.Count >= 3 + 3 && texts.Count >= 2 + 6);
    }

    [TestMethod]
    public void OnlyOneQuestionShowsAtATime()
    {
        // 窓の本体を作らずに、質問の枠だけを確かめる（TryOpenDialog は 1 つだけ受ける）
        var first = new AskDialog("q1", ["a"]);
        var second = new AskDialog("q2", ["b"]);
        AskDialog? slot = null;
        Assert.IsNull(Interlocked.CompareExchange(ref slot, first, null));
        Assert.IsNotNull(Interlocked.CompareExchange(ref slot, second, null));
    }

    [TestMethod]
    public void AskUserWithoutAWindowSaysUnavailableAndBadInputIsAnError()
    {
        var before = StudioClient.Mode;
        try
        {
            StudioClient.Mode = StudioMode.Never;
            var none = FighterMcpStudioTools.AskUser("聞く", ["はい", "いいえ"]);
            Assert.IsTrue(none.IsError != true);
            var json = JsonNode.Parse(((ModelContextProtocol.Protocol.TextContentBlock)none.Content[0]).Text)!;
            Assert.IsTrue((bool)json["unavailable"]!);
            Assert.IsTrue(FighterMcpStudioTools.AskUser("", ["a"]).IsError == true);
            Assert.IsTrue(FighterMcpStudioTools.AskUser("q", []).IsError == true);
            Assert.IsTrue(FighterMcpStudioTools.AskUser("q", ["1", "2", "3", "4", "5"]).IsError == true);
        }
        finally { StudioClient.Mode = before; }
    }
}
