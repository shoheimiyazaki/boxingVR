using System.Globalization;
using System.Numerics;
using Aigis.Render;
using MiniRing.Bots;

namespace MiniRing.Arena;

/// <summary>テストの動画のタイトル・結果の札に出す、1 つのコーナーの中身（体から出した値と、撮った引数だけ）。</summary>
/// <param name="Name">画面の名前（表示名・リングネーム）。</param>
/// <param name="Country">国（名簿のキャラクターだけ。無ければ空）。</param>
/// <param name="Textbook">教科書（ボットのスタイルの名前）。</param>
/// <param name="Gear">持つ物（武器か、はめる物）。</param>
/// <param name="HeightCm">身長 [cm]（名簿のプロフィールにあれば。無ければ 0）。</param>
internal sealed record TestCorner(string Name, string Country, string Textbook, string Gear, int HeightCm);

/// <summary>テストの動画のタイトルの札の中身。</summary>
/// <param name="Tool">道具の名前（コマンドの最初の語: video・groundlab…）。</param>
/// <param name="Red">赤コーナー。</param>
/// <param name="Blue">青コーナー。</param>
/// <param name="Rules">決まりの 1 行（時間・ラウンド・K.O. まで・レフェリー）。</param>
/// <param name="Seed">試合の種。</param>
/// <param name="Speed">撮影の速さ（<see cref="GameSpeed"/>）。</param>
internal sealed record TestBoutInfo(string Tool, TestCorner Red, TestCorner Blue, string Rules, int Seed, float Speed);

/// <summary>
/// 出血のモデル（体の版 140〜、<c>Fighter.Circulation.cs</c>）の値。読むだけで試合には触れない。
/// 戻り値を null 許容にしているのは、行を出すかの判断を描く側に残すため（今はどの体もモデルを持つので常に値がある）。
/// </summary>
internal static class FighterVitals
{
    /// <summary>失った血の割合（0..1）。</summary>
    public static float? BloodLoss(Fighter fighter) => fighter.BloodLoss;

    /// <summary>脳の酸素の蓄え（0..1）。</summary>
    public static float? BrainOxygen(Fighter fighter) => fighter.BrainOxygen;

    /// <summary>出血のモデルがある体か。</summary>
    public static bool HasCirculation => true;
}

/// <summary>出来事の帯の 1 行。</summary>
/// <param name="Time">試合の秒（hitlog・bottrace の時刻と同じ）。</param>
/// <param name="Red">赤がした出来事か（点の色。骨折・ダウンなら相手の側がした）。</param>
/// <param name="Text">中身。</param>
/// <param name="Major">重い出来事（骨折・切断・ダウン・決着。金の字）。</param>
internal readonly record struct TestEvent(float Time, bool Red, string Text, bool Major);

/// <summary>当たりの印（世界の点・ダメージ・当たった試合の秒）。</summary>
internal readonly record struct TestHitMark(Vector3 Point, float Damage, float Time, bool Red);

/// <summary>
/// テストの動画の画面のための記録: 当てた数・ダウンの数・骨折と切断（体の図）・出来事・当たりの印。毎歩の後に <see cref="Observe"/> を呼ぶ。
/// 試合の出来事の一覧を読むだけ（§1.6: 試合には触れない）。
/// </summary>
internal sealed class TestHudLedger
{
    /// <summary>出来事の帯に載せる当たりのダメージの下限（字幕の「重い一撃」と同じ量: <c>VideoMaker.BigHitDamage</c>）。</summary>
    private readonly float _majorHit;

    private readonly Dictionary<(Fighter, int), string> _limbs = [];
    private readonly List<TestEvent> _events = [];
    private readonly List<TestHitMark> _marks = [];
    private readonly HashSet<Fighter> _down = [];
    private readonly HashSet<Fighter> _dead = [];

    private readonly string _redName;
    private readonly string _blueName;

    /// <param name="majorHit">出来事の帯に載せる当たりのダメージの下限。</param>
    /// <param name="redName">赤の画面の名前（骨折・ダウンなど、体に起きた出来事の主語）。</param>
    /// <param name="blueName">青の画面の名前。</param>
    public TestHudLedger(float majorHit, string redName, string blueName)
    {
        _majorHit = majorHit;
        _redName = redName;
        _blueName = blueName;
        Bodies = new ShowBodies((f, body) => _limbs.GetValueOrDefault((f, body)));
    }

    /// <summary>体の図の読み手（折れた・切れた部位はここが覚えている）。</summary>
    public ShowBodies Bodies { get; }

    /// <summary>
    /// 試合を通して赤・青が与えたダメージ（相手の体の TotalDamage の累計）。K.O. の後は世界ごと作り直され体の TotalDamage は 0 に戻るので、
    /// 戻る前の分をここが持ち越す（結果の札が 0 になっていた）。
    /// </summary>
    public DamageDealtTally Dealt { get; } = new();

    public int RedHits { get; private set; }

    public int BlueHits { get; private set; }

    public int RedDowns { get; private set; }

