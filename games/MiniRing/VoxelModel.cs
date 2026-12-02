namespace MiniRing;

public enum VoxelModel { Full, Lite }

/// <summary>The host's default for new matches. Replay always supplies its recorded model explicitly.</summary>
public static class VoxelModelSelection
{
    private const string Flag = "--voxel-model";
    private static readonly AsyncLocal<VoxelModel> Selected = new();
    public static VoxelModel Current => Selected.Value;

    public static void Take(ref string[] args)
    {
        var index = Array.IndexOf(args, Flag);
        if (index < 0)
        {
            return;
        }

        if (index + 1 >= args.Length || Array.LastIndexOf(args, Flag) != index)
        {
            throw new ArgumentException($"{Flag} は full または lite を 1 回だけ指定してください。");
        }

        Selected.Value = args[index + 1] switch
        {
            "full" => VoxelModel.Full,
            "lite" => VoxelModel.Lite,
            _ => throw new ArgumentException($"{Flag} は full または lite を指定してください。"),
        };
        args = [.. args[..index], .. args[(index + 2)..]];
    }
}
