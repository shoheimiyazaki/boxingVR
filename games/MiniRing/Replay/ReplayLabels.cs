namespace MiniRing.Replay;

/// <summary>リプレイの画面に出す、武器の型の和名（表に無い型は元の名前のまま出す）。</summary>
public static class ReplayLabels
{
    public static string Form(string name) => name switch
    {
        "shomen" => "正面斬り",
        "kesa" => "袈裟斬り",
        "gyaku-kesa" => "逆袈裟",
        "kiriage" => "斬り上げ",
        "kiri-oroshi" => "斬り下ろし",
        "yoko-barai" => "横払い",
        "nuki-do" => "抜き胴",
        "tsuki" => "突き",
        "kote" => "小手",
        "kote-men" => "小手面",
        "hiki-men" => "引き面",
        "harai-men" => "払い面",
        "gaeshi" => "返し",
        "yoko-uchi" => "横打ち",
        "uchi-oroshi" => "打ち下ろし",
        "ashi-barai" => "足払い",
        "gyakufu" => "逆風",
        "chop" => "打ち込み",
        "chop-left" => "左の打ち込み",
        "chop-right" => "右の打ち込み",
        "butt" => "柄打ち",
        "snap" => "返し打ち",
        "oberhau" => "オーバーハウ",
        "unterhau" => "ウンターハウ",
        "zornhau" => "ツォルンハウ",
        "zwerchhau" => "ツヴェルヒハウ",
        "krumphau" => "クルンプハウ",
        "schielhau" => "シールハウ",
        "scheitelhau" => "シャイテルハウ",
        "stich" => "シュティヒ",
        _ => name,
    };
}