    public int BlueDowns { get; private set; }

    public IReadOnlyList<TestEvent> Events => _events;

    public IReadOnlyList<TestHitMark> Marks => _marks;

    public void Observe(BoxingGame game, float time)
    {
        Dealt.Observe(game.ScoredAgainst(game.Cpu), game.ScoredAgainst(game.Player));
        // 選手どうしの当たりだけを数える（会場の NPC が打った・打たれた分は、得点にも選手の札にも入らない）。
        foreach (var hit in game.RecentHits.Where(h => IsBout(game, h.Attacker) && IsBout(game, h.Victim)))
        {
            Landed(game, hit.Attacker, hit.Point, hit.Damage, time, HitZones.Label(hit.Zone));
        }

        foreach (var hit in game.WeaponHits.Where(h => IsBout(game, h.Attacker) && IsBout(game, h.Victim)))
        {
            Landed(game, hit.Attacker, hit.Point, hit.Damage, time, HitZones.Label(hit.Zone));
        }

        foreach (var broken in game.BrokenBones.Where(b => IsBout(game, b.Victim)))
        {
            var body = broken.Body >= 0 ? broken.Body : MiniRing.Audio.Broadcast.PartId(broken.Victim, broken.Part, broken.Position);
            _limbs[(broken.Victim, body)] = "骨折";
            _events.Add(new TestEvent(time, broken.Victim != game.Player, $"BROKEN  {NameOf(game, broken.Victim)} {PartLabel(broken.Part)}", Major: true));
        }

        foreach (var sever in game.RecentSevers)
        {
            if (sever.Victim is { } cut && IsBout(game, cut) && sever.Body >= 0)
            {
                _limbs[(cut, sever.Body)] = "切断";
                _events.Add(new TestEvent(time, cut != game.Player, $"SEVERED  {NameOf(game, cut)}", Major: true));
            }
        }

        foreach (var regrowth in game.RecentRegrowths)
        {
            _limbs.Remove((regrowth.Fighter, regrowth.Body));
        }

        foreach (var fighter in new[] { game.Player, game.Cpu })
        {
            var red = fighter == game.Player;
            if (fighter.IsKnockedDown && _down.Add(fighter))
            {
                if (red)
                {
                    RedDowns++;
                }
                else
                {
                    BlueDowns++;
                }

                _events.Add(new TestEvent(time, !red, $"DOWN  {NameOf(game, fighter)}", Major: true));
            }
            else if (!fighter.IsKnockedDown)
            {
                _down.Remove(fighter);
            }

            if (fighter.IsDead && _dead.Add(fighter))
            {
                _events.Add(new TestEvent(time, !red, $"FATAL  {NameOf(game, fighter)}", Major: true));
            }
        }
    }

    /// <summary>道具が知っている出来事（K.O. の決着など）を帯に足す。</summary>
    public void Note(float time, bool red, string text) => _events.Add(new TestEvent(time, red, text, Major: true));

    private void Landed(BoxingGame game, Fighter attacker, Vector3 point, float damage, float time, string zone)
    {
        var red = attacker == game.Player;
        if (red)
        {
            RedHits++;
        }
        else
        {
            BlueHits++;
        }

        _marks.Add(new TestHitMark(point, damage, time, red));
        if (damage >= _majorHit)
        {
            _events.Add(new TestEvent(time, red, string.Create(CultureInfo.InvariantCulture, $"{zone}  {damage:0}"), Major: false));
        }
    }

    /// <summary>試合の選手か（会場の NPC でないか）。</summary>
    private static bool IsBout(BoxingGame game, Fighter fighter) => game.SeatOf(fighter) >= 0;

    private string NameOf(BoxingGame game, Fighter fighter) => fighter == game.Player ? _redName : _blueName;

    private static string PartLabel(BodyPartKind part) => part switch
    {
        BodyPartKind.UpperArm => "上腕",
        BodyPartKind.Forearm => "前腕",
        BodyPartKind.Thigh => "太もも",
        BodyPartKind.Shin => "すね",
        BodyPartKind.Head => "頭",
        BodyPartKind.Chest => "胸",
        _ => part.ToString(),
    };
}

/// <summary>
/// 体の TotalDamage（相手に与えた量）の累計。値が減ったら体が作り直された（K.O. の後など）ので、その前の最後の値を持ち越す。描画だけ（試合の計算に入れない）。
/// </summary>
internal sealed class DamageDealtTally
{
    private float _redCarry;
    private float _blueCarry;
    private float _redLast;
    private float _blueLast;

    /// <summary>今の体の TotalDamage（赤が与えた = 青の体の値、青が与えた = 赤の体の値）を見る。</summary>
    public void Observe(float redDealtNow, float blueDealtNow)
    {
        if (redDealtNow < _redLast)
        {
            _redCarry += _redLast;
        }

        if (blueDealtNow < _blueLast)
        {
            _blueCarry += _blueLast;
        }

        _redLast = redDealtNow;
        _blueLast = blueDealtNow;
    }

    public float Red(float redDealtNow) => _redCarry + redDealtNow;

