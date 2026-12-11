using System.Text;

namespace MiniRing.FighterKit;

/// <summary>入口（<c>vgv-fighter</c>）。中身は <see cref="Kit.Run"/>（テストも同じ入口を通る）。</summary>
internal static class KitProgram
{
    public static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false); // 日本語の説明をどの端末・パイプでも UTF-8 で
        if (args.Length >= 1 && args[0] == "mcp")
        {
            var studio = StudioMode.Auto;
            if (args.Length == 3 && args[1] == "--studio" && Enum.TryParse(args[2], true, out StudioMode parsed)) { studio = parsed; }
            else if (args.Length != 1)
            {
                Console.Error.WriteLine("使い方 / usage: vgv-fighter mcp [--studio auto|always|never]");
                return 2;
            }
            StudioClient.Mode = studio;
            FighterMcpServer.RunAsync().GetAwaiter().GetResult();
            return 0;
        }
        return Kit.Run(args, Console.Out);
    }
}
