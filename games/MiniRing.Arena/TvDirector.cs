using System.Globalization;
using System.Numerics;
using Aigis.Physics.Voxels;

namespace MiniRing.Arena;

/// <summary>中継のカメラの種類。</summary>
internal enum TvShot
{
    /// <summary>いつもの中継カメラ（リングの横から 2 人を見下ろす）。</summary>
    Main,

    /// <summary>天井のカメラ（倒れた選手を真上から）。</summary>
    Ceiling,

    /// <summary>リング脇のカメラマン（倒れた選手を床の高さから）。</summary>
    Ringside,

    /// <summary>休みの間、リングの中に入ったカメラマン（コーナーで休む選手の上半身を手持ちで）。</summary>
    Corner,

    /// <summary>ハイライトのリプレイ（自由なカメラ・スロー）。</summary>
    Replay,

    /// <summary>休みの間、リングの中のカメラマンが手持ちで選手の傷にズームで寄る（切り替えずに 1 カットで）。</summary>
    Wound,

    /// <summary>休みの間、リング全体（高い所から、リングとコーナーの 2 人が入る引きの絵をゆっくり横へ流す）。</summary>
    Wide,

    /// <summary>休みの間、リングの中のカメラマンの手持ち（選手の斜め前から胸から上。揺れ・寄り引き・選手の動きに少し遅れて追う）。</summary>
    Handheld,
}

/// <summary>
/// リプレイの候補になる場面: 当たった歩・打たれた側・当たった所・見どころの重み（ダメージに、ダウン・骨折・切断を足す）・説明。
/// </summary>
internal sealed record TvHighlight(int Step, bool RedVictim, Vector3 Point, float Score, string Text, int Round);

/// <summary>休みの間の 1 つのカット（休みの始まりからの映像の秒）。</summary>
internal readonly record struct TvSegment(float Start, float End, TvShot Shot, bool Red, TvHighlight? Highlight, TvWound? Wound = null);

/// <summary>
/// 傷のアップの候補: どちらの選手の、どの部位（ボクセルの体 <paramref name="Body"/>）の、格子の中のどの点（<paramref name="Grid"/>、格子の中心からの座標）に、
/// どれだけ重い傷か（打撃の重さ・削れたセル・骨折・切断の和）。部位に付いた点なので、倒れても腕が動いても今の位置を追える。
/// </summary>
internal sealed record TvWound(bool Red, VoxelBody Body, Vector3 Grid, string Name, float Score)
{
    /// <summary>
    /// 前の休みに映した傷で、まだ削れたセルが残り、いま治っていく途中。休みの後ろの方で映し、再生で戻るセルを見せる
    /// （実況へは「治りかけ」と伝える）。
    /// </summary>
    public bool Healing { get; init; }

    /// <summary>
    /// 傷のいまの位置（世界）。点は、部位のセルが今残っている範囲の中へ寄せる（部位が切れると先の側のセルが空になるので、
    /// 切れた先を指したままだと何も無いマットを映した）。切れた腕なら切り口のあたりになる。
    /// </summary>
    public Vector3 Position
    {
        get
        {
            var grid = Grid;
            if (Body.Grid.OccupiedBounds() is { } kept)
            {
                grid = Vector3.Clamp(grid, kept.Center - kept.HalfExtents, kept.Center + kept.HalfExtents);
            }

            return Vector3.Transform(grid, Body.GridToWorld());
        }
    }
}

/// <summary>
/// テレビ中継の演出の頭（描画と音だけ。試合には触れない）: どのカメラで映すか、休みの間のカット割り、リプレイにする場面の選び方。
/// <list type="bullet">
/// <item>ラウンド中はいつもの中継カメラ。ダウンを取られたら一呼吸おいて、天井のカメラとリング脇のカメラマンを交互に。</item>
/// <item>休みの間は、選手を映すカット（手持ち・コーナー・リング脇）を優先し、リング全体・天井を差し込み、リプレイは 1〜2 本、傷のアップは多くて 1 カット（<see cref="PlanBreak"/>）。</item>
/// <item>リプレイは、そのラウンドで重かった場面（ダメージ・ダウン・骨折・切断）を 2 つまで、時刻の順に。同じ試合をもう一度回した影の試合（決定的なので同じに進む）を
/// 1 歩を <see cref="ReplayFramesPerStep"/> コマで描く（30 fps・1 歩 1/60 s なら実時間の 0.25 倍のスロー）。</item>
/// </list>
/// </summary>
internal sealed class TvDirector(int width, int height, int fps, float stepDt, string redName, string blueName, string? redGear = null, string? blueGear = null)
{
    /// <summary>リプレイにする最低の重み（これより軽い場面は流さない）。</summary>
    private const float MinScore = 12f;

    /// <summary>ダウン・骨折・切断の見どころの上乗せ（重い 1 発 2 つ分ほど）。</summary>
    private const float EventBonus = 40f;

    /// <summary>リプレイで当たる前に見せる長さ [試合の s]（構え・振りかぶり）。1.678 → 1.2（2026-11-24、スローを 0.25 倍へ落としたので、1 本が長くなりすぎないよう縮めた）。</summary>
    public const float ReplayBefore = 1.2f;

    /// <summary>リプレイで当たった後に見せる長さ [試合の s]（崩れ・飛ぶ破片）。1.175 → 1.0（同じ理由）。</summary>
    public const float ReplayAfter = 1.0f;

    /// <summary>
    /// リプレイで影の試合の 1 歩を何コマ映すか。1 → 2（2026-11-24、ユーザー: リプレイはさらに速度を落として。30 fps・1 歩 1/60 s で実時間の 0.5 倍 → 0.25 倍）。
    /// 試合の 1 歩の長さは変えない（影の試合が本番と同じに進む決定性のため）。カメラはコマごとに動くので、絵は止まらずに流れる。
    /// </summary>
    public const int ReplayFramesPerStep = 2;

    /// <summary>ダウンの前に打たれた一発を探す長さ [試合の s]（ダウンは打たれてから数秒後に取られることがある）。</summary>
    private const float DownLookBack = 7.553f;

    /// <summary>ダウンからカメラを切り替えるまでの間 [映像の s]（倒れる瞬間はいつものカメラで見せる）。</summary>
    private const float DownCutDelay = 0.8f;

    /// <summary>
    /// ダウン中の 1 カットの長さ [映像の s]。2.6 → 5.0（2026-11-18、ユーザー: 短い周期でパカパカ入れ替わる。ダウンを数えない VFC では倒れている時間が長く、
    /// 天井とリング脇が 2.6 秒ごとに 1 分近く入れ替わり続けた）。
    /// </summary>
    private const float DownShotSeconds = 5.0f;

    /// <summary>
    /// 休みの選手を映す 1 カットの長さ [映像の s]: <see cref="FighterShotSeconds"/> 〜 + <see cref="FighterShotSpread"/>。2.0〜4.0 → 4.5〜7.0
    /// （2026-11-18、ユーザー: インターバル中に選手を正面から映すカメラが短い周期でパカパカ入れ替わる。中継のコーナーの絵は 1 カット 5〜8 秒ほど続く）。
    /// </summary>
    private const float FighterShotSeconds = 4.5f;

    private const float FighterShotSpread = 2.5f;

    /// <summary>休みのリング全体・天井の差し込みの 1 カットの長さ [映像の s]: 〜 + 0.5。2.0〜2.4 → 3.0〜3.5（同じ理由）。</summary>
    private const float InsertShotSeconds = 3f;