    public float Blue(float blueDealtNow) => _blueCarry + blueDealtNow;
}

/// <summary>
/// テストの試合の動画（<c>video</c> の中継でない道・ドリルの動画・<c>imitate</c>）の画面: タイトルの札・試合中の選手の札と時計と出来事・結果の札。
/// 見た目はファイター・スタジオのカード（<c>games/MiniRing.Studio/FighterCard.cs</c>: 暗い紺の地・金の縁・角の丸い札）に揃える。
/// 描画だけ（試合の計算に入れない）。設計は docs/plans/TEST_VIDEO_HUD_DESIGN.md。
/// </summary>
internal sealed class TestVideoHud(int width, int height)
{
    private static readonly Vector4 Panel = new(0.045f, 0.055f, 0.09f, 0.82f);
    private static readonly Vector4 PanelEdge = new(0.93f, 0.74f, 0.25f, 0.45f);
    private static readonly Vector4 Gold = new(0.93f, 0.74f, 0.25f, 1f);
    private static readonly Vector4 White = new(0.96f, 0.97f, 1f, 1f);
    private static readonly Vector4 Muted = new(0.62f, 0.68f, 0.78f, 1f);
    private static readonly Vector4 Faint = new(0.42f, 0.47f, 0.56f, 1f);
    private static readonly Vector4 Track = new(0.14f, 0.17f, 0.25f, 1f);
    private static readonly Vector4 Hurt = new(1f, 0.55f, 0.4f, 1f);

    /// <summary>赤コーナーの色（<c>VideoMaker</c> の字幕と同じ）。</summary>
    public static readonly Vector4 Red = new(1f, 0.45f, 0.4f, 1f);

    /// <summary>青コーナーの色。</summary>
    public static readonly Vector4 Blue = new(0.5f, 0.68f, 1f, 1f);

    /// <summary>当たりの印を出す長さ [試合の s]。</summary>
    private const float MarkSeconds = 0.6f;

    /// <summary>出来事の帯に並べる数。</summary>
    private const int FeedRows = 5;

    /// <summary>720p を 1 とした大きさの倍率（解像度が変わっても同じ割合に）。</summary>
    private float S => height / 720f;

    /// <summary>選手の札の幅 [px]。</summary>
    private float CardWidth => 318f * S;

    /// <summary>
    /// 試合中の画面。<paramref name="clock"/> は時計の大きな字（残り・経過）、<paramref name="roundLabel"/> はその上の小さな字。
    /// <paramref name="viewProjection"/> は当たりの印を画面へ写す描画の行列（表示の空間）。
    /// </summary>
    public (List<ScreenTextDraw> Text, List<UiShapeDraw> Shapes) Match(BoxingGame game, TestHudLedger ledger, string red, string blue, string? redGear, string? blueGear,
        float time, string roundLabel, string clock, Matrix4x4 viewProjection)
    {
        var text = new List<ScreenTextDraw>();
        var shapes = new List<UiShapeDraw>();
        var leftBottom = FighterCard(text, shapes, game.Player, red, redGear, ledger.RedHits, ledger.RedDowns, ledger.Dealt.Red(game.ScoredAgainst(game.Cpu)), ledger.Bodies, left: true);
        var rightBottom = FighterCard(text, shapes, game.Cpu, blue, blueGear, ledger.BlueHits, ledger.BlueDowns, ledger.Dealt.Blue(game.ScoredAgainst(game.Player)), ledger.Bodies, left: false);
        Clock(text, shapes, roundLabel, clock, time);
        Feed(text, shapes, ledger, time, MathF.Max(leftBottom, rightBottom) + (10f * S));
        HitMarks(text, shapes, game, ledger, time, viewProjection);
        return (text, shapes);
    }

