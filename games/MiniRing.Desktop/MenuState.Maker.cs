using System.Globalization;
using System.Numerics;
using System.Text.Json;
using MiniRing.Characters;
using MiniRing.Voxels;

namespace MiniRing.Desktop;

/// <summary>作成画面のタブ（左の列）。</summary>
internal enum MakerTab { Basic, Parts, Dimensions }

/// <summary>作成画面の行の種類: 文字の入力・◀ ▶ で選ぶ・スライダー（◀ ▶ とバーのドラッグ）。</summary>
internal enum MakerRowKind { Text, Choice, Slider }

/// <summary>作成画面の行 1 つ（<see cref="Key"/> は値の持ち主を指す名前）。</summary>
internal sealed record MakerRow(string Key, string Label, MakerRowKind Kind);

/// <summary>作成画面で作っている人の行き先: 名簿（ユーザーのフォルダ）・キャンペーンの新しい選手・キャンペーンの選手の作り変え。</summary>
internal enum MakerTarget { Roster, NewBoxer, Remake }

/// <summary>作成画面の右下のボタン（行の並び）。</summary>
internal enum MakerButton { RandomAll, RandomFace, RandomName, RandomBody, Save, Back }

/// <summary>作成画面の配置（設計の画面 640 × 464）。描画（<see cref="MenuView"/>）と指す位置の判定（<see cref="MenuState"/>）が同じ値を使う。</summary>
internal static class MakerLayout
{
    public const int VisibleRows = 11;
    public static readonly Vector2 RowSize = new(318f, 20f);
    public static Vector2 RowCenter(int visibleIndex) => new(172f, 140f + (visibleIndex * 21f));

    public static readonly Vector2 TabSize = new(102f, 22f);
    public static Vector2 TabCenter(int tab) => new(66f + (tab * 104f), 112f);

    /// <summary>行の ◀ ▶（<paramref name="side"/> は −1 = ◀、+1 = ▶）。</summary>
    public static Vector2 Arrow(int visibleIndex, int side) => new(side < 0 ? 152f : 322f, RowCenter(visibleIndex).Y);

    /// <summary>スライダーのバー（左端の x と幅）。</summary>
    public const float BarLeft = 172f;
    public const float BarWidth = 90f;
    public static Vector2 BarCenter(int visibleIndex) => new(BarLeft + (BarWidth / 2f), RowCenter(visibleIndex).Y);
    public static Vector2 BarHitSize => new(BarWidth + 10f, 20f);

    /// <summary>バーの x から 0〜1。</summary>
    public static float BarFraction(float x) => Math.Clamp((x - BarLeft) / BarWidth, 0f, 1f);

    public static readonly Vector2 ButtonSize = new(88f, 28f);
    public static Vector2 ButtonCenter(int index) => new(384f + ((index % 3) * 94f), 338f + ((index / 3) * 34f));

    /// <summary>頭の絵の枠（正面・斜め）。</summary>
    public static readonly Vector2 PreviewSize = new(138f, 156f);
    public static Vector2 PreviewCenter(int view) => new(415f + (view * 144f), 176f);
}

/// <summary>
/// 作成画面（ファイター作成、2026-12-19）: ランダム生成（<see cref="CharacterGenerator"/>）か手で、顔・名前・体格を決めてユーザーのフォルダへ保存する。
/// 状態は純粋（描画・ファイル・音を持たない。保存は殻 <see cref="MatchMenu"/> が <see cref="MenuAction.SaveFighter"/> で受けて行う）。
/// 作る物は下書き（<see cref="CharacterDraft"/>）で、保存の形は名簿のファイルそのもの（ブラウザのキャラメイク <c>miniring-arena maker</c> と同じ）。
/// 顔・名前は見た目と名札だけ（強さは体格から。§1.7）。教育は教科書を選ぶだけ（§1.8）。
/// </summary>
internal sealed partial class MenuState
{
    /// <summary>名前などの欄の文字数の上限。</summary>
    public const int MakerTextLimit = 24;

    private static readonly string[] PartCategories = ["hair", "brows", "eyes", "nose", "mouth", "jaw", "ears", "beard", "browridge"];

    private static readonly Dictionary<string, string> CategoryLabels = new Dictionary<string, string>
    {
        ["hair"] = "髪型", ["brows"] = "眉", ["eyes"] = "目", ["nose"] = "鼻", ["mouth"] = "口", ["jaw"] = "輪郭（あご）", ["ears"] = "耳", ["beard"] = "ひげ", ["browridge"] = "眉の張り出し",
    };