    /// <summary>休みの最後の 1 カットがこれより短く残るなら、ひとつ前のカットに足して 1 本にする [映像の s]（短い端のカットを作らない）。</summary>
    private const float ShortestTail = 4f;

    /// <summary>傷のアップにする最低の重み（打撃の重さ＋失ったセル。重い 1 発 3 つ分ほど。軽い傷には寄らない）。</summary>
    private const float WoundMinScore = 30f;

    /// <summary>傷のアップ 1 カットの長さ [映像の s]: 上半身から始めて傷へ振り、ズームで寄り切って少し止める。</summary>
    public const float WoundSeconds = 4.2f;

    private readonly List<TvHighlight> _candidates = [];
    private static readonly bool[] Corners = [true, false];
    /// <summary>部位ごとの傷: 重さの和と、重さで重み付けした格子の中の点の和。</summary>
    private readonly Dictionary<VoxelBody, (bool Red, string Name, float Score, Vector3 Sum)> _wounds = [];
    private readonly Dictionary<Fighter, bool> _wasDown = [];

    /// <summary>選手ごとに最後に打たれた一発（歩・点・説明）。キーは打たれたのが赤か。ダウンの場面をさかのぼって探すのに使う。</summary>
    private readonly Dictionary<bool, (int Step, Vector3 Point, string Text)> _lastHit = [];

    /// <summary>前の休みに傷のアップで映した部位（次の休みで、まだ傷が残っていれば治りかけとして映す候補）。</summary>
    private readonly HashSet<VoxelBody> _shown = [];

    /// <summary>休みの数（カット割りの揺らぎの種。決まった順に数えるので、同じ試合なら同じカット割り）。</summary>
    private int _breaks;

    /// <summary>リングの中の手持ちカメラが追っている選手と、遅れて追う狙いの点。</summary>
    private Fighter? _handSubject;

    private Vector3 _handFocus;

    /// <summary>リング脇のカメラがいま撮っている選手・カットの経過時間・回り込む側（+1 / −1）。1 カットの間は側を変えない。</summary>
    private Fighter? _ringsideSubject;

    private float _ringsideShotTime = float.MaxValue;
    private float _ringsideSide;
    private float? _downSince;
    private bool _over;

    /// <summary>1 歩ごとに試合を見て、リプレイの候補を集める。</summary>
    public void Observe(BoxingGame game, int step)
    {
        ArgumentNullException.ThrowIfNull(game);
        string Name(Fighter f) => f == game.Player ? redName : blueName;
        foreach (var hit in game.RecentHits)
        {
            _lastHit[hit.Victim == game.Player] = (step, hit.Point, string.Create(CultureInfo.InvariantCulture, $"{Name(hit.Attacker)}の{(hit.Elbow ? "肘" : hit.Kick ? "蹴り" : hit.Hand == Hand.Left ? "左" : "右")}が{Name(hit.Victim)}の{MiniRing.Audio.Broadcast.ZoneName(hit.Zone)}に"));
            AddWound(hit.Victim == game.Player, hit.Victim, hit.Point, hit.Damage);
            if (hit.Damage >= 8f)
            {
                _candidates.Add(new TvHighlight(step, hit.Victim == game.Player, hit.Point, hit.Damage,
                    string.Create(CultureInfo.InvariantCulture, $"{Name(hit.Attacker)}の{MiniRing.Audio.Broadcast.Strength(hit.Damage)}{(hit.Elbow ? "肘" : hit.Kick ? "蹴り" : hit.Hand == Hand.Left ? "左" : "右")}が{Name(hit.Victim)}の{MiniRing.Audio.Broadcast.ZoneName(hit.Zone)}に"), game.MatchRound));
            }
        }

        foreach (var hit in game.WeaponHits)
        {
            _lastHit[hit.Victim == game.Player] = (step, hit.Point, string.Create(CultureInfo.InvariantCulture, $"{Name(hit.Attacker)}の{(hit.Attacker == game.Player ? redGear : blueGear) ?? "武器"}が{Name(hit.Victim)}の{MiniRing.Audio.Broadcast.ZoneName(hit.Zone)}に"));
            // 刃は数字のダメージが小さくても深く削る（削れたセルの数）ので、両方で重みを付ける。
            AddWound(hit.Victim == game.Player, hit.Victim, hit.Point, hit.Damage + (0.25f * hit.Cells));
            if (hit.Damage >= 8f || hit.Cells >= 15)
            {
                _candidates.Add(new TvHighlight(step, hit.Victim == game.Player, hit.Point, hit.Damage + (0.25f * hit.Cells),
                    string.Create(CultureInfo.InvariantCulture, $"{Name(hit.Attacker)}の{(hit.Attacker == game.Player ? redGear : blueGear) ?? "武器"}が{Name(hit.Victim)}の{MiniRing.Audio.Broadcast.ZoneName(hit.Zone)}に"), game.MatchRound));
            }
        }

        foreach (var fighter in new[] { game.Player, game.Cpu })
        {
            var down = fighter.IsKnockedDown;
            if (down && !_wasDown.GetValueOrDefault(fighter))
            {
                // ダウンは打たれてから数秒後に取られることがある（中腰で待つ DownFaintTime 4 秒）ので、長めにさかのぼる。
                Boost(fighter == game.Player, step, "→ ダウン", fighter.ChestPosition, game.MatchRound, DownLookBack, name: Name(fighter));
            }

            _wasDown[fighter] = down;
        }

        if (game.MatchOver && !_over)
        {
            _over = true;
            if (game.Decision is null && game.PlayerWins != game.CpuWins)
            {
                // K.O. は倒れてから数秒後（動かないまま 4 秒・10 カウント。倒れたまま休みを越えることもある）に決まるので、
                // 負けた側が最後に倒された一発（前のラウンドでも）に上乗せする。倒されずに決まった（臓器が壊れた）ときは直前の一撃に。
                var loserRed = game.CpuWins > game.PlayerWins;
                var cause = new TvResult(1, game.Message, 0, 0f, [], []).Cause;
                var what = cause.Length > 0 ? $"→ K.O.（{cause}）" : "→ K.O.";
                var felled = _candidates.FindLastIndex(c => c.RedVictim == loserRed && c.Text.Contains("ダウン", StringComparison.Ordinal));
                if (felled >= 0 && step - _candidates[felled].Step < (int)(67.14f / stepDt))
                {
                    _candidates[felled] = _candidates[felled] with { Score = _candidates[felled].Score + 80f, Text = _candidates[felled].Text + " " + what };
                }
                else
                {
                    Boost(loserRed, step, what, game.Player.ChestPosition, game.MatchRound, DownLookBack, 80f, Name(loserRed ? game.Player : game.Cpu));
                }
            }
        }

        foreach (var broken in game.BrokenBones)
        {
            var part = broken.Body >= 0 ? MiniRing.Audio.Broadcast.PartName(broken.Victim, broken.Body) : "";
            AddWound(broken.Victim == game.Player, broken.Victim, broken.Position, EventBonus);
            Boost(broken.Victim == game.Player, step, $"→ {part}骨折", broken.Position, game.MatchRound, name: Name(broken.Victim));
        }

        foreach (var sever in game.RecentSevers)
        {
            var victim = sever.Victim ?? (Vector3.DistanceSquared(sever.Position, game.Player.PelvisPosition) < Vector3.DistanceSquared(sever.Position, game.Cpu.PelvisPosition) ? game.Player : game.Cpu);
            var part = sever.Body >= 0 ? MiniRing.Audio.Broadcast.PartName(victim, sever.Body) : "";
            AddWound(victim == game.Player, victim, sever.Position, 2f * EventBonus);
            Boost(victim == game.Player, step, $"→ {part}切断", sever.Position, game.MatchRound, name: Name(victim));
        }
    }