    /// <summary>
    /// 1 人の選手の札（左上か右上）: 名前・持つ物・与えたダメージ / 当てた数 / ダウン、意識・スタミナ（・血・脳の酸素）のバー、見えている傷。札の下の端の y を返す。
    /// </summary>
    private float FighterCard(List<ScreenTextDraw> text, List<UiShapeDraw> shapes, Fighter fighter, string name, string? gear, int hits, int downs, float dealt, ShowBodies bodies, bool left)
    {
        var s = S;
        var w = CardWidth;
        var x = left ? 14f * s : width - (14f * s) - w;
        var y = 12f * s;
        var color = left ? Red : Blue;
        var wounds = bodies.Of(fighter).Wounds().Take(2).ToArray();
        var bloodLoss = FighterVitals.BloodLoss(fighter);
        var brain = FighterVitals.BrainOxygen(fighter);
        var parts = fighter.ConsciousnessBreakdown();
        var note = fighter.IsDead ? null : ConsciousNote(parts);
        var rows = 2 + (bloodLoss is null ? 0 : 1) + (brain is null ? 0 : 1);
        var h = (66f + (rows * 21f) + (note is null ? 0f : NoteHeight) + (wounds.Length > 0 ? 6f + (wounds.Length * 17f) : 0f) + 8f) * s;
        shapes.Add(new UiShapeDraw(new Vector2(x + (w / 2f), y + (h / 2f)), new Vector2(w, h), Panel, new Vector4(10f * s), PanelEdge, 1.2f, 1f));
        shapes.Add(UiShapeDraw.Rounded(new Vector2(x + (w / 2f), y + (2.5f * s)), new Vector2(w - (20f * s), 3f * s), 1.5f * s, color));

        var pad = 14f * s;
        var nameX = left ? x + pad : x + w - pad;
        var anchor = left ? TextAnchor.Left : TextAnchor.Right;
        var farX = left ? x + w - pad : x + pad;
        var farAnchor = left ? TextAnchor.Right : TextAnchor.Left;
        text.Add(new ScreenTextDraw(name, new Vector2(nameX, y + (9f * s)), 23f * s, White, anchor));
        text.Add(new ScreenTextDraw(left ? "RED" : "BLUE", new Vector2(farX, y + (10f * s)), 13f * s, color, farAnchor));
        if (gear is { Length: > 0 })
        {
            text.Add(new ScreenTextDraw(gear, new Vector2(farX, y + (25f * s)), 13f * s, Muted, farAnchor));
        }

        // 与えたダメージ（判定と同じ量 = 相手の体の TotalDamage）・当てた数・ダウン。
        var stats = string.Create(CultureInfo.InvariantCulture, $"DMG {dealt:0}   HITS {hits}   DOWNS {downs}");
        text.Add(new ScreenTextDraw(stats, new Vector2(nameX, y + (38f * s)), 14f * s, Gold, anchor));

        var rowY = y + (66f * s);
        ConsciousRow(text, shapes, x, rowY, w, left, parts, note);
        rowY += 21f * s;
        if (note is { } why)
        {
            // 意識が立ち直れる線の下にいる訳: 脳しんとうなら抜けるまでの秒（減っていく）、酸素・脳の組織なら ✕（待っても戻らない）。
            text.Add(new ScreenTextDraw(why.Text, new Vector2(nameX, rowY - (9f * s)), 13f * s, why.Hopeless ? Hurt : Gold, anchor));
            rowY += NoteHeight * s;
        }

        StaminaRow(text, shapes, x, rowY, w, left, fighter);
        rowY += 21f * s;
        if (bloodLoss is { } loss)
        {
            Bar(text, shapes, x, rowY, w, left, "血", 1f - loss, ConsciousColor(1f - loss));
            rowY += 21f * s;
        }

        if (brain is { } oxygen)
        {
            Bar(text, shapes, x, rowY, w, left, "脳 O₂", oxygen, ConsciousColor(oxygen));
            rowY += 21f * s;
        }

        if (wounds.Length > 0)
        {
            rowY += 2f * s;
            foreach (var wound in wounds)
            {
                text.Add(new ScreenTextDraw("• " + wound, new Vector2(nameX, rowY - (8f * s)), 14f * s, Hurt, anchor));
                rowY += 17f * s;
            }
        }

        return y + h;
    }

    /// <summary>1 本のバー（0..1）: 名前・溝・帯・数字（%）。青の札は左右を反転する（帯は内側から外へ伸びる）。</summary>
    private void Bar(List<ScreenTextDraw> text, List<UiShapeDraw> shapes, float x, float rowY, float w, bool left, string label, float value, Vector4 color)
    {
        var s = S;
        var (barLeft, barWidth) = BarSpan(x, w);
        var cy = rowY;
        Label(text, x, w, rowY, label, string.Create(CultureInfo.InvariantCulture, $"{value * 100f:0}"));
        shapes.Add(UiShapeDraw.Rounded(new Vector2(barLeft + (barWidth / 2f), cy), new Vector2(barWidth, 8f * s), 4f * s, Track));
        var fill = MathF.Max(8f * s, Math.Clamp(value, 0f, 1f) * barWidth);
        var fillCenter = left ? barLeft + (fill / 2f) : barLeft + barWidth - (fill / 2f);
        shapes.Add(UiShapeDraw.Rounded(new Vector2(fillCenter, cy), new Vector2(fill, 8f * s), 4f * s, value <= 0.001f ? Track : color));
    }

    /// <summary>意識の訳の 1 行の高さ（札の単位）。</summary>
    private const float NoteHeight = 18f;