    private static readonly Lazy<IReadOnlyList<Vector3>> SkinRamp = new(() =>
        [.. CharacterMaker.Roots.SelectMany(r => r.Skins).Distinct().OrderBy(c => (0.2126f * c.X) + (0.7152f * c.Y) + (0.0722f * c.Z))]);

    private static readonly IReadOnlyList<MakerRow> BasicRows =
    [
        new("name", "名前", MakerRowKind.Text), new("reading", "読み（カタカナ）", MakerRowKind.Text), new("hud", "画面の名前", MakerRowKind.Text),
        new("country", "国", MakerRowKind.Choice), new("root", "顔のルーツ", MakerRowKind.Choice), new("bodyType", "体型", MakerRowKind.Choice),
        new("height", "身長 cm", MakerRowKind.Slider), new("weight", "体重 kg", MakerRowKind.Slider), new("textbook", "教科書（戦い方）", MakerRowKind.Choice),
    ];

    private static readonly IReadOnlyList<MakerRow> PartRows =
    [
        .. PartCategories.Select(c => new MakerRow("part:" + c, CategoryLabels[c], MakerRowKind.Choice)),
        new("skin", "肌の色", MakerRowKind.Slider), new("hairColor", "髪の色", MakerRowKind.Choice), new("irisColor", "瞳の色", MakerRowKind.Choice),
    ];

    private static readonly IReadOnlyList<MakerRow> DimensionRows =
        [.. FaceParts.Fields.Select(f => new MakerRow("dim:" + f.Key, f.Label, MakerRowKind.Slider))];

    private ulong _makerSeed = 1;
    private string _makerIdBase = "fighter";
    private string _makerPreviewKey = "";
    private string? _makerDrag;

    /// <summary>作っている下書き（ページを開いた最初にランダムで作る）。</summary>
    public CharacterDraft? MakerDraft { get; private set; }

    public MakerTab MakerTabNow { get; private set; }

    /// <summary>左の列のカーソルの行（<see cref="MakerOnButtons"/> が false のとき）。</summary>
    public int MakerIndex { get; private set; }

    public int MakerFirst { get; private set; }

    /// <summary>カーソルが右下のボタンにあるか、そのボタンの位置（0〜5: <see cref="MakerButton"/>）。</summary>
    public bool MakerOnButtons { get; private set; }

    public int MakerButtonIndex { get; private set; }

    /// <summary>文字の入力中（名前・読み・画面の名前の欄）。入力中は矢印・WASD・Q/E を方向に数えない。</summary>
    public bool MakerEditing { get; private set; }

    /// <summary>顔のひな形のルーツ（null = おまかせ: ランダムのたびにルーツも選ぶ）。</summary>
    public string? MakerRootId { get; private set; }

    /// <summary>顔・体を変えるたびに増える番号（頭の絵の作り直しの合図）。</summary>
    public int MakerRevision { get; private set; }

    public IReadOnlyList<MakerRow> MakerRows => MakerRowsOf(MakerTabNow);

    private static IReadOnlyList<MakerRow> MakerRowsOf(MakerTab tab) => tab switch
    {
        MakerTab.Basic => BasicRows,
        MakerTab.Parts => PartRows,
        _ => DimensionRows,
    };

    /// <summary>乱数の種の初め（殻が時計から入れる。試合の計算には入らない。テストは固定）。</summary>
    public void SeedMaker(ulong seed) => _makerSeed = seed;

    private ulong NextMakerSeed()
    {
        _makerSeed = unchecked((_makerSeed * 6364136223846793005UL) + 1442695040888963407UL);
        return _makerSeed;
    }

    private IReadOnlyCollection<string> TakenIds => [.. Roster.Select(c => c.Id)];

    /// <summary>作っている人の行き先。</summary>
    public MakerTarget MakerFor { get; private set; }

    private (CharacterDraft? Draft, string IdBase, string? Root) _rosterMaker = (null, "fighter", null); // キャンペーンの人を作る間、名簿用の作りかけを取っておく

    private (string Reading, string HudName) _givenAliases; // 名前と一緒に決まった読みと画面の名前（手で書いた物と見分ける）

