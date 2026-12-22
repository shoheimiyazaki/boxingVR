using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace MiniRing.Gimmicks;

/// <summary>会場にギミックを 1 個置く（会場のファイルの <c>Gimmicks</c> の 1 つ）。並びの順が、剛体を足す順・呼ぶ順（試合の再現がこの順に依る）。</summary>
/// <param name="Name">置いた物の名前。会場の中で重ならない。</param>
/// <param name="Use">パッケージの id（<see cref="GimmickCatalog"/>）。</param>
/// <param name="At">置き場所 [m]（X, Y, Z。リングの面の中心から）。何の点かは部品ごと: 吊り点・箱の中心。</param>
/// <param name="Yaw">Y 軸まわりの回転 [度]（<see cref="Venues.VenuePiece.YawDegrees"/> と同じ向き）。</param>
/// <param name="Cue">前触れの合図を受ける筋書き（会場の <c>Cues</c>）の名前。</param>
/// <param name="With">パッケージの値の差し替え。書いた欄だけを上書きする。</param>
public sealed record GimmickPlacement(string Name, string Use, float[] At, float Yaw = 0f, string? Cue = null, JsonObject? With = null)
{
    [JsonIgnore]
    internal string Where => $"置いた物 {Name}（{Use}）";

    internal void Check()
    {
        if (string.IsNullOrWhiteSpace(Name))
        {
            throw new ArgumentException($"置いた物（{Use}）に名前がありません。");
        }

        if (At is not { Length: 3 } || !At.All(float.IsFinite) || !float.IsFinite(Yaw) || MathF.Abs(Yaw) > 360f)
        {
            throw new ArgumentException($"{Where}: At は有限の数 3 つ、Yaw は −360〜360 度です。");
        }
    }
}