    /// <summary>
    /// 意識の行: バーは今の意識、その奥の淡いバーは脳しんとうが全部抜けたら届く上限（脳の組織 × 脳の酸素の働き）、細い縦の線は立ち直れる線。
    /// 意識が 0 でも上限が満ちていれば「脳しんとうで押さえられているだけ（待てば戻る）」と見える。待っても戻らないときは数字の所が ✕。
    /// </summary>
    private void ConsciousRow(List<ScreenTextDraw> text, List<UiShapeDraw> shapes, float x, float rowY, float w, bool left, ConsciousnessParts parts, ConsciousnessNote? note)
    {
        var s = S;
        var (barLeft, barWidth) = BarSpan(x, w);
        var value = parts.Consciousness;
        Label(text, x, w, rowY, "意識", note is { Hopeless: true } ? "✕" : string.Create(CultureInfo.InvariantCulture, $"{value * 100f:0}"));
        shapes.Add(UiShapeDraw.Rounded(new Vector2(barLeft + (barWidth / 2f), rowY), new Vector2(barWidth, 8f * s), 4f * s, Track));
        float Center(float fill) => left ? barLeft + (fill / 2f) : barLeft + barWidth - (fill / 2f);
        var ceiling = Math.Clamp(parts.Clear, 0f, 1f);
        if (ceiling > value + 0.005f)
        {
            var ghost = MathF.Max(8f * s, ceiling * barWidth);
            var tint = ConsciousColor(ceiling);
            shapes.Add(UiShapeDraw.Rounded(new Vector2(Center(ghost), rowY), new Vector2(ghost, 8f * s), 4f * s, tint with { W = 0.28f }));
        }

        if (value > 0.001f)
        {
            var fill = MathF.Max(8f * s, Math.Clamp(value, 0f, 1f) * barWidth);
            shapes.Add(UiShapeDraw.Rounded(new Vector2(Center(fill), rowY), new Vector2(fill, 8f * s), 4f * s, ConsciousColor(value)));
        }

        var lineX = left ? barLeft + (parts.RecoverLine * barWidth) : barLeft + barWidth - (parts.RecoverLine * barWidth);
        shapes.Add(UiShapeDraw.Rounded(new Vector2(lineX, rowY), new Vector2(1.5f * s, 13f * s), 0.75f * s, White with { W = 0.7f }));
    }

    /// <summary>意識の訳の 1 行（文と、待っても戻らないか）。</summary>
    internal readonly record struct ConsciousnessNote(string Text, bool Hopeless);

    /// <summary>
    /// 意識が立ち直れる線の下にいる訳（線より上なら null）。脳しんとうは今の量と、抜けて線へ届くまでの秒（毎秒減る）。
    /// 脳へ届く酸素・脳の組織が足かせなら ✕ と、今の値と要る値（待っても戻らない）。読む値は <see cref="Fighter.ConsciousnessBreakdown"/> だけ。
    /// </summary>
    internal static ConsciousnessNote? ConsciousNote(ConsciousnessParts p)
    {
        var c = CultureInfo.InvariantCulture;
        if (p.Limiter == "none")
        {
            return null;
        }

        if (p.Limiter == "concussion")
        {
            return new ConsciousnessNote(string.Create(c, $"脳しんとう {p.Concussion:0.00}  立てるまで {MathF.Ceiling(p.WaitSeconds):0} 秒"), false);
        }

        // 脳しんとうが抜けても線に届かない: 脳の組織が線より下か、脳へ届く酸素が 0 から戻すのに要る量より少なければ、待っても戻らない。
        if (p.BrainTissue < p.RecoverLine)
        {
            return new ConsciousnessNote(string.Create(c, $"✕ 戻らない: 脳の組織 {p.BrainTissue * 100f:0}%（要る {p.RecoverLine * 100f:0}%）"), true);
        }

        return p.BrainSupply < p.SupplyToWake
            ? new ConsciousnessNote(string.Create(c, $"✕ 戻らない: 脳へ届く酸素 {p.BrainSupply * 100f:0}%（要る {p.SupplyToWake * 100f:0}%）"), true)
            : new ConsciousnessNote(string.Create(c, $"脳の酸素が戻っている  脳 O₂ {p.BrainOxygen * 100f:0}%（届く {p.BrainSupply * 100f:0}%）"), false);
    }

    /// <summary>スタミナの行: 中継と同じメーター（鈍る・危ないの区域、尽きかけの点滅。<see cref="TvHud.StaminaBar(Vector2, float, float, Fighter)"/>）。</summary>
    private void StaminaRow(List<ScreenTextDraw> text, List<UiShapeDraw> shapes, float x, float rowY, float w, bool left, Fighter fighter)
    {
        var (barLeft, barWidth) = BarSpan(x, w);
        Label(text, x, w, rowY, "スタミナ", string.Create(CultureInfo.InvariantCulture, $"{fighter.Stamina * 100f:0}"));
        shapes.AddRange(TvHud.StaminaBar(new Vector2(barLeft, rowY), barWidth, 8f * S, fighter));
    }

    private (float Left, float Width) BarSpan(float x, float w) => (x + (74f * S), w - (74f * S) - (50f * S));

    private void Label(List<ScreenTextDraw> text, float x, float w, float rowY, string label, string value)
    {
        var s = S;
        text.Add(new ScreenTextDraw(label, new Vector2(x + (14f * s), rowY - (8f * s)), 13f * s, Muted));
        text.Add(new ScreenTextDraw(value, new Vector2(x + w - (14f * s), rowY - (9f * s)), 15f * s, White, TextAnchor.Right));
    }