    /// <summary>作成画面を開く。名簿用は作りかけの続きから、キャンペーンの新しい選手は毎回ランダムの人から、作り変えは今の選手から。</summary>
    private void EnterMaker(MakerTarget target = MakerTarget.Roster)
    {
        Page = MenuPage.Maker;
        MakerEditing = false;
        SetTab(MakerTab.Basic);
        if (MakerFor == MakerTarget.Roster) { _rosterMaker = (MakerDraft, _makerIdBase, MakerRootId); }
        MakerFor = target;
        (MakerDraft, _makerIdBase, MakerRootId) = target == MakerTarget.Roster ? _rosterMaker : (null, "fighter", null);
        MakerRevision++; // 人が替わった（頭の絵を作り直す）
        if (target == MakerTarget.Remake && Boxer is { } boxer)
        {
            SetMakerDraft(CharacterMaker.FromCharacter(boxer.Character));
            _givenAliases = (boxer.Character.Reading, boxer.Character.HudName);
        }

        if (MakerDraft is null)
        {
            Roll(GenerateScope.All);
        }
    }

    /// <summary>作成画面から戻る先。</summary>
    private MenuPage MakerHome => MakerFor switch { MakerTarget.NewBoxer => MenuPage.Campaign, MakerTarget.Remake => MenuPage.Boxer, _ => MenuPage.Top };

    /// <summary>決めた人を、行き先へ渡す頼みにする（名前が空なら <see cref="InvalidDataException"/>）。</summary>
    private MenuOutcome SubmitMaker()
    {
        var draft = MakerSaveDraft();
        return MakerFor switch
        {
            MakerTarget.NewBoxer => new(MenuAction.Campaign, Cue: MenuCue.Confirm, Request: new CampaignRequest.Create(draft with { Id = "" })), // id は置き場が振る
            MakerTarget.Remake => new(MenuAction.Campaign, Cue: MenuCue.Confirm, Request: new CampaignRequest.Remake(Boxer!.Id, draft with { Id = Boxer.Id })),
            _ => new(MenuAction.SaveFighter, Cue: MenuCue.Confirm, Draft: draft),
        };
    }

    /// <summary>種を進めて、範囲 <paramref name="scope"/> をランダムで作り直す。</summary>
    public void Roll(GenerateScope scope)
    {
        var seed = NextMakerSeed();
        var draft = CharacterGenerator.Generate(seed, scope, MakerDraft, MakerRootId, TakenIds);
        if (scope.HasFlag(GenerateScope.Name))
        {
            _makerIdBase = draft.Id;
            _givenAliases = (draft.Reading, draft.HudName);
        }

        SetMakerDraft(draft with { Id = "" });
    }

    private void SetMakerDraft(CharacterDraft draft)
    {
        MakerDraft = draft;
        var key = PreviewKeyOf(draft);
        if (key != _makerPreviewKey)
        {
            _makerPreviewKey = key;
            MakerRevision++;
        }
    }

    private static string PreviewKeyOf(CharacterDraft d)
        => string.Create(CultureInfo.InvariantCulture, $"{d.HeightCm}:{d.WeightKg}:{d.Arms}:{d.Legs}:") + JsonSerializer.Serialize(d.Face);

    /// <summary>頭の絵のための体と顔だけのファイター（名前・id・国は仮。保存する物ではない）。</summary>
    public FighterCharacter MakerPreviewCharacter()
        => CharacterMaker.ToFile((MakerDraft ?? throw new InvalidOperationException("下書きがありません。")) with { Id = "preview", Name = "preview", Country = "japan", Order = 1 }, []).Character;

    /// <summary>保存する下書き（id は名前から作り、名簿・ユーザーのフォルダの id と重ならない物。名前が空なら <see cref="InvalidDataException"/>）。</summary>
    public CharacterDraft MakerSaveDraft()
    {
        var draft = MakerDraft ?? throw new InvalidOperationException("下書きがありません。");
        if (string.IsNullOrWhiteSpace(draft.Name))
        {
            throw new InvalidDataException("名前を書いてください（名前の欄で Enter か、ランダムの「名前」）。");
        }

        var name = draft.Name.Trim();
        return draft with
        {
            Id = CharacterGenerator.IdFor(_makerIdBase, TakenIds),
            Name = name,
            Reading = string.IsNullOrWhiteSpace(draft.Reading) ? name : draft.Reading.Trim(),
            HudName = string.IsNullOrWhiteSpace(draft.HudName) ? name : draft.HudName.Trim(),
            Country = string.IsNullOrWhiteSpace(draft.Country) ? CountryIds[0] : draft.Country,
        };
    }

