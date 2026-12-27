namespace MiniRing;

/// <summary>試合の状態（<see cref="BoxingGame.StateChecksum"/> に入る値）の組。</summary>
public enum StateGroup
{
    /// <summary>動く剛体（番号 = 剛体の id）: 位置・姿勢・速度。</summary>
    Body,

    /// <summary>選手（番号 = 試合の選手の順）: 受けたダメージ・クリーンヒット・死・状態。</summary>
    Fighter,

    /// <summary>頭に重ねた顔の層（番号 = 選手の順）: 埋まったセルの数・格子の版。</summary>
    Face,

    /// <summary>武器に重ねた手の格子（番号 = 武器ごとの通し番号）: 埋まったセルの数・格子の版。</summary>
    WeaponHand,

    /// <summary>試合: 赤の勝ち・青の勝ち・ラウンド。</summary>
    Match,

    /// <summary>銃の仕掛け（番号 = 武器の順）: 残り・薬室・撃った数・動く部品の位置。</summary>
    Firearm,

    /// <summary>飛んでいる弾（番号 = 撃った順）: 位置。</summary>
    Bullet,

    /// <summary>会場を這う生き物（<see cref="Gimmicks.Kinds.CrawlKind"/>）。</summary>
    Crawler,
}

/// <summary>状態の値を順に受け取る先（<see cref="BoxingGame.VisitState{TSink}"/>）。struct にして、チェックサムの道で割り当てを作らない。</summary>
public interface IStateSink
{
    public void Add(StateGroup group, int index, int field, float value);
}

/// <summary>状態の欄の名前（statedump・statediff が読む）。</summary>
public static class StateFields
{
    private static readonly string[][] Names =
    [
        ["px", "py", "pz", "qx", "qy", "qz", "qw", "vx", "vy", "vz"],
        ["damage", "cleanHits", "dead", "state"],
        ["filled", "version"],
        ["filled", "version"],
        ["redWins", "blueWins", "round", "lawless", "official"],
        ["rounds", "chambered", "shots", "action"],
        ["px", "py", "pz"],
        ["px", "py", "pz", "eaten", "mood"],
    ];

    public static string Name(StateGroup group, int field) => Names[(int)group][field];
}

/// <summary>FNV-1a 64 で状態をまとめる（<see cref="BoxingGame.StateChecksum"/> の中身。前と同じ順・同じ式）。</summary>
internal struct StateHash : IStateSink
{
    private ulong _hash;
    private bool _started;

    public readonly ulong Value => _started ? _hash : 14695981039346656037UL;

    public void Add(StateGroup group, int index, int field, float value)
    {
        if (!_started)
        {
            _hash = 14695981039346656037UL;
            _started = true;
        }

        _hash = Mix(_hash, value);
    }

    /// <summary>1 つの値を FNV-1a 64 に混ぜる（4 バイト、下位から）。</summary>
    public static ulong Mix(ulong hash, float value)
    {
        var bits = (uint)BitConverter.SingleToInt32Bits(value);
        for (var i = 0; i < 4; i++)
        {
            hash = (hash ^ ((bits >> (8 * i)) & 0xFF)) * 1099511628211UL;
        }

        return hash;
    }
}
