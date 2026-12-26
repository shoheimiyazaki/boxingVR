using System.Globalization;

/// <summary>
/// --name value 形式の引数。値が空白で区切られて複数来たら（run.cmd 経由では cmd がカンマで区切る）カンマでつなぐ。
/// 知らない名前は誤字として拒む。
/// </summary>
internal sealed record Options(IReadOnlyDictionary<string, string> Values)
{
    public static Options Parse(string[] args, params string[] known)
    {
        var values = new Dictionary<string, string>();
        string? current = null;
        foreach (var arg in args)
        {
            if (arg.StartsWith("--", StringComparison.Ordinal))
            {
                current = arg[2..];
                if (!known.Contains(current))
                {
                    throw new ArgumentException($"知らない引数 --{current}（使えるもの: {string.Join(", ", known.Select(k => "--" + k))}）。");
                }

                values[current] = "";
            }
            else if (current is null)
            {
                throw new ArgumentException($"引数 '{arg}' の前に --name がありません。");
            }
            else
            {
                values[current] = values[current].Length == 0 ? arg : values[current] + "," + arg;
            }
        }

        var empty = values.FirstOrDefault(p => p.Value.Length == 0);
        return empty.Key is null ? new Options(values) : throw new ArgumentException($"--{empty.Key} に値がありません。");
    }

    public string? Get(string name) => Values.GetValueOrDefault(name);

    public int Int(string name, int fallback, int min = int.MinValue)
    {
        var value = Get(name) is { } v ? int.Parse(v, CultureInfo.InvariantCulture) : fallback;
        return value >= min ? value : throw new ArgumentException($"--{name} は {min} 以上にしてください（{value}）。");
    }

    public float Float(string name, float fallback, float min = float.MinValue)
    {
        var value = Get(name) is { } v ? float.Parse(v, CultureInfo.InvariantCulture) : fallback;
        return float.IsFinite(value) && value >= min ? value : throw new ArgumentException($"--{name} は {min} 以上にしてください（{value}）。");
    }

    public IReadOnlyList<string> List(string name, IReadOnlyList<string> fallback)
        => Get(name) is { } v ? v.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) : fallback;

    /// <summary><c>--seeds</c> の種の列: <c>1,2,5</c> と範囲 <c>101-104</c>（両端を含む）を混ぜて書ける。</summary>
    public IReadOnlyList<int> Seeds(IReadOnlyList<int> fallback)
        => Get("seeds") is null ? fallback : [.. List("seeds", []).SelectMany(SeedRange)];

    /// <summary><c>--out</c> があれば、フォルダを作って書く（長い測りの後で、フォルダが無いだけで結果を失わない）。</summary>
    public void WriteOut(string text)
    {
        if (Get("out") is not { } path)
        {
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path, text);
    }

    private static IEnumerable<int> SeedRange(string text)
    {
        var ends = text.Split('-').Select(s => int.Parse(s, CultureInfo.InvariantCulture)).ToArray();
        return ends.Length <= 2 && ends[^1] >= ends[0]
            ? Enumerable.Range(ends[0], ends[^1] - ends[0] + 1)
            : throw new ArgumentException($"--seeds の範囲は 101-104 の形で書いてください（{text}）。");
    }
}
