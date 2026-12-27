using System.Numerics;

namespace MiniRing.Crowd;

/// <summary>主審の旗の示し方（撲刀の礼法、docs/BOKUTO.md）。どれも両手の目標の置き場所で、旗は腕の先に付いて動く。</summary>
public enum FlagSignal
{
    /// <summary>両旗を体の脇に下ろす（試合中）。</summary>
    Lowered,

    /// <summary>両旗をまっすぐ上げる（やめ）。</summary>
    BothUp,

    /// <summary>取った側の旗を斜め上へ上げる（一本・勝負あり）。</summary>
    Award,

    /// <summary>反則した側の旗を斜め下へ差す。</summary>
    Foul,

    /// <summary>両旗を体の前の低い所で交わして振る（相打ち: どちらも取らない）。</summary>
    Crossed,

    /// <summary>両旗を頭の上で交わす（引き分け）。</summary>
    Draw,
}

/// <summary>主審が見ている状況（ワールドの物理の空間）。</summary>
/// <param name="Self">自分の体フレーム。</param>
/// <param name="Center">自分の重心。</param>
/// <param name="Standing">立っているか。</param>
/// <param name="ArmReach">腕の長さ [m]。</param>
/// <param name="Red">赤方の腰。</param>
/// <param name="White">白方の腰。</param>
/// <param name="Layout">試合場。</param>
/// <param name="Lawless">規則が無くなった後か（審判に戻らず、離れる）。</param>
public readonly record struct OfficialSense(BodyFrame Self, Vector3 Center, bool Standing, float ArmReach, Vector3 Red, Vector3 White, RingLayout Layout, bool Lawless);

/// <summary>
/// 主審の頭（2026-12-27、ユーザーの指定）: 選手と同じ契約 <see cref="FighterCommand"/> だけを出す入力元。右手に赤旗、左手に白旗を持つので、
/// <b>赤方が自分の右手の側、白方が左手の側に見える所</b>（両者を結ぶ線の垂直二等分線の上の片側）へ歩き続ける。両者が回れば回り、入れ替われば間を突っ切らずに外を回る。
/// 見てから動くまでに人の反応の遅れがあるので、急に寄られれば避けきれず、巻き込まれることがある。立っていられるか・死ぬかは体と物理が決める。
/// </summary>
public sealed class OfficialMind
{
    /// <summary>歩く速さの上限 [m/s]（人の小走り。体の上限は <see cref="CrowdBody.WalkSpeed"/>）。</summary>
    private const float Pace = 2f;

    /// <summary>歩く速さが変わる上限 [m/s²]（人の歩き出し）。</summary>
    private const float StrideAccel = 4f;

    /// <summary>目標の場所へ寄る速さ [1/s]（1 m の遅れで 1.5 m/s）。</summary>
    private const float Approach = 1.5f;

    /// <summary>見た物が動きに出るまでの遅れの時定数 [s]（人の反応 0.2〜0.3 s）。</summary>
    private const float ReactionSeconds = 0.25f;

    /// <summary>両者の向きをならす時定数 [s]（組み合って近いと、結ぶ線の向きが細かく振れる）。</summary>
    private const float LineSeconds = 0.35f;

    /// <summary>回り込むとき、1 度に見込む角の上限 [rad]（円の外を回る。大きいと間を突っ切る）。</summary>
    private const float OrbitStep = 0.7f;

    /// <summary>選手がこの割合 × 立つ距離より近ければ離れる（2.0 m なら 1.4 m。木刀の届き 1.7 m ほどの内側: 近くで見る代わりに、流れた打ちに巻き込まれることがある）と、離れる速さ [1/s]。</summary>
    private const float KeepAwayShare = 0.7f;
    private const float AwayGain = 2.2f;

    /// <summary>試合場の床の縁から残す距離 [m]。</summary>
    private const float EdgeMargin = 0.5f;

    /// <summary>旗の手が目標へ移る速さの時定数 [s]（一本の旗は 0.2 s ほどで上がる）。</summary>
    private const float FlagSeconds = 0.09f;