    /// <summary>
    /// 打たれた点に一番近い体の部位（体に付いたボクセルの部位）に、その重さと、その部位の格子の中での点を足す（傷のアップの候補）。
    /// 点を部位の格子に付けておくので、休みに倒れていても腕が動いていても、カメラは今の傷の位置を狙える（体の中心から測った推定の点は、
    /// 倒れた選手・切れて飛んだ足で外れた）。点は格子の箱の中へ寄せる（表面のすぐ外に当たった点を体の上に置く）。
    /// </summary>
    private void AddWound(bool red, Fighter victim, Vector3 point, float score)
    {
        if (victim.Voxels is not { } voxels || voxels.Parts.Count == 0)
        {
            return;
        }

        static float Outside(VoxelBody body, Vector3 world)
        {
            var local = Vector3.Abs(body.WorldToGrid(world)) - body.Grid.HalfExtents;
            return Vector3.Max(local, Vector3.Zero).LengthSquared();
        }

        var part = voxels.Parts.MinBy(p => Outside(p.Body, point))!;
        var half = part.Body.Grid.HalfExtents;
        var grid = Vector3.Clamp(part.Body.WorldToGrid(point), -half, half) * 0.8f;
        (bool Red, string Name, float Score, Vector3 Sum) old = _wounds.GetValueOrDefault(part.Body, (red, MiniRing.Audio.Broadcast.PartName(victim, part.Body.BodyId), 0f, Vector3.Zero));
        _wounds[part.Body] = (old.Red, old.Name, old.Score + score, old.Sum + (grid * score));
    }

    /// <summary>ここまでの試合で、選手ごとの一番重い傷（重い順。軽い傷しか無い選手は入れない）。</summary>
    /// <remarks>
    /// 傷の重さ = その部位に当たった打撃の重さ（打撲は皮膚のあざの色で外から見える）＋ 部位が始めから失ったセルの数（削れた・切れて落ちた）。
    /// 2026-11-17: いったん「内部の傷は見えないので外傷だけ」にしたが、内部の傷を皮膚の色（赤い腫れ・青紫・まだら）で見せるようにしたので、
    /// 打撲も数える形へ戻した（ユーザーの指定）。寄る点は、その部位に当たった打撃の点を重さで重み付けした平均。
    /// </remarks>
    public IReadOnlyList<TvWound> Wounds() =>
        [.. Corners
            .Select(red => _wounds.Where(w => w.Value.Red == red)
                .Select(w => new TvWound(red, w.Key, w.Value.Score > 0f ? w.Value.Sum / w.Value.Score : Vector3.Zero, w.Value.Name, w.Value.Score + LostCells(w.Key.Grid)) { Healing = _shown.Contains(w.Key) && LostCells(w.Key.Grid) > 0 })
                .OrderByDescending(w => w.Score).FirstOrDefault())
            .OfType<TvWound>()
            .Where(w => w.Score >= WoundMinScore)
            .OrderByDescending(w => w.Score)];

    /// <summary>格子が始めから失ったセルの数（全部の材質を合わせた、始めの数 − 残りの数。作った後に材質だけ替わったセル（関節の皮膚）は失った物に数えない）。</summary>
    private static int LostCells(Aigis.Foundation.Voxels.VoxelGrid grid)
    {
        var lost = 0;
        for (var m = 1; m < grid.Palette.Count; m++)
        {
            lost += grid.Initial((byte)m) - grid.Remaining((byte)m);
        }

        return Math.Max(0, lost);
    }

    /// <summary>
    /// 直前の <paramref name="lookBackSeconds"/>（試合の時間）のうち同じ側が打たれた一番新しい場面（重い打撃の候補）に上乗せする。候補に無ければ、
    /// その間に打たれた一番新しい一発（軽くても）を場面にし、それも無ければその歩を場面にする。
    /// 軽い打撃の後に崩れたダウンが倒れた歩を場面にしたので、リプレイは倒れる所から始まり、打たれた所が映らなかった（2026-11-24、ユーザー）。
    /// </summary>
    private void Boost(bool redVictim, int step, string what, Vector3 point, int round, float lookBackSeconds = 2.518f, float bonus = EventBonus, string name = "")
    {
        var lookBack = (int)(lookBackSeconds / stepDt);
        for (var i = _candidates.Count - 1; i >= 0; i--)
        {
            var c = _candidates[i];
            if (c.Step < step - lookBack)
            {
                break;
            }

            if (c.RedVictim == redVictim)
            {
                _candidates[i] = c with { Score = c.Score + bonus, Text = c.Text + " " + what };
                return;
            }
        }

        if (_lastHit.TryGetValue(redVictim, out var last) && last.Step >= step - lookBack)
        {
            // 候補は歩の順に並べておく（上の探し方が新しい方から見て、古い所で止めるため）。
            var at = _candidates.FindIndex(c => c.Step > last.Step);
            _candidates.Insert(at < 0 ? _candidates.Count : at, new TvHighlight(last.Step, redVictim, last.Point, bonus, last.Text + " " + what, round));
            return;
        }

        _candidates.Add(new TvHighlight(step, redVictim, point, bonus, $"{name} {what.TrimStart('→', ' ')}".Trim(), round));
    }

    /// <summary>決着のリプレイの場面: K.O. を上乗せした場面（倒した一撃）。影の試合が通り過ぎていたら無し。</summary>
    public TvHighlight? Finale(int firstStep)
    {
        var before = (int)(ReplayBefore / stepDt);
        var finale = _candidates.LastOrDefault(c => c.Text.Contains("K.O.", StringComparison.Ordinal));
        return finale is not null && finale.Step - before >= firstStep ? finale : null;
    }

    /// <summary>
    /// そのラウンドのリプレイ: 重い順に、窓が重ならないものを <paramref name="count"/> まで選び、時刻の順に返す。
    /// <paramref name="firstStep"/> より前は影の試合がもう通り過ぎたので選ばない。
    /// </summary>
    public IReadOnlyList<TvHighlight> Highlights(int round, int count, int firstStep)
    {
        var before = (int)(ReplayBefore / stepDt);
        var window = before + (int)(ReplayAfter / stepDt);
        var chosen = new List<TvHighlight>();
        foreach (var c in _candidates.Where(c => c.Round == round && c.Score >= MinScore && c.Step - before >= firstStep).OrderByDescending(c => c.Score))
        {
            if (chosen.Count < count && chosen.All(o => Math.Abs(o.Step - c.Step) > window))
            {
                chosen.Add(c);
            }
        }

        return [.. chosen.OrderBy(c => c.Step)];
    }

    /// <summary>リプレイ 1 本の映像の長さ [s]（1 歩 1 コマ）。</summary>
    public float ReplaySeconds => ((int)(ReplayBefore / stepDt) + (int)(ReplayAfter / stepDt) + 1) * ReplayFramesPerStep / (float)fps;

    /// <summary>休みのカット割りで、選手の体が大きく映るカット（映像の 6 割以上をこれにする）。</summary>
    public static bool ShowsFighter(TvShot shot) => shot is TvShot.Handheld or TvShot.Corner or TvShot.Ringside or TvShot.Wound or TvShot.Replay;

