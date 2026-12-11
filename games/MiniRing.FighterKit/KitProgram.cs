using System.Text;

namespace MiniRing.FighterKit;

/// <summary>入口（<c>vgv-fighter</c>）。中身は <see cref="Kit.Run"/>（テストも同じ入口を通る）。</summary>
internal static class KitProgram
{
    public static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false); // 日本語の説明をどの端末・パイプでも UTF-8 で
        return Kit.Run(args, Console.Out);
    }
}