    /// <summary>相打ちで旗を振る速さ [rad/s] と幅 [腕の長さ倍]。</summary>
    private const float WaveRate = 11f;
    private const float WaveWidth = 0.16f;

    /// <summary>
    /// 足の置き方。幅 0.55（脚の長さ比、約 0.45 m）: 顔をいつも両者へ向けて横へ歩くので、足を交差させずに運べる 1 歩の長さは足の幅で決まる。
    /// 0.3 では回り込み続けると足が体の後ろに残り、触られずに 1 分で 12 回中 10 回転んだ。0.42 で 5 回、0.55 で 2 回（2026-12-27）。
    /// </summary>
    private static readonly FootStance Upright = new(0.06f, 0.55f, 8f, -8f);

    private readonly float _distance;
    private Vector3 _red;
    private Vector3 _white;
    private Vector3 _line; // 赤 → 白の向き（ならした物）
    private Vector3 _stride;
    private Vector3 _facing;
    private Vector3 _right;
    private Vector3 _left;
    private float _turn = 1f; // 真後ろに回り込むときに選んだ側
    private float _time;
    private bool _seen;

    /// <param name="distance">両者の中点から取る距離 [m]。</param>
    /// <param name="facing">始めの向き。</param>
    public OfficialMind(float distance, Vector3 facing) => (_distance, _facing) = (distance, facing);

    /// <summary>今の旗の示し方。</summary>
    public FlagSignal Signal { get; private set; }

    /// <summary>旗を示す側（真 = 赤、偽 = 白。両旗の示し方では null）。</summary>
    public bool? ForRed { get; private set; }

    /// <summary>旗の示し方を変える（声と同じ歩に）。</summary>
    public void Show(FlagSignal signal, bool? forRed) => (Signal, ForRed) = (signal, forRed);

    /// <summary>赤が右手・白が左手に見える立ち位置の向き（中点から主審への単位ベクトル）。右手 = 前 × 上 なので、前 = 上 × 右手。</summary>
    internal static Vector3 SideOf(Vector3 redToWhite) => -Vector3.Normalize(Vector3.Cross(Vector3.UnitY, -redToWhite));

    /// <summary>1 歩分の目標。</summary>
    public FighterCommand Read(in OfficialSense sense, float dt)
    {
        _time += dt;
        var see = 1f - MathF.Exp(-dt / ReactionSeconds);
        (_red, _white) = _seen ? (Vector3.Lerp(_red, sense.Red, see), Vector3.Lerp(_white, sense.White, see)) : (sense.Red, sense.White);
        var line = Flat(_white - _red);
        if (!_seen)
        {
            _line = line.LengthSquared() > 1e-6f ? Vector3.Normalize(line) : Vector3.UnitZ;
            _seen = true;
        }

        // 離れているほど向きが確か: 重なるほど近い間は、前の向きを信じる。
        _line += (line - _line) * (1f - MathF.Exp(-dt / LineSeconds));
        var along = _line.LengthSquared() > 1e-4f ? Vector3.Normalize(_line) : Vector3.UnitZ;
        if (!sense.Standing)
        {
            _stride = Vector3.Zero;
            var low = new Vector3(0.25f, -0.55f, 0.35f) * sense.ArmReach;
            return new FighterCommand(Vector3.Zero, _facing, new HandCommand(low, false), new HandCommand(low with { X = -low.X }, false));
        }

        var middle = 0.5f * (_red + _white);
        var from = Flat(sense.Center - middle);
        var want = Goal(sense, middle, from, SideOf(along));
        var walk = Approach * Flat(want - sense.Center);
        walk = walk.Length() > Pace ? Vector3.Normalize(walk) * Pace : walk;
        walk += Away(sense.Center, _red, KeepAwayShare * _distance) + Away(sense.Center, _white, KeepAwayShare * _distance);
        var change = walk - _stride;
        var most = StrideAccel * dt;
        _stride += change.Length() > most ? Vector3.Normalize(change) * most : change;
        if (from.LengthSquared() > 1e-4f)
        {
            _facing = -Vector3.Normalize(from); // いつも両者の間を向く
        }

        var (left, right) = Flags(sense.Lawless ? FlagSignal.Lowered : Signal, ForRed, sense.ArmReach);
        var ease = 1f - MathF.Exp(-dt / FlagSeconds);
        (_left, _right) = _left == default ? (left, right) : (Vector3.Lerp(_left, left, ease), Vector3.Lerp(_right, right, ease));
        var move = _stride / CrowdBody.WalkSpeed;
        return new FighterCommand(move.LengthSquared() > 1f ? Vector3.Normalize(move) : move, _facing, new HandCommand(_left, false), new HandCommand(_right, false), Stance: Upright, Gaze: middle + new Vector3(0f, 0.4f, 0f));
    }