    /// <summary>保存できた（殻が呼ぶ）: 名簿の後ろへ足し、次の人をランダムで作る。</summary>
    public void FighterSaved(FighterCharacter fighter)
    {
        ArgumentNullException.ThrowIfNull(fighter);
        Roster = [.. Roster, fighter];
        Grid = new SelectGrid(Roster);
        _textbooks = null;
        MakerDraft = null;
        Roll(GenerateScope.All);
    }

    // ───────── 値の読み書き（行の Key ごと）

    private CharacterDraft Draft0 => MakerDraft ?? throw new InvalidOperationException("下書きがありません。");

    private static readonly IReadOnlyList<string> CountryIds = CharacterGenerator.CountryIds;

    private (int Min, int Max) HeightBounds => CharacterMaker.HeightRange(Draft0.Legs);

    private (int Min, int Max) WeightBounds
    {
        get
        {
            var d = Draft0;
            var build = new BodyBuild(BodySizing.HeightRatio(d.HeightCm, d.Legs), d.Arms, d.Legs, 1f);
            return BodySizing.WeightRange(build, CharacterMaker.Range.MinMuscle, CharacterMaker.Range.MaxMuscle);
        }
    }

    private int BodyTypeIndexNow()
    {
        var d = Draft0;
        var muscle = BodySizing.Solve(d.HeightCm, d.WeightKg, d.Arms, d.Legs).Muscle;
        var types = CharacterMaker.BodyTypes;
        var best = 0;
        var bestDistance = float.MaxValue;
        for (var i = 0; i < types.Count; i++)
        {
            var distance = Math.Abs(muscle - types[i].Muscle) + Math.Abs(d.Arms - types[i].Arms) + Math.Abs(d.Legs - types[i].Legs);
            if (distance < bestDistance) { (best, bestDistance) = (i, distance); }
        }

        return best;
    }

    private static IReadOnlyList<string> PartOptions(string category)
    {
        var ids = FacePartLibrary.Default.Parts(category).Select(p => p.Id);
        return FaceSpec.Optional.Contains(category) ? ["", .. ids] : [.. ids];
    }

    private int PartIndex(string category)
    {
        var options = PartOptions(category);
        var chosen = Draft0.Face.Parts.TryGetValue(category, out var w) && w.Count > 0 ? w.OrderByDescending(p => p.Value).ThenBy(p => p.Key, StringComparer.Ordinal).First().Key : "";
        return Math.Max(0, options.ToList().IndexOf(chosen));
    }

    private bool PartBlended(string category) => Draft0.Face.Parts.TryGetValue(category, out var w) && w.Count > 1;

    private static int NearestColor(IReadOnlyList<PaletteColor> palette, float[] color)
    {
        var c = new Vector3(color[0], color[1], color[2]);
        var best = -1;
        var bestDistance = 0.06f; // これ以内なら「その色」、離れていれば「カスタム」（ランダムの色は選びの色と少しずれる）
        for (var i = 0; i < palette.Count; i++)
        {
            var distance = Vector3.Distance(palette[i].Color, c);
            if (distance < bestDistance) { (best, bestDistance) = (i, distance); }
        }

        return best;
    }

    private static float SkinFraction(float[] skin)
    {
        var ramp = SkinRamp.Value;
        var c = new Vector3(skin[0], skin[1], skin[2]);
        var best = 0f;
        var bestDistance = float.MaxValue;
        for (var i = 0; i < ramp.Count - 1; i++)
        {
            var edge = ramp[i + 1] - ramp[i];
            var u = edge.LengthSquared() < 1e-9f ? 0f : Math.Clamp(Vector3.Dot(c - ramp[i], edge) / edge.LengthSquared(), 0f, 1f);
            var distance = Vector3.Distance(c, ramp[i] + (edge * u));
            if (distance < bestDistance) { (best, bestDistance) = ((i + u) / (ramp.Count - 1), distance); }
        }

        return best;
    }

    private static float[] SkinAt(float fraction)
    {
        var ramp = SkinRamp.Value;
        var position = Math.Clamp(fraction, 0f, 1f) * (ramp.Count - 1);
        var i = Math.Min((int)position, ramp.Count - 2);
        var c = Vector3.Lerp(ramp[i], ramp[i + 1], position - i);
        return [c.X, c.Y, c.Z];
    }