    /// <summary>決まった揺らぎ（0..1）。休みの数と番号から決まるので、同じ試合なら同じカット割りになる（時計・種なしの乱数は使わない）。</summary>
    private static float Roll(int k)
    {
        var h = unchecked((uint)k * 2654435761u);
        h ^= h >> 15;
        h *= 2246822519u;
        h ^= h >> 13;
        return (h & 0xffff) / 65535f;
    }

    /// <summary>
    /// 休みのカット割り（休みの始まりからの映像の秒。2026-11-18、ユーザーの指定で組み直し）:
    /// <list type="bullet">
    /// <item>いつものカメラ（始めと終わり。休みの 12 %、最大 2.5 秒）で挟む。差し込み（リング全体・天井）は 3.0〜3.5 秒、休みの 15 % まで。</item>
    /// <item>始めのすぐ後に、傷のアップ（重い傷があるときだけ、重さで入れるかを決め、休み 1 回に多くて 1 カット。まだ映していない傷）。</item>
    /// <item>リングの中の手持ちで選手（多く打たれた側）→ リプレイを続けて 1〜2 本（重い順。休みが 18 秒未満なら 1 本。間は金の帯のワイプ）。</item>
    /// <item>残りは、選手を映すカット（手持ち・コーナー・リング脇。4.5〜7.0 秒で揺らし、短い端のカットは作らない）を 2 人交互に回し、3 つに 1 つ（2 つ目から）、リング全体か天井を差し込む
    /// （差し込みは休みの 12 % まで。同じ種類を続けない）。休みの後ろの半分で、前の休みに映した傷がまだ治りきっていなければ、治りかけを映す。</item>
    /// </list>
    /// 傷のアップとリプレイは、休みが短くて入らなければ入れない。
    /// </summary>
    public IReadOnlyList<TvSegment> PlanBreak(float breakVideoSeconds, IReadOnlyList<TvHighlight> highlights, bool redFirst, IReadOnlyList<TvWound>? wounds = null)
    {
        var breakIndex = _breaks++;
        float R(int k) => Roll((breakIndex * 7919) + k);
        var margin = MathF.Min(2.5f, breakVideoSeconds * 0.12f);
        var plan = new List<TvSegment> { new(0f, margin, TvShot.Main, redFirst, null) };
        var t = margin;
        var end = breakVideoSeconds - margin;

        // 傷のアップ: 休み 1 回に多くて 1 カット。まだ映していない傷は始めのすぐ後（削れたセルがまだ残っているうちに）、
        // 映した後でまだ残る傷は休みの後ろの方（再生で戻っていくセルを見せる）。軽い傷ほど入れない。
        TvWound? early = null;
        TvWound? late = null;
        var candidate = 0;
        foreach (var wound in (wounds ?? []).OrderByDescending(w => w.Score))
        {
            var chance = wound.Healing ? 0.5f : Math.Clamp((wound.Score - 30f) / 100f, 0.2f, 0.85f);
            if (R(100 + candidate++) < chance && (wound.Healing ? late is null && early is null : early is null && late is null))
            {
                if (wound.Healing)
                {
                    late = wound;
                }
                else
                {
                    early = wound;
                }
            }
        }

        // リプレイ 1〜2 本（重い順に選び、時刻の順に流す。入る長さだけ。傷のアップより優先して場所をとる）。
        var replays = new List<TvHighlight>();
        var replayLimit = breakVideoSeconds >= 18f ? 2 : 1;
        foreach (var h in highlights.OrderByDescending(h => h.Score).Take(replayLimit).OrderBy(h => h.Step))
        {
            replays.Add(h);
        }

        while (replays.Count > 0 && t + (ReplaySeconds * replays.Count) > end - 0.5f)
        {
            replays.RemoveAt(replays.Count - 1);
        }

        if (early is not null && t + WoundSeconds + (ReplaySeconds * replays.Count) <= end - 2f)
        {
            plan.Add(new TvSegment(t, t + WoundSeconds, TvShot.Wound, early.Red, null, early));
            t += WoundSeconds;
            Remember(early);
        }

        // 選手の手持ち 1 カットの後ろに、リプレイを続けて流す。
        var first = FighterShotSeconds + R(1);
        if (end - t - (ReplaySeconds * replays.Count) >= first + 1.5f)
        {
            plan.Add(new TvSegment(t, t + first, TvShot.Handheld, redFirst, null));
            t += first;
        }

        foreach (var highlight in replays)
        {
            plan.Add(new TvSegment(t, t + ReplaySeconds, TvShot.Replay, highlight.RedVictim, highlight));
            t += ReplaySeconds;
        }

        // 休みの残り: 選手を映すカットを 2 人交互に回し、3 つに 1 つだけリング全体・天井を差し込む。
        var fighterShots = new[] { TvShot.Corner, TvShot.Handheld, TvShot.Ringside, TvShot.Handheld };
        var fighterSlot = breakIndex; // 休みごとに回す順の始まりをずらす（1 回の休みに入るカットは 3〜4 本なので、毎回同じ種類から始めると後ろの種類が出ない）
        var inserts = new[] { TvShot.Wide, TvShot.Ceiling };
        var insertBudget = breakVideoSeconds * 0.15f;
        var insertUsed = 0f;
        var red = !redFirst;
        var slot = 0;
        var lastWasInsert = false;
        var lastShot = plan[^1].Shot;
        while (end - t >= InsertShotSeconds) // これより短い余りは、休みの終わりのいつものカメラが早めに引き取る（短いカットを作らない）
        {
            if (late is not null && t >= breakVideoSeconds * 0.5f && t + WoundSeconds <= end)
            {
                plan.Add(new TvSegment(t, t + WoundSeconds, TvShot.Wound, late.Red, null, late));
                t += WoundSeconds;
                Remember(late);
                late = null;
                lastWasInsert = false;
                lastShot = TvShot.Wound;
                continue;
            }

            var insert = slot % 3 == 1 && !lastWasInsert && insertUsed + InsertShotSeconds + 0.5f <= insertBudget
                && end - t - (InsertShotSeconds + 0.5f) >= ShortestTail;
            var duration = insert ? InsertShotSeconds + (0.5f * R(10 + slot)) : FighterShotSeconds + (FighterShotSpread * R(10 + slot));
            // 残りが短い端のカットになるなら、このカットで休みの最後まで撮る（傷のアップが後ろに入る休みは、その前で区切る）。
            // 傷のアップがこの後に入る（休みの後ろの半分で、入る長さが残る）なら、ここでは区切る。
            var woundLater = late is not null && end - MathF.Max(t + duration, breakVideoSeconds * 0.5f) >= WoundSeconds;
            duration = end - t - duration < ShortestTail && !woundLater ? end - t : MathF.Min(duration, end - t);
            TvShot shot;
            if (insert)
            {
                shot = inserts[(slot / 3) % inserts.Length];
                insertUsed += duration;
            }
            else
            {
                shot = fighterShots[fighterSlot++ % fighterShots.Length];
                if (shot == lastShot)
                {
                    shot = fighterShots[fighterSlot++ % fighterShots.Length];
                }
            }

            plan.Add(new TvSegment(t, t + duration, shot, red, null));
            t += duration;
            red = !red;
            lastWasInsert = insert;
            lastShot = shot;
            slot++;
        }

        // 端数は、ひとつ前のカットを延ばして埋める（リプレイ・傷のアップは決まった長さなので延ばさない）。
        if (t < end - 1e-3f && plan[^1] is { Shot: not (TvShot.Replay or TvShot.Wound or TvShot.Main) } tail)
        {
            plan[^1] = tail with { End = end };
            t = end;
        }

        plan.Add(new TvSegment(t, breakVideoSeconds + 5f, TvShot.Main, redFirst, null));
        return plan;

        void Remember(TvWound wound)
        {
            if (wound.Body is not null)
            {
                _shown.Add(wound.Body);
            }
        }
    }

