namespace MiniRing.Presentation;

/// <summary>リプレイの画面で、1 つずつ出し入れできる表示。前半は試合に重ねる分析、後半は画面の部品。</summary>
[Flags]
public enum ReplayLayers
{
    None = 0,

    /// <summary>拳・武器の先が通った道。</summary>
    Trails = 1 << 0,

    /// <summary>打ちの速さ（直前の最高の速さ）。</summary>
    Speeds = 1 << 1,

    /// <summary>当たった所・部位・強さ。</summary>
    Hits = 1 << 2,

    /// <summary>出している技・守りの名前。</summary>
    Actions = 1 << 3,

    /// <summary>関節をつないだ骨組み。</summary>
    Skeleton = 1 << 4,

    /// <summary>手の目標（体がバネで追っている狙い）。</summary>
    Targets = 1 << 5,

    /// <summary>重心と、その真下の床・両足。</summary>
    Balance = 1 << 6,

    /// <summary>2 人の距離と、それぞれの届く距離。</summary>
    Range = 1 << 7,

    /// <summary>歩いた跡。</summary>
    Footpath = 1 << 8,

    /// <summary>顔の向き。</summary>
    Look = 1 << 9,

    /// <summary>部位ごとの残った力の図・出血・脈。</summary>
    Condition = 1 << 10,

    /// <summary>試合の HUD。</summary>
    GameHud = 1 << 16,

    /// <summary>顔の窓。</summary>
    Faces = 1 << 17,

    /// <summary>下のバーに足す、意識・スタミナなどの細いグラフ。</summary>
    Graphs = 1 << 18,

    /// <summary>下のバー。</summary>
    Bar = 1 << 19,

    /// <summary>試合に重ねる分析の全部。</summary>
    Analysis = Trails | Speeds | Hits | Actions | Skeleton | Targets | Balance | Range | Footpath | Look | Condition,

    /// <summary>最初の表示: 試合をそのまま見せ、分析は自分で足す。</summary>
    Default = GameHud | Faces | Bar,
}

/// <summary>押せる 1 行（カメラ・表示の一覧）。</summary>
/// <param name="Label">名前。</param>
/// <param name="Key">同じことをするキー（無ければ空）。</param>
/// <param name="On">今オンか・選ばれているか（null なら状態を持たない押しボタン）。</param>
/// <param name="Invoke">押したとき。</param>
/// <param name="Heading">true なら見出し（押せない）。</param>
public sealed record ReplayMenuItem(string Label, string Key, Func<bool>? On, Action Invoke, bool Heading = false)
{
    public static ReplayMenuItem Title(string label) => new(label, "", null, static () => { }, true);
}
