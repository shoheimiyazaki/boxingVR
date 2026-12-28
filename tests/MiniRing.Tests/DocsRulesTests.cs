using System.Text.RegularExpressions;
using MiniRing.Bots;
using MiniRing.Materials;
using MiniRing.Replay;

namespace MiniRing.Tests;

/// <summary>エージェントと人が読む文書の決まり: 毎回読まれる CLAUDE.md を太らせない・文書は索引から引ける・リンクは生きている・版の履歴はコードの定数と合う。</summary>
[TestClass]
[TestCategory("L0")]
public sealed class DocsRulesTests
{
    /// <summary>CLAUDE.md は全部のセッションが最初に全部読む。ここを超えたら、中身を docs/ へ移して 1 行の道しるべにする。</summary>
    private const int ClaudeMdBudget = 40_000;

    [TestMethod]
    public void ClaudeMd_StaysSmall()
    {
        var bytes = System.Text.Encoding.UTF8.GetByteCount(Read("CLAUDE.md"));
        Assert.IsLessThanOrEqualTo(ClaudeMdBudget, bytes, "CLAUDE.md が大きすぎる。経緯・状況は docs/STATUS.md、近道は docs/DEBT.md、道具は docs/TOOLS.md へ移す。");
    }

    [TestMethod]
    public void EveryDocument_IsInTheIndex()
    {
        var index = Read("docs/README.md");
        var missing = DocNames().Where(n => n != "README.md" && !index.Contains($"]({n})", StringComparison.Ordinal)).ToList();
        Assert.IsEmpty(missing, "docs/README.md の索引に 1 行足す: " + string.Join(", ", missing));
    }

    /// <summary>動画・録音は git の外（docs/MEDIA.md）なので見ない。</summary>
    [TestMethod]
    public void EveryLink_LeadsToAFile()
    {
        var broken = new List<string>();
        foreach (var file in DocNames().Select(n => "docs/" + n).Append("CLAUDE.md").Append("README.md"))
        {
            var text = Regex.Replace(Read(file), "```.*?```", "", RegexOptions.Singleline);
            foreach (var target in Regex.Matches(text, @"\]\(([^)\s#]+)[^)\s]*\)").Select(m => m.Groups[1].Value))
            {
                var path = Path.Combine(TestPaths.RepoRoot, Path.GetDirectoryName(file)!, target);
                if (!Regex.IsMatch(target, @"^[a-z]+:|\.(mp4|wav)$") && !File.Exists(path) && !Directory.Exists(path))
                {
                    broken.Add($"{file} → {target}");
                }
            }
        }

        Assert.IsEmpty(broken, "リンクの先が無い（終わった指示書は docs/plans/done/ へ移っている）:\n" + string.Join("\n", broken));
    }

    [TestMethod]
    [DataRow("ReplayFile.Version", ReplayFile.Version)]
    [DataRow("MaterialTable.Version", MaterialTable.Version)]
    [DataRow("Fighter.BodyVersion", Fighter.BodyVersion)]
    [DataRow("BoxerBot.LogicVersion", BoxerBot.LogicVersion)]
    public void TheVersionHistory_StartsWithTheVersionInTheCode(string constant, int version)
    {
        var section = Regex.Match(Read("docs/VERSIONS.md"), $@"^## [^\n]*`{Regex.Escape(constant)}`[^\n]*\n(.*?)(?=^## |\z)", RegexOptions.Multiline | RegexOptions.Singleline);
        Assert.IsTrue(section.Success, $"docs/VERSIONS.md に `{constant}` の節が無い。");
        var first = Regex.Match(section.Groups[1].Value, @"^- \**(\d+|次の版)", RegexOptions.Multiline).Groups[1].Value;
        Assert.IsTrue(first == "次の版" || first == version.ToString(System.Globalization.CultureInfo.InvariantCulture),
            $"`{constant}` は {version}、docs/VERSIONS.md のその節の先頭は「{first}」。版を上げたら先頭に 1 行足す（枝では「次の版」。bump-version スキル）。");
    }

    private static IEnumerable<string> DocNames() => Directory.EnumerateFiles(Path.Combine(TestPaths.RepoRoot, "docs"), "*.md").Select(f => Path.GetFileName(f)!);

    private static string Read(string path) => File.ReadAllText(Path.Combine(TestPaths.RepoRoot, path)).Replace("\r\n", "\n", StringComparison.Ordinal);
}