    /// <summary>決着の後、勝者・敗者を映す配分（映像の長さに対する割合）。勝者を一番長く（アップ 3〜4 秒）、敗者はやや短く、最後に引き。</summary>
    private const float EndWinnerShare = 0.40f;

    private const float EndLoserShare = 0.30f;

    /// <summary>
    /// 決着の後（勝敗の画面の前）のカット割り（決着の歩からの映像の秒。<paramref name="endVideoSeconds"/> は 8〜10 秒の想定）:
    /// 勝者の手持ちのアップ（約 4 割、3〜4 秒）→ 敗者（約 3 割、2〜3 秒。倒れていればリング脇の低い所から、立っていれば手持ち）→ リング全体の引き（残り、2 秒前後）。
    /// 引き分けは両者を同じ長さで映してから引き。決まった割合なので同じ試合なら同じカット割り（乱数なし）。
    /// </summary>
    /// <param name="endVideoSeconds">決着の後の映像の長さ [s]。</param>
    /// <param name="winnerRed">勝者が赤か（引き分けは null）。</param>
    /// <param name="loserDown">敗者（引き分けなら青）が倒れているか。</param>
    public static IReadOnlyList<TvSegment> PlanEnd(float endVideoSeconds, bool? winnerRed, bool loserDown)
    {
        var plan = new List<TvSegment>();
        if (winnerRed is null)
        {
            var half = endVideoSeconds * 0.3f;
            plan.Add(new TvSegment(0f, half, TvShot.Handheld, true, null));
            plan.Add(new TvSegment(half, half * 2f, TvShot.Handheld, false, null));
            plan.Add(new TvSegment(half * 2f, endVideoSeconds + 5f, TvShot.Wide, true, null));
            return plan;
        }

        var winner = endVideoSeconds * EndWinnerShare;
        var loser = winner + (endVideoSeconds * EndLoserShare);
        plan.Add(new TvSegment(0f, winner, TvShot.Handheld, winnerRed.Value, null));
        plan.Add(new TvSegment(winner, loser, loserDown ? TvShot.Ringside : TvShot.Handheld, !winnerRed.Value, null));
        plan.Add(new TvSegment(loser, endVideoSeconds + 5f, TvShot.Wide, winnerRed.Value, null));
        return plan;
    }

    /// <summary>
    /// 試合の始め（入場からゴングまで）のカット割り: リング全体の引き → 赤の手持ち → 青の手持ち → 引き（それぞれ約 1/4）。選手が始めのエモートをする間、2 人を順に映す。
    /// </summary>
    public static IReadOnlyList<TvSegment> PlanIntro(float introVideoSeconds)
    {
        var quarter = introVideoSeconds * 0.25f;
        return
        [
            new TvSegment(0f, quarter, TvShot.Wide, true, null),
            new TvSegment(quarter, quarter * 2f, TvShot.Handheld, true, null),
            new TvSegment(quarter * 2f, quarter * 3f, TvShot.Handheld, false, null),
            new TvSegment(quarter * 3f, introVideoSeconds + 5f, TvShot.Wide, false, null),
        ];
    }

    /// <summary>ラウンド中・決着の後のカメラ: ダウンを取られた選手がいれば、一呼吸おいて天井とリング脇を交互に。</summary>
    public (TvShot Shot, Fighter? Subject) Live(BoxingGame game, float videoTime)
    {
        var downed = game.Player.IsKnockedDown ? game.Player : game.Cpu.IsKnockedDown ? game.Cpu : null;
        if (game.MatchOver && downed is null)
        {
            downed = game.PlayerWins > game.CpuWins ? game.Cpu : game.CpuWins > game.PlayerWins ? game.Player : null;
        }

        if (downed is null || game.InBreak)
        {
            _downSince = null;
            return (TvShot.Main, null);
        }

        _downSince ??= videoTime;
        var since = videoTime - _downSince.Value - DownCutDelay;
        if (since < 0f)
        {
            return (TvShot.Main, null);
        }

        if (!game.CountsDowns)
        {
            // ダウンを数えない団体（VFC）: 倒れた相手への追撃が長く続くので、両者の全身が入る俯瞰（いつものカメラ。倒れた選手がいると高く引く）を主にし、
            // 真上と倒れた選手の寄りは間に短く挟む（2026-11-19、ユーザー: 追撃のカメラワークが見にくい。俯瞰を主に、上からとアップは補助）。
            var cycle = since % ((DownOverviewSeconds + InsertShotSeconds) * 2f);
            var half = DownOverviewSeconds + InsertShotSeconds;
            return (cycle % half) < DownOverviewSeconds ? (TvShot.Main, null) : (cycle < half ? TvShot.Ceiling : TvShot.Ringside, downed);
        }

        return (((int)(since / DownShotSeconds)) % 2 == 0 ? TvShot.Ceiling : TvShot.Ringside, downed);
    }

    /// <summary>ダウンを数えない団体で、倒れた選手がいる間の俯瞰の 1 カットの長さ [映像の s]（間に真上か寄りを <see cref="InsertShotSeconds"/> 秒挟む）。見て決めた値。</summary>
    private const float DownOverviewSeconds = 7f;

    /// <summary>
    /// 選手がどれだけ横たわっているか（0 = 腰から頭が真上、1 = 腰と頭が同じ高さ）。腰から頭への線の傾き（高さの差 ÷ 長さ）から。体格によらない。カメラの高さを決める（見た目だけ）。
    /// </summary>
    public static float Lying(Fighter f)
    {
        var spine = f.HeadPosition - f.PelvisPosition;
        var length = spine.Length();
        return length < 1e-4f ? 0f : Math.Clamp(1f - (spine.Y / length), 0f, 1f);
    }

    /// <summary>天井のカメラ: 倒れた選手の腰の真上から見下ろし、ゆっくり寄る。</summary>
    public (Matrix4x4 ViewProjection, Vector3 Eye) Ceiling(BoxingGame game, Fighter subject, float shotTime)
    {
        var target = (subject.PelvisPosition + subject.ChestPosition) * 0.5f;
        var axis = game.Cpu.PelvisPosition - game.Player.PelvisPosition;
        axis.Y = 0f;
        var up = axis.LengthSquared() > 1e-6f ? Vector3.Normalize(axis) : Vector3.UnitZ;
        var eye = target + new Vector3(0f, 2.535f - (0.169f * shotTime), 0f);
        eye = OutsideBody(eye, subject == game.Player ? game.Cpu : game.Player);
        return DisplaySpace.Standard.Camera(eye, target, up, 40f * MathF.PI / 180f, Aspect, 0.02f, 30f, TvDirector.CameraMargin); // 物理の空間で決めた目 → 表示の空間（部屋の内側へ寄せる）
    }