    /// <summary>残りの割合の色（多い = 緑、半分を切ると金、3 割を切ると赤。見分けやすさだけで、体の決まりの閾値ではない）。</summary>
    private static Vector4 ConsciousColor(float value) => value >= 0.6f ? new Vector4(0.5f, 0.88f, 0.62f, 1f) : value >= 0.3f ? Gold : new Vector4(1f, 0.38f, 0.3f, 1f);

    /// <summary>上の真ん中の時計: ラウンド（または TEST）・大きな時計・試合の秒（小数 1 桁。道具の時刻と照らす数）。</summary>
    private void Clock(List<ScreenTextDraw> text, List<UiShapeDraw> shapes, string roundLabel, string clock, float time)
    {
        var s = S;
        var cx = width * 0.5f;
        var w = 150f * s;
        var h = 74f * s;
        var y = 12f * s;
        shapes.Add(new UiShapeDraw(new Vector2(cx, y + (h / 2f)), new Vector2(w, h), Panel, new Vector4(10f * s), PanelEdge, 1.2f, 1f));
        text.Add(new ScreenTextDraw(roundLabel, new Vector2(cx, y + (6f * s)), 13f * s, Gold, TextAnchor.Center));
        text.Add(new ScreenTextDraw(clock, new Vector2(cx, y + (20f * s)), 32f * s, White, TextAnchor.Center));
        text.Add(new ScreenTextDraw(string.Create(CultureInfo.InvariantCulture, $"t = {time:0.0} s"), new Vector2(cx, y + (54f * s)), 13f * s, Muted, TextAnchor.Center));
    }

    /// <summary>右の出来事の帯: 直近の出来事（試合の秒・誰が・何を）。新しいものほど下。</summary>
    private void Feed(List<ScreenTextDraw> text, List<UiShapeDraw> shapes, TestHudLedger ledger, float time, float top)
    {
        var events = ledger.Events;
        var recent = events.Skip(Math.Max(0, events.Count - FeedRows)).ToArray(); // 毎コマ全部をなめない（出来事は時刻の順に足される）
        if (recent.Length == 0)
        {
            return;
        }

        var s = S;
        var w = 232f * s;
        var x = width - (14f * s) - w;
        var rowH = 19f * s;
        var h = (recent.Length * rowH) + (10f * s);
        shapes.Add(UiShapeDraw.Rounded(new Vector2(x + (w / 2f), top + (h / 2f)), new Vector2(w, h), 8f * s, Panel with { W = 0.6f }));
        var y = top + (5f * s);
        foreach (var e in recent)
        {
            var age = time - e.Time;
            var fresh = age < 1.5f ? 1f : 0.7f;
            var color = e.Red ? Red : Blue;
            shapes.Add(UiShapeDraw.Rounded(new Vector2(x + (12f * s), y + (rowH / 2f)), new Vector2(7f * s, 7f * s), 3.5f * s, color));
            text.Add(new ScreenTextDraw(string.Create(CultureInfo.InvariantCulture, $"{e.Time,5:0.0}"), new Vector2(x + (22f * s), y + (2f * s)), 14f * s, Faint));
            text.Add(new ScreenTextDraw(e.Text, new Vector2(x + (66f * s), y + (1f * s)), 15f * s, (e.Major ? Gold : White) with { W = fresh }));
            y += rowH;
        }
    }

    /// <summary>当たりの印: 当たった点に、ダメージに比例した輪（広がって消える）と数字。</summary>
    private void HitMarks(List<ScreenTextDraw> text, List<UiShapeDraw> shapes, BoxingGame game, TestHudLedger ledger, float time, Matrix4x4 viewProjection)
    {
        var s = S;
        var screen = new Vector2(width, height);
        for (var i = ledger.Marks.Count - 1; i >= 0; i--)
        {
            var mark = ledger.Marks[i];
            var age = time - mark.Time;
            if (age > MarkSeconds)
            {
                break;
            }

            if (age < 0f || mark.Damage < 1f || !Camera.TryWorldToScreen(viewProjection, game.Display.Point(mark.Point), screen, out var pixel))
            {
                continue;
            }

            var fade = 1f - (age / MarkSeconds);
            var color = (mark.Red ? Red : Blue) with { W = fade };
            var size = (14f + MathF.Min(40f, mark.Damage * 1.2f) + (age * 50f)) * s;
            shapes.Add(UiShapeDraw.Outline(pixel, new Vector2(size, size), size, color, 2.5f * s));
            if (mark.Damage >= 5f)
            {
                text.Add(new ScreenTextDraw(string.Create(CultureInfo.InvariantCulture, $"{mark.Damage:0}"), pixel + new Vector2(size * 0.5f, -size * 0.5f - (age * 20f * s)), 18f * s, White with { W = fade }));
            }
        }
    }