    /// <summary>行の今の値の文字。</summary>
    public string MakerValueText(MakerRow row)
    {
        var d = Draft0;
        static string Blank(string value) => value.Length == 0 ? "（未入力）" : value;
        static string ColorName(IReadOnlyList<PaletteColor> palette, float[] color) => NearestColor(palette, color) is var i and >= 0 ? palette[i].Label : "カスタム";
        switch (row.Key)
        {
            case "name": return Blank(d.Name);
            case "reading": return Blank(d.Reading);
            case "hud": return Blank(d.HudName);
            case "country": return CharacterRoster.Countries.TryGetValue(d.Country, out var country) ? country.Name : "（未設定）";
            case "root": return MakerRootId is { } r ? CharacterMaker.RootOf(r).Label : "おまかせ";
            case "bodyType": return CharacterMaker.BodyTypes[BodyTypeIndexNow()].Label;
            case "height": return d.HeightCm.ToString(CultureInfo.InvariantCulture);
            case "weight": return d.WeightKg.ToString(CultureInfo.InvariantCulture);
            case "textbook": return d.Textbook;
            case "skin": return "";
            case "hairColor": return ColorName(CharacterGenerator.HairPalette, d.Face.Hair);
            case "irisColor": return ColorName(CharacterGenerator.IrisPalette, d.Face.Iris);
        }

        if (row.Key.StartsWith("part:", StringComparison.Ordinal))
        {
            var category = row.Key[5..];
            var options = PartOptions(category);
            var id = options[PartIndex(category)];
            var text = id.Length == 0 ? "なし" : CharacterGenerator.PartLabel(id);
            return PartBlended(category) ? text + "＋" : text;
        }

        var field = FaceParts.Fields.First(f => "dim:" + f.Key == row.Key);
        return field.Get(d.Face.Values).ToString("0.00", CultureInfo.InvariantCulture);
    }

    /// <summary>色の行の今の色（見本の四角の色。色の行でなければ null）。</summary>
    public Vector3? MakerSwatch(MakerRow row)
    {
        var d = Draft0;
        float[]? c = row.Key switch { "skin" => d.Face.Skin, "hairColor" => d.Face.Hair, "irisColor" => d.Face.Iris, _ => null };
        return c is null ? null : new Vector3(c[0], c[1], c[2]);
    }

    /// <summary>スライダー行の位置（0〜1）。</summary>
    public float MakerFraction(MakerRow row)
    {
        var d = Draft0;
        switch (row.Key)
        {
            case "height":
                var (h0, h1) = HeightBounds;
                return Math.Clamp((d.HeightCm - h0) / (float)Math.Max(1, h1 - h0), 0f, 1f);
            case "weight":
                var (w0, w1) = WeightBounds;
                return Math.Clamp((d.WeightKg - w0) / (float)Math.Max(1, w1 - w0), 0f, 1f);
            case "skin": return SkinFraction(d.Face.Skin);
        }

        var field = FaceParts.Fields.First(f => "dim:" + f.Key == row.Key);
        return Math.Clamp((field.Get(d.Face.Values) - field.Min) / (field.Max - field.Min), 0f, 1f);
    }

    /// <summary>スライダー行をバーの位置（0〜1）に合わせる。</summary>
    private void MakerSetFraction(MakerRow row, float fraction)
    {
        var d = Draft0;
        switch (row.Key)
        {
            case "height":
                var (h0, h1) = HeightBounds;
                SetHeight(h0 + (int)MathF.Round(fraction * (h1 - h0)));
                return;
            case "weight":
                var (w0, w1) = WeightBounds;
                SetMakerDraft(d with { WeightKg = Math.Clamp(w0 + (int)MathF.Round(fraction * (w1 - w0)), w0, w1), HeightRatio = null, MuscleRatio = null });
                return;
            case "skin":
                SetMakerDraft(d with { Face = d.Face with { Skin = SkinAt(fraction) } });
                return;
        }

        var field = FaceParts.Fields.First(f => "dim:" + f.Key == row.Key);
        var value = MathF.Round(field.Min + (Math.Clamp(fraction, 0f, 1f) * (field.Max - field.Min)), 3);
        SetMakerDraft(d with { Face = d.Face with { Values = field.With(d.Face.Values, value) } });
    }

