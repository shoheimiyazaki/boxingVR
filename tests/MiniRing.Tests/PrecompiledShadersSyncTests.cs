using Aigis.Render;
using MiniRing.Arena;

namespace MiniRing.Tests;

/// <summary>GLSL を直したのに SPIR-V の配列（<see cref="PrecompiledShaders"/>）を作り直していない、を止める。作り直しは <c>miniring-arena shaders --out …</c>。</summary>
[TestClass]
public sealed class PrecompiledShadersSyncTests
{
    [TestMethod]
    public void EverySpirvArray_IsWhatItsGlslCompilesTo()
    {
        using var compiler = new ShaderCompiler();
        var stale = ShaderCommand.All().Where(s => !s.Compile(compiler).AsSpan().SequenceEqual(s.Precompiled)).Select(s => s.ArrayName).ToList();
        Assert.IsEmpty(stale, "GLSL と SPIR-V が合わない。bash tools/remote-arena.sh src/Aigis.Render/PrecompiledShaders.cs -- shaders で作り直す: " + string.Join(", ", stale));
    }

    /// <summary>shaderc へは文字数を渡す（<see cref="ShaderCompiler"/>）。UTF-8 で 2 バイト以上になる字があると、その分だけ終わりが切れる。</summary>
    [TestMethod]
    public void EveryGlslSource_IsAscii()
    {
        foreach (var shader in ShaderCommand.All())
        {
            var at = shader.Glsl.AsSpan().IndexOfAnyExceptInRange('\0', '\x7f');
            Assert.AreEqual(-1, at, $"{shader.Name} の GLSL に ASCII でない字がある: …{(at < 0 ? "" : shader.Glsl.Substring(Math.Max(0, at - 20), Math.Min(40, shader.Glsl.Length - Math.Max(0, at - 20))))}…");
        }
    }

    [TestMethod]
    public void EverySpirvArray_HasASource()
    {
        var made = ShaderCommand.All().Select(s => s.ArrayName).Order(StringComparer.Ordinal).ToList();
        var arrays = typeof(PrecompiledShaders).GetFields().Where(f => f.FieldType == typeof(uint[])).Select(f => f.Name).Order(StringComparer.Ordinal).ToList();
        CollectionAssert.AreEqual(arrays, made);
    }

    [TestMethod]
    public void Replacing_AnArray_ChangesOnlyThatArray()
    {
        const string source = "    public static readonly uint[] AVertSpirv =\n    [\n        0x00000001,\n    ];\n    // 1 words (4 bytes)\n\n    public static readonly uint[] BVertSpirv =\n    [\n        0x00000002,\n    ];\n";
        var replaced = ShaderCommand.Replace(source, "AVertSpirv", [0xABCDu, 2, 3, 4, 5, 6, 7, 8, 9]);
        Assert.AreEqual(
            "    public static readonly uint[] AVertSpirv =\n    [\n        0x0000ABCD, 0x00000002, 0x00000003, 0x00000004, 0x00000005, 0x00000006, 0x00000007, 0x00000008,\n        0x00000009,\n    ];\n\n    public static readonly uint[] BVertSpirv =\n    [\n        0x00000002,\n    ];\n",
            replaced);
    }
}