    /// <summary>
    /// リング脇のカメラマン: 倒れた選手を、リングの内側の床の高さから見る（選手はロープ際に倒れることが多いので、外からでは体の中に入る）。
    /// 選手の大きさ（頭と胸の間）に比例した距離で、ゆっくり横へ回る。
    /// </summary>
    public (Matrix4x4 ViewProjection, Vector3 Eye) Ringside(BoxingGame game, Fighter subject, float shotTime)
    {
        var center = game.Layout.Center;
        var target = Vector3.Lerp(subject.PelvisPosition, subject.HeadPosition, 0.6f);
        var inward = new Vector3(center.X - target.X, 0f, center.Z - target.Z);
        inward = inward.LengthSquared() > 1e-4f ? Vector3.Normalize(inward) : Vector3.UnitX;
        // 相手の選手が手前をふさがない側へ回る（左右のうち相手の胸から遠い方）。
        var opponent = subject == game.Player ? game.Cpu : game.Player;
        var swing = 0.6f - (0.1f * shotTime);
        var left = target + (Vector3.Transform(inward, Quaternion.CreateFromAxisAngle(Vector3.UnitY, swing)) * BodyScale(subject) * 6f);
        var right = target + (Vector3.Transform(inward, Quaternion.CreateFromAxisAngle(Vector3.UnitY, -swing)) * BodyScale(subject) * 6f);
        // 回り込む側は、カットの始め（別の選手・経過時間が戻った）にだけ選び、そのカットの間は変えない。
        // 毎コマ選び直すと、相手が動くたびに左右が入れ替わり、視点が 0.2〜0.6 秒ごとに飛んだ（2026-11-18、ユーザー: 正面のカメラがパカパカ入れ替わる）。
        if (subject != _ringsideSubject || shotTime < _ringsideShotTime)
        {
            _ringsideSubject = subject;
            _ringsideSide = Vector3.DistanceSquared(left, opponent.ChestPosition) >= Vector3.DistanceSquared(right, opponent.ChestPosition) ? 1f : -1f;
        }

        _ringsideShotTime = shotTime;
        var eye = _ringsideSide > 0f ? left : right;
        eye.Y = subject.PelvisPosition.Y + (BodyScale(subject) * 0.9f);
        eye = OutsideBody(eye, subject == game.Player ? game.Cpu : game.Player);
        return DisplaySpace.Standard.Camera(eye, target, Vector3.UnitY, 38f * MathF.PI / 180f, Aspect, 0.01f, 30f, TvDirector.CameraMargin); // 物理の空間で決めた目 → 表示の空間（部屋の内側へ寄せる）
    }

    /// <summary>
    /// カメラの目を、映していない方の選手の体の外へ押し出す（体の軸 = 腰から頭の線分から、体の大きさ × <see cref="BodyClearance"/> の外）。
    /// 倒れた選手を斜め前・低い所から撮るカメラの目が、そばに立つ相手の体の中に入り、画面全体が肌の色で埋まった（2026-11-18、VFC の決着の後）。見た目だけ。
    /// </summary>
    private static Vector3 OutsideBody(Vector3 eye, Fighter other)
    {
        var a = other.PelvisPosition;
        var ab = other.HeadPosition - a;
        var along = Math.Clamp(Vector3.Dot(eye - a, ab) / MathF.Max(ab.LengthSquared(), 1e-6f), 0f, 1f);
        var nearest = a + (ab * along);
        var away = eye - nearest;
        var clearance = BodyScale(other) * BodyClearance;
        var distance = away.Length();
        if (distance >= clearance)
        {
            return eye;
        }

        // 軸の上にいれば、水平に相手の正面の外へ（向きが決まらないときは上へ）。
        away = distance > 1e-4f ? away / distance : Vector3.UnitY;
        return nearest + (away * clearance);
    }

    /// <summary>体の軸からカメラの目を離す距離（体の大きさ = 頭と胸の間 の倍数）。腕を広げた胴の半分の幅より少し外（見て決めた値）。</summary>
    private const float BodyClearance = 2.5f;

    /// <summary>選手の大きさの目安 [m]: 頭と胸の中心の間（体格が大きいほど長い）。カメラの距離をこれに比例させる。上限は、頭が断たれて飛んだときにカメラが部屋の端まで引かないように（体格の大きい選手でも 0.37 m ほど）。</summary>
    private static float BodyScale(Fighter f) => Math.Clamp(Vector3.Distance(f.HeadPosition, f.ChestPosition), 0.0845f, 0.563f);

    /// <summary>リングの中のカメラマン（休み）: コーナーで休む選手の正面、胸の高さから手持ちで上半身を撮り、少しずつ寄る。</summary>
    public (Matrix4x4 ViewProjection, Vector3 Eye) Corner(BoxingGame game, Fighter subject, float shotTime, float videoTime)
    {
        var center = game.Layout.Center;
        var chest = subject.ChestPosition;
        var inward = new Vector3(center.X - chest.X, 0f, center.Z - chest.Z);
        inward = inward.LengthSquared() > 1e-4f ? Vector3.Normalize(inward) : Vector3.UnitZ;
        var side = Vector3.Cross(Vector3.UnitY, inward);
        var distance = BodyScale(subject) * (5.2f - (0.4f * shotTime));
        // 手持ちの揺れ（決まった正弦の和。見た目だけ）。
        var sway = (side * (0.0225f * MathF.Sin(1.3f * videoTime))) + new Vector3(0f, 0.0169f * MathF.Sin((2.1f * videoTime) + 1f), 0f);
        var eye = chest + (inward * distance) + (side * 0.225f) + new Vector3(0f, 0.113f, 0f) + sway;
        var target = Vector3.Lerp(chest, subject.HeadPosition, 0.6f);
        eye = OutsideBody(eye, subject == game.Player ? game.Cpu : game.Player);
        return DisplaySpace.Standard.Camera(eye, target, Vector3.UnitY, 45f * MathF.PI / 180f, Aspect, 0.01f, 30f, TvDirector.CameraMargin); // 物理の空間で決めた目 → 表示の空間（部屋の内側へ寄せる）
    }

    /// <summary>
    /// リング全体のカメラ（休み）: 手前の角の上から、リングとコーナーの 2 人が入る引きの絵を、ゆっくり横へ流す。
    /// リングの大きさに比例した距離・高さ（武器の広いリングでも入る）。見た目だけ。
    /// </summary>
    public (Matrix4x4 ViewProjection, Vector3 Eye) Wide(BoxingGame game, float shotTime)
    {
        var center = game.Layout.Center;
        var size = game.Layout.Size;
        // 手前（プレイヤー側）から、角度をゆっくり振る（-0.35 → +0.1 rad ほど）。
        var azimuth = -0.35f + (0.045f * shotTime);
        // 高さは 2 人の胸から測る（リングはテーブルの上にあるので、床から測るとテーブルの縁が手前をふさぐ）。
        var level = (game.Player.ChestPosition.Y + game.Cpu.ChestPosition.Y) * 0.5f;
        var eye = new Vector3(center.X, level + (size * 0.95f), center.Z) + new Vector3(MathF.Sin(azimuth), 0f, -MathF.Cos(azimuth)) * (size * 1.1f);
        var target = new Vector3(center.X, level - (size * 0.12f), center.Z);
        return DisplaySpace.Standard.Camera(eye, target, Vector3.UnitY, 45f * MathF.PI / 180f, Aspect, 0.02f, 30f, TvDirector.CameraMargin); // 物理の空間で決めた目 → 表示の空間（部屋の内側へ寄せる）
    }

