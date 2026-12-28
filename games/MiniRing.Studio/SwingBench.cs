using System.Collections.Immutable;
using MiniRing.Bots;
using MiniRing.Motion;
using MiniRing.Training;
using MiniRing.Weapons;

namespace MiniRing.Studio;

/// <summary>場面 <c>swing</c> のキー（1 フレーム分）。</summary>
internal readonly record struct SwingKeys(int Step = 0, int Time = 0, int Form = 0, int Standoff = 0, int Turn = 0, bool Insert = false, bool Delete = false, bool StrikeHere = false, bool Cut = false,
    bool Continuous = false, bool Opponent = false, bool Weapon = false, bool Edge = false, bool Reset = false, bool Undo = false, bool Save = false, bool Edit = false);

/// <summary>
/// 技づくりと試し切りの机（場面 <c>swing</c>、docs/FIGHTER_KIT.md「技づくりと試し切り」）: 作りかけの型・選んでいる鍵・元に戻す履歴・相手と武器・直近の結果。
/// 世界を作り直しても残る状態だけを持つ（窓も物理も知らない）。
/// </summary>
internal sealed class SwingBench
{
    public const int HistoryLimit = 50;

    /// <summary>[ ] を 1 回押したときの時刻の動き [s]。</summary>
    private const float TimeStep = 0.01f;

    /// <summary>+ − を 1 回押したときの間合いの動き [m]。</summary>
    private const float StandoffStep = 0.05f;

    /// <summary>通り道ごと回すときの 1 回の角 [rad]（約 3°）。</summary>
    private const float TurnStep = 0.05f;

    /// <summary>試し切りの武器: 木刀と真剣（同じ扱いなので同じ型で振れる）。</summary>
    private static readonly WeaponKind[] Weapons = [WeaponLibrary.Get("bokken").Kind, WeaponKind.Katana];

    private static readonly IReadOnlyList<MoveFile> Forms = MoveExport.KatanaFlows();

    private ImmutableStack<SwingDraft> _history = [];
    private IReadOnlyList<(MoveFile Move, string Path)> _own = [];
    private Func<string, float?> _ownStandoff = _ => null;

    public SwingBench(string form = "flow-men") => Start(Forms.First(f => f.Id == form));

    /// <summary>
    /// 見せているファイターの自分の型（パッケージの <c>moves/</c>）と、型ごとの間合いの差分（教育の <c>Forms.&lt;型&gt;.Reach</c>、無ければ null）を渡す。
    /// 型を替えるキーは自分の型を先に回り、同じ名前の組み込みの型は隠す（試合でも差し替わる）。
    /// </summary>
    public void Use(IReadOnlyList<(MoveFile Move, string Path)> own, Func<string, float?> standoff) => (_own, _ownStandoff) = (own, standoff);

    /// <summary>型を替えるキーで回る順: 自分の型、差し替えていない組み込みの型。</summary>
    private IReadOnlyList<(MoveFile Move, string? Path)> Choices =>
        [.. _own.Select(o => (o.Move, (string?)o.Path)), .. Forms.Where(f => _own.All(o => o.Move.Id != f.Id)).Select(f => (f, (string?)null))];

    public SwingDraft Draft { get; private set; } = null!;

    /// <summary>始まりの型（組み込みの型の名前か、読んだファイルの名前）。</summary>
    public string Base { get; private set; } = "";

    /// <summary>この机が読むか書くかしたファイル。保存先がこれと同じときだけ上書きしてよい（別のファイターの同じ名前の技は別の物）。</summary>
    public string? OwnedPath { get; private set; }

    public bool Changed { get; private set; }
    public int Key { get; private set; }
    public WeaponKind Weapon { get; private set; } = Weapons[0];
    public SwingOpponent Opponent { get; private set; } = SwingOpponent.Bare;

    /// <summary>刃の向きを、斬りの面に自動で合わせるか（<see cref="SwingDraft.AlignEdge"/>）。</summary>
    public bool AlignEdge { get; private set; } = true;

    /// <summary>間合いへ足す長さ [m]（型ごとの直しの上に）。</summary>
    public float Standoff { get; private set; }

    public bool Continuous { get; private set; }

    /// <summary>試し切りの世界を見せているか（false なら鍵を編集する世界）。</summary>
    public bool Cutting { get; private set; }

    public SwingOutcome? Last { get; private set; }

    /// <summary>1 つ前の結果（直す前との比べ）。</summary>
    public SwingOutcome? Previous { get; private set; }

    public StalkState? Bamboo { get; private set; }
    public (int Swings, int Points) Tally { get; private set; }

    /// <summary>試合と同じ間合いの直しを含む、試し切り 1 回。</summary>
    public SwingTrial NewTrial(float armReach) => new(Weapon, Draft.Move, armReach, Opponent, (_ownStandoff(Base) ?? SwingTrial.StandoffOf(Weapon, Base)) + Standoff);

    public SwordMotion Motion() => FormSwordsman.BuildFlow(Weapon, Draft.Move);

    /// <summary>この型から始める。ファイルから読んだ型は同じ名前へ書き戻し、組み込みの型は新しい名前（<c>my-…</c>）にする。</summary>
    public void Open(MoveFile move, string? path = null)
    {
        var builtIn = path is null && Forms.Any(f => f.Id == move.Id);
        if (builtIn) { Start(move); }
        else
        {
            _history = [];
            (Draft, Base, OwnedPath, Changed, Cutting) = (SwingDraft.From(move), BaseOf(move.Id), path, false, false);
            Key = StrikeKey();
        }

        ClearResults();
    }

