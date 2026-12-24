using System.Text.Json;
using MiniRing.Voxels;

namespace MiniRing.Venues;

/// <summary>
/// 会場の NPC 1 人の見た目: 体格・顔・服。体格は選手と同じ <see cref="BodyBuild"/>（大きい・太い体は重く強い: CLAUDE.md §1.7）、顔はキャラクターファイルの <c>face</c> と同じ書き方
/// （<see cref="FaceSpec.FromJson"/>）、服は色と小物（<see cref="Clothes"/>、見た目だけ）。
/// </summary>
/// <param name="Height">身長（基準の体の倍率）。</param>
/// <param name="Arms">腕の長さ（同）。</param>
/// <param name="Legs">脚の長さ（同）。</param>
/// <param name="Muscle">胴・腕・脚の太さ（同）。</param>
/// <param name="Face">顔。無ければ名前（席の番号）から決まる顔。</param>
/// <param name="Clothes">服。無ければ役の既定。</param>
public sealed record CrowdLook(float Height = 1f, float Arms = 1f, float Legs = 1f, float Muscle = 1f, JsonElement? Face = null, Clothes? Clothes = null)
{
    internal BodyBuild Build => new(Height, Arms, Legs, Muscle);

    /// <summary>顔の定義（<paramref name="name"/> は足りない部位を決める名前）。</summary>
    internal FaceSpec FaceOf(string name) => Face is { } face ? FaceSpec.FromJson(face, name) : FaceSpec.For(name);

    internal void Validate(string where)
    {
        try
        {
            _ = Build.Validate();
            _ = FaceOf("npc");
            _ = Clothes?.Validate();
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidDataException)
        {
            throw new ArgumentException($"{where}: 見た目が読めません: {ex.Message}", ex);
        }
    }

    public bool Equals(CrowdLook? other) => other is not null && (Height, Arms, Legs, Muscle, Clothes) == (other.Height, other.Arms, other.Legs, other.Muscle, other.Clothes)
        && Face.HasValue == other.Face.HasValue && (Face is not { } face || JsonElement.DeepEquals(face, other.Face!.Value));

    public override int GetHashCode() => HashCode.Combine(Height, Arms, Legs, Muscle, Clothes);
}