    private void SetHeight(int heightCm)
    {
        var d = Draft0;
        var (lo, hi) = HeightBounds;
        heightCm = Math.Clamp(heightCm, lo, hi);
        if (heightCm == d.HeightCm) { return; }
        try
        {
            // 太さ（体型）を保ったまま身長を変える（体重は式で出し直す）。
            var muscle = BodySizing.Solve(d.HeightCm, d.WeightKg, d.Arms, d.Legs).Muscle;
            var weight = BodySizing.WeightFor(heightCm, muscle, d.Arms, d.Legs);
            var (w0, w1) = BodySizing.WeightRange(heightCm, d.Arms, d.Legs);
            SetMakerDraft(d with { HeightCm = heightCm, WeightKg = Math.Clamp(weight, w0, w1), HeightRatio = null, MuscleRatio = null });
        }
        catch (ArgumentOutOfRangeException)
        {
            // 作れない身長（脚の長さとの組）は動かさない。
        }
    }

    /// <summary>行の値を 1 つ動かす（<paramref name="direction"/> −1 / +1。スライダーは範囲の 1/40、身長・体重は 1）。</summary>
    private void MakerStep(MakerRow row, int direction)
    {
        var d = Draft0;
        static int Cycle(int index, int direction, int count) => Wrap(index + direction, count);
        switch (row.Key)
        {
            case "country":
                var countryIndex = Math.Max(0, CountryIds.ToList().IndexOf(d.Country));
                SetMakerDraft(d with { Country = CountryIds[Cycle(countryIndex, direction, CountryIds.Count)], Origin = "" });
                return;
            case "root":
                // おまかせ（null）→ 各ルーツ。選んだら、そのルーツの顔にする（ルーツは顔のひな形）。
                var roots = CharacterMaker.Roots;
                var current = MakerRootId is null ? 0 : 1 + roots.ToList().FindIndex(r => r.Id == MakerRootId);
                var next = Cycle(current, direction, roots.Count + 1);
                MakerRootId = next == 0 ? null : roots[next - 1].Id;
                if (MakerRootId is { } rootId)
                {
                    SetMakerDraft(d with { Face = CharacterGenerator.Face(NextMakerSeed(), rootId) });
                }

                return;
            case "bodyType":
                var type = CharacterMaker.BodyTypes[Cycle(BodyTypeIndexNow(), direction, CharacterMaker.BodyTypes.Count)];
                var (lo, hi) = CharacterMaker.HeightRange(type.Legs);
                var height = Math.Clamp(d.HeightCm, lo, hi);
                SetMakerDraft(d with { HeightCm = height, WeightKg = BodySizing.WeightFor(height, type.Muscle, type.Arms, type.Legs), Arms = type.Arms, Legs = type.Legs, HeightRatio = null, MuscleRatio = null });
                return;
            case "textbook":
                var books = Textbooks.ToList();
                SetMakerDraft(d with { Textbook = books[Cycle(Math.Max(0, books.IndexOf(d.Textbook)), direction, books.Count)] });
                return;
            case "height": SetHeight(d.HeightCm + direction); return;
            case "weight":
                var (w0, w1) = WeightBounds;
                SetMakerDraft(d with { WeightKg = Math.Clamp(d.WeightKg + direction, w0, w1), HeightRatio = null, MuscleRatio = null });
                return;
            case "hairColor":
                SetMakerDraft(d with { Face = d.Face with { Hair = Rotate(CharacterGenerator.HairPalette, d.Face.Hair) } });
                return;
            case "irisColor":
                SetMakerDraft(d with { Face = d.Face with { Iris = Rotate(CharacterGenerator.IrisPalette, d.Face.Iris) } });
                return;
        }

        if (row.Key.StartsWith("part:", StringComparison.Ordinal))
        {
            var category = row.Key[5..];
            var options = PartOptions(category);
            var id = options[Cycle(PartIndex(category), direction, options.Count)];
            var parts = d.Face.Parts.ToDictionary(p => p.Key, p => p.Value);
            parts[category] = id.Length == 0 ? [] : new Dictionary<string, float> { [id] = 1f };
            SetMakerDraft(d with { Face = d.Face with { Parts = parts } });
            return;
        }

        if (row.Kind == MakerRowKind.Slider)
        {
            MakerSetFraction(row, MakerFraction(row) + (direction / 40f));
        }

        float[] Rotate(IReadOnlyList<PaletteColor> palette, float[] color)
        {
            var now = NearestColor(palette, color);
            var next = now < 0 ? (direction > 0 ? 0 : palette.Count - 1) : Cycle(now, direction, palette.Count);
            var c = palette[next].Color;
            return [c.X, c.Y, c.Z];
        }
    }