    private static string ShortName(string form) => form.StartsWith("flow-", StringComparison.Ordinal) ? form["flow-".Length..] : form;

    /// <summary>この机が付けた名前（<c>my-&lt;型&gt;</c>・<c>my-&lt;型&gt;-2</c>）なら、基の型。違えばその名前のまま。</summary>
    private static string BaseOf(string id) =>
        Forms.Select(f => f.Id).Where(f => id == "my-" + ShortName(f) || id.StartsWith("my-" + ShortName(f) + "-", StringComparison.Ordinal)).MaxBy(f => f.Length) ?? id;

    private void Start(MoveFile form)
    {
        var name = ShortName(form.Id);
        _history = [];
        (Draft, Base, OwnedPath, Changed, Cutting) = (SwingDraft.From(form).Named("my-" + name), form.Id, null, false, false);
        Key = StrikeKey();
    }

    /// <summary>最初の打つ瞬間にいちばん近い鍵。</summary>
    private int StrikeKey()
    {
        var strike = Draft.Strikes[0];
        return Draft.Keys.Select((k, i) => (Distance: MathF.Abs(k.Time - strike), i)).Min().i;
    }

    public void Select(int key) => Key = Math.Clamp(key, 0, Draft.Keys.Count - 1);

    /// <summary>引きずりを決める: <paramref name="from"/> から変わっていれば、元に戻す履歴に積む。</summary>
    public void Commit(SwingDraft from)
    {
        if (from.Equals(Draft)) { return; }
        _history = _history.Push(from);
        if (_history.Count() > HistoryLimit) { _history = [.. _history.Take(HistoryLimit).Reverse()]; }
    }

    /// <summary>履歴に積まずに替える（引きずりの途中）。</summary>
    public void Preview(SwingDraft draft)
    {
        if (draft.Equals(Draft)) { return; }
        (Draft, Changed, Cutting) = (draft, true, false);
        Select(Key);
    }

    private void Edit(SwingDraft draft)
    {
        var from = Draft;
        Preview(draft);
        Commit(from);
    }

    /// <summary>キー 1 フレーム分。世界を作り直す要るなら true。保存は呼んだ側がする。</summary>
    public bool Press(in SwingKeys keys)
    {
        var (cutting, weapon, opponent, standoff) = (Cutting, Weapon, Opponent, Standoff);
        if (keys.Step != 0) { Select(Key + keys.Step); Cutting = false; }
        if (keys.Time != 0) { Edit(Draft.WithTime(Key, Draft.Keys[Key].Time + (keys.Time * TimeStep))); }
        if (keys.Turn != 0) { Edit(Draft.Turned(keys.Turn * TurnStep)); }
        if (keys.Insert && Draft.Insert(Key) is var (inserted, at)) { Edit(inserted); Select(at); }
        if (keys.Delete) { Edit(Draft.Remove(Key)); }
        if (keys.StrikeHere) { Edit(Draft.WithStrikeAt(Key)); }
        if (keys.Edge) { AlignEdge = !AlignEdge; }
        if (keys.Undo && !_history.IsEmpty)
        {
            _history = _history.Pop(out var before);
            (Draft, Changed, Cutting) = (before, true, false);
            Select(Key);
        }

        if (keys.Form != 0)
        {
            var choices = Choices;
            var now = choices.Select((f, i) => (f.Move.Id, i)).FirstOrDefault(f => f.Id == Base, (Id: "", i: keys.Form > 0 ? -1 : 0)).i;
            var (next, path) = choices[(now + keys.Form + choices.Count) % choices.Count];
            Open(next, path);
        }
        else if (keys.Reset && Choices.FirstOrDefault(f => f.Move.Id == Base).Move is { } form)
        {
            Edit(SwingDraft.From(form).Named(Draft.Move.Id));
        }

        if (keys.Weapon) { Weapon = Weapons[(Array.IndexOf(Weapons, Weapon) + 1) % Weapons.Length]; }
        if (keys.Opponent) { Opponent = (SwingOpponent)(((int)Opponent + 1) % Enum.GetValues<SwingOpponent>().Length); }
        if (keys.Standoff != 0) { Standoff = Math.Clamp(Standoff + (keys.Standoff * StandoffStep), -0.8f, 0.8f); }
        if ((weapon, opponent, standoff) != (Weapon, Opponent, Standoff)) { Cutting = false; ClearResults(); }
        if (keys.Edit) { (Cutting, Continuous) = (false, false); }
        if (keys.Continuous) { Continuous = !Continuous; }
        var cut = keys.Cut || (keys.Continuous && Continuous && !Cutting);
        if (cut) { Cutting = true; }
        if (!Cutting && cutting) { Continuous = false; }
        return cut || cutting != Cutting || weapon != Weapon || opponent != Opponent;
    }

    /// <summary>試し切り 1 回の結果（振れなければ null）。</summary>
    public void Record(SwingOutcome? outcome, StalkState? bamboo)
    {
        (Previous, Last, Bamboo) = (Last, outcome, bamboo);
        Tally = (Tally.Swings + 1, Tally.Points + (outcome?.Point is null ? 0 : 1));
    }

    private void ClearResults() => (Previous, Last, Bamboo, Tally) = (null, null, null, (0, 0));

    /// <summary>書いた後に呼ぶ。</summary>
    public void Saved(string name, string path) => (Draft, OwnedPath, Changed) = (Draft.Named(name), path, false);
}
