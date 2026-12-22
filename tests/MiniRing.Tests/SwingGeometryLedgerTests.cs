using System.Numerics;
using System.Text.Json;
using MiniRing.Characters;
using MiniRing.Training;

namespace MiniRing.Tests;

/// <summary>
/// 刃の軌道の幾何の記録（<see cref="SwingGeometryLedger"/>、docs/WEAPON_DEFENSE.md §33）が読むだけであること（付けても付けなくても
/// 試合の状態のチェックサムが同じ）、行が JSON として読めて、刃の握り → 切っ先の長さが武器の形と合い、当たりの出来事が記録に残ること。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class SwingGeometryLedgerTests
{
    private const float Dt = 1f / 60f;
    private const int Steps = 420; // 7 秒: 種 9005 の jin 対 konrad は 5.9 秒に頭へ決まる（DefenseLedgerTests と同じ場面）

    private static (ulong Checksum, string? Text) Run(bool record)
    {
        var red = CharacterRoster.Get("jin");
        var blue = CharacterRoster.Get("konrad");
        using var game = new BoxingGame(seed: 9005, corners: CharacterBout.For(red, blue, 9005));
        using var text = new StringWriter();
        var geom = record ? new SwingGeometryLedger(game, text) : null;
        geom?.WriteHeader(new Dictionary<string, string> { ["command"] = "test" });
        for (var i = 0; i < Steps; i++)
        {
            game.Step(default, Dt);
            geom?.Observe((i + 1) * Dt);
            if (game.Player.IsDead || game.Cpu.IsDead || game.Player.IsKnockedDown || game.Cpu.IsKnockedDown)
            {
                break;
            }
        }

        return (game.StateChecksum(), record ? text.ToString() : null);
    }

    [TestMethod]
    public void RecordingDoesNotChangeTheBout()
    {
        Assert.AreEqual(Run(false).Checksum, Run(true).Checksum);
    }

    [TestMethod]
    public void LinesParseAndBladesKeepTheirLength()
    {
        var (_, text) = Run(true);
        var lines = text!.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.IsTrue(lines.Length > 100);
        using (var meta = JsonDocument.Parse(lines[0]))
        {
            Assert.AreEqual("meta", meta.RootElement.GetProperty("kind").GetString());
        }

        var lengths = new List<float>();
        var hits = 0;
        foreach (var line in lines.Skip(1))
        {
            using var doc = JsonDocument.Parse(line);
            var root = doc.RootElement;
            if (root.TryGetProperty("ev", out var ev))
            {
                hits += ev.EnumerateArray().Count(e => e.GetProperty("e").GetString() == "hit");
            }

            if (!root.TryGetProperty("f", out var fighters))
            {
                continue;
            }

            foreach (var f in fighters.EnumerateArray())
            {
                Assert.IsTrue(f.GetProperty("parts").GetArrayLength() >= 13, "部位の箱が全部ある");
                if (f.TryGetProperty("w", out var w))
                {
                    lengths.Add(Vector3.Distance(Vec(w.GetProperty("guard")), Vec(w.GetProperty("tip"))));
                }
            }
        }

        // 刃（鍔 → 切っ先）は剛体なので、同じ武器なら毎歩同じ長さ（折れていない試合）。刀とロングソードはどちらも 0.5 m より長い。
        Assert.IsTrue(lengths.Count > 100);
        Assert.IsTrue(lengths.Min() > 0.5f, $"刃の長さ {lengths.Min()}");
        Assert.IsTrue(hits > 0, "当たりの出来事が記録に残る");
    }

    /// <summary>手の左右の名前が、同じ側の前腕と同じであること（形式 3 までは逆で、蹴りの脚を取り違えて読んでいた）。</summary>
    [TestMethod]
    public void HandNamesMatchTheForearmOfTheSameSide()
    {
        var red = CharacterRoster.Get("narong");
        var blue = CharacterRoster.Get("dmitri");
        using var game = new BoxingGame(seed: 501, corners: CharacterBout.For(red, blue, 501));
        using var text = new StringWriter();
        var geom = new SwingGeometryLedger(game, text);
        for (var i = 0; i < 30; i++)
        {
            game.Step(default, Dt);
            geom.Observe((i + 1) * Dt);
        }

        using var doc = JsonDocument.Parse(text.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries)[^1]);
        foreach (var f in doc.RootElement.GetProperty("f").EnumerateArray())
        {
            var forearms = f.GetProperty("parts").EnumerateArray().Where(p => p.GetProperty("k").GetString() == "Forearm").ToList();
            foreach (var hand in f.GetProperty("hands").EnumerateObject())
            {
                var wrist = Vec(hand.Value.GetProperty("grip"));
                var nearest = forearms.MinBy(p => Vector3.Distance(wrist, Vec(p.GetProperty("c"))));
                Assert.AreEqual(nearest.GetProperty("s").GetString(), hand.Name);
            }
        }
    }

    private static Vector3 Vec(JsonElement a) => new(a[0].GetSingle(), a[1].GetSingle(), a[2].GetSingle());
}