    /// <summary>タイトルの札（<paramref name="fade"/> 0..1 で現れる）。</summary>
    public (List<ScreenTextDraw> Text, List<UiShapeDraw> Shapes) Title(TestBoutInfo info, float fade)
    {
        var s = S;
        var text = new List<ScreenTextDraw>();
        var shapes = new List<UiShapeDraw>
        {
            new(new Vector2(width * 0.5f, height * 0.5f), new Vector2(width, height), new Vector4(0f, 0f, 0f, 0.55f * fade)),
        };
        var cx = width * 0.5f;
        text.Add(new ScreenTextDraw("TEST BOUT", new Vector2(cx, 70f * s), 18f * s, Fade(Gold, fade), TextAnchor.Center));
        text.Add(new ScreenTextDraw(info.Tool, new Vector2(cx, 94f * s), 15f * s, Fade(Muted, fade), TextAnchor.Center));
        var cardW = 420f * s;
        var cardH = 250f * s;
        var top = 150f * s;
        CornerCard(text, shapes, info.Red, cx - (40f * s) - cardW, top, cardW, cardH, Red, fade);
        CornerCard(text, shapes, info.Blue, cx + (40f * s), top, cardW, cardH, Blue, fade);
        text.Add(new ScreenTextDraw("VS", new Vector2(cx, top + (cardH / 2f) - (22f * s)), 40f * s, Fade(White, fade), TextAnchor.Center));

        // 下の帯: 決まりと、撮り直しに要る数（種・版・速さ）。
        var stripY = top + cardH + (40f * s);
        var stripW = 900f * s;
        shapes.Add(new UiShapeDraw(new Vector2(cx, stripY + (36f * s)), new Vector2(stripW, 72f * s), Fade(Panel, fade), new Vector4(10f * s), Fade(PanelEdge, fade), 1.2f, 1f));
        text.Add(new ScreenTextDraw(info.Rules, new Vector2(cx, stripY + (12f * s)), 20f * s, Fade(White, fade), TextAnchor.Center));
        text.Add(new ScreenTextDraw(string.Create(CultureInfo.InvariantCulture,
            $"seed {info.Seed}   ·   body v{Fighter.PhysicsVersion}   ·   logic v{BoxerBot.LogicVersion}   ·   speed ×{info.Speed:0.##}{(FighterVitals.HasCirculation ? "   ·   bleeding on" : "")}"),
            new Vector2(cx, stripY + (42f * s)), 16f * s, Fade(Muted, fade), TextAnchor.Center));
        return (text, shapes);
    }

    private void CornerCard(List<ScreenTextDraw> text, List<UiShapeDraw> shapes, TestCorner corner, float x, float y, float w, float h, Vector4 color, float fade)
    {
        var s = S;
        shapes.Add(new UiShapeDraw(new Vector2(x + (w / 2f), y + (h / 2f)), new Vector2(w, h), Fade(Panel, fade), new Vector4(14f * s), Fade(PanelEdge, fade), 1.5f, 1f));
        shapes.Add(UiShapeDraw.Rounded(new Vector2(x + (w / 2f), y + (3f * s)), new Vector2(w - (28f * s), 4f * s), 2f * s, Fade(color, fade)));
        var px = x + (24f * s);
        text.Add(new ScreenTextDraw(color == Red ? "RED CORNER" : "BLUE CORNER", new Vector2(px, y + (20f * s)), 14f * s, Fade(color, fade)));
        text.Add(new ScreenTextDraw(corner.Name, new Vector2(px, y + (42f * s)), MathF.Min(40f, 560f / MathF.Max(1f, corner.Name.Length)) * s, Fade(White, fade)));
        var rows = new List<(string Key, string Value)>();
        if (corner.Country.Length > 0)
        {
            rows.Add(("国", corner.Country));
        }

        rows.Add(("教科書", corner.Textbook));
        rows.Add(("持つ物", corner.Gear));
        if (corner.HeightCm > 0)
        {
            rows.Add(("身長", string.Create(CultureInfo.InvariantCulture, $"{corner.HeightCm} cm")));
        }

        var rowY = y + (104f * s);
        foreach (var (key, value) in rows)
        {
            text.Add(new ScreenTextDraw(key, new Vector2(px, rowY), 16f * s, Fade(Muted, fade)));
            text.Add(new ScreenTextDraw(value, new Vector2(px + (96f * s), rowY - (1f * s)), 19f * s, Fade(White, fade)));
            rowY += 34f * s;
        }
    }

    /// <summary>結果の札の 1 列の中身。</summary>
    internal sealed record ResultColumn(string Name, float Dealt, int Hits, int Downs, float Consciousness, float? BloodLoss, IReadOnlyList<string> Wounds, bool Dead);