    /// <summary>行きたい場所: 目標の側へ、両者のまわりの円に沿って回る。規則が無くなった後は、そのまま外へ離れる。</summary>
    private Vector3 Goal(in OfficialSense sense, Vector3 middle, Vector3 from, Vector3 side)
    {
        var now = from.LengthSquared() > 1e-4f ? Vector3.Normalize(from) : side;
        Vector3 want;
        if (sense.Lawless)
        {
            want = middle + (now * sense.Layout.Size);
        }
        else
        {
            var angle = MathF.Atan2(Vector3.Dot(Vector3.Cross(now, side), Vector3.UnitY), Vector3.Dot(now, side));
            if (MathF.Abs(angle) < 0.75f * MathF.PI)
            {
                _turn = angle < 0f ? -1f : 1f;
            }
            else
            {
                angle = _turn * MathF.Abs(angle); // ほぼ真後ろ: 前に選んだ側から回る（毎歩、左右に迷わない）
            }

            want = middle + (_distance * Vector3.Transform(now, Quaternion.CreateFromAxisAngle(Vector3.UnitY, Math.Clamp(angle, -OrbitStep, OrbitStep))));
        }

        // 床から落ちない。
        var room = sense.Layout.Half - EdgeMargin;
        var off = want - sense.Layout.Center;
        return sense.Layout.Center + new Vector3(Math.Clamp(off.X, -room, room), off.Y, Math.Clamp(off.Z, -room, room));
    }

    private static Vector3 Away(Vector3 self, Vector3 fighter, float keep)
    {
        var off = Flat(self - fighter);
        var distance = off.Length();
        return distance > 1e-4f && distance < keep ? off / distance * (AwayGain * (keep - distance)) : Vector3.Zero;
    }

    /// <summary>旗の示し方ごとの両手の目標（体フレーム。+X が左手の側）。</summary>
    private (Vector3 Left, Vector3 Right) Flags(FlagSignal signal, bool? forRed, float reach)
    {
        var low = new Vector3(0.24f, -0.86f, 0.2f);
        var up = new Vector3(0.2f, 0.9f, 0.22f);
        var award = new Vector3(0.62f, 0.68f, 0.25f);
        var foul = new Vector3(0.66f, -0.5f, 0.45f);
        var wave = WaveWidth * MathF.Sin(WaveRate * _time);
        var (left, right) = signal switch
        {
            FlagSignal.BothUp => (up, up),
            FlagSignal.Award => forRed == true ? (low, award) : (award, low),
            FlagSignal.Foul => forRed == true ? (low, foul) : (foul, low),
            FlagSignal.Crossed => (new Vector3(wave - 0.05f, -0.45f, 0.6f), new Vector3(-wave - 0.05f, -0.4f, 0.6f)), // 右は下で符号を返す
            FlagSignal.Draw => (new Vector3(-0.08f, 0.88f, 0.3f), new Vector3(-0.08f, 0.88f, 0.3f)),
            _ => (low, low),
        };
        return (left * reach, right with { X = -right.X } * reach);
    }

    private static Vector3 Flat(Vector3 v) => new(v.X, 0f, v.Z);
}
