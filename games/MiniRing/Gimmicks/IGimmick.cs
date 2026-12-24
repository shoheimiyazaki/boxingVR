using System.Numerics;
using Aigis.Foundation.Voxels;
using Aigis.Physics;
using MiniRing.Venues;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing.Gimmicks;

/// <summary>
/// 試合に置かれたギミック 1 個。動かしてよいのは支えの点と駆動の力だけで、物の姿勢は物理が決める（CLAUDE.md §1.1・§1.2）。
/// 呼ばれる順は、選手の前に作った組・後に作った組のそれぞれの中で会場の並びの順（試合の再現がこの順に依る、§1.6）。
/// </summary>
public interface IGimmick
{
    /// <summary>置いた物の名前。</summary>
    public string Name { get; }

    /// <summary>描画・灯り・カメラが読む、共通の今の様子。</summary>
    public GimmickView View { get; }

    /// <summary>筋書きの合図: これから <paramref name="warn"/> 秒の前触れを始める。自分の時計で動く物は受けない。</summary>
    public void Trigger(float warn) => throw new InvalidOperationException($"{Name} は筋書きの合図を受けません。");

    /// <summary>物理の歩の前: 支えと駆動を動かす。</summary>
    public void BeforeStep(float dt)
    {
    }

    /// <summary>物理の歩の直後（応力で潰す・押された体の仕事を数える）。</summary>
    public void AfterStep()
    {
    }

    /// <summary>歩の当たりの全部（武器・蹴り・肘）の後。</summary>
    public void AfterContacts()
    {
    }

    /// <summary><see cref="BoxingGame.Step"/> の終わりに、粉・小石と音のもとになる量を出す（見た目と音だけ。試合に響かない）。</summary>
    public void Effects(float dt)
    {
    }
}

/// <summary>種類ごとの今の様子を出すギミック（試験と研究の道具用。<see cref="BoxingGame.GimmickStates{T}"/>）。</summary>
public interface IGimmickState<T>
{
    public T State { get; }
}

/// <summary>体を脅かすギミック: 見えている様子から、これから通る所を出す（筋書きの時刻のように見えない値は使わない）。危なさへの換算は <see cref="HazardField"/> の 1 つの式。</summary>
public interface IHazardSource
{
    public void Forecast(HazardSink into);
}

/// <summary>弾を止める動く硬い箱（鉄の機械）を持つギミック: 動力の剛体なので、止まった物の光線では見つからない。</summary>
public interface IGimmickBarrier
{
    /// <summary>剛体の番号と、箱の半分の大きさ。</summary>
    public (int Body, Vector3 Half) Barrier { get; }
}

/// <summary>足の下の面として読める箱を持つギミック（<see cref="Terrain.ISurfaceSource"/> の 1 つ）。今は面が無ければ false。</summary>
public interface IGimmickSurface
{
    public bool TryGetSurface(out (Vector3 Center, Vector3 Half, Quaternion Inverse, float Y, SurfaceMaterial Material) box);
}

/// <summary>自分で形を描くギミック（節のある生き物のように、部品の箱では表せない物。描画だけ）。</summary>
public interface IGimmickFigure
{
    public void WriteInstances(List<Aigis.Render.PrimitiveInstance> into);
}

/// <summary>体に取り付くギミック: 取り付かれた人が払う所を読む。</summary>
public interface IGimmickPest
{
    /// <summary>その体に取り付いている物の所（物理の空間）。無ければ null。</summary>
    public Vector3? OnBody(Fighter fighter);
}

/// <summary>前触れが始まった合図（全部の種類が同じ口へ出す: 音・数え・試験が 1 か所で受ける）。</summary>
/// <param name="Name">置いた物の名前。</param>
/// <param name="Kind">力学の部品の名前。</param>
/// <param name="Point">前触れの出る所（物理の空間）。</param>
/// <param name="Seconds">前触れの長さ [s]（危なくなるまで）。</param>
public readonly record struct GimmickCue(string Name, string Kind, Vector3 Point, float Seconds);

