using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Aigis.Render;
using Silk.NET.Shaderc;

namespace MiniRing.Arena;

/// <summary>
/// <c>shaders</c>: 組み込みの GLSL（<see cref="ShaderSource"/> など）を shaderc でコンパイルし直し、<see cref="PrecompiledShaders"/> の配列と比べる。
/// <c>--out src/Aigis.Render/PrecompiledShaders.cs</c> を付けると、変わった配列だけを置き換えて書く（変わった GLSL の分だけの差分になる）。
/// </summary>
internal static class ShaderCommand
{
    private static readonly Type[] Sources = [typeof(ShaderSource), typeof(OverlaySource), typeof(UiShapeSource), typeof(DecalSource), typeof(PostProcessSource)];

    /// <summary>1 本のシェーダー: GLSL の定数の名前と、対になる配列（<c>名前 + Spirv</c>）。</summary>
    internal sealed record Shader(string Name, string Glsl, uint[] Precompiled)
    {
        public string ArrayName => Name + "Spirv";

        public uint[] Compile(ShaderCompiler compiler)
            => compiler.Compile(Glsl, Name.EndsWith("Vert", StringComparison.Ordinal) ? ShaderKind.VertexShader : ShaderKind.FragmentShader, Name);
    }

    /// <summary>公開された GLSL の全部。頂点は <c>…Vert</c>、画素は <c>…Frag</c> で終わる名前。</summary>
    internal static IReadOnlyList<Shader> All()
        => [.. Sources.SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.Static))
            .Where(f => f.IsLiteral && f.FieldType == typeof(string))
            .Select(f => new Shader(f.Name, (string)f.GetRawConstantValue()!, ArrayOf(f.Name + "Spirv")))];

    public static int Run(Options o)
    {
        using var compiler = new ShaderCompiler();
        var stale = All().Select(s => (Shader: s, Words: s.Compile(compiler))).Where(s => !s.Words.AsSpan().SequenceEqual(s.Shader.Precompiled)).ToList();
        foreach (var (shader, words) in stale)
        {
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"stale {shader.ArrayName}: {shader.Precompiled.Length} -> {words.Length} words"));
        }

        if (o.Get("out") is { } path)
        {
            var text = File.ReadAllText("src/Aigis.Render/PrecompiledShaders.cs");
            File.WriteAllText(path, stale.Aggregate(text, (t, s) => Replace(t, s.Shader.ArrayName, s.Words)));
            Console.WriteLine($"{path}: {stale.Count} array(s) replaced");
            return 0;
        }

        Console.WriteLine(stale.Count == 0 ? "every SPIR-V array matches its GLSL" : "run again with --out src/Aigis.Render/PrecompiledShaders.cs");
        return stale.Count == 0 ? 0 : 1;
    }

    /// <summary>1 つの配列の中身を置き換える。後ろに語数の書き置きがあれば外す（数えた値は配列から分かる）。</summary>
    internal static string Replace(string source, string arrayName, uint[] words)
    {
        var newline = source.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var array = new Regex($@"(public static readonly uint\[\] {Regex.Escape(arrayName)} =\r?\n    \[\r?\n).*?(    \];)(\r?\n(?:\r?\n)?    // (?:\w+: )?\d+ words \(\d+ bytes\))?", RegexOptions.Singleline);
        if (array.Count(source) != 1)
        {
            throw new ArgumentException($"PrecompiledShaders.cs に {arrayName} の配列がちょうど 1 つ要ります。");
        }

        var body = new StringBuilder();
        foreach (var row in words.Chunk(8))
        {
            body.Append("        ").AppendJoin(' ', row.Select(w => string.Create(CultureInfo.InvariantCulture, $"0x{w:X8},"))).Append(newline);
        }

        return array.Replace(source, m => m.Groups[1].Value + body + m.Groups[2].Value);
    }

    private static uint[] ArrayOf(string name)
        => typeof(PrecompiledShaders).GetField(name, BindingFlags.Public | BindingFlags.Static)?.GetValue(null) as uint[]
            ?? throw new InvalidOperationException($"PrecompiledShaders に {name} がありません。");
}
