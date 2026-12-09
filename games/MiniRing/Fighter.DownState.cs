namespace MiniRing;

/// <summary>
/// 倒れ・起き上がりの状態の持ち主（L3a、P6 V10 の②、2026-12-10）。意識・体の張り・ダウンの数え・起き上がりの高さはここだけが書く。
/// 脚の制御・腕の制御（L3b）は <see cref="Fighter.Rise"/>・<see cref="Fighter.StaysDown"/> の読み取りだけを使い、これらの private を直接読まない。
/// 試合の規則（L6）は <see cref="Fighter.IsKnockedDown"/>・<see cref="Fighter.DownTime"/> を読む。
/// </summary>
public sealed partial class Fighter
{
    /// <summary>死んだ・投げで起き上がれない体は、もう起き上がらない（外れない）。</summary>
    private bool _stayDown;

    /// <summary>
    /// 脚が体を支えられなくなって倒れた（<see cref="TickStanding"/>）。<see cref="_stayDown"/> と同じく起き上がらないが、体が再生して脚が戻れば
    /// （<see cref="Regrow"/> で <see cref="CanStand"/> が真に戻れば）外れる。死・投げ倒しの「起き上がらない」は外れない。
    /// </summary>
    private bool _legsGaveOut;

    /// <summary>審判がダウンを取った（<see cref="IsKnockedDown"/> の元）。</summary>
    private bool _counted;

    /// <summary>立っていない（倒れた・起き上がり中）時間 [s]。</summary>
    private float _onFloorTime;

    /// <summary>今、腰を上げようとしている高さ（読み出しは <see cref="Rise"/>）。</summary>
    private float _rise = 1f;
}
