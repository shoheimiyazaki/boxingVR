namespace MiniRing.Tests;

/// <summary>テストが読み書きする場所。リポジトリの根はここで 1 回だけ探す（根の目印を各テストで探さない: <see cref="ArchitectureRulesTests"/> が見る）。</summary>
internal static class TestPaths
{
    /// <summary>リポジトリ（かワークツリー）の根。テストの出力の場所から上へ、解決ファイルのある所まで。</summary>
    public static string RepoRoot { get; } = FindRepoRoot();

    /// <summary>GPU で描いた絵の出力先 <c>.visualcheck</c>（git の外）。無ければ作る。</summary>
    public static string VisualCheck() => Directory.CreateDirectory(Path.Combine(RepoRoot, ".visualcheck")).FullName;

    private static string FindRepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "MiniRing.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new DirectoryNotFoundException($"リポジトリの根（MiniRing.slnx のある所）が {AppContext.BaseDirectory} の上に無い。");
    }
}