/// <summary>ギミックが体へ与えた 1 回の衝撃（<see cref="IGimmickHost.Blow"/>）: 何が・その質量 [kg]・誰の・どの部位の剛体へ・どこへ・力積 [N·s]・止めた速さ [m/s]・仕事 [J]・相手の材質・押す向き。</summary>
public readonly record struct BodyBlow(string Name, float Mass, Fighter Victim, int Part, Vector3 Point, float Impulse, float Stop, float Energy, SurfaceMaterial Material, Vector3 Push);

/// <summary>応力で潰れたセルの後始末（<see cref="IGimmickHost.Crush"/>）: 何が・潰した仕事 <paramref name="Work"/> [J]・誰の・どの部位の・どのセルが、<paramref name="From"/> にある物に押されて。<paramref name="Cause"/> は骨が断たれた原因の名前（部品の名前）。</summary>
public readonly record struct CrushedCells(string Name, float Work, Fighter Victim, VoxelPart Part, List<RemovedVoxel> Cells, Vector3 From, string Cause);

/// <summary>ギミックが試合へ触れる口。これ以外の <see cref="BoxingGame"/> の中身は見せない。</summary>
public interface IGimmickHost
{
    public PhysicsWorld World { get; }

    /// <summary>会場の座標の原点（リングの面の中心、物理の空間）。</summary>
    public Vector3 Origin { get; }

    public Terrain Terrain { get; }

    /// <summary>体（選手と会場の NPC）。</summary>
    public IReadOnlyList<Fighter> Fighters { get; }

    /// <summary>仕掛けが動く時間か（始めの挨拶・ラウンドの間の休みは偽）。</summary>
    public bool Running { get; }

    /// <summary>試合の種と、ラウンドごとの種（乱数は <see cref="SeededUnit"/> に種と番号を渡して引く）。</summary>
    public int MatchSeed { get; }

    public int RoundSeed { get; }

    /// <summary>見た目の揺らぎだけに使う乱数（試合の計算に使わない）。</summary>
    public Random LookRandom { get; }

    /// <summary>
    /// ボクセルの備え付けを足す: 体・武器と同じ 1 つの当たりで触れる。<paramref name="name"/>・<paramref name="surface"/> は体へ当たったときの記録の名前と材質、
    /// <paramref name="footed"/> は足元で留まっている物か（割れたとき、足元につながった側が残る）。
    /// </summary>
    public Weapon AddFixture(WeaponKind kind, VoxelGrid grid, Vector3 center, Quaternion orientation, string name, SurfaceMaterial surface, bool footed = false);

    /// <summary>体への衝撃（床に落ちた衝撃と同じ道）。1 ボクセルにも満たなければ null。</summary>
    public CanvasImpact? Blow(in BodyBlow blow);

    /// <summary>応力で潰れたセルの後始末（拳・武器と同じ道: 欠片・骨の断ち・臓器の死）。死んだら真。</summary>
    public bool Crush(in CrushedCells crushed);

    /// <summary>あごで肉を削り取る（拳・武器と同じ道: 出血・骨の断ち・臓器の死）。<paramref name="volume"/> [m³] まで。実際に減った体積 [m³] を返す。</summary>
    public float Bite(Fighter victim, VoxelPart part, Vector3 at, Vector3 way, float volume);

    /// <summary>血・体液を飛ばす（見た目だけ）。<paramref name="copper"/> は青い血の割合。</summary>
    public void Spill(Vector3 at, Vector3 velocity, float volume, float copper);

    /// <summary>振り回される物（武器・グローブ・拳のボクセル）と、刃か。</summary>
    public IEnumerable<(Aigis.Physics.Voxels.VoxelBody Body, bool Edge)> Strikers { get; }

    /// <summary>前触れの合図を出す。</summary>
    public void Cue(in GimmickCue cue);

    /// <summary>備え付けの音のもとになる量を出す（<see cref="BoxingGame.StructureSounds"/>）。</summary>
    public void Sound(StructureSoundKind kind, Weapon body, float energy, float seconds = 0f);

    public void Sound(in StructureSound sound);

    /// <summary>粉の粒と、こぼれる小石（見た目だけ）。</summary>
    public void Puff(Vector3 at, Vector3 velocity, float life, float size);

    public void Pebble(Vector3 at, Vector3 velocity, Quaternion orientation, float size, Vector3 spin);
}