    /// <summary>
    /// リングの中の手持ちカメラ（休み）: カメラマンが選手の斜め前（2 人で反対側）に立ち、胸から上を撮る。
    /// 狙いの点は選手の動きに少し遅れて追い（時定数 0.35 秒）、手の揺れ（周期の違う正弦の和）・ゆっくりした寄り引きとズームの呼吸が付く。
    /// コーナー（<see cref="Corner"/>）より近く、顔と肩が大きく入る。見た目だけ。呼ぶたびに 1 コマぶん遅れて追う状態を進める（1 コマに 1 回呼ぶ）。
    /// </summary>
    public (Matrix4x4 ViewProjection, Vector3 Eye) Handheld(BoxingGame game, Fighter subject, float shotTime, float videoTime)
    {
        var center = game.Layout.Center;
        var chest = subject.ChestPosition;
        var aim = Vector3.Lerp(chest, subject.HeadPosition, 0.6f);
        if (_handSubject != subject || shotTime < 1.5f / fps)
        {
            _handSubject = subject;
            _handFocus = aim;
        }
        else
        {
            _handFocus += (aim - _handFocus) * (1f - MathF.Exp(-1f / (fps * 0.35f)));
        }

        var scale = BodyScale(subject);
        var inward = new Vector3(center.X - _handFocus.X, 0f, center.Z - _handFocus.Z);
        inward = inward.LengthSquared() > 1e-4f ? Vector3.Normalize(inward) : Vector3.UnitZ;
        // 斜め前（2 人で反対側へ振る）。
        var angle = (subject == game.Player ? 0.5f : -0.5f) + (0.08f * MathF.Sin(0.5f * videoTime));
        var direction = Vector3.Transform(inward, Quaternion.CreateFromAxisAngle(Vector3.UnitY, angle));
        // ゆっくりした寄り引き（歩みながら近づく）。
        var distance = scale * (3.3f - (0.12f * shotTime) + (0.25f * MathF.Sin((0.7f * videoTime) + 0.5f)));
        var shake = (Vector3.Cross(Vector3.UnitY, direction) * (0.0113f * MathF.Sin(2.3f * videoTime) + (0.00563f * MathF.Sin(5.1f * videoTime))))
            + new Vector3(0f, (0.0113f * MathF.Sin((1.7f * videoTime) + 1f)) + (0.00563f * MathF.Sin((4.3f * videoTime) + 2f)), 0f);
        // 横たわった選手（頭が腰の高さ近くまで下がった）は、胸の高さから撮ると重なった体で画面が埋まった（2026-11-18、VFC の決着の後）。
        // 頭が下がった分だけ、カメラマンは立ち上がって見下ろす（立っていれば 0、横たわれば距離の 1.2 倍の高さ）。
        var lying = Math.Clamp(1f - ((subject.HeadPosition.Y - subject.PelvisPosition.Y) / (scale * 3f)), 0f, 1f);
        var eye = _handFocus + (direction * distance) + new Vector3(0f, (scale * 0.12f) + (lying * distance * 1.2f), 0f) + shake;
        // 狙いの揺れは距離に比例（角度のぶれ）。
        var jitter = (Vector3.Cross(Vector3.UnitY, direction) * MathF.Sin((3.1f * videoTime) + 0.4f) + (Vector3.UnitY * MathF.Sin((2.7f * videoTime) + 1.3f))) * (0.006f * distance);
        var fov = 40f + (1.5f * MathF.Sin((0.6f * videoTime) + 2f));
        eye = OutsideBody(eye, subject == game.Player ? game.Cpu : game.Player);
        return DisplaySpace.Standard.Camera(eye, _handFocus + jitter, Vector3.UnitY, fov * MathF.PI / 180f, Aspect, 0.01f, 30f, TvDirector.CameraMargin); // 物理の空間で決めた目 → 表示の空間（部屋の内側へ寄せる）
    }

    /// <summary>
    /// 傷のアップ（休み）: リングの中のカメラマンが選手の正面に立ち、手持ちで上半身を映してから傷へ振り、ズームで寄る（切り替えない 1 カット）。
    /// 寄るほど手の揺れが大きく見えるよう、揺れは狙う点の方を動かす（見た目だけ、決まった正弦の和）。
    /// </summary>
    public (Matrix4x4 ViewProjection, Vector3 Eye) Wound(BoxingGame game, Fighter subject, TvWound wound, float shotTime, float videoTime)
    {
        static float Ease(float x) => x * x * (3f - (2f * x));
        var center = game.Layout.Center;
        var at = wound.Position;
        var scale = BodyScale(subject);
        // カメラは傷から測って置く（胸から測ると、倒れたままの選手ではマットの中に潜った）: 傷からリングの中央の方へ下がり、
        // 傷より上・足首より十分上から見下ろす。ゆっくり半歩前へ出る。
        var inward = new Vector3(center.X - at.X, 0f, center.Z - at.Z);
        inward = inward.LengthSquared() > 1e-4f ? Vector3.Normalize(inward) : Vector3.UnitZ;
        var side = Vector3.Cross(Vector3.UnitY, inward);
        var floor = MathF.Min(subject.AnklePosition(Hand.Left).Y, subject.AnklePosition(Hand.Right).Y);
        var back = scale * (4.4f - (0.5f * Ease(Math.Clamp(shotTime / WoundSeconds, 0f, 1f))));
        var eye = at + (inward * back) + (side * scale * 0.6f);
        eye.Y = MathF.Max(at.Y + (scale * 1.4f), floor + (scale * 1.6f));
        eye += (side * (0.0169f * MathF.Sin(1.3f * videoTime))) + new Vector3(0f, 0.0141f * MathF.Sin((2.1f * videoTime) + 1f), 0f);
        // 体全体（胸と腰の間）→ 傷へ振る（0.4〜1.3 秒）、ズームは 1.0〜3.0 秒で 46° → 12°（少し行き過ぎて戻る）。
        var pan = Ease(Math.Clamp((shotTime - 0.4f) / 0.9f, 0f, 1f));
        var zoom = Ease(Math.Clamp((shotTime - 1.0f) / 2.0f, 0f, 1f));
        var settle = shotTime > 3.0f ? 0.06f * MathF.Exp(-3f * (shotTime - 3.0f)) * MathF.Sin(9f * (shotTime - 3.0f)) : 0f;
        var fov = (46f + ((12f - 46f) * zoom)) * (1f + settle);
        var distance = Vector3.Distance(eye, at);
        var shake = ((side * MathF.Sin(3.1f * videoTime)) + (Vector3.UnitY * MathF.Sin((2.3f * videoTime) + 0.7f))) * (0.004f * distance);
        var body = Vector3.Lerp(subject.ChestPosition, subject.PelvisPosition, 0.3f);
        var target = Vector3.Lerp(body, at, pan) + shake;
        eye = OutsideBody(eye, subject == game.Player ? game.Cpu : game.Player);
        return DisplaySpace.Standard.Camera(eye, target, Vector3.UnitY, fov * MathF.PI / 180f, Aspect, 0.01f, 30f, TvDirector.CameraMargin); // 物理の空間で決めた目 → 表示の空間（部屋の内側へ寄せる）
    }