    /// <summary>
    /// 結果の札: 勝敗・決まり方・試合の秒、左右の列（与えたダメージ・当てた数・ダウン・終わりの意識・失った血・傷）、終わりのチェックサム。
    /// </summary>
    public (List<ScreenTextDraw> Text, List<UiShapeDraw> Shapes) Result(int winner, string? finish, float matchSeconds, ResultColumn red, ResultColumn blue, ulong checksum, int seed, float fade)
    {
        var s = S;
        var cx = width * 0.5f;
        var text = new List<ScreenTextDraw>();
        var shapes = new List<UiShapeDraw>
        {
            new(new Vector2(cx, height * 0.5f), new Vector2(width, height), new Vector4(0f, 0f, 0f, 0.6f * fade)),
        };
        var verdict = winner == 0 ? "DRAW" : $"{(winner > 0 ? red.Name : blue.Name)} WINS";
        var verdictColor = winner > 0 ? Red : winner < 0 ? Blue : Gold;
        text.Add(new ScreenTextDraw("RESULT", new Vector2(cx, 46f * s), 18f * s, Fade(Gold, fade), TextAnchor.Center));
        text.Add(new ScreenTextDraw(verdict, new Vector2(cx, 70f * s), 56f * s, Fade(verdictColor, fade), TextAnchor.Center));
        var method = finish is { Length: > 0 } ? finish.Split("  ")[0] : "DECISION（与えたダメージ）";
        text.Add(new ScreenTextDraw(string.Create(CultureInfo.InvariantCulture, $"{method}   ·   {matchSeconds:0.0} s"), new Vector2(cx, 138f * s), 20f * s, Fade(White, fade), TextAnchor.Center));

        var colW = 420f * s;
        var colH = 330f * s;
        var top = 186f * s;
        ResultCard(text, shapes, red, cx - (20f * s) - colW, top, colW, colH, Red, winner > 0, fade);
        ResultCard(text, shapes, blue, cx + (20f * s), top, colW, colH, Blue, winner < 0, fade);
        var footY = top + colH + (18f * s);
        shapes.Add(UiShapeDraw.Rounded(new Vector2(cx, footY + (13f * s)), new Vector2(620f * s, 30f * s), 8f * s, Fade(Panel, fade)));
        text.Add(new ScreenTextDraw(string.Create(CultureInfo.InvariantCulture,
            $"checksum {checksum:x16}   ·   seed {seed}   ·   body v{Fighter.PhysicsVersion}   ·   logic v{BoxerBot.LogicVersion}"),
            new Vector2(cx, footY + (4f * s)), 16f * s, Fade(Muted, fade), TextAnchor.Center));
        return (text, shapes);
    }

    private void ResultCard(List<ScreenTextDraw> text, List<UiShapeDraw> shapes, ResultColumn c, float x, float y, float w, float h, Vector4 color, bool won, float fade)
    {
        var s = S;
        shapes.Add(new UiShapeDraw(new Vector2(x + (w / 2f), y + (h / 2f)), new Vector2(w, h), Fade(Panel, fade), new Vector4(14f * s), Fade(won ? Gold : PanelEdge, fade), won ? 2.5f : 1.5f, 1f));
        shapes.Add(UiShapeDraw.Rounded(new Vector2(x + (w / 2f), y + (3f * s)), new Vector2(w - (28f * s), 4f * s), 2f * s, Fade(color, fade)));
        var px = x + (24f * s);
        text.Add(new ScreenTextDraw(c.Name, new Vector2(px, y + (18f * s)), 28f * s, Fade(White, fade)));
        if (won)
        {
            text.Add(new ScreenTextDraw("WIN", new Vector2(x + w - (24f * s), y + (24f * s)), 18f * s, Fade(Gold, fade), TextAnchor.Right));
        }
        else if (c.Dead)
        {
            text.Add(new ScreenTextDraw("DEAD", new Vector2(x + w - (24f * s), y + (24f * s)), 18f * s, Fade(Hurt, fade), TextAnchor.Right));
        }

        var rows = new List<(string Key, string Value)>
        {
            ("与えたダメージ", string.Create(CultureInfo.InvariantCulture, $"{c.Dealt:0}")),
            ("当てた数", c.Hits.ToString(CultureInfo.InvariantCulture)),
            ("ダウン", c.Downs.ToString(CultureInfo.InvariantCulture)),
            ("終わりの意識", string.Create(CultureInfo.InvariantCulture, $"{c.Consciousness * 100f:0} %")),
        };
        if (c.BloodLoss is { } loss)
        {
            rows.Add(("失った血", string.Create(CultureInfo.InvariantCulture, $"{loss * 100f:0} %")));
        }

        var rowY = y + (66f * s);
        foreach (var (key, value) in rows)
        {
            text.Add(new ScreenTextDraw(key, new Vector2(px, rowY), 16f * s, Fade(Muted, fade)));
            text.Add(new ScreenTextDraw(value, new Vector2(x + w - (24f * s), rowY - (2f * s)), 21f * s, Fade(White, fade), TextAnchor.Right));
            rowY += 30f * s;
        }

        rowY += 6f * s;
        foreach (var wound in c.Wounds.Take(4))
        {
            text.Add(new ScreenTextDraw("• " + wound, new Vector2(px, rowY), 15f * s, Fade(Hurt, fade)));
            rowY += 21f * s;
        }

        if (c.Wounds.Count == 0)
        {
            text.Add(new ScreenTextDraw("見える傷なし", new Vector2(px, rowY), 15f * s, Fade(Faint, fade)));
        }
    }

    private static Vector4 Fade(Vector4 color, float fade) => color with { W = color.W * fade };
}
