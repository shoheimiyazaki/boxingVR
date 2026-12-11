using System.Numerics;
using Aigis.Foundation;
using Aigis.Render;
using MiniRing.Characters;

namespace MiniRing.FighterKit;

internal static class FighterMcpRender
{
    public static byte[] Render(string root, string id, string view, int size)
    {
        if (!FighterPackage.IsValidId(id) || size is < 128 or > 1024 || view is not ("front" or "side" or "oblique"))
        {
            throw KitException.Usage("id・向き・大きさが不正です。", "Invalid id, view or size (128..1024).");
        }
        var fighter = FighterMcpData.Resolve(root, id).Character;
        try
        {
            return Gpu(fighter, view, size);
        }
        catch (Exception gpuError) when (gpuError is not OutOfMemoryException)
        {
            Console.Error.WriteLine("GPU 描画に失敗 / GPU rendering failed: " + gpuError.Message);
            if (view != "front")
            {
                throw new KitException(ExitCodes.NotAvailable, "render-unavailable", "GPU 描画に失敗し、CPU の肖像は正面だけです。", "GPU rendering failed; the CPU portrait supports only front view.");
            }
            try { return Cpu(fighter, size); }
            catch (Exception cpuError) when (cpuError is not OutOfMemoryException)
            {
                throw new KitException(ExitCodes.NotAvailable, "render-unavailable", "画像を作れません: " + cpuError.Message, "Could not render an image: " + cpuError.Message);
            }
        }
    }

    private static byte[] Gpu(FighterCharacter fighter, string view, int size)
    {
        var opponent = CharacterRoster.All.First(c => c.Id != fighter.Id);
        using var game = new BoxingGame(seed: 1, corners: CharacterBout.For(fighter, opponent, 1));
        using var renderer = new HeadlessRenderer((uint)size, (uint)size);
        var center = game.Player.ChestPosition - new Vector3(0f, 0.30f, 0f);
        var direction = Vector3.Normalize((game.Cpu.ChestPosition - game.Player.ChestPosition) with { Y = 0f });
        var side = Vector3.Cross(Vector3.UnitY, direction);
        var cameraDirection = view switch
        {
            "side" => side,
            "oblique" => Vector3.Normalize(direction + side),
            _ => direction,
        };
        var eye = center + (cameraDirection * 3.5f);
        var (projection, displayEye) = DisplaySpace.Standard.Camera(eye, center, Vector3.UnitY, 40f * MathF.PI / 180f, 1f, 0.01f, 30f);
        var rgba = renderer.RenderPrimitiveScene(ArenaLook.Background, projection, [], [], lighting: game.BuildLighting(),
            cameraPosition: displayEye, voxels: game.BuildVoxelVolumes());
        using var output = new MemoryStream();
        PngWriter.WriteRgba(output, size, size, rgba);
        return output.ToArray();
    }

    private static byte[] Cpu(FighterCharacter fighter, int size)
    {
        var image = CharacterPortraits.Build(fighter).Body;
        var rgba = new byte[size * size * 4];
        var scale = Math.Min((double)(size * 0.85) / image.Width, (double)(size * 0.85) / image.Height);
        var width = (int)(image.Width * scale);
        var height = (int)(image.Height * scale);
        var left = (size - width) / 2;
        var top = (size - height) / 2;
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var color = image.ColorAt(Math.Min(image.Width - 1, (int)(x / scale)), Math.Min(image.Height - 1, (int)(y / scale)));
                var offset = (((top + y) * size) + left + x) * 4;
                rgba[offset] = (byte)(color.X * 255);
                rgba[offset + 1] = (byte)(color.Y * 255);
                rgba[offset + 2] = (byte)(color.Z * 255);
                rgba[offset + 3] = (byte)(color.W * 255);
            }
        }
        using var output = new MemoryStream();
        PngWriter.WriteRgba(output, size, size, rgba);
        return output.ToArray();
    }
}