    /// <summary>
    /// リプレイのカメラ: 打った側と打たれた側の間（当たった所へ寄せた点）を、2 人を結ぶ線の横から見る。2026-11-24（ユーザー: 打つ所が見切れる・
    /// 倒れる場所にカメラが最初からある・腕が折れる瞬間が手前の腕に隠れる）に組み直した:
    /// <list type="bullet">
    /// <item>見る点は 2 人の胸の中点と当たった点の間で、コマごとにゆっくり追う（倒れていく体へ先回りしない）。距離は 2 人の間合いに比例し、打つ拳・武器も入る。</item>
    /// <item>回り込む側は、当たった点が打たれた側の胸から寄っている側（折れた腕・打たれた顔の側）。反対の腕・体の陰にならない。1 本の間は側を変えず、少しだけ回る。</item>
    /// </list>
    /// 見た目だけ（影の試合には触れない）。1 コマに 1 回呼ぶ。
    /// </summary>
    public (Matrix4x4 ViewProjection, Vector3 Eye) Replay(BoxingGame replay, TvHighlight highlight, float progress)
    {
        var victim = highlight.RedVictim ? replay.Player : replay.Cpu;
        var attacker = highlight.RedVictim ? replay.Cpu : replay.Player;
        var axis = victim.ChestPosition - attacker.ChestPosition;
        axis.Y = 0f;
        var spread = axis.Length();
        axis = spread > 1e-3f ? axis / spread : Vector3.UnitX;
        // 2 人の頭と腰が入る箱の真ん中から当たった点へ寄せた点を見て、箱の広がり（横・高さの大きい方）に比例して引く
        // （胸の間だけを見ると、倒れた選手が画面の下へ外れた）。
        Vector3[] points = [victim.HeadPosition, victim.PelvisPosition, attacker.HeadPosition, attacker.PelvisPosition];
        var min = points.Aggregate(Vector3.Min);
        var max = points.Aggregate(Vector3.Max);
        var extent = MathF.Max(MathF.Max(max.X - min.X, max.Z - min.Z), max.Y - min.Y);
        var desired = Vector3.Lerp((min + max) * 0.5f, highlight.Point, ReplayPointShare);
        var reach = MathF.Max(ReplayDistance, (MathF.Max(spread, extent) + ReplayMargin) / ReplayWidthPerDistance);
        var rise = ReplayRise + (ReplayLyingRise * Lying(victim));
        if (_replayOf != highlight)
        {
            _replayOf = highlight;
            _replayFocus = desired;
            _replayReach = reach;
            _replayRise = rise;
            _replaySide = ReplaySide(axis, highlight.Point - victim.ChestPosition);
        }
        else
        {
            var blend = CameraFollow.Blend(ReplayFollowRate, 1f / fps);
            _replayFocus = Vector3.Lerp(_replayFocus, desired, blend);
            _replayReach += (reach - _replayReach) * blend;
            _replayRise += (rise - _replayRise) * blend;
        }

        var angle = ReplaySweep * (progress - 0.5f);
        var direction = Vector3.Transform(_replaySide, Quaternion.CreateFromAxisAngle(Vector3.UnitY, angle));
        var eye = InsideCage(replay.Layout, _replayFocus + (direction * _replayReach) + new Vector3(0f, _replayRise * _replayReach, 0f));
        return DisplaySpace.Standard.Camera(eye, _replayFocus, Vector3.UnitY, 40f * MathF.PI / 180f, Aspect, 0.01f, 30f, TvDirector.CameraMargin); // 物理の空間で決めた目 → 表示の空間（部屋の内側へ寄せる）
    }

    /// <summary>
    /// リプレイで回り込む側（水平の単位ベクトル）: 打った側から打たれた側への向き <paramref name="axis"/> の横のうち、当たった点が打たれた側の胸から
    /// 寄っている側（<paramref name="offset"/> = 当たった点 − 胸）。ほぼ正面に当たったときは今までの側（<c>axis × 上</c>）。
    /// </summary>
    public static Vector3 ReplaySide(Vector3 axis, Vector3 offset)
    {
        var side = Vector3.Cross(axis, Vector3.UnitY);
        offset.Y = 0f;
        return Vector3.Dot(offset, side) < -ReplaySideDeadZone ? -side : side;
    }

    /// <summary>
    /// 檻（<see cref="RingLayout.IsCage"/>）なら、カメラの目を金網の内側（辺から <see cref="CageInset"/> 内）へ寄せ、寄せた水平の距離 × <see cref="CageRise"/> だけ高くする
    /// （近づいたぶん見下ろして 2 人を入れる）。狭い檻（3.66 m）では 2 人から 2.5 m 引く目が金網の外に出て、大事な場面が手前の金網でほとんど見えなかった
    /// （2026-11-24、ユーザー）。四角いリングはそのまま（ロープ越しの絵）。見た目だけ。
    /// </summary>
    public static Vector3 InsideCage(RingLayout layout, Vector3 eye)
    {
        if (!layout.IsCage)
        {
            return eye;
        }

        var center = layout.Center;
        var limit = layout.Half - CageInset;
        var flat = new Vector2(eye.X - center.X, eye.Z - center.Z);
        var before = flat.Length();
        for (var pass = 0; pass < 2; pass++)
        {
            for (var edge = 0; edge < 6; edge++)
            {
                var angle = HexCage.NormalAngle(edge);
                var normal = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                var over = Vector2.Dot(flat, normal) - limit;
                if (over > 0f)
                {
                    flat -= normal * over;
                }
            }
        }

        var lost = MathF.Max(0f, before - flat.Length());
        return new Vector3(center.X + flat.X, eye.Y + (lost * CageRise), center.Z + flat.Y);
    }

    /// <summary>檻の中でカメラの目を辺から離す距離 [m]（金網の棒と手前の描画の切れを避ける。見て決めた値）。</summary>
    private const float CageInset = 0.15f;

    /// <summary>金網の内側へ寄せた水平の距離に対して、目を高くする割合（寄ったぶん見下ろして 2 人を入れる。見て決めた値）。</summary>
    private const float CageRise = 0.6f;

    /// <summary>リプレイの見る点を、2 人の頭と腰の箱の真ん中から当たった点へ寄せる割合（見て決めた値）。</summary>
    private const float ReplayPointShare = 0.35f;

    /// <summary>打たれた側が横たわるほど足す見下ろしの高さ（距離に対する比。いつものカメラの倒れた選手の俯瞰と同じ考え。見て決めた値）。</summary>
    private const float ReplayLyingRise = 0.6f;

    /// <summary>リプレイのカメラの最短の距離 [m]（今までの 1.408 m。打ち合う間合いではこの距離）。</summary>
    private const float ReplayDistance = 1.408f;

    /// <summary>2 人の間合いの外に取る余白 [m]（両側の頭と振った腕が入る）。</summary>
    private const float ReplayMargin = 0.8f;

    /// <summary>画角 40°・16:9 の横幅は距離の約 1.3 倍。</summary>
    private const float ReplayWidthPerDistance = 1.3f;

    /// <summary>見る点・距離を追う速さ [1/s]（時定数 0.8 秒。倒れていく体へゆっくり付いていく）。</summary>
    private const float ReplayFollowRate = 1.25f;

    /// <summary>1 本のリプレイで回り込む角 [rad]（約 34°。今までの 80° は、スローを遅くすると回りすぎに見える）。</summary>
    private const float ReplaySweep = 0.6f;

    /// <summary>見下ろす高さ（距離に対する比。今までの 0.282 / 1.408）。</summary>
    private const float ReplayRise = 0.2f;

    /// <summary>当たった点が胸の正面にほぼ重なるとき（[m]、これより小さい横のずれ）は、今までの側から撮る。</summary>
    private const float ReplaySideDeadZone = 0.02f;

    private TvHighlight? _replayOf;
    private Vector3 _replayFocus;
    private Vector3 _replaySide;
    private float _replayReach;
    private float _replayRise;

    private float Aspect => (float)width / height;

    /// <summary>中継のカメラの目を、部屋の壁・床・天井の照明からこれだけ内側に保つ [m]（<see cref="LivingRoom.KeepInside"/>。見た目だけ）。</summary>
    public const float CameraMargin = 0.25f;
}