    private string MakerText(string key) => key switch { "name" => Draft0.Name, "reading" => Draft0.Reading, _ => Draft0.HudName };

    private void SetMakerText(string key, string value)
    {
        var d = Draft0;
        SetMakerDraft(key switch
        {
            // 名前を書き換えたら、前の名前と一緒に決まった読み・画面の名前は残さない（空なら、決めるときに新しい名前で補う）。
            "name" => d with { Name = value, Reading = d.Reading == _givenAliases.Reading ? "" : d.Reading, HudName = d.HudName == _givenAliases.HudName ? "" : d.HudName },
            "reading" => d with { Reading = value },
            _ => d with { HudName = value },
        });
        if (key == "name" && value.Any(c => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9'))
        {
            _makerIdBase = value;
        }
    }

    // ───────── 入力

    private MenuOutcome ApplyMaker(MenuInput input)
    {
        if (!input.Held && !input.Click) { _makerDrag = null; }
        if (MakerEditing) { return ApplyMakerText(input); }
        if (input.Cancel)
        {
            Page = MakerHome;
            return new(Cue: MenuCue.Confirm);
        }

        var (oldTab, oldIndex, oldButtons, oldButton, oldDraft) = (MakerTabNow, MakerIndex, MakerOnButtons, MakerButtonIndex, MakerDraft);
        if (input.Tab != 0)
        {
            SetTab((MakerTab)Wrap((int)MakerTabNow + input.Tab, 3));
        }

        var rows = MakerRows;
        var confirm = input.Confirm;
        if (input.Pointer is { } point)
        {
            for (var tab = 0; tab < 3; tab++)
            {
                if (input.Click && MouseLayout.Inside(point, MakerLayout.TabCenter(tab), MakerLayout.TabSize)) { SetTab((MakerTab)tab); rows = MakerRows; }
            }

            var visible = Math.Min(MakerLayout.VisibleRows, rows.Count - MakerFirst);
            if (MenuLayout.HitCenters(point, visible, MakerLayout.RowCenter, MakerLayout.RowSize) is { } rowHit)
            {
                (MakerOnButtons, MakerIndex) = (false, MakerFirst + rowHit);
                var row = rows[MakerIndex];
                if (row.Kind == MakerRowKind.Slider && input.Click && MouseLayout.Inside(point, MakerLayout.BarCenter(rowHit), MakerLayout.BarHitSize)) { _makerDrag = row.Key; }
                if (row.Kind != MakerRowKind.Text) { input = StepByArrows(input, visible, rows); }
                confirm |= input.Click && row.Kind == MakerRowKind.Text;
            }
            else if (MenuLayout.HitCenters(point, 6, MakerLayout.ButtonCenter, MakerLayout.ButtonSize) is { } buttonHit)
            {
                (MakerOnButtons, MakerButtonIndex) = (true, buttonHit);
                confirm |= input.Click;
            }

            if (_makerDrag is { } dragKey && input.Held && rows.FirstOrDefault(r => r.Key == dragKey) is { } dragRow)
            {
                MakerSetFraction(dragRow, MakerLayout.BarFraction(point.X));
            }
        }

        MoveMakerCursor(input, rows);
        if (!MakerOnButtons && input.X != 0 && _makerDrag is null)
        {
            var row = rows[MakerIndex];
            if (row.Kind != MakerRowKind.Text) { MakerStep(row, input.X); }
        }
        else if (MakerOnButtons && input.X != 0)
        {
            MakerButtonIndex = (MakerButtonIndex / 3 * 3) + Wrap((MakerButtonIndex % 3) + input.X, 3);
        }

        MakerFirst = Math.Clamp(MakerFirst, Math.Max(0, MakerIndex - MakerLayout.VisibleRows + 1), Math.Max(0, Math.Min(MakerIndex, rows.Count - MakerLayout.VisibleRows)));
        var moved = (MakerTabNow, MakerIndex, MakerOnButtons, MakerButtonIndex) != (oldTab, oldIndex, oldButtons, oldButton) || !ReferenceEquals(oldDraft, MakerDraft);
        if (!confirm) { return new(Cue: moved ? MenuCue.Move : MenuCue.None); }
        return PressMaker(rows);
    }

    private void SetTab(MakerTab tab)
    {
        MakerTabNow = tab;
        (MakerIndex, MakerFirst, MakerOnButtons) = (0, 0, false);
    }

    private MenuInput StepByArrows(MenuInput input, int visible, IReadOnlyList<MakerRow> rows)
    {
        for (var vi = 0; vi < visible; vi++)
        {
            var v = vi;
            input = Arrows(input, side => MakerLayout.Arrow(v, side), $"mk{rows[MakerFirst + v].Key}");
        }

        return input;
    }

    private void MoveMakerCursor(MenuInput input, IReadOnlyList<MakerRow> rows)
    {
        var y = input.Scroll != 0 ? Math.Sign(input.Scroll) : input.Y;
        if (y == 0) { return; }
        if (!MakerOnButtons)
        {
            MakerIndex += y;
            if (MakerIndex >= rows.Count) { (MakerOnButtons, MakerIndex) = (true, rows.Count - 1); MakerButtonIndex = Math.Min(MakerButtonIndex, 2); }
            MakerIndex = Math.Max(0, MakerIndex);
        }
        else if (y < 0)
        {
            if (MakerButtonIndex >= 3) { MakerButtonIndex -= 3; }
            else { MakerOnButtons = false; MakerIndex = rows.Count - 1; }
        }
        else if (MakerButtonIndex < 3)
        {
            MakerButtonIndex += 3;
        }
    }

    private MenuOutcome PressMaker(IReadOnlyList<MakerRow> rows)
    {
        if (!MakerOnButtons)
        {
            var row = rows[MakerIndex];
            switch (row.Kind)
            {
                case MakerRowKind.Text:
                    MakerEditing = true;
                    return new(Cue: MenuCue.Confirm);
                case MakerRowKind.Choice:
                    MakerStep(row, 1);
                    return new(Cue: MenuCue.Move);
                default:
                    return new(Cue: MenuCue.None);
            }
        }

        switch ((MakerButton)MakerButtonIndex)
        {
            case MakerButton.RandomAll: Roll(GenerateScope.All); return new(Cue: MenuCue.Confirm);
            case MakerButton.RandomFace: Roll(GenerateScope.Face); return new(Cue: MenuCue.Confirm);
            case MakerButton.RandomName: Roll(GenerateScope.Name); return new(Cue: MenuCue.Confirm);
            case MakerButton.RandomBody: Roll(GenerateScope.Body); return new(Cue: MenuCue.Confirm);
            case MakerButton.Save:
                try
                {
                    return SubmitMaker();
                }
                catch (InvalidDataException ex)
                {
                    return new(Cue: MenuCue.Confirm, Notice: ex.Message);
                }

            default:
                Page = MakerHome;
                return new(Cue: MenuCue.Confirm);
        }
    }

    private MenuOutcome ApplyMakerText(MenuInput input)
    {
        var row = MakerRows[MakerIndex];
        var done = input.Confirm || input.Cancel;
        if (!done && input.Click && input.Pointer is { } point)
        {
            // 別の所を押したら入力を終える（同じ行の中を押したときは続ける）。
            var hit = MenuLayout.HitCenters(point, Math.Min(MakerLayout.VisibleRows, MakerRows.Count - MakerFirst), MakerLayout.RowCenter, MakerLayout.RowSize);
            done = hit is null || MakerFirst + hit.Value != MakerIndex;
        }

        var text = MakerText(row.Key);
        if (input.Backspace && text.Length > 0)
        {
            text = text[..^1];
        }

        if (input.Typed is { Length: > 0 } typed)
        {
            foreach (var c in typed)
            {
                if (!char.IsControl(c) && !char.IsSurrogate(c) && text.Length < MakerTextLimit && IsDrawable(c)) { text += c; }
            }
        }

        if (text != MakerText(row.Key)) { SetMakerText(row.Key, text); }
        if (done) { MakerEditing = false; }
        return new(Cue: done ? MenuCue.Confirm : MenuCue.None);
    }

    /// <summary>字の入力で受ける文字（ゲームの字体 DotGothic16 が持つ字だけ。持たない字は見えないので受けない）。</summary>
    private static bool IsDrawable(char c) => c == ' ' || UiFont.Ensure().Has(c);
}
