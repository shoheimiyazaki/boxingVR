using System.Numerics;
using System.Text.Json.Serialization;
using MiniRing.Motion;

namespace MiniRing.Bots;

/// <summary>
/// 剣士の守り方: 相手の剣先を見て、当たりそうなら受ける（刀で）か外す（足で下がる・横へ）。<see cref="Mode"/> が <see cref="DefenseMode.Legacy"/> 以外なら、
/// 相手の武器を握りから先までの線として読み、受け流す・足と頭で外す（<see cref="WeaponDefense"/>。武器の種類によらない）。
/// </summary>
/// <param name="Enabled">守るか。</param>
/// <param name="BlockShare">受けるか外すかのうち、受ける割合（0..1。<see cref="DefenseMode.Legacy"/> だけ）。</param>
/// <param name="Horizon">剣先がこの先どこへ来るかを読む時間 [s]（剣先の今の速度のまま進むとして）。</param>
/// <param name="Margin">剣先が体の線（頭から腰）へこれより近づくと読めたら守る [腕の長さ]。</param>
/// <param name="ThreatSpeed">これより遅い剣先は見ない [腕の長さ / s]（構えた剣の揺れ）。</param>
/// <param name="HoldTime">受け・外しを続ける時間 [s]（読めなくなってから）。</param>
/// <param name="Counter">受けた後すぐに、近い間合いの技で打ち返すか（返し技）。</param>
/// <param name="WatchFists">相手の拳も見て守るか（拳で戦う相手・武器を落とした相手に）。</param>
/// <param name="Mode">守りの組み立て方。</param>
/// <param name="Deflect">受け流しで、刀が来る線を押す向きを、来る向きの真逆から体の外側へ傾ける角 [rad]（0 = 正面で止める）。</param>
/// <param name="Forte">受け流しで来る線と交わる、自分の刀の所（0 = 手元・1 = 先）。手元ほど手首にかかる梃子が短い。</param>
/// <param name="Lead">受け流しで、読んだ所よりこれだけ手前（来る向きの逆）で迎える [腕の長さ]。</param>
/// <param name="StepDelay">足で外すとき、足が動き出すまでの遅れの読み [s]。</param>
/// <param name="HeadTime">頭を沈める・引くのにかかる時間の読み [s]。</param>
/// <param name="Drive">受け流しで、迎える所より押す向きへこれだけ先を手の目標にする [腕の長さ]（当たる時にも腕が押している）。</param>
/// <param name="Bind">受け流しで、来る線のどこで迎えるか（0 = 相手の握り・1 = 先）。体へ来る点より握りの側なら、その分遅い所で迎える。</param>
/// <param name="Flat">受け流しで、刃でなく鎬（刀の平らな面）を来る線へ向けるか。</param>
/// <param name="Clearance">受け流しの刀（左手から先まで）を、自分の体の線（頭から腰）からこれより離しておく [腕の長さ]。</param>
/// <param name="Adaptive">速さの 2 乗と残り時間から、受け・そらし・流しを連続に決めるか。</param>
/// <param name="LoadSpeed">流す割合が半分になる基準の速さ [腕の長さ/s]（到達時間が Horizon のとき）。質量を見ない速さの 2 乗による負荷の近似。</param>
/// <param name="YieldAngle">負荷が十分大きいときの傾き [rad]。軽い打ちは Deflect へ近づく。</param>
/// <param name="YieldDistance">負荷が十分大きいとき、来る向きへ手を逃がす長さ [腕の長さ]。</param>
/// <param name="CounterClearance">返しに移るとき、相手の刃の線と体の線に必要な離れ [腕の長さ]。</param>
/// <param name="CounterTime">返す前に、相手の刃の線が体へ戻らないか先を見る時間 [s]。</param>
/// <param name="Reach">受けの目標を、残り時間のうちに手と刀の向きが動ける範囲へ置く（<see cref="WeaponDefense.ReachableParry"/>）。どこも遮れなければ受けず、足と頭だけで外す。</param>
/// <param name="HandSpeed">手が動ける速さの見積もり [腕の長さ / s]（腕のサーボ・PD の追従から。guardlab の掃引で選ぶ）。</param>
/// <param name="ReactDelay">受けを決めてから手が動き出すまでの遅れ [s]。</param>
/// <param name="TurnSpeed">刀の向きを回せる速さの見積もり [rad/s]（手首のサーボは肩より弱い）。</param>
/// <param name="InterceptGap">届く範囲で来る線と自分の刀の線がこれより近づけなければ受けない [腕の長さ]（刃の厚みと余裕）。</param>
/// <param name="Economy">受けの評価に足す、構えからの動きの大きさの重み（構えのままで足りるなら動かさない。<see cref="WeaponDefense.ReachableParry"/>）。</param>
/// <param name="Arc">相手の振りを肩まわりの弧として読むか（<see cref="WeaponLine.Predict"/>。false なら今の速度のまま直線）。</param>
/// <param name="Follow">相手の体の動き（歩み・踏み込み）に肩の位置がついてくる割合。0 は今の肩の位置のまま（旧）、1 は相手の体の速度のまま進む前提で、足と頭で外す動きの届く範囲（<see cref="WeaponDefense.BestStep"/>）を読む間じゅう動かして比べる（詰めてくる相手から、下がりながら離れる）。物理量: 相手の体の速度。</param>
/// <param name="CounterByReach">受けた後の返しの技を、間合いの近さでなく「物打ちが今の相手の距離へ届く時刻」の早さで選ぶか（<see cref="SwordsmanBot"/>。刀の握りの届きの時間の表 <see cref="ReachCurve"/>。行き過ぎる技は深さの分だけ遅いと数える）。</param>
/// <param name="CounterOverlap">受けの接触が相手の刃を流している間（滑り速さ s [腕の長さ/s]）、返しの隙の判定（<see cref="WeaponDefense.CounterOpening(in FighterSense, SwordDefense, float)"/>）の必要な離れを (1 − Overlap × s/(s + LoadSpeed)) 倍にして、受けを解く前に返しへ移る度合い。0 なら今まで通り（解いてから返す）。滑って流れている間は相手の刃が体へ戻らない、という物理量から。</param>
/// <param name="CounterSpring">返しの打ちで、受けで開いた体（脚の沈み・胴のひねり）のバネの戻りを刀の手へ移す割合（<see cref="HandCommand.Spring"/>。体が持っているエネルギーまでで、移した分だけ体は止まる）。0 は移さない。</param>
/// <param name="Cover">空いた手（左手）の物（盾・グローブ）を、来る線が体へ届く所へ差し入れて覆うか（<see cref="WeaponDefense.Cover"/>）。覆える広さは、その物の見える大きさ（<see cref="SwordsmanBot.OffhandRadius"/>）から。</param>
/// <param name="BlockWhenExposed">受け（ParryAndStep）は、足と頭で外したあとも来る線が着く時に体が武器の届く範囲に残るとき（<see cref="WeaponDefense.Exposure"/> &gt; 0）だけ刃を差し入れる。
/// 届く範囲の外へ出られるなら刃を出さず足と頭だけ（刃と腕を来る線へ出すと、外せた打ちを自分から迎えて間合いが詰まる）。false なら、間に合う受けがあれば常に受ける。</param>
/// <param name="Forecast">予備動作を読むか（<see cref="SwingForecast"/>）: 体から離れていく武器（振りかぶり・引き）を、止まって肩を中心に回りながら体へ返ってくる打ちとして読み、
/// その軌道で受けの置き所・足と頭の外し方を決める。false なら、体へ向かって動き出した線だけを読む（旧）。</param>
/// <param name="StrikeSpeed">予備動作の読みで、頂きから一様に加速して着く時の先の速さの読み [腕の長さ/s]（相手の打ちの速さの見積もり。速いほど早く来ると読む）。</param>
/// <param name="Race">打ちの競り: 技を出している最中にも相手の打ちを読み（<see cref="WeaponDefense.Read"/>、<paramref name="Forecast"/> なら予備動作から）、相手の打ちが着く時間が
/// 自分の次の打ちが着く時間（型の打ちの時刻の表の残り。振り抜いた後は無限）より <paramref name="RaceLead"/> 秒以上早ければ、技を捨てて守りへ移る。false なら技の最中は守らない（旧）。
/// 比べるのは 2 つの到着の時間だけ（技の種類・相手の武器は見ない）。</param>
/// <param name="StepWalks">相手の遠間の内で下がって外すとき、脚のバネを放つのに加えて、外す向きへ歩く指令も出す（docs/WEAPON_DEFENSE.md §20.4）。
/// 切ると歩く指令は 0（バネだけ）: バネが空（自分の踏み込みの直後）か蹴れる足が無い歩では、0 の歩く指令が体をその場に止め、外しが動かない。</param>
/// <param name="Guess">見込みの守り（あてずっぽう、ユーザーの指定 2026-12-18）: 読み（<see cref="WeaponDefense.Read"/>）が打ちを見つけていない間も、相手の武器の線が
/// 「今から振られたら」（止まった所からの予備動作の読み <see cref="SwingForecast"/> と同じ式）着くまでの時間が、自分が相手の届く範囲の外へ歩いて出る時間
/// （<paramref name="GuessAccel"/> で加速し歩く速さで進む）より短ければ、その見込みの打ちを守る（<see cref="WeaponDefense.Guess"/>）。読めてからでは外せない打ち
/// （docs/WEAPON_DEFENSE.md §20.3 の「外せない見込み」）に、確かな読みを待たずに守りを始めるため。2 つの時間の比べだけで、技の種類は見ない。</param>
/// <param name="Early">早く決める守り（20 の (6)）: 予備動作から読んだ打ち（<paramref name="Forecast"/>）は、読みの地平 <paramref name="Horizon"/> で切らず、
/// 読んだ軌道の着く時（<see cref="SwingForecast.Arrival"/>）まで見る。振りかぶりの頂きの前に読めた打ちで、外しの足を早く始める。</param>
/// <param name="GuessAccel">見込みの守りで、自分の体を歩いて運ぶ加速度の見込み [m/s²]（体の歩く加速度の上限 <see cref="FighterTuning.MaxMoveAccel"/> と同じ 6）。</param>
/// <param name="Overhead">頭の上から降る刃を、肩を中心にした弧として進めて読む（2026-12-21、ユーザーの指摘: 背の高い相手が真上から振り下ろす刃は、まっすぐに進めた読みでは頭の上を通り過ぎると見え、当たる 0.06 秒前まで見つからない）。弧の読みは頭の上の領域だけに使う（<see cref="WeaponDefense.Read"/>）。false なら今までの読みだけ（旧）。</param>
/// <param name="Lift">降ってくる刃を上へ弾く（2026-12-21、ユーザーの指摘: 降る刃を能動的に弾くように上へ振る）: 受けの手の目標を、来る刃の下向きの速さの割合（下向きの成分 / 速さ）× この値 [腕の長さ] だけ上へずらし、手が上へ動いたまま刃に当たるようにする（受けの接触の点より先を目標にして、手に上向きの速さを持たせる）。種類の分岐は無く、来る向きの下向き成分の連続の量。0 なら今までの受け（旧）。</param>
/// <param name="Closing">見込みの守りで、相手が振る間に踏み込む分 [腕の長さ]（ユーザーの指摘 2026-12-20: 振りかぶって間合いへ入ってくる刃は、入ってから読むのでは遅い。踏み込みの飛び込みは 0.3 s で 1.5 m ほど進む）: 相手の刃の届く範囲（肩からの球）をこの分だけ広げて見る。0 なら今までの届く範囲だけ（旧）。</param>
/// <param name="RaceLead">打ちの競りで、相手が先に着くとみなす時間の差 [s]（相手が先に打っても、自分の打ちがこの時間のうちに着くなら打ち切らない）。</param>
/// <param name="BlockMargin">足と頭で外せると読む打ちでも、届く範囲の外へ出る余裕がこの深さ [腕の長さ] に満たない（ぎりぎり間に合う）なら刃を出す（<see cref="BlockWhenExposed"/> の判定を、届く範囲の縁を <paramref name="BlockMargin"/> だけ広げて測る）。
/// 外し切れるかは足の見積もりの誤差を含むので、余裕の無い外しは当てにしない、という物理量（受けの機会を増やす重み。0 は旧: 外せると読めば刃を出さない）。武器の種類・技は見ない。</param>
/// <param name="BlockStay">刃を出している間、足と頭で外す動きを縮める割合（0 は旧: 受けと外しを両方いっぱいに。1 は刃を出したら足と頭では外さない）。受けは足場と間合いが要り、下がりながらでは相手の刃に届かない（受けが捉える前に外れてしまう）という物理量から。</param>
/// <param name="Meet">迎え撃つ受け（<see cref="WeaponDefense.InterceptParry"/>）: 正なら、来る刃が通る道の途中で自分の刀が先に着ける所へ渡す。値は、来る向きの逆へ目標を先へ出して
/// 当たる時にも腕が押しているようにする距離 [腕の長さ]。0 は旧（<see cref="WeaponDefense.ReachableParry"/>: 体に着く直前の線との離れと動きの大きさの和で選ぶ）。</param>
/// <param name="Out">迎え撃つ受けで、受ける所を体の線から遠くへ取る重み（手の動きの大きさ 1 に対して）。刃は触れてから 0.03〜0.08 s で体に届くので、近くで受けると止める前に入る:
/// 試合の 2795 回の刃の接触で、頭・胸から 0.40 m 未満で受けると 70%、0.68 m より遠くなら 22% が押し切られた（docs/WEAPON_DEFENSE.md §36）。</param>
/// <param name="KnowForms">相手の刃の動きを、知っている型（その武器の教科書）と照らして続きを読むか（<see cref="FormReader"/>・<see cref="FormForecast"/>）。どの型とも合わない間は今の動きから読む。</param>
/// <param name="Contact">迎え撃つ受けで、自分の刀のうち受けに使う所の始まり（0 = 鍔、1 = 切っ先）。</param>
/// <param name="HandsOut">迎え撃つ受けで、自分の握りを来る刃の線から離す重み（手の動きの大きさ 1 に対して）。</param>
/// <param name="Strikes">1 回の技で打つ本数の上限（0 = 型の最後まで）。この本数を打ち抜いたら、連続技の残りを出さずに技を終え、守りと間合いへ戻る。</param>
/// <param name="Opening">隙を待つか（<see cref="KnowForms"/> と組む）: 正なら、相手の型に、自分の最初の打ちが届くまでに来る打ちが残っている間は技を始めない。
/// 相手が型を出していない間は、この時間 [s] だけ待ってから自分から始める。0 は旧: 相手の様子を見ずに始める。</param>
/// <param name="Beat">先に届く技だけを始める（<see cref="KnowForms"/> と組む）: 正なら、技を始める時に、踏み込みと詰める歩きを含めた自分の最初の打ちが着くまでの時間（<see cref="SwordsmanBot.ArrivalFrom"/>）と、
/// 相手の型に残っている次の打ちが着くまでの時間（<see cref="FormReader.SoonestStrike"/>）を比べ、自分が Beat [s] 以上早い技から選ぶ。1 つも無ければ間合いの際で構えて（守りながら）待つ。
/// 相手の打ちが残っていない（振り終わり）・型を出していない間は、いつでも始める。<paramref name="Opening"/> との違いは、詰める時間を数えること・間に合う技へ選び直すこと・
/// 構えている相手を待たないこと。比べるのは 2 つの到着の時間だけ。0 は旧。</param>
/// <param name="Hop">下がって抜く: 正なら、来る打ちが着くまでの時間が Hop [s] 以内で、外す向きが相手から離れる向きなら、歩かずに脚のバネを放って一気に下がる。
/// 歩く加速では 0.3 s で 0.27 m しか動けないが、脚のバネなら 0.9 m ほど運ぶ。0 は旧（自分の方が遠くまで届く相手からだけ）。</param>
/// <param name="Low">迎え撃つ受けで、自分の握りを頭より低く保つ重み（速い振り下ろしは、手を頭の上へ挙げて受けると 87%、頭より低く前で受けると 56% が押し切られた）。</param>
/// <param name="Leave">打ち終えたら離れる: 正なら、技を終えてからこの時間 [s] の間、相手の剣先の触れる距離の内にいれば、脚のバネで離れる。0 は旧（休む間に歩いて下がる）。</param>
/// <param name="Room">下がる動きを、背中のロープが近いほど空いている横への動きに替えるか（<see cref="SwordsmanBot.Footing"/>。間合いの取り合いの型と同じ足の運び）。</param>
/// <param name="SeePoint">相手の武器の線を、握りから切っ先（握りから遠い端）まで見るか。false は旧: 速く動いている端まで（手元が先に動く振り出しでは柄頭になる）。</param>
/// <param name="Track">受けている間、毎歩の新しい読みで、今の刀の位置と残り時間から受けを置き直すか。ふさげる所の中では直前の命令からの動きが最も小さい所を選ぶので、
/// 読みが変わらなければ動かない。false は旧: 打ちごとに最初の読みで 1 度だけ決める。</param>
/// <param name="Shape">受けの形を選ぶ式の値（腕の届き・手首・交わる角の条件と、構えからの動きの重み。<see cref="ParryShape"/>）。null は <see cref="ParryShape.Default"/>。</param>
/// <param name="CounterEvaded">足と頭で外した打ちの後にも返すか（抜き技）。受けた後の返し <paramref name="Counter"/> と同じ道を通る。false は旧: 刃で受けた後だけ返す。</param>
/// <param name="CounterRelease">相手の刃の線が体から外れて離れていく（<see cref="WeaponDefense.CounterOpening(in FighterSense, SwordDefense)"/>）なら、<paramref name="HoldTime"/> を待たずに守りを解いて返すか。
/// 振り抜いた刃は戻るまで受けにも打ちにも使えず、その間は <paramref name="HoldTime"/> より短いことが多い。隙が見えなければ、今まで通り HoldTime の後に返す。false は旧。</param>
/// <param name="CounterByArrival">返しの技を、踏み込みと詰める歩きまで含めて最初の打ちが着く時間（<see cref="SwordsmanBot.ArrivalFrom"/>）÷ 教科書の重みの小さい順に選ぶか。
/// false は旧（間合いの近さ、<paramref name="CounterByReach"/> なら今の距離のまま届く時刻）: 踏み込んで返す遠さではどの技も届かず、重みを見ない間合いの近さで選ぶ。</param>
/// <param name="Preempt">出ばな: 相手の武器が体から離れていく（振りかぶる）間、そこから返って着くまでの時間（<see cref="SwingForecast.Arrival"/>）より、自分の技の最初の打ちが
/// この秒数以上早く着く（<see cref="SwordsmanBot.ArrivalFrom"/>）なら、守りも休みも待たずに打つ。比べるのは 2 つの着く時間だけで、技の種類は見ない
/// （振りかぶりの要らない突きが、いちばん早く着く技になりやすい）。負なら相打ち気味でも出る。null（既定）は旧: 出ばなを打たない。</param>
public sealed record SwordDefense(bool Enabled = true, float BlockShare = 0.6f, float Horizon = 0.4196f, float Margin = 0.45f, float ThreatSpeed = 3.575f,
    float HoldTime = 0.5035f, bool Counter = true, bool WatchFists = true, DefenseMode Mode = DefenseMode.Legacy, float Deflect = 0.5f, float Forte = 0.35f,
    float Lead = 0.1f, float StepDelay = 0.08392f, float HeadTime = 0.2518f, float Clearance = 0.6f, float Drive = 0f, float Bind = 1f, bool Flat = false, bool Cover = false,
    bool Adaptive = false, float LoadSpeed = 7.150f, float YieldAngle = 1.1f, float YieldDistance = 0.08f, float CounterClearance = 0.6f, float CounterTime = 0.2014f,
    bool Reach = false, float HandSpeed = 3.575f, float ReactDelay = 0.05035f, float TurnSpeed = 5.958f, float InterceptGap = 0.15f, float Economy = 0f, bool Arc = false, float Follow = 0f,
    bool CounterByReach = false, float CounterOverlap = 0f, float CounterSpring = 0f, ParryShape? Shape = null, bool BlockWhenExposed = false,
    bool Forecast = false, float StrikeSpeed = 12f, bool Race = false, float RaceLead = 0.05f, bool StepWalks = false, bool Guess = false, float GuessAccel = 6f, bool Early = false, float BlockMargin = 0f, float BlockStay = 0f, float Closing = 0f, bool Overhead = false, float Lift = 0f,
    float Meet = 0f, bool Track = false, bool SeePoint = false, float Out = 1f, bool KnowForms = false,
    float Contact = 0.15f, float HandsOut = 0f, int Strikes = 0, float Opening = 0f, float Hop = 0f, float Low = 0f, float Leave = 0f, bool Room = false, float Beat = 0f,
    bool CounterEvaded = false, bool CounterRelease = false, bool CounterByArrival = false, float? Preempt = null)
{
    /// <summary>守らない。</summary>
    public static SwordDefense None { get; } = new(Enabled: false);

    /// <summary>受けの形を選ぶ式の値（<see cref="Shape"/>、無ければ既定）。JSON には書かない（ファイルの欄は <see cref="Shape"/>）。</summary>
    [JsonIgnore]
    public ParryShape ParryFit => Shape ?? ParryShape.Default;

    /// <summary>範囲の検査をして自分を返す（外なら <see cref="ArgumentOutOfRangeException"/>）。範囲は、試して採った値（<see cref="Adopted"/>・<see cref="Parrying"/>・guardspar の探索）を含む余裕。</summary>
    public SwordDefense Validated()
    {
        if (!Enum.IsDefined(Mode))
        {
            throw new ArgumentOutOfRangeException(nameof(Mode), Mode, "守りの組み立て方を知りません。");
        }

        WeaponStyle.InRange(BlockShare, 0f, 1f, "Defense.BlockShare");
        WeaponStyle.InRange(Horizon, 0.03357f, 1.678f, "Defense.Horizon");
        WeaponStyle.InRange(Margin, 0f, 1.5f, "Defense.Margin");
        WeaponStyle.InRange(Follow, 0f, 2f, "Defense.Follow");
        WeaponStyle.InRange(BlockMargin, 0f, 2f, "Defense.BlockMargin");
        WeaponStyle.InRange(BlockStay, 0f, 1f, "Defense.BlockStay");
        WeaponStyle.InRange(ThreatSpeed, 0.2979f, 11.92f, "Defense.ThreatSpeed");
        WeaponStyle.InRange(HoldTime, 0f, 3.357f, "Defense.HoldTime");
        WeaponStyle.InRange(Deflect, -1.2f, 1.2f, "Defense.Deflect");
        WeaponStyle.InRange(Forte, 0f, 1f, "Defense.Forte");
        WeaponStyle.InRange(Lead, -0.5f, 1f, "Defense.Lead");
        WeaponStyle.InRange(StepDelay, 0f, 0.8392f, "Defense.StepDelay");
        WeaponStyle.InRange(HeadTime, 0f, 1.343f, "Defense.HeadTime");
        WeaponStyle.InRange(Clearance, 0f, 2f, "Defense.Clearance");
        WeaponStyle.InRange(Drive, 0f, 1.5f, "Defense.Drive");
        WeaponStyle.InRange(Bind, 0f, 1f, "Defense.Bind");
        WeaponStyle.InRange(LoadSpeed, 0.2979f, 29.79f, "Defense.LoadSpeed");
        WeaponStyle.InRange(YieldAngle, 0f, 1.5f, "Defense.YieldAngle");
        WeaponStyle.InRange(YieldDistance, 0f, 1f, "Defense.YieldDistance");
        WeaponStyle.InRange(CounterClearance, 0f, 2f, "Defense.CounterClearance");
        WeaponStyle.InRange(CounterTime, 0.01678f, 0.8392f, "Defense.CounterTime");
        WeaponStyle.InRange(HandSpeed, 0.2979f, 35.75f, "Defense.HandSpeed");
        WeaponStyle.InRange(ReactDelay, 0f, 0.8392f, "Defense.ReactDelay");
        WeaponStyle.InRange(TurnSpeed, 0.2979f, 59.58f, "Defense.TurnSpeed");
        WeaponStyle.InRange(InterceptGap, 0f, 1f, "Defense.InterceptGap");
        WeaponStyle.InRange(Economy, 0f, 5f, "Defense.Economy");
        WeaponStyle.InRange(CounterOverlap, 0f, 1f, "Defense.CounterOverlap");
        WeaponStyle.InRange(CounterSpring, 0f, 1f, "Defense.CounterSpring");
        WeaponStyle.InRange(StrikeSpeed, 0.5f, 60f, "Defense.StrikeSpeed");
        WeaponStyle.InRange(RaceLead, -0.5f, 1f, "Defense.RaceLead");
        WeaponStyle.InRange(GuessAccel, 0.5f, 60f, "Defense.GuessAccel");
        WeaponStyle.InRange(Closing, 0f, 6f, "Defense.Closing");
        WeaponStyle.InRange(Lift, 0f, 1f, "Defense.Lift");
        WeaponStyle.InRange(Meet, 0f, 1f, "Defense.Meet");
        WeaponStyle.InRange(Out, 0f, 10f, "Defense.Out");
        WeaponStyle.InRange(Contact, 0f, 0.9f, "Defense.Contact");
        WeaponStyle.InRange(Strikes, 0, 10, "Defense.Strikes");
        WeaponStyle.InRange(Opening, 0f, 10f, "Defense.Opening");
        WeaponStyle.InRange(Beat, 0f, 1f, "Defense.Beat");
        WeaponStyle.InRange(Hop, 0f, 2f, "Defense.Hop");
        WeaponStyle.InRange(Low, 0f, 10f, "Defense.Low");
        WeaponStyle.InRange(Leave, 0f, 2f, "Defense.Leave");
        WeaponStyle.InRange(HandsOut, 0f, 10f, "Defense.HandsOut");
        Shape?.Validate();
        return this;
    }

    /// <summary>
    /// 守りのドリル（guardlab）と練習試合で選んだ守り: 武器を握りから先までの線として読み、足と頭で、振られている武器の届く範囲から出る
    /// （<see cref="WeaponDefense"/>。docs/WEAPON_DEFENSE.md）。
    /// </summary>
    public static SwordDefense Adopted { get; } = new(Mode: DefenseMode.Step);

    /// <summary>
    /// 受け流しながら足と頭で外す守り（ドリルで「受け流しだけ」より効いた値: 来る線の握りの側 3 割で迎え（遅い所）、外へ 30° 傾けて押し、
    /// 迎える所より 0.3 腕の長さ先を手の目標にして払う。docs/WEAPON_DEFENSE.md）。
    /// </summary>
    public static SwordDefense Parrying { get; } = new(Mode: DefenseMode.ParryAndStep, Deflect: 0.52f, Lead: 0.2f, Drive: 0.3f, Bind: 0.3f);

    /// <summary>比較用の連続の守り。基準速度 7.15 腕/s、最大約 63°、引き 0.08 腕。採否は docs/WEAPON_DEFENSE.md の測定で決める。</summary>
    public static SwordDefense Continuous { get; } = new(Mode: DefenseMode.ParryAndStep, Adaptive: true, Deflect: 0.05f, Lead: 0.3f, Drive: 0.3f, Bind: 0.3f);
}

/// <summary>
/// 間合いの取り合い（打って離れる: ヒットアンドアウェイ）。相手の届く距離を読み、その少し外（遠間）に立って待つ。相手に隙が見えたら
/// （振り終えた直後・武器を落とした）、または待ちきれなくなったら、一気に技の間合いまで詰めて打ち、打ち終えたらすぐ遠間まで下がる。
/// 相手が自分の技の間合いへ入ってきたら、その出端を打つ。下がる・待つ間はロープを背負わないよう、空いている横へ回る。
/// </summary>
/// <param name="Margin">相手の届く距離（読み）より外に立つ余裕 [m]。</param>
/// <param name="Lunge">相手の届く距離の読みに足す、相手の踏み込みの分 [腕の長さ]。</param>
/// <param name="OpeningTime">相手の振りが終わってから、隙と見て打ちに出る時間の窓 [s]。</param>
/// <param name="Patience">隙が来ないとき、自分から攻めて出るまでに待つ時間 [s]。</param>
/// <param name="Circle">遠間で待つ間に横へ回る強さ（歩く速さに対する割合）。</param>
/// <param name="Debana">相手が自分の技の間合いへ踏み込んできたら、その出端を打つか。</param>
/// <param name="PatienceSpread">待ちきれなくなるまでの時間を、待つたびに Patience の (1 ± この割合) の間で振る（種付き）。0 なら毎回 Patience（両者が同じ時計で同時に攻める相打ちを避ける）。</param>
public sealed record HitAndAway(float Margin = 0.169f, float Lunge = 0.35f, float OpeningTime = 0.6714f, float Patience = 2.014f, float Circle = 0.35f, bool Debana = true, float PatienceSpread = 0f)
{
    /// <summary>形の検査をして自分を返す。</summary>
    public HitAndAway Validated() =>
        Margin is >= -0.5634f and <= 1.408f && Lunge is >= 0f and <= 2f && OpeningTime is >= 0f and <= 3.357f && Patience is > 0f and <= 16.78f && Circle is >= 0f and <= 1f && PatienceSpread is >= 0f and < 1f
            ? this
            : throw new ArgumentOutOfRangeException(nameof(Margin), "間合いの取り合いの値が範囲の外です。");
}

/// <summary>
/// 間合いの際からの踏み込み（docs/plans/SWORD_LUNGE_PLAN.md）: 剣先どうしが触れる距離（間合いの際）で構えて待ち、技を出すときは
/// 脚のバネを放つ踏み込み（<see cref="FighterCommand.Step"/>）で技の間合いまで一気に詰める。型は踏み込みと同時に始まり（振りかぶりが跳ぶ間に入る）、
/// 脚のバネは型の最初の打ちが前足の着地に合う時刻に放つ。踏み込みの速さ・距離は体（脚のバネ・質量）から出る（§1.1）。ここの値は、自分の踏み込みが
/// どれだけ運ぶか・いつ着くかの見積もりで、技（入力の側）の値（§1.8）。
/// </summary>
/// <param name="Reach">脚のバネを全部放った踏み込みが胸を運ぶ距離の見積もり [腕の長さ]（基準の体で 0.89 m = 腕 0.581 m の 1.53 倍、SwordLungeProbe で測った）。
/// 技の間合いとの差 ÷ これが放つ割合。差がこれより大きければ、歩いてこの距離まで詰めてから踏み込む。</param>
/// <param name="Landing">脚のバネを放ってから打ちを合わせる時刻 [s]: 前足の着地（基準の体で 0.29 s）の少し前。剣道の打突は踏み込み足の着地の
/// 約 0.04 s 前に当たる（docs/plans/SWORD_LUNGE_PLAN.md の文献）。型の最初の打ちまでの時間より長くすると、型を始めると同時に放つ（振りかぶりながら跳ぶ）。
/// 刀の教科書は 0.5（面・袈裟の最初の打ちは型の始めから 0.47 s）: 0.28 では振りかぶる間に体が後ろへ流れて放つのが遅れ、打ちが着く前に下りた（体の版 132、lungelab）。</param>
/// <param name="Settle">間合いの際（自分と相手の剣先が胸から前へ出た長さの和）を読む時定数 [s]。振っている剣先の一瞬の伸びで待つ所を揺らさない。</param>
/// <param name="Ready">歩くのを止めてから踏み込むまでの間 [s]。脚のバネは腰より後ろの足でしか床を蹴れないので、歩いて詰めた直後（足が体の前に揃っている）には
/// 放てない。止まって足が構え（後ろ足が腰の後ろ）に戻るのを待つ（剣道の攻めてから打つ間）。</param>
/// <param name="Ease">止まる所の手前で歩く指令を弱め始める残りの距離 [m]（残り ÷ これを指令の大きさにする）。</param>
/// <param name="Damping">止まる所へ歩くとき、距離の縮む速さを見越す時間 [s]（残り + 速さ × これ で指令を決める。体は歩く指令に遅れて付いてくるので、
/// 残りだけで決めると行き過ぎて行ったり来たりする）。</param>
/// <param name="Approach">振りかぶりながら歩いて詰める距離の上限 [腕の長さ]（docs/plans/SWORD_LUNGE_PLAN.md §16、2026-12-18、ユーザーの指摘）。0 なら今まで
/// （構えたまま踏み込みで届く所まで歩いて止まり、そこから型を始める）。正なら、踏み込みで届く距離 + これの内に入ったら型を始め、踏み込みを放つまでの間は
/// 構えのまま止まらず相手へ歩き、振りかぶりの時計を歩く時間に合わせて遅らせる（技の経路の時間の変化。姿勢は書かない）。間合いの際（<see cref="SwordsmanBot.Edge"/>）
/// から技の間合いまでが 1 歩より遠い分を、危ない間合いの内で構えて止まらずに詰める。</param>
public sealed record SwordLunge(float Reach = 0.85f, float Landing = 0.28f, float Settle = 0.3f, float Ready = 0.3f, float Ease = 0.3f, float Damping = 0.5f, float Approach = 0f)
{
    /// <summary>形の検査をして自分を返す。</summary>
    public SwordLunge Validated() =>
        Reach is > 0f and <= 4f && Landing is >= 0f and <= 1f && Settle is > 0f and <= 3f && Ready is >= 0f and <= 2f && Ease is > 0f and <= 2f && Damping is >= 0f and <= 2f && Approach is >= 0f and <= 4f
            ? this
            : throw new ArgumentOutOfRangeException(nameof(Reach), "踏み込みの値が範囲の外です。");
}

/// <summary>
/// 両手で剣を握って戦うボット。技は動きの区間（<see cref="MotionTechnique"/>）で、構え（コンストラクタに渡すフレーム）から出す:
/// <list type="bullet">
/// <item>構えのまま、遠間（いちばん遠い技の間合いの少し外、<see cref="StandOff"/>）で相手と向き合う。</item>
/// <item>次の技を 1 つ決めて、その技の間合いまで歩いて詰め、間合いに入ったら技の動きをなぞる（踏み込みも動きのうち）。</item>
/// <item>相手が狙いより内側へ詰めてきたら、その近さで出せる技で迎え撃つ。</item>
/// <item>技を出し終えたら <see cref="Rest"/> 秒、構えに戻って遠間へ下がる。</item>
/// <item>守り（<see cref="SwordDefense"/>）: 技を出していない間、相手の剣先がこの先体の線へ近づくと読めたら、刀を剣先の通り道へ横たえて受けるか、
/// 剣先の来る向きの逆へ足で下がって外す。受けた後は、近い間合いの技で打ち返す。</item>
/// </list>
/// 技の選び方・守り方の選び方だけが乱数で、種が同じなら同じ試合になる。
/// </summary>
public sealed class SwordsmanBot : IFighterControl, Brains.ITechniqueControl, Brains.IGuessControl
{
    // 前蹴りの後は、通常の HitAndAway と同じ読み・余裕・下がりを使う。
    private static readonly HitAndAway CloseRecovery = new();
    private readonly IReadOnlyList<MotionTechnique> _techniques;
    private readonly MotionFrame _guard;
    private MotionFrame _guardNow;
    private readonly Random _random;
    private readonly float _rate;
    private readonly float _walkSpeed;
    private readonly float _maxTwist;
    private SwordDefense _defense;
    private readonly float _bladeLength;
    private readonly float _spacing;
    private readonly float _opponentReach;
    private MotionTechnique? _plan;
    private MotionTechnique? _current;
    private float _time;
    private float _start;
    private float _restUntil;
    private float _plannedAt;
    private float _defendUntil;
    private MotionFrame? _block;
    private Vector3 _evade;
    private Vector3 _head;
    private IReadOnlyList<WeaponLine> _lines = [];
    private Vector3 _threatHilt;
    private Vector3 _threatDirection;
    private bool _threatFist;
    private WeaponThreat _parryThreat;

    /// <summary>いまの打ちを読み始めた時 [s]（受けの残り時間を、読み直す間も減らして見るため）。</summary>
    private float _blowTime;
    private bool _evadedThisBlow;
    private bool _counter;
    private bool _counterPlanned;
    private bool _counterStrike;
    private readonly HitAndAway? _hitAndAway;
    private bool _attacking;
    private bool _retreating;
    private float _waitStart;
    private float _waitPatience = -1f; // 今の待ちの辛抱の長さ（PatienceSpread で待つたびに振る。負なら未決）
    private float _openUntil;
    private bool _opponentSwinging;
    private bool _swingReached; // 今の振りが、こちらに届く距離の中で起きたか（隙の根拠。WatchOpponent）
    private float _circleSide = 1f;
    private float _ropeSide;
    private readonly AimTuning _aimTuning;
    private float _aimForward;
    private readonly Dictionary<BodyPartKind, float> _forwardNow = [];
    private float _retreatStart;
    private bool _circleTurned;
    private BodyPartKind? _openTarget;

    /// <summary>狙った技の間合いに着けないまま、この秒数が過ぎたら狙いを決め直す。</summary>
    public const float PlanPatience = 2.518f;

    /// <param name="techniques">持っている技。</param>
    /// <param name="guard">構え（技を出していない間のフレーム）。</param>
    /// <param name="seed">技の選び方の乱数の種。</param>
    /// <param name="rate">動きの再生の速さ（<see cref="MotionImitation.Rate"/>）。</param>
    /// <param name="rest">技を出し終えてから次を狙うまでの間 [s]。</param>
    /// <param name="exact">技を、その間合い ± <see cref="MotionTechnique.Window"/> に入ったときだけ出す（近すぎれば下がる。ドリル用）。</param>
    /// <param name="tuning">歩く速さ・胴のひねりの上限。</param>
    /// <param name="defense">守り方（null なら守らない）。</param>
    /// <param name="bladeLength">剣の握り（右手）から先までの長さ [腕の長さ]（受けるとき、剣のどこで受けるか）。</param>
    /// <param name="spacing">両手の間隔 [腕の長さ]（受けの構えの左手の位置）。</param>
    /// <param name="opponentReach">相手の肩から剣先までが届く長さ [腕の長さ]（これより先を通る剣先は届かないので守らない）。</param>
    /// <param name="hitAndAway">間合いの取り合い（打って離れる）。null なら、遠間で構えて技を 1 つずつ狙って詰める（ドリルと同じ）。</param>
    /// <param name="aim">狙いの付け方（<see cref="Aim"/> を決めたときの、通り道のずらし方）。null なら既定。</param>
    public SwordsmanBot(IReadOnlyList<MotionTechnique> techniques, MotionFrame guard, int seed, float rate, float rest = 1.007f, bool exact = false, FighterTuning? tuning = null,
        SwordDefense? defense = null, float bladeLength = 1.4f, float spacing = SwordForms.KatanaSpacing, float opponentReach = 3f, HitAndAway? hitAndAway = null, AimTuning? aim = null)
    {
        ArgumentNullException.ThrowIfNull(techniques);
        if (techniques.Count == 0)
        {
            throw new ArgumentException("技が 1 つも無い。", nameof(techniques));
        }

        _techniques = techniques;
        _guard = guard with { Velocity = default };
        _guardNow = _guard;
        _random = new Random(seed);
        _rate = rate;
        Rest = rest;
        Exact = exact;
        var t = tuning ?? FighterTuning.Default;
        _walkSpeed = t.WalkSpeed;
        _maxTwist = t.MaxTorsoTwistRadians;
        _handClosing = t.HandKd / 2f;
        _defense = defense ?? SwordDefense.None;
        _bladeLength = bladeLength;
        _spacing = spacing;
        _opponentReach = opponentReach;
        _hitAndAway = hitAndAway?.Validated();
        _aimTuning = (aim ?? new AimTuning()).Validated();
        _circleSide = _hitAndAway is null || _random.Next(2) == 0 ? 1f : -1f;
        StandOff = techniques.Max(x => x.Range) + 0.2254f;
    }

    /// <summary>守りの構えの寄せ方（<see cref="GuardStance"/>）。null なら基の構えのまま。</summary>
    public GuardStance? Stance { get; init; }

    /// <summary>相手の武器が上へ構えられている間だけ守りの構えへ重ねる寄せ方（<see cref="WeaponStyle.RaisedStance"/>）。null なら重ねない。</summary>
    public GuardStance? RaisedStance { get; init; }

    /// <summary>今の歩の <see cref="RaisedStance"/> の重み（0〜1。重ねていない・相手の武器が見えない間は 0）。測る・見せる用で、判断には使わない。</summary>
    public float RaisedWeightNow { get; private set; }

    /// <summary>今の守りの構えの目標（基の構え + 距離の寄せ + <see cref="RaisedStance"/>。腕の長さの単位、体の枠）。測る用で、判断には使わない。</summary>
    public MotionFrame GuardTarget => _guardNow;

    /// <summary>上段の構え（<see cref="RaisedStance"/>）を重み 1 で重ねた形（重ねない設定なら null）。構えが完成したかを測る用で、判断には使わない。</summary>
    public MotionFrame? RaisedTarget => RaisedStance is { } raised ? raised.Apply(_guardNow, 1f, _spacing) : null;

    /// <summary>重みが半分以上だった時間の合計 [s]（測る用）。</summary>
    public float RaisedSeconds { get; private set; }

    /// <summary>重みが半分以上の状態が今まで続いている時間 [s]（続いていなければ -1。測る用）。</summary>
    public float RaisedFor => _raisedSince < 0f ? -1f : _time - _raisedSince;

    /// <summary>重みが最後に半分以上だった時から [s]（一度も無ければ -1。測る用）。</summary>
    public float RaisedAgo => _raisedLast < 0f ? -1f : _time - _raisedLast;

    /// <summary>この脳が動いていた時間 [s]（<see cref="RaisedSeconds"/> の分母。測る用）。</summary>
    public float ActiveSeconds => _time;

    private float _raisedSince = -1f;
    private float _raisedLast = -1f;

    private void NoteRaised(float weight, float dt)
    {
        RaisedWeightNow = weight;
        if (weight >= 0.5f)
        {
            RaisedSeconds += dt;
            if (_raisedSince < 0f)
            {
                _raisedSince = _time;
            }

            _raisedLast = _time;
        }
        else
        {
            _raisedSince = -1f;
        }
    }

    /// <summary>構えて向き合う距離 [m]（いちばん遠い技の間合いの少し外: 遠間）。踏み込み（<see cref="Lunge"/>）があれば、休む間は間合いの際（<see cref="Edge"/>）で待つ。</summary>
    public float StandOff { get; }

    /// <summary>
    /// true の間は、技の間合いに入っても打たずにその場で構える（Studio の打ち込みの打ち手: 最適な間合いで止まって合図を待つ。ドリル用で、試合では使わない。既定 false）。
    /// 判断の中身は変えない（打つ手前で止めるだけ）。
    /// </summary>
    public bool HoldFire { get; set; }

    private bool _heldStill;

    /// <summary>始めに休む時間 [s]（技を出し終えた後と同じく、休む間の距離で構えて待ってから狙い始める。ドリル用。既定 0）。</summary>
    public float StartRest
    {
        init => _restUntil = value;
    }

    /// <summary>間合いの際からの踏み込み（<see cref="SwordLunge"/>）。null なら歩いて技の間合いへ詰める（今まで）。</summary>
    public SwordLunge? Lunge
    {
        get => _lunge;
        init => _lunge = value?.Validated();
    }

    private readonly SwordLunge? _lunge;

    /// <summary>
    /// 間合いの際の読み [m]: 自分の剣先・握りが胸から相手の向きへ出た長さと、相手の剣先・握り・拳がその胸からこちらへ出た長さの和
    /// （<see cref="SwordLunge.Settle"/> で慣らした値。剣先どうしが触れる胸と胸の距離）。まだ読んでいなければ 0。
    /// </summary>
    public float Edge { get; private set; }

    /// <summary>技を出したときに放った脚のバネの割合（踏み込まなければ 0。<see cref="Used"/> と同じ順）。</summary>
    public List<float> UsedLunge { get; } = [];

    /// <summary>出した技ごとの、始めた時の余裕 [s]: 相手の次の打ちが着くまで − 自分の最初の打ちが着くまで（<see cref="SwordDefense.Beat"/> の比べ。相手の打ちが残っていなければ +∞）。</summary>
    public List<float> UsedLead { get; } = [];

    private float _seenBlade;
    private float _movedAt;
    private float _distanceRate;
    private float _lungeFrom;
    private float _lungeUntil;
    private float _lungeShare;

    /// <summary>踏み込みの脚のバネを放っている（技の型の最初の打ちまで。調べ物用）。</summary>
    public bool IsLunging => _current is not null && _time >= _lungeFrom && _time < _lungeUntil;

    /// <summary>振りかぶりながら詰めている（<see cref="SwordLunge.Approach"/>。踏み込みで届く所へ着いて脚のバネを放つまで）。</summary>
    private bool _approaching;

    /// <summary>振りかぶりながら詰める間の、脚のバネを放つ型の時刻（録った時刻。最初の打ちの Landing 前）と、放ってから放ち続ける時間 [s]。</summary>
    private float _lungeFormTime;
    private float _lungeTail;

    /// <summary>振りかぶりながら詰め始めた時刻 [s]。<see cref="PlanPatience"/> を過ぎても届く所へ着かなければ（相手が下がり続けた）技を捨てる。</summary>
    private float _approachSince;

    /// <summary>技を出し終えてから次を狙うまでの間 [s]。</summary>
    public float Rest { get; }

    /// <summary>技を間合いぴったりでだけ出すか。</summary>
    public bool Exact { get; }

    /// <summary>
    /// 自分からは打たず、その場で構えて守るだけ（守りのドリルの受け手）。打ち返しもしない。
    /// </summary>
    public bool Passive { get; set; }

    /// <summary>ドリル用: 自分から攻めず、守りからの返しだけを許す。</summary>
    public bool CounterOnly { get; init; }

    /// <summary>
    /// 右手から後ろの端までの長さ [腕の長さ]（両端を使う武器。棒）。受けるとき、体から離す線を左手の先ではなく後ろの端まで見る。null なら左手まで（刀・ロングソード）。
    /// </summary>
    public float? RearLength { get; init; }

    /// <summary>
    /// 空いた手（左手）の物が手の前に広げる面の半径 [腕の長さ]（盾・グローブ: <see cref="MiniRing.Weapons.Weapon.CoverRadiusOf"/> ÷ 腕の長さ。見えている寸法）。0 なら何も持たない。
    /// 守り（<see cref="SwordDefense.Cover"/>）で、来る線をどれだけ離れた所まで受けられるかを決める。
    /// </summary>
    public float OffhandRadius { get; init; }

    /// <summary>
    /// 刃の通り道で切る（<see cref="BladeCutChooser"/>）。技を選ぶまでは今まで通りで、選んだ技の型は振る面と狙う高さの好みになり、
    /// 武器の手だけを <see cref="BladeCutPlan"/> の円弧で振る（足・胴のひねり・頭は型のまま）。計画が作れなければ型のまま振る。null なら使わない。
    /// </summary>
    public BladeCutStyle? BladeCut { get; init; }

    private readonly BladeCutPlayback _cut = new();
    private readonly Dictionary<string, CutPreference?> _preferences = [];
    private CutState _cutState;
    private Vector3 _cutStep;
    private float _cutStepUntil;

    /// <summary>刃の通り道で選んだ狙い・面・深さ・詰めの記録（比べ・テスト用）。</summary>
    public List<ChosenCut> CutTargets { get; } = [];

    private enum CutState
    {
        Off,
        Waiting,
        Running,
    }

    private CutPreference? Preference(MotionTechnique technique)
    {
        if (!_preferences.TryGetValue(technique.Name, out var preference))
        {
            preference = CutPreference.Of(technique.Motion);
            _preferences[technique.Name] = preference;
        }

        return preference;
    }

    /// <summary>刃の通り道で振った回数（比べ・テスト用）。</summary>
    public int PlannedCuts { get; private set; }

    /// <summary>今出している技（出していなければ null）。</summary>
    public MotionTechnique? Current => _current;

    /// <summary>直近の技の時計の進む割合（<see cref="Pacing"/>。調べ物用）。</summary>
    public float Gate => _gate;

    /// <summary>直近の握りの今の目標からのずれ [腕の長さ] と、剣の向きのずれ [rad]（<see cref="Pacing"/> の時計を遅らせる量。経路の上の遅れは数えない。調べ物用）。</summary>
    public float GateGrip { get; private set; }

    /// <inheritdoc cref="GateGrip"/>
    public float GateAngle { get; private set; }

    /// <summary>出している技の型の進み（0 = 始め、1 = 終わり。技を出していなければ 0）。体が付いてこない間は時計が遅れる（<see cref="Pacing"/>）。</summary>
    public float TechniqueProgress => _current is { } c && c.Motion.Duration > 0f ? ((Pacing is null ? (_time - _start) * _rate : _phase) / c.Motion.Duration) : 0f;

    /// <summary>今守っているか（受けている・外している）。</summary>
    public bool Defending => _time < _defendUntil;

    /// <summary>いま刃を差し入れる受けの構えを持っているか（読むだけの道具用。足と頭で外すだけの守りは false）。</summary>
    public bool HasBlock => _block is not null;

    /// <summary>いま目指している受けの構え（体フレーム。読むだけの道具用。無ければ null）。</summary>
    public MiniRing.Motion.MotionFrame? BlockFrame => _block;

    /// <summary>いまの受けの構えを決めてからの時間 [s]（読むだけの道具用）。</summary>
    public float BlockAge => _time - _blowTime;

    /// <summary>いまの打ちを読み始めてからの時間 [s]（別の打ちと読み直すまで。読むだけの道具用）。</summary>
    public float ReadAge => _time - _readStart;

    private float _readStart;

    /// <summary>この剣士の守りの値（教科書 ＋ 教育。読むだけの道具が同じ値で読み直すため）。</summary>
    public SwordDefense Defense => _defense;

    /// <summary>道具用: 守り方を途中から差し替える（同じ試合の途中の瞬間から別の守り方を試す。<c>weaponexcitement --switch</c>）。試合の遊びでは呼ばない。</summary>
    public void SwapDefense(Func<SwordDefense, SwordDefense> change) => _defense = change(_defense);

    /// <summary>
    /// 守りの 1 歩の計画（読むだけの道具 <c>forecastaudit</c> が、受けた打ちを「見込みで外せない・読み違い・体が遅れた」に分けるため。試合は変えない）。
    /// </summary>
    /// <param name="Time">決めた時刻（ボットの時計）[s]。</param>
    /// <param name="BlowStart">この打ちの守りを始めた時刻（同じ打ちの計画は同じ値）[s]。</param>
    /// <param name="Move">足の向き（ワールド、長さ 1 = 歩く速さ）。</param>
    /// <param name="Head">頭のずれ（体の向き、腕の長さ。<see cref="WeaponDefense.BestStep"/> の答え）。</param>
    /// <param name="HeadWorld">頭を振り切った時のずれ（ワールド）[m]。</param>
    /// <param name="Exposed">足と頭の答えのあとも、自分の見積もりで来る線に残る（<see cref="WeaponDefense.Exposure"/> &gt; 0）。</param>
    /// <param name="Blocked">刃（空いた手の物）を差し入れた。</param>
    /// <param name="Threat">読んだ脅威。</param>
    /// <param name="WalkSpeed">歩く速さ [m/s]。</param>
    public readonly record struct GuardPlan(float Time, float BlowStart, Vector3 Move, Vector3 Head, Vector3 HeadWorld, bool Exposed, bool Blocked, WeaponThreat Threat, float WalkSpeed);

    /// <summary>最後に決めた守りの計画（<see cref="GuardPlan"/>）。守っていなければ前のまま。</summary>
    public GuardPlan? Plan { get; private set; }

    /// <summary>守りの足の外し方（ワールド、長さ 1 = 歩く速さ。調べ物用）。</summary>
    public Vector3 Evade => _evade;

    /// <summary>今受けているか（守っていて、受けを選んだ）。</summary>
    public bool Blocking => Defending && _block is not null;

    /// <summary>これまでに出した技の名前（順に）。</summary>
    public List<string> Used { get; } = [];

    /// <summary>技を出した時の間合い（胸と胸の水平の距離、順に）。</summary>
    public List<float> UsedAt { get; } = [];

    /// <summary>技を出した時の、その技の間合い（<see cref="RangeOf"/>: 狙いのずれ・武器の折れを入れた値、順に）。出した距離（<see cref="UsedAt"/>）と比べて、間合いの内側で出したかを測る。</summary>
    public List<float> UsedRange { get; } = [];

    /// <summary>受けた回数。</summary>
    public int Blocks { get; private set; }

    /// <summary>足で外した回数。</summary>
    public int Evasions { get; private set; }

    /// <summary>
    /// 調べる道具向け（試合を変えない）: 受けの構えを決め直した・解いた直近の理由。決め直しのきっかけ（握りが動いた・向きが変わった、
    /// 見ている線が刃と拳の間で替わったか）と、その結果（受け直した・外せるので解いた・届かないので解いた・返しへ）。
    /// </summary>
    public string? BlockChange { get; private set; }

    /// <summary>返しとして技を出している間か（ドリルで返しの当たりを数える）。</summary>
    public bool Countering => _current is not null && _counterStrike;

    /// <summary>返しの技を出した回数。</summary>
    public int Counters { get; private set; }

    /// <summary>
    /// 狙う相手の部位（<see cref="MotionAim.Targets"/> のどれか。null なら技そのままの通り道）。入力元の意図（コントローラの方向など）から
    /// 毎フレーム変えてよい。狙う部位があれば、技はその部位を打てる技（ドリルで測った <see cref="MotionTechnique.Skill"/>）から選び、
    /// 相手の今の姿勢でのその部位の位置へ、間合いと両手の通り道を合わせて出す（<see cref="MotionAim"/>）。
    /// </summary>
    public BodyPartKind? Aim { get; set; }

    /// <summary>
    /// 狙う部位を自分で選ぶか（ボット）。技を決めるたびに、相手の構えでいちばん空いている部位（<see cref="OpenTarget"/>）を <see cref="Aim"/> にする。
    /// </summary>
    public bool AutoAim { get; init; }

    /// <summary>
    /// 技の選ばれやすさ（技の名前 → 重み。書いていない技は 1、0 の技は出さない）。null なら全部の技を同じ割合で（今までの選び方: 乱数の使い方も同じ）。
    /// 狙いを決めたとき（<see cref="Aim"/>）の選び方には効かない。
    /// </summary>
    public IReadOnlyDictionary<string, float>? Weights { get; init; }

    private IReadOnlyList<MotionTechnique>? _pool;

    /// <summary>選ぶ技の集まり: 重みが 0 でない技（<see cref="Weights"/> が null なら全部の技）。全部 0 なら全部の技。</summary>
    internal IReadOnlyList<MotionTechnique> Pool => _pool ??= Weights is null
        ? _techniques
        : _techniques.Where(t => Weights.GetValueOrDefault(t.Name, 1f) > 0f).ToList() is { Count: > 0 } positive ? positive : _techniques;

    /// <summary>
    /// 技を決めて歩いて詰める（計画）の候補にする技の間合いの下限 [m]（型の形の間合い <see cref="MotionTechnique.KindRange"/>）。
    /// これより間合いが短い技（柄頭打ち・前蹴り・押し斬りなど、剣の間合いの内側の技）は、自分から近づいて出す技にはならず、
    /// 相手がすでに近い（今の距離が計画の候補でいちばん短い技の間合いより短い）とき、または相手が詰めてきて迎え撃つときだけ、
    /// 全部の技の中から今の距離に間合いが合う技として選ばれる。0 なら全部が計画の候補（今までの選び方）。
    /// </summary>
    public float PlanMinReach { get; init; }

    private IReadOnlyList<MotionTechnique>? _planPool;

    /// <summary>計画の候補: <see cref="Pool"/> のうち間合いが <see cref="PlanMinReach"/> 以上の技（内側の技が <see cref="Pool"/> に無ければ <see cref="Pool"/> そのもの）。</summary>
    private IReadOnlyList<MotionTechnique> PlanPool => _planPool ??= PlanMinReach <= 0f
        ? Pool
        : Pool.Where(t => t.KindRange >= PlanMinReach).ToList() is { Count: > 0 } far && far.Count < Pool.Count ? far : Pool;

    /// <summary>テスト用: 相手が距離 <paramref name="distance"/> [m] にいるときに決める計画の技（<see cref="ChoosePlan"/> と同じ）。</summary>
    internal MotionTechnique PlanAt(float distance)
    {
        _distance = distance;
        return ChoosePlan();
    }

    /// <summary>今の相手との水平の距離 [m]（毎歩）。技を決めるとき、すでに近いかを見る。</summary>
    private float _distance = float.MaxValue;

    /// <summary>
    /// すでに近いときに、今の距離に合う技として数える間合いの幅 [m]（出す窓 <see cref="MotionTechnique.Window"/> より広い: 数 cm 歩いて合わせてから出す）。
    /// 教科書の値（<see cref="WeaponStyle.CloseWindow"/>）。既定は今までの手で決めた値 <see cref="LegacyCloseWindow"/>。
    /// </summary>
    public float CloseWindow { get; init; } = LegacyCloseWindow;

    /// <summary>今までの <see cref="CloseWindow"/> の値 [m]（LogicVersion 47 で手で決めた 0.15 m を実物大へ換算した値）。</summary>
    public const float LegacyCloseWindow = 0.4225f;

    /// <summary>
    /// 出している技を捨てる、届きの余り [m]: 次の打ちの物打ちが届く距離（型の残りの踏み込みを引いた値）より、今の距離がこれ以上近いと、
    /// 振りかぶりを続けても物打ちで打てない（刃の根元・手・柄で当たる）ので、その技をやめて今の距離に合う技を選び直す（合う技が無ければ構えて、
    /// 次の技の間合いへ下がる）。null なら技を最後まで出す（今まで）。教科書の値（<see cref="WeaponStyle.Overrun"/>）。
    /// </summary>
    public float? Overrun { get; init; }

    /// <summary>出している技を、相手が近すぎて捨てた回数（<see cref="Overrun"/>）。</summary>
    public int Abandoned { get; private set; }

    /// <summary>この歩の守りは、読みでなく見込みの打ち（<see cref="SwordDefense.Guess"/>）を守っている。</summary>
    public bool Guessing { get; private set; }

    /// <summary>打ちの競りで、相手の打ちが先に着くと読んで技を捨てた回数（<see cref="SwordDefense.Race"/>）。</summary>
    public int Conceded { get; private set; }

    /// <summary>出している技の届きの時間の表（狙いでずらす前の技から）と、その技の間合いと表の最初の届きの差 [m]（狙いの前後・武器の折れ）。</summary>
    private ReachCurve? _currentCurve;

    private float _currentOffset;

    /// <summary>今の距離 <paramref name="distance"/> と技 <paramref name="technique"/> の間合いの差 [m]（正 = 遠い、負 = 近すぎる）。</summary>
    private float Miss(MotionTechnique technique, float distance) => distance - RangeOf(technique);

    /// <summary>テスト用: 全部の技（<see cref="Pool"/>）のうち、間合いが今の距離 <paramref name="distance"/> にいちばん近い技（<see cref="NearestByRange"/>）。</summary>
    internal MotionTechnique NearestAt(float distance) => NearestByRange(Pool, distance);

    /// <summary>受けている間に見た滑りの割合（<see cref="WeaponDefense.SlideShare"/>）の最大。</summary>
    public float MaxSlide { get; private set; }

    /// <summary>受けを解く前に返しへ移った回数（<see cref="SwordDefense.CounterOverlap"/>）。</summary>
    public int Overlaps { get; private set; }

    /// <summary>テスト用: 全部の技のうち、物打ちが今の距離 <paramref name="distance"/> へいちばん早く届く技（<see cref="EarliestReaching"/>。腕の長さは 1 歩読んでから）。</summary>
    internal MotionTechnique EarliestAt(float distance) => EarliestReaching(Pool, distance);

    /// <summary>
    /// <paramref name="from"/> のうち、間合いが今の距離 <paramref name="distance"/> にいちばん近い技。間合いが同じ（約 3 mm 以内）技が複数あるときは、
    /// 並びの順でなく教科書の重みで種付きの乱数から選ぶ（同じ間合いの技が並びの先頭へ偏らない。1 つだけなら乱数を使わない）。
    /// </summary>
    private MotionTechnique NearestByRange(IReadOnlyList<MotionTechnique> from, float distance)
    {
        var best = from.Min(t => MathF.Abs(Miss(t, distance)));
        var ties = from.Where(t => MathF.Abs(Miss(t, distance)) - best <= 0.002817f).ToList();
        return ties.Count == 1 ? ties[0] : PickFrom(ties);
    }

    /// <summary>
    /// <paramref name="from"/> のうち、今の距離 <paramref name="distance"/> から始めて最初の打ちが着くまでの時間（<see cref="ArrivalFrom"/>）÷ 重みがいちばん小さい技
    /// （<see cref="SwordDefense.CounterByArrival"/>）。重み 0 の技・蹴りは選ばず、残らなければ間合いの近さ。乱数は使わない（同じ値の技は並びの先）。
    /// </summary>
    private MotionTechnique EarliestArriving(IReadOnlyList<MotionTechnique> from, float distance)
    {
        float Weight(MotionTechnique t) => Weights?.GetValueOrDefault(t.Name, 1f) ?? 1f;
        return from.Where(t => t.Motion.Kick is null && Weight(t) > 0f).MinBy(t => ArrivalFrom(t, distance) / Weight(t)) ?? NearestByRange(from, distance);
    }

    /// <summary>
    /// <paramref name="from"/> のうち、物打ちが今の距離 <paramref name="distance"/> へいちばん早く届く技（受けた後の返し。<see cref="SwordDefense.CounterByReach"/>）。
    /// 技の届きの時間の表（<see cref="ReachCurve"/>）の打ちのうち、物打ちが距離に届く（足りない分が <see cref="MotionTechnique.Window"/> 以内）最初の打ちの時刻を、
    /// 行き過ぎる深さ（腕の長さ）の分だけ遅いと数え、教科書の重みで割って比べる。重み 0 の技・蹴りは選ばない。届く技が 1 つも無ければ間合いの近さ（<see cref="NearestByRange"/>）。
    /// 乱数は使わない（同じ値の技は並びの先）。
    /// </summary>
    private MotionTechnique EarliestReaching(IReadOnlyList<MotionTechnique> from, float distance)
    {
        if (_armReach <= 0f)
        {
            return NearestByRange(from, distance);
        }

        MotionTechnique? best = null;
        var bestCost = float.MaxValue;
        foreach (var technique in from)
        {
            var weight = Weights?.GetValueOrDefault(technique.Name, 1f) ?? 1f;
            if (technique.Motion.Kick is not null || weight <= 0f)
            {
                continue;
            }

            var offset = RangeOf(technique) - (MotionAim.Landing(technique, _armReach).Point.Z * _armReach);
            foreach (var (at, reach) in MotionAim.Curve(technique, _armReach).Strikes)
            {
                var depth = (reach * _armReach) + offset - distance; // 正 = 行き過ぎ
                if (depth < -MotionTechnique.Window)
                {
                    continue;
                }

                var cost = at * (1f + (MathF.Max(0f, depth) / _armReach)) / weight;
                if (cost < bestCost)
                {
                    bestCost = cost;
                    best = technique;
                }

                break;
            }
        }

        return best ?? NearestByRange(from, distance);
    }

    /// <summary><paramref name="from"/> から 1 つ選ぶ（<see cref="Weights"/> が null なら同じ割合）。</summary>
    private MotionTechnique PickFrom(IReadOnlyList<MotionTechnique> from)
    {
        if (Weights is null)
        {
            return from[_random.Next(from.Count)];
        }

        var total = from.Sum(t => Weights.GetValueOrDefault(t.Name, 1f));
        var x = (float)_random.NextDouble() * total;
        foreach (var t in from)
        {
            x -= Weights.GetValueOrDefault(t.Name, 1f);
            if (x <= 0f)
            {
                return t;
            }
        }

        return from[^1];
    }

    /// <summary>
    /// 自分の体を避ける刃の通り道（<see cref="SelfClearance"/>）。技のフレームの剣を、刃の線が自分の頭・胴・脚から離れるまで外へ傾けて体へ渡す
    /// （体は目標を追うので、目標が体を通れば刃は自分を斬る）。null なら技のまま。
    /// </summary>
    public SelfClearance? Clearance { get; init; }

    private MotionFrame Clear(MotionFrame frame) => Clearance is { } c ? c.Keep(frame, _bladeLength) : frame;

    /// <summary>
    /// 技の時計の進め方（<see cref="SwingPacing"/>）。null なら録った速さのまま（体が付いてこなくても進む）。技の経路は変えず、時計だけを、
    /// 体が目標にどれだけ付いてきているか（握りの位置と剣の向きのずれ）で遅らせる。
    /// </summary>
    public SwingPacing? Pacing { get; init; }

    /// <summary>技の中の時計（録った速さの秒）。</summary>
    private float _phase;

    /// <summary>今の歩で時計を進める割合（<see cref="SwingPacing.Gate(SwordMotion, float, Vector3, Vector3)"/>）。</summary>
    private float _gate = 1f;

    /// <summary>体が今の目標と、ここまでの経路にどれだけ付いてきているか（<see cref="SwingPacing"/>）から、時計の進む割合を出す。</summary>
    private float GateOf(in FighterSense sense, SwordMotion motion, float time)
    {
        if (Pacing is not { } pacing || !sense.SelfWeapon.Held || sense.ArmReach <= 0f)
        {
            return 1f;
        }

        var grip = sense.Self.WorldToLocal(sense.SelfWeapon.Grip) / sense.ArmReach;
        var blade = sense.Self.InverseRotate(sense.SelfWeapon.Blade);
        var target = motion.Sample(time);
        GateGrip = Vector3.Distance(grip, target.Right);
        GateAngle = MathF.Acos(Math.Clamp(Vector3.Dot(blade, target.Blade), -1f, 1f));
        // 時計を遅らせるずれ: 今の目標と、ここまでの経路の点（Lag 秒、斬る区間だけ）のうち最も近い点から（経路の上で遅れて追う体は待たない）。
        var now = pacing.Nearest(motion, time, grip, blade);
        var lag = pacing.Error(now.Grip, now.Angle);
        // 体が目標へ近づいた速さ: 前の歩の握りと剣の向きから同じ目標（今の目標とそこまでの経路）までのずれと、今のずれの差。目標の進みは含まない（目標が逃げても体が動いていれば近づく）。
        // 何も止めていない腕は、ずれを手のバネの減衰の速さ（ζω = HandKd / 2）で縮める: その速さで割った値が 1 なら自由に追っていて、0 なら止まっている。
        if (_lastBlade is { } lastBlade && _lastGrip is { } lastGrip && _stepDt > 0f && lag > 0f)
        {
            var then = pacing.Nearest(motion, time, lastGrip, lastBlade);
            var before = pacing.Error(then.Grip, then.Angle);
            Progress = (before - lag) / _stepDt / (_handClosing * lag);
        }

        _lastBlade = blade;
        _lastGrip = grip;
        return pacing.Gate(now.Grip, now.Angle);
    }

    /// <summary>
    /// 刃が止められている: 技の時計が、体が目標へ近づいていないのに待った時間（Σ 歩 × (1 − 進む割合) × (1 − <see cref="Progress"/>)、Progress は ±1 で切る）が、
    /// その技の型の長さ（型の時間 ÷ 時計の速さ）を越えた。自由に追う腕（<see cref="Progress"/> = 1）を待つ時間は数えないので、遅くても動いている振りは捨てない。
    /// 型を進めれば刃は止めている物（多くは自分の体）を通るので、技を捨てて別の技を選び直す（捨て方は間合いが合わない技と同じ）。
    /// </summary>
    private bool Blocked(MotionTechnique running)
    {
        if (Pacing is null || _unproductive <= running.Motion.Duration / _rate)
        {
            return false;
        }

        Stalls++;
        return true;
    }

    /// <summary>
    /// 打ちの競り（<see cref="SwordDefense.Race"/>）: 守りの読みで相手の打ちが体へ着く時間が、自分の次の打ちが着く時間より <see cref="SwordDefense.RaceLead"/> 以上早いか。
    /// 自分の時間は、刃の通り道で振っていればその円弧の当たる時刻まで、型なら打ちの時刻の表（<see cref="ReachCurve.Strikes"/>）の次の打ちまで（型の秒を今の速さで割る）。
    /// 打ちを振り抜いた後（次の打ちが無い）は無限（戻りの間は打てない）。時刻の表の無い技（蹴り）は比べない。
    /// </summary>
    private bool Outpaced(MotionTechnique technique, in FighterSense sense)
    {
        if (!_defense.Race || !_defense.Enabled || _defense.Mode == DefenseMode.Legacy || (_currentCurve is null && _cutState != CutState.Running))
        {
            return false;
        }

        if (ReadThreat(sense) is not { } threat || threat.Time + _defense.RaceLead >= OwnArrival(technique))
        {
            return false;
        }

        Conceded++;
        return true;
    }

    /// <summary>決めた本数（<see cref="SwordDefense.Strikes"/>）を打ち抜いたか。打ちの時刻から、刃が振り抜けるまでの間（<see cref="FollowThrough"/>）を置く。</summary>
    private bool Delivered(MotionTechnique technique)
    {
        if (_defense.Strikes <= 0 || _currentCurve is not { } curve || _cutState == CutState.Running || technique.Motion.Kick is not null || curve.Strikes.Count <= _defense.Strikes)
        {
            return false;
        }

        var time = Pacing is null ? (_time - _start) * _rate : _phase;
        return time > curve.Strikes[_defense.Strikes - 1].Time + (FollowThrough * _rate);
    }

    /// <summary>打ちが着いてから刃が振り抜けるまで [s]。</summary>
    private const float FollowThrough = 0.12f;

    /// <summary>
    /// 今 <paramref name="technique"/> を始めてよいか（<see cref="SwordDefense.Opening"/>）: 相手の型に、自分の最初の打ちが着くまでに来る打ちが残っていない。
    /// 相手が型を出していない間は、相手の最後の動きから Opening 秒待つ。比べるのは 2 つの到着の時間だけ。
    /// </summary>
    private bool MayStart(MotionTechnique technique)
    {
        if (_defense.Opening <= 0f || _reader is null)
        {
            return true;
        }

        var own = _armReach > 0f && technique.Motion.Kick is null && MotionAim.Curve(technique, _armReach) is { Strikes.Count: > 0 } curve ? curve.Strikes[0].Time / _rate : 0.5f;
        return _reader.Cue is null ? _time - _busySince >= _defense.Opening || _time - _busySince <= Recovery : _reader.NextStrike() > own + 0.1f;
    }

    /// <summary>
    /// 距離 <paramref name="distance"/> から今 <paramref name="technique"/> を始めたとき、最初の打ちが着くまでの時間の見積もり [s]。
    /// 間合いに入っていれば型の最初の打ちの時刻。遠ければ <see cref="LungeStrike"/>・<see cref="ApproachClock"/> と同じ見方で、振りかぶりと詰める歩き
    /// （今の詰まる速さ、歩く速さの半分を下限）の遅い方が済んでから脚のバネを放ち、着地の頃に打ちが来る。
    /// </summary>
    internal float ArrivalFrom(MotionTechnique technique, float distance)
    {
        // 打ちの時刻の表の無い技（蹴り）は、振り出しから着くまでの目安 0.5 s（MayStart と同じ）。
        var first = _armReach > 0f && technique.Motion.Kick is null && MotionAim.Curve(technique, _armReach) is { Strikes.Count: > 0 } curve ? curve.Strikes[0].Time / _rate : 0.5f;
        var gap = Miss(technique, distance);
        if (gap <= MotionTechnique.Window)
        {
            return first;
        }

        var closing = MathF.Max(-_distanceRate, 0.5f * _walkSpeed);
        if (_lunge is not { } lunge || Exact)
        {
            return (gap / closing) + first;
        }

        var walk = MathF.Max(0f, gap - (lunge.Reach * _armReach)) / closing;
        var landing = MathF.Min(first, lunge.Landing);
        return MathF.Max(first - landing, walk) + landing;
    }

    /// <summary>今 <paramref name="technique"/> を始めれば、相手の型の次の打ちより <see cref="SwordDefense.Beat"/> 以上早く着くか（読めていない・打ちが残っていないなら着く）。</summary>
    private bool Beats(MotionTechnique technique, float distance) =>
        _defense.Beat <= 0f || _reader is null || ArrivalFrom(technique, distance) + _defense.Beat <= _reader.SoonestStrike();

    /// <summary>先に届く技が無くて待った歩の数・間に合う技へ選び直した回数（<see cref="SwordDefense.Beat"/>。調べ物用）。</summary>
    public int Withheld { get; private set; }

    public int Replanned { get; private set; }

    /// <summary>振りかぶる相手より先に着く技を打った回数（<see cref="SwordDefense.Preempt"/>。調べ物用）。</summary>
    public int Preempts { get; private set; }

    /// <summary>
    /// 出ばなに打つ技（<see cref="SwordDefense.Preempt"/>）。相手の武器の先が体から離れていく間だけ、今止まって返ってくるとした時の着く時間を読み、
    /// 今の距離（か踏み込み）で届く技のうち、着く時間 ÷ 重みがいちばん小さい技が間に合えばそれを返す。
    /// </summary>
    private MotionTechnique? Preempting(in FighterSense sense, float distance)
    {
        if (_defense.Preempt is not { } spare || Passive || Defending || _lines.FirstOrDefault(l => l.Length > 1e-4f) is not { Length: > 1e-4f } line
            || line.SwingSpeed < _defense.ThreatSpeed * sense.ArmReach) // 構えの揺れは振りかぶりではない（守りの読みと同じ線）
        {
            return null;
        }

        var (top, bottom) = WeaponDefense.BodyLine(sense);
        var away = Vector3.Dot(line.TipVelocity - line.BodyVelocity, line.Tip - WeaponDefense.ClosestOnSegment(line.Tip, top, bottom)) > 0f;
        if (!away || SwingForecast.Read(line, top, bottom, _defense.StrikeSpeed * sense.ArmReach) is not { } swing)
        {
            return null;
        }

        var able = Pool.Where(t => Fits(t, distance) || LungeShare(t, distance) is not null).ToList();
        return able.Count > 0 && EarliestArriving(able, distance) is { } best && ArrivalFrom(best, distance) + spare <= swing.Arrival ? best : null;
    }

    /// <summary>
    /// 決めてある技が相手の打ちに間に合わなければ、間に合う技から教科書の重みで選び直す（<see cref="SwordDefense.Beat"/>）。1 つも無ければ false（始めずに待つ）。
    /// </summary>
    private bool PlanInTime(IReadOnlyList<MotionTechnique> pool, float distance)
    {
        if (_plan is { } plan && Beats(plan, distance))
        {
            return true;
        }

        var able = pool.Where(t => (Weights?.GetValueOrDefault(t.Name, 1f) ?? 1f) > 0f && Beats(t, distance)).ToList();
        if (able.Count == 0)
        {
            Withheld++;
            return false;
        }

        _plan = PickFrom(able);
        _plannedAt = _time;
        Replanned++;
        return true;
    }

    /// <summary>相手が型を終えてから次を始めるまでの間のうち、こちらの打ちが間に合う分 [s]（剣士の休み 1 s − 振り出しから着くまで 0.5 s）。</summary>
    private const float Recovery = 0.4f;

    /// <summary>相手が型を出しているのを最後に見た時刻。</summary>
    private float _busySince;

    /// <summary>自分の次の打ちが着くまでの時間 [s]（<see cref="Outpaced"/>）。</summary>
    private float OwnArrival(MotionTechnique technique)
    {
        if (_cutState == CutState.Running)
        {
            return _cutStepUntil > _time ? _cutStepUntil - _time : float.PositiveInfinity;
        }

        var time = Pacing is null ? (_time - _start) * _rate : _phase;
        if (_currentCurve is { } curve && _rate > 0f)
        {
            foreach (var (at, _) in curve.Strikes)
            {
                if (at > time && at <= technique.Motion.Duration)
                {
                    return (at - time) / _rate;
                }
            }
        }

        return float.PositiveInfinity;
    }

    /// <summary>刃が止められて捨てた技の数（<see cref="Blocked"/>）。</summary>
    public int Stalls { get; private set; }

    /// <summary>今の技で、体が目標へ近づいていないのに時計が待った時間 [s]（<see cref="Blocked"/>）。</summary>
    private float _unproductive;

    /// <summary>手のバネがずれを縮める速さ ζω [1/s]（<see cref="FighterTuning.HandKd"/> / 2）。</summary>
    private readonly float _handClosing;

    private Vector3? _lastBlade;
    private Vector3? _lastGrip;
    private float _stepDt;

    /// <summary>技の時計の速さ（型の 1 秒を何秒で進めるかの逆数。調べ物用）。</summary>
    public float Rate => _rate;

    /// <summary>直近の歩で体が目標へ近づいた速さ ÷ 何も止めていない腕が縮める速さ（1 = 自由に追う、0 = 止まっている、負 = 離れていく）。</summary>
    public float Progress { get; private set; }

    /// <summary>
    /// 相手の構えでいちばん空いている部位: 部位ごとに、相手の拳と剣（握りから先までの線）からの近さ（守られている度合い）と、その部位を打てる
    /// 自分の技の割合（<see cref="MotionTechnique.Skill"/>）を掛けた点がいちばん高い所。打てる技が 1 つも無ければ null。
    /// </summary>
    private BodyPartKind? OpenTarget(in FighterSense sense)
    {
        BodyPartKind? best = null;
        var bestScore = 0f;
        foreach (var part in MotionAim.Targets)
        {
            var skill = Pool.Max(t => t.Skill?.GetValueOrDefault(part) ?? 0f);
            if (skill <= 0f)
            {
                continue;
            }

            var at = MotionAim.TargetPoint(sense, part);
            var cover = float.MaxValue;
            foreach (var fist in new[] { sense.OpponentLeft.Position, sense.OpponentRight.Position })
            {
                // 部位そのものが拳・前腕なら、その拳では守れない。
                if (fist != default && !(part == BodyPartKind.Forearm && Vector3.Distance(fist, at) < 0.3f * sense.ArmReach))
                {
                    cover = MathF.Min(cover, Vector3.Distance(fist, at));
                }
            }

            if (sense.OpponentBlade.Present)
            {
                cover = MathF.Min(cover, Vector3.Distance(at, ClosestOnSegment(at, sense.OpponentBlade.Hilt, sense.OpponentBlade.Tip)));
            }

            // 守りから腕の長さほど離れていれば、空いている（それより遠くても点は増えない）。
            var open = MathF.Min(1f, cover / sense.ArmReach);
            var score = open * skill;
            if (score > bestScore)
            {
                bestScore = score;
                best = part;
            }
        }

        return best;
    }

    /// <summary>
    /// 技 <paramref name="technique"/> を出す間合い: 技の間合いに、狙う所が相手の胸より手前にある分を足し、武器が折れて失った長さ
    /// （<see cref="WeaponSense.Lost"/>）だけ近づく（短くなった武器のまま使う）。
    /// </summary>
    private float RangeOf(MotionTechnique technique) => technique.Motion.Kick is not null ? technique.Range
        : technique.Range + _aimForward + (technique.Motion.Strikes is { Count: > 0 } ? _aimTuning.Extend * _armReach : 0f) - (_armReach > 0f && MotionAim.StrikingEndX(technique, _armReach) > MiniRing.Weapons.Weapon.GripOf(technique.Weapon).X ? _lost : 0f); // 腕の長さを読む前（テストの PlanAt）は 0 で割らない（NaN を落ちる所の表に残さない）

    private float _armReach;

    /// <summary>自分の武器が折れて失った長さ [m]（毎歩 <see cref="FighterSense.SelfWeapon"/> から）。</summary>
    private float _lost;

    private bool Fits(MotionTechnique technique, float distance) => MathF.Abs(Miss(technique, distance)) <= MotionTechnique.Window;

    /// <summary>
    /// 次に狙う技: 狙う部位が無ければ全ての技から乱数で。あれば、その部位を打てた割合（<see cref="MotionTechnique.Skill"/>）がいちばん高い技の
    /// 8 割以上の技から乱数で（測っていなければ、ドリルでいちばん斬った部位がそこの技、それも無ければ全ての技から）。
    /// </summary>
    private MotionTechnique ChoosePlan()
    {
        if (AutoAim)
        {
            // 狙いを決め直したら、その部位の前後の差で間合いも決め直す（このフレームのうちに）。空いた所が無ければ狙わない。
            Aim = _openTarget;
            _aimForward = Aim is { } chosen ? _forwardNow.GetValueOrDefault(chosen) : 0f;
        }

        // すでに近い（計画の候補でいちばん短い技より内側）: 歩いて詰める必要が無いので、全部の技から今の距離に間合いが合う技
        // （|間合い − 距離| が窓の中。1 つも無ければ、いちばん近い間合いの技）を、教科書の重みで選ぶ。
        // 連続の量（距離と間合い）と重みだけで決め、技の種類で分けない。
        if (!ReferenceEquals(PlanPool, Pool) && _distance < PlanPool.Min(RangeOf) - MotionTechnique.Window)
        {
            var fitting = Pool.Where(t => MathF.Abs(Miss(t, _distance)) <= CloseWindow).ToList();
            return fitting.Count > 0 ? PickFrom(fitting) : NearestByRange(Pool, _distance);
        }

        if (Aim is not { } aimAt)
        {
            return PickFrom(PlanPool);
        }

        var best = PlanPool.Max(t => t.Skill?.GetValueOrDefault(aimAt) ?? 0f);
        IReadOnlyList<MotionTechnique> pool = best > 0f
            ? [.. PlanPool.Where(t => (t.Skill?.GetValueOrDefault(aimAt) ?? 0f) >= 0.8f * best)]
            : PlanPool.Where(t => t.Target == aimAt).ToList() is { Count: > 0 } named ? named : PlanPool;
        return PickFrom(pool);
    }

    /// <summary>相手の隙（振り終えた直後）を見て打ちに出た回数（<see cref="HitAndAway"/>）。</summary>
    public int Openings { get; private set; }

    /// <summary>相手が間合いへ踏み込んできた出端を打った回数。</summary>
    public int Debanas { get; private set; }

    /// <summary>隙が来ないまま待ちきれず、自分から攻めて出た回数。</summary>
    public int Pressures { get; private set; }

    /// <summary>今、打った後に遠間へ下がっているか。</summary>
    public bool Retreating => _retreating;

    /// <summary>今、技の間合いへ詰めているか（打ちに出た）。</summary>
    public bool Attacking => _attacking;

    /// <summary>今、相手より遠くまで届くので、相手の遠間に立って自分の間合いを保っているか（<see cref="Outreaches"/>）。</summary>
    public bool Holding { get; private set; }

    /// <summary>今、技の型を出しているか（打ち始めてから型の終わりまで）。</summary>
    public bool Striking => _current is not null;

    /// <summary>
    /// 相手の武器（無ければ拳）がこちらの胸に届く、胸と胸の距離の読み [m]: 武器の握りから先までの長さ + 腕の長さの 1.15 倍（肩の回り込み）
    /// + 踏み込み（<see cref="HitAndAway.Lunge"/>）。体の形は同じ人形なので、腕の長さは自分のもので読む。
    /// </summary>
    public static float OpponentReach(in FighterSense sense, float lunge)
    {
        var blade = sense.OpponentBlade;
        var weapon = blade.Present ? Vector3.Distance(blade.Hilt, blade.Tip) : 0f;
        return weapon + (sense.ArmReach * (WeaponDefense.ShoulderReach + lunge));
    }

    /// <summary>今の間合いの際（自分と相手の出ている長さの和）を読み、<see cref="Edge"/> を慣らす。</summary>
    private void ReadEdge(in FighterSense sense, Vector3 face, float dt)
    {
        if (_lunge is not { } lunge)
        {
            return;
        }

        var weapon = sense.SelfWeapon;
        var mine = weapon.Held ? Out(sense.Self.Origin, face, weapon.Grip, weapon.Grip + (weapon.Blade * weapon.Reach)) : 0f;

        var theirs = Out(sense.OpponentChest, -face, sense.OpponentLeft.Position, sense.OpponentRight.Position);
        if (sense.OpponentBlade is { Present: true } blade)
        {
            // 見えている「切っ先」は速く動いている端なので、構えでは柄頭（握りのすぐ後ろ）と入れ替わることがある。握りから見た端までの長さの
            // いちばん長かったもの（振ったときに見た剣の長さ）を覚え、今の端がその半分より近ければ柄頭と読んで、剣先は握りから逆の向きへその長さの所に読む。
            var along = blade.Tip - blade.Hilt;
            var length = along.Length();
            _seenBlade = MathF.Max(_seenBlade, length);
            if (length > 1e-4f)
            {
                var tip = blade.Hilt + (along / length * (length >= 0.5f * _seenBlade ? _seenBlade : -_seenBlade));
                theirs = MathF.Max(theirs, Out(sense.OpponentChest, -face, blade.Hilt, tip));
            }
        }

        var now = mine + theirs;
        Edge = Edge <= 0f ? now : Edge + ((now - Edge) * MathF.Min(1f, dt / lunge.Settle));
    }

    /// <summary>点 <paramref name="a"/>・<paramref name="b"/> の、<paramref name="from"/> から <paramref name="toward"/> の向きへ水平に出た長さの大きい方。</summary>
    private static float Out(Vector3 from, Vector3 toward, Vector3 a, Vector3 b)
    {
        var flat = new Vector3(toward.X, 0f, toward.Z);
        return MathF.Max(Vector3.Dot(a - from, flat), Vector3.Dot(b - from, flat));
    }

    /// <summary>
    /// 距離 <paramref name="want"/> へ歩く指令（± 5.6 cm の内は止まる）。踏み込むなら、残りが <see cref="SwordLunge.Ease"/> より短くなったら歩く指令を
    /// 残りに比例して弱める（全速で歩いて行き過ぎ、行ったり来たりして止まれないと、足が構えに戻らず踏み込めない）。止まる幅の外にいた最後の時刻を覚える。
    /// </summary>
    private Vector3 Approach(float distance, float want, Vector3 face)
    {
        var off = distance - want;
        if (_lunge is { } lunge)
        {
            // 距離の変わる速さ（相手の動きも入る。間合いは相対の量なので）を見越して、行き過ぎる前に弱める（PD）。
            var ahead = off + (lunge.Damping * _distanceRate);
            if (MathF.Abs(off) <= 0.05634f && MathF.Abs(_distanceRate) * lunge.Damping <= 0.05634f)
            {
                return Vector3.Zero;
            }

            _movedAt = _time;
            return face * Math.Clamp(ahead / lunge.Ease, -1f, 1f);
        }

        if (MathF.Abs(off) <= 0.05634f)
        {
            return Vector3.Zero;
        }

        _movedAt = _time;
        return face * MathF.Sign(off);
    }

    /// <summary>踏み込みで技の間合いへ届く距離か（技の間合いとの差が窓の外で、踏み込みの見積もり + 窓の内）。届くなら放つ割合。</summary>
    private float? LungeShare(MotionTechnique plan, float distance)
    {
        if (_lunge is not { } lunge || _armReach <= 0f || plan.Motion.Kick is not null)
        {
            return null;
        }

        var gap = distance - RangeOf(plan);
        var reach = lunge.Reach * _armReach;
        // 振りかぶりながら詰めるなら、詰める分の内でも型を始める（歩いている最中でよい: 止まるのは踏み込みを放つ時で、構えで止まる間を作らない）。
        var approach = lunge.Approach * _armReach;
        var ready = approach > 0f || _time - _movedAt >= lunge.Ready;
        return gap > MotionTechnique.Window && gap <= reach + approach + MotionTechnique.Window && ready ? MathF.Min(1f, gap / reach) : null;
    }

    /// <summary>
    /// 技を踏み込みながら出す: 型は今始め、脚のバネは型の最初の打ちが <see cref="SwordLunge.Landing"/> 後に来る時刻に放つ
    /// （最初の打ちが Landing より早い型は今すぐ放つ）。
    /// </summary>
    private FighterCommand LungeStrike(MotionTechnique technique, float share, in FighterSense sense, Vector3 face, float distance)
    {
        var first = technique.Motion.Strikes is { Count: > 0 } strikes ? strikes[0] / _rate : 0f;
        var command = Strike(technique, sense, face, distance);
        _lungeShare = share;
        var windup = MathF.Max(0f, first - _lunge!.Landing);
        _lungeFrom = _time + windup;
        // 最初の打ちが放ってから Landing 後（前足の着地の頃）に来るよう、その時刻から最初の打ちまで放つ指令を出す（蹴る足は足の運びが持ち上げない: FootworkInput.Thrust）。
        // 体はバネを割合 × 時定数で放ち、脚の線が立って渡せない分は残るので、打ちまで出し続けると割合によらずほぼ放ちきる: 割合は放つ速さで、量ではない
        // （LungePulseSeconds だけにすると、構えの足の向きで放ったバネが 0.67〜0.89 に減り、袈裟が 0.26 m 届かなかった。docs/plans/SWORD_LUNGE_PLAN.md §6）。
        _lungeUntil = _lungeFrom + MathF.Max(first - windup, TechniqueExecution.LungePulseSeconds - windup);
        // 振りかぶりながら詰める: 踏み込みで届かない残りがあれば、放つ時刻は決めず（ApproachClock）、届く所へ着いて振りかぶりが放つ所へ来た歩で放つ。
        if (_lunge.Approach > 0f && distance - RangeOf(technique) - (share * _lunge.Reach * _armReach) > MotionTechnique.Window)
        {
            _approaching = true;
            _approachSince = _time;
            _lungeFormTime = windup * _rate;
            _lungeTail = _lungeUntil - _lungeFrom;
            _lungeFrom = _lungeUntil = float.PositiveInfinity;
        }

        UsedLunge[^1] = share;
        return Lunging(command, face, distance);
    }

    /// <summary>
    /// 踏み込みの間（<see cref="LungeStrike"/> が決めた時刻）だけ、脚のバネを相手の向きへ放つ指令を足す。放つまでは型の歩く指令を止める。
    /// 振りかぶりながら詰める（<see cref="SwordLunge.Approach"/>）なら、放つまでは踏み込みで届く所へ、手前で弱めて止まる歩き（<see cref="Approach"/>）で詰める。
    /// 全速で歩いたまま放つと、両足が腰より前に着いていて蹴れる後ろ足が無く、脚のバネが放てなかった（§16: 重心の最高速 1.0 m/s）。弱めて止まると足が構えへ戻る。
    /// </summary>
    private FighterCommand Lunging(FighterCommand command, Vector3 face, float distance) =>
        _approaching ? command with { MoveWorld = Approach(distance, distance - RemainingWalk(distance), face) }
        : _time >= _lungeUntil ? command
        : _time >= _lungeFrom ? command with { Step = face * _lungeShare, MoveWorld = Vector3.Zero }
        : command with { MoveWorld = Vector3.Zero };

    /// <summary>
    /// 振りかぶりながら詰める間の、踏み込みで届く所までの残り [m]（負 = もう届く）。届く所 = 技の間合い + 放つ割合 × 届く距離 + 今の詰まる速さで
    /// 着地（<see cref="SwordLunge.Landing"/>）までに運ばれる分（歩いてきた勢いは踏み込みに乗る。数えないと着地で行き過ぎた: §16）。
    /// </summary>
    private float RemainingWalk(float distance) =>
        _current is { } running ? distance - RangeOf(running) - (_lungeShare * _lunge!.Reach * _armReach) - (MathF.Max(0f, -_distanceRate) * _lunge.Landing) : 0f;

    /// <summary>
    /// 振りかぶりながら詰める間（<see cref="SwordLunge.Approach"/>）の型の時計の割合。振りかぶりが放つ所（<see cref="_lungeFormTime"/>）へ来るまでの
    /// 残りの時間を、届く所までの残りを今の詰まる速さ（歩く速さの半分を下限）で歩く時間に合わせる。届く所へ着いて、振りかぶりも放つ所へ来た歩で脚のバネを放つ
    /// （振りかぶりが先に来れば、振りかぶったまま歩いて着くのを待つ。着いたのが先なら振りかぶりを録った速さで進める）。
    /// </summary>
    private float ApproachClock(float distance, float formTime)
    {
        if (!_approaching)
        {
            return 1f;
        }

        var remaining = RemainingWalk(distance);
        var windupLeft = (_lungeFormTime - formTime) / _rate;
        if (remaining <= 0f && windupLeft <= 0f)
        {
            _approaching = false;
            _lungeFrom = _time;
            _lungeUntil = _time + _lungeTail;
            return 1f;
        }

        if (remaining <= 0f)
        {
            return 1f;
        }

        var closing = MathF.Max(-_distanceRate, 0.5f * _walkSpeed);
        return Math.Clamp(windupLeft / (remaining / closing), 0f, 1f);
    }

    /// <summary>構えの足の置き方（教科書の <see cref="WeaponStyle.Feet"/>）。null なら体の調整の構え。どの指令にも同じ値を載せる。</summary>
    public FootStance? Feet
    {
        get => _feet;
        init => _feet = value?.Validated();
    }

    private readonly FootStance? _feet;

    public FighterCommand Read(in FighterSense sense, float dt) => ReadCore(sense, dt) with { Stance = _feet };

    /// <summary>使える技の名前（脳の <c>techniques</c>、docs/plans/LUAU_BRAIN_PLAN.md）。</summary>
    public IReadOnlyList<string> TechniqueNames => _techniqueNames ??= [.. Pool.Select(t => t.Name)];

    private IReadOnlyList<string>? _techniqueNames;
    private bool _hold;

    /// <summary>脳の strike(name): 次の計画をこの技にする（間合いへの歩き・踏み込み・型はこのボットのまま）。</summary>
    public bool Request(string technique)
    {
        var chosen = Pool.FirstOrDefault(t => t.Name == technique);
        if (chosen is null)
        {
            return false;
        }

        _plan = chosen;
        _plannedAt = _time;
        return true;
    }

    /// <summary>離れる向き（単位ベクトル）。<see cref="SwordDefense.Room"/> なら、背中のロープが近いほど空いている横へ向ける。</summary>
    private Vector3 AwayFrom(in FighterSense sense, Vector3 away, Vector3 face)
    {
        var move = _defense.Room ? Footing(sense, away, face, sense.ArmReach) with { Y = 0f } : away;
        return move.LengthSquared() > 1e-6f ? Vector3.Normalize(move) : away;
    }

    /// <summary>脚のバネで下がって抜いた歩の数（<see cref="SwordDefense.Hop"/>）。</summary>
    public int Hops { get; private set; }

    /// <summary>受けを置き直した歩の数（<see cref="SwordDefense.Track"/>）。</summary>
    public int Tracked { get; private set; }

    /// <summary>脳の hold(): このフレームは新しく打たない（打っている技と守りはそのまま、構えて待つ）。</summary>
    public void HoldThisFrame() => _hold = true;

    /// <summary>
    /// 脳の guess(action, on): このフレームの見込みの守りを脳が決める。true なら、読みが打ちを見つけていない間、いちばん早く着く見込みの打ち
    /// （<see cref="GuessReading.Earliest"/>）を守る（出る時間との比べは脳がした）。false なら教育で入れていても見込まない。
    /// </summary>
    public void GuessThisFrame(bool use) => _guessOverride = use;

    private bool? _guessOverride;
    private bool? _guessNow;

    /// <summary>脳の sense の guessTime・escapeTime: 今から振られたら着く時間と、その線の届く範囲の外へ歩いて出る時間（<see cref="WeaponDefense.ReadGuess"/>）。</summary>
    public GuessReading ReadGuess(in FighterSense sense) => WeaponDefense.ReadGuess(sense, WeaponDefense.Lines(sense, _defense.WatchFists, _defense.SeePoint), _defense, _walkSpeed);

    /// <summary>脳の busy: 技の型を出している間。</summary>
    public bool Busy => Striking;

    /// <summary>技の間合い [m]（脳の <c>ranges</c>）。</summary>
    public IReadOnlyDictionary<string, float> TechniqueRanges => _ranges ??= Pool.GroupBy(t => t.Name).ToDictionary(g => g.Key, g => RangeOf(g.First()), StringComparer.Ordinal);

    private Dictionary<string, float>? _ranges;

    private FighterCommand ReadCore(in FighterSense sense, float dt)
    {
        var holding = _hold;
        _hold = false;
        _guessNow = _guessOverride; // このフレームの守り（Guard）が読む。次のフレームは脳がまた決める
        _guessOverride = null;
        _time += dt;
        _armReach = sense.ArmReach;
        _lost = sense.SelfWeapon.Lost;
        var toOpponent = sense.OpponentChest - sense.Self.Origin;
        toOpponent.Y = 0f;
        var distance = toOpponent.Length();
        _distanceRate = _distance < float.MaxValue && dt > 0f ? (distance - _distance) / dt : 0f;
        _stepDt = dt;
        _distance = distance;
        _guardNow = Stance is { } stance ? stance.Apply(_guard, stance.Weight(distance), _spacing) : _guard;
        var raisedWeight = 0f;
        if (RaisedStance is { } raised && sense.OpponentBlade.Present)
        {
            // 相手の武器（柄・切っ先の高い方）が自分の胸より上へ上がっている高さ [腕の長さ]。重みは距離と高さから連続に決まる。
            var height = (MathF.Max(sense.OpponentBlade.Hilt.Y, sense.OpponentBlade.Tip.Y) - sense.Self.Origin.Y) / MathF.Max(1e-3f, sense.ArmReach);
            raisedWeight = raised.Weight(distance, height);
            _guardNow = raised.Apply(_guardNow, raisedWeight, _spacing);
        }

        NoteRaised(raisedWeight, dt);
        var face = distance > 1e-4f ? toOpponent / distance : sense.Self.Forward;
        ReadEdge(sense, face, dt);
        _lines = WeaponDefense.Lines(sense, _defense.WatchFists, _defense.SeePoint);
        WatchForm(sense, dt);
        _busySince = _reader?.Cue is null ? _busySince : _time;
        WatchOpponent(sense, distance);
        _openTarget = AutoAim ? OpenTarget(sense) : null;
        _forwardNow.Clear();
        if (AutoAim || Aim is not null)
        {
            foreach (var part in MotionAim.Targets)
            {
                _forwardNow[part] = _aimTuning.ForwardGain * MotionAim.ForwardOffset(sense, MotionAim.TargetPoint(sense, part, _aimTuning.Inset), face);
            }
        }

        _aimForward = Aim is { } aimAt ? _forwardNow[aimAt] : 0f;
        if (!sense.OpponentAlive)
        {
            _current = null;
            _cut.Cancel();
            _cutState = CutState.Off;
            return MotionImitation.ToCommand(_guardNow, sense, face, 0f, _walkSpeed, _maxTwist);
        }

        if (_current is { } running && (Overran(running, distance) || InsideTheirReach(running, sense, distance) || Delivered(running) || Blocked(running) || Outpaced(running, sense) || (_approaching && _time - _approachSince > PlanPatience)))
        {
            // 相手が近すぎて、次の打ちが物打ちで届かない: 技を捨てる。振り終えた技と同じ所（休み・下がり → 守り → 間合いの取り方 → 次の技）を通り、
            // 休みの間でも相手が近ければ（下の pressed）今の距離に合う技を選び直す。
            Abandoned++;
            _cut.Cancel();
            _cutState = CutState.Off;
            EndTechnique(running);
        }

        if (_current is { } technique)
        {
            // 技の時計は、体が目標に付いてきている間だけ進む（付いてこられない振りは、体の追いつきを待つ）。
            // 振りかぶりながら詰める間は、型の時計を詰める時間に合わせて遅らせる（踏み込みを放つまで）。
            var approaching = ApproachClock(distance, Pacing is null ? (_time - _start) * _rate : _phase);
            _phase += dt * _rate * _gate * approaching;
            _cueRate = _rate * _gate * approaching;
            _start += Pacing is null ? dt * (1f - approaching) : 0f;
            _unproductive += dt * (1f - _gate) * (1f - Math.Clamp(Progress, -1f, 1f)); // 離れていく歩は待ちを増やす: 行って戻る揺れは差し引き 0 の進み
            var t = Pacing is null ? (_time - _start) * _rate : _phase;
            // 刃の通り道: 型の足が間合いへ運んだ所（型の打ちの始めから、構えに入る時間だけ前）で、狙いと面を選んで円弧を計画する。
            if (BladeCut is { } cutStyle && _cutState == CutState.Waiting && Preference(technique) is { } preference &&
                t >= preference.Start - (cutStyle.Preparation * _rate))
            {
                var hand = sense.BladeGrip(Hand.Right) is not null ? Hand.Right : Hand.Left;
                var advance = CutPreference.Advance(technique.Motion, t, preference.Peak, sense.ArmReach);
                _cutState = BladeCutChooser.TryStart(_cut, hand, sense, preference, cutStyle, MotionAim.Targets, advance, out var chosen) ? CutState.Running : CutState.Off;
                if (_cutState == CutState.Running)
                {
                    PlannedCuts++;
                    CutTargets.Add(chosen);
                    // 詰める距離は、刃が通るまでに歩いて運ぶ（歩く速さの上限の割合で）。
                    var contact = _cut.Plan!.ContactTime;
                    _cutStep = face * MathF.Min(1f, chosen.Step / contact / _walkSpeed);
                    _cutStepUntil = _time + contact;
                }
            }

            if (_cutState == CutState.Running)
            {
                // 足・胴のひねり・頭は型の経路のまま、武器の手だけを円弧で。円弧の時計は固定（体の追いつきは待たない）。
                var step = _time < _cutStepUntil ? _cutStep : Vector3.Zero;
                var body = MotionImitation.WithKick(MotionImitation.ToCommand(Clear(technique.Motion.Sample(MathF.Min(t, technique.Motion.Duration))), sense, face, _rate, _walkSpeed, _maxTwist, step), technique.Motion, t, sense);
                if (_cut.TryRead(sense, body, dt, out var cut))
                {
                    return Lunging(cut, face, distance);
                }

                // 振り抜いて構えへ戻った（か、握りが変わって計画が切れた）: 型の残りは振らずに技を終える。
                _cutState = CutState.Off;
                t = technique.Motion.Duration;
            }

            if (t < technique.Motion.Duration)
            {
                var frame = technique.Motion.Sample(t);
                _gate = technique.Motion.Kick is null ? GateOf(sense, technique.Motion, t) : 1f;
                return Lunging(Sprung(MotionImitation.WithKick(MotionImitation.ToCommand(Clear(frame), sense, face, _rate * _gate, _walkSpeed, _maxTwist), technique.Motion, t, sense)), face, distance);
            }

            EndTechnique(technique);
        }

        // 出ばな: 振りかぶった相手の打ちより先に着く技があれば、守らずに打つ。
        if (!holding && Preempting(sense, distance) is { } first)
        {
            Preempts++;
            _counter = _counterPlanned = _retreating = false;
            _attacking = _hitAndAway is not null;
            return LungeShare(first, distance) is { } spring && !Fits(first, distance) ? LungeStrike(first, spring, sense, face, distance) : Strike(first, sense, face, distance);
        }

        // 守り: 技を出していない間だけ（打っている最中は打ち切る）。
        if (_defense.Enabled && _defense.Mode != DefenseMode.Legacy)
        {
            if (Guard(sense, face) is { } guarded)
            {
                return guarded;
            }
        }
        else if (_defense.Enabled && !Defending && Threat(sense) is { } threat)
        {
            StartDefense(sense, face, threat);
        }

        if (Defending)
        {
            return _block is { } block
                ? MotionImitation.ToCommand(block, sense, face, 0f, _walkSpeed, _maxTwist)
                : MotionImitation.ToCommand(_guardNow with { Head = new Vector3(0f, _guardNow.Head.Y - _guard.Head.Y, -0.15f) }, sense, face, 0f, _walkSpeed, _maxTwist, _evade);
        }

        if (_defense.Leave > 0f && _time - _retreatStart < _defense.Leave && _time > _defense.Leave && distance < Edge && !_counter)
        {
            return MotionImitation.ToCommand(_guardNow, sense, face, 0f, _walkSpeed, _maxTwist, -face) with { Step = AwayFrom(sense, -face, face) };
        }

        // 打たない受け手: 間合いの取り合いが無ければその場で構え、あれば遠間を保って回るだけ。
        _counter &= !Passive;
        if (_counterPlanned && _time - _plannedAt > PlanPatience)
        {
            _counterPlanned = false;
            _plan = null;
            _attacking = false;
        }
        if (holding || ((Passive || (CounterOnly && !_counter && !_counterPlanned)) && _hitAndAway is null))
        {
            return MotionImitation.ToCommand(_guardNow, sense, face, 0f, _walkSpeed, _maxTwist);
        }

        if (_counter)
        {
            // 受けた直後: 休まず、近い間合いの技で打ち返す。
            _counter = false;
            _counterPlanned = true;
            _restUntil = _time;
            _plan = _defense.CounterByArrival ? EarliestArriving(Pool, distance) : _defense.CounterByReach ? EarliestReaching(Pool, distance) : NearestByRange(Pool, distance);
            _plannedAt = _time;
            _attacking = _hitAndAway is not null;
            _retreating = false;
        }

        var outreach = _hitAndAway is null && !HoldFire && Outreaches(sense); // 構えて待つ（HoldFire）打ち手は、間合いの取り合いの型（遠間から打つ）に入らない
        Holding = outreach;
        if ((_hitAndAway ?? (outreach ? HoldingRead : _retreating ? CloseRecovery : null)) is { } h)
        {
            // 間合いの取り合いの型を持たない剣士も、自分の届く距離が相手の遠間（相手の届く距離 + 余裕）より遠ければ、その遠間に立って
            // 自分の間合いから打つ（遠い技だけで。相手が詰めてきても近間の技で迎えず下がる）。
            return HitAndAwayStep(sense, h, distance, face, outreach ? PlanPool : Pool, outreach);
        }

        var resting = _time < _restUntil;
        var closest = PlanPool.Min(RangeOf);
        var pressed = !Exact && (resting ? distance <= closest + MotionTechnique.Window : _plan is { } p && distance < RangeOf(p) - MotionTechnique.Window);
        if (!resting || pressed)
        {
            if (_plan is null || _time - _plannedAt > PlanPatience)
            {
                _plan = ChoosePlan();
                _plannedAt = _time;
            }

            var fits = Pool.Where(x => Fits(x, distance)).ToList();
            if (HoldFire)
            {
                // 技の間合いに入ったら止まる。足の流れで窓の縁を出入りして行き来しないよう、止まっている間は窓の 2.5 倍まで外れても動かない（ヒステリシス）。
                _heldStill = fits.Count > 0 || (_heldStill && Pool.Any(x => MathF.Abs(Miss(x, distance)) <= 2.5f * MotionTechnique.Window));
                if (_heldStill)
                {
                    return MotionImitation.ToCommand(_guardNow, sense, face, 0f, _walkSpeed, _maxTwist);
                }
            }

            if (!PlanInTime(pressed ? Pool : PlanPool, distance) || !MayStart(_plan))
            {
                // 隙を待つ間は、間合いの際（踏み込みで届き、相手も踏み込まないと届かない所）で構える。
                return MotionImitation.ToCommand(_guardNow, sense, face, 0f, _walkSpeed, _maxTwist, Approach(distance, Edge - _lost, face));
            }

            if (_defense.Beat > 0f)
            {
                fits.RemoveAll(x => !Beats(x, distance));
            }

            if (fits.Count > 0 && (pressed || fits.Contains(_plan)))
            {
                return Strike(fits.Contains(_plan) ? _plan : PickFrom(fits), sense, face, distance);
            }

            if (!pressed && LungeShare(_plan, distance) is { } share)
            {
                return LungeStrike(_plan, share, sense, face, distance);
            }
        }

        // 休む間は遠間（踏み込むなら間合いの際）、狙う間は技の間合い（踏み込むなら、踏み込みで届く所）まで歩く。
        var want = _lunge is { } lunge && !Exact
            ? resting ? Edge - _lost : MathF.Min(Edge, RangeOf(_plan!) + ((lunge.Reach + lunge.Approach) * _armReach))
            : resting ? StandOff - _lost : RangeOf(_plan!);
        var walk = Approach(distance, want, face);
        return MotionImitation.ToCommand(_guardNow, sense, face, 0f, _walkSpeed, _maxTwist, _defense.Room ? Footing(sense, walk, face, sense.ArmReach) : walk);
    }

    /// <summary>
    /// 技を終える（振り終えた・捨てた、どちらも同じ）: 休み（<see cref="Rest"/>）に入り、打って離れる間合いの取り方か蹴った後なら下がる（同じ下がりで剣の間合いへ）。
    /// この後は技を出していない歩と同じ判断（守り → 間合いの取り方 → 次の技）を通る。
    /// </summary>
    private void EndTechnique(MotionTechnique technique)
    {
        _current = null;
        _plan = null;
        _lungeUntil = 0f;
        _lungeFrom = 0f;
        _approaching = false;
        _restUntil = _time + Rest;
        _attacking = false;
        // 打って離れる剣士・自分の間合いを保つ剣士（相手より遠くまで届く）・蹴った後は、打ち終えたら遠間へ下がる。
        _retreating = _hitAndAway is not null || Holding || technique.Motion.Kick is not null;
        _retreatStart = _time;
    }

    /// <summary>
    /// 出している技の次の打ちが、相手が近すぎて物打ちで届かないか（<see cref="Overrun"/>）: 型の今の時刻の体の位置から次の打ちが届く距離と、
    /// 今の距離の差が <see cref="Overrun"/> を超える。刃の通り道で振っている間・蹴り・打ちの残っていない戻りは見ない。
    /// </summary>
    private bool Overran(MotionTechnique technique, float distance)
    {
        if (Overrun is not { } overrun || _currentCurve is not { } curve || _cutState == CutState.Running || technique.Motion.Kick is not null || _armReach <= 0f)
        {
            return false;
        }

        var time = Pacing is null ? (_time - _start) * _rate : _phase;
        if (curve.Next(time) is not { } next)
        {
            return false;
        }

        return _currentOffset + (next * _armReach) - distance > overrun;
    }

    /// <summary>
    /// 自分の間合いを保つ剣士（<see cref="Outreaches"/>、歩ごとに同じ比べを読み直す）の続きの打ち（技の最初の打ちを終えた後、まだ打ちが残る）が、
    /// 相手の遠間（<see cref="HoldTheirs"/>）の内から出るか。出るなら、その打ちを出さずに技を終え、遠間へ下がる歩へ戻る（連続技の途中でも、
    /// 届く距離の短い相手の届く所に留まって打ち続けない）。刃の通り道で振っている間・蹴り・最初の打ちの前（遠間から踏み込んで出す打ち）は見ない。
    /// </summary>
    private bool InsideTheirReach(MotionTechnique technique, in FighterSense sense, float distance)
    {
        if (_hitAndAway is not null || _currentCurve is not { } curve || _cutState == CutState.Running || technique.Motion.Kick is not null || curve.Strikes.Count == 0)
        {
            return false;
        }

        var time = Pacing is null ? (_time - _start) * _rate : _phase;
        if (time < curve.Strikes[0].Time || curve.Next(time) is null || !Outreaches(sense))
        {
            return false;
        }

        if (distance >= HoldTheirs)
        {
            return false;
        }

        HoldBreaks++;
        return true;
    }

    /// <summary>自分の間合いを保つ剣士が、相手の遠間の内で続きの打ちを捨てた回数（<see cref="InsideTheirReach"/>）。</summary>
    public int HoldBreaks { get; private set; }

    /// <summary>返しの打ちの間、受けで開いた体のバネの戻りを刀の手へ移す（<see cref="SwordDefense.CounterSpring"/>）。返しでなければそのまま。</summary>
    private FighterCommand Sprung(FighterCommand command) =>
        _counterStrike && _defense.CounterSpring > 0f ? command with { Right = command.Right with { Spring = _defense.CounterSpring } } : command;

    /// <summary>技 <paramref name="technique"/> を今の間合い <paramref name="distance"/> から出す。</summary>
    private FighterCommand Strike(MotionTechnique technique, in FighterSense sense, Vector3 face, float distance)
    {
        var range = RangeOf(technique);
        var lead = ArrivalFrom(technique, distance);
        // 打ちで腕を伸ばしきる（AimTuning.Extend）: 届きの表・落ちる所も伸ばした通り道から測る（間合いの表には RangeOf が同じだけ足している）。
        technique = MotionAim.Extended(technique, _aimTuning.Extend, _aimTuning.ExtendRamp) with { Name = technique.Name };
        _currentCurve = _armReach > 0f && technique.Motion.Kick is null ? MotionAim.Curve(technique, _armReach) : null;
        _currentOffset = _currentCurve is null ? 0f : range - (MotionAim.Landing(technique, _armReach).Point.Z * _armReach);
        // 狙う部位があれば、今のその位置へ両手の通り道をずらす（姿勢でなく目標の通り道を変える）。
        if (Aim is { } aimAt)
        {
            var target = sense.Self.WorldToLocal(MotionAim.TargetPoint(sense, aimAt, _aimTuning.Inset)) / sense.ArmReach;
            technique = MotionAim.Aimed(technique, target, sense.ArmReach, _aimTuning) with { Name = technique.Name };
        }

        // 教育で相手の頭の高さを追う型なら、今見えている頭の高さの差の分だけ両手の通り道を上下へずらす（FormTune.Follow）。
        if (technique.HeadFollow != 0f && sense.SelfHead != default)
        {
            technique = technique with { Motion = FormTune.Raised(technique.Motion, FormTune.FollowLift(technique.HeadFollow, sense.OpponentHead.Y, sense.SelfHead.Y, sense.ArmReach)) };
        }

        _counterStrike = _counterPlanned;
        Counters += _counterStrike ? 1 : 0;
        _counterPlanned = false;
        _current = technique;
        _start = _time;
        _phase = 0f;
        _gate = 1f;
        _lastBlade = _lastGrip = null;
        Progress = 0f;
        _unproductive = 0f;
        Used.Add(technique.Name);
        UsedAt.Add(distance);
        UsedRange.Add(range);
        UsedLunge.Add(0f);
        UsedLead.Add((_reader?.SoonestStrike() ?? float.PositiveInfinity) - lead);
        _lungeUntil = 0f;
        _lungeFrom = 0f;
        _approaching = false;
        _cut.Cancel();
        _cutState = BladeCut is not null && technique.Motion.Kick is null ? CutState.Waiting : CutState.Off;
        return Sprung(MotionImitation.ToCommand(Clear(technique.Motion.Frames[0]), sense, face, _rate, _walkSpeed, _maxTwist));
    }

    /// <summary>
    /// 相手の振りを見る: 剣先（武器が無ければ拳）が、相手の胴の動きを差し引いて守りの読みの速さ（<see cref="SwordDefense.ThreatSpeed"/>）より
    /// 速ければ振っている。振りが終わったら、そこから <see cref="HitAndAway.OpeningTime"/> 秒を隙と見る（振り抜いた剣は戻るまで受けに使えない）。
    /// </summary>
    private void WatchOpponent(in FighterSense sense, float distance)
    {
        SeeReach(sense);
        if (_hitAndAway is not { } h)
        {
            return;
        }

        var blade = sense.OpponentBlade;
        var speed = blade.Present
            ? (blade.TipVelocity - sense.OpponentVelocity).Length()
            : MathF.Max((sense.OpponentLeft.Velocity - sense.OpponentVelocity).Length(), (sense.OpponentRight.Velocity - sense.OpponentVelocity).Length());
        var swinging = speed > _defense.ThreatSpeed * sense.ArmReach;
        // 届かない遠さでの振り（試合の始めに剣が構えへ動く・握り直す）は、こちらへの攻めではなく、終わっても打ち込める隙ではない。
        // 隙の根拠にするのは、こちらに届く距離（遠間 = 相手の届く距離 + 余裕）の中での振りだけ。
        _swingReached |= swinging && distance <= SafeDistance(sense, h);
        if (_opponentSwinging && !swinging)
        {
            if (_swingReached)
            {
                _openUntil = _time + h.OpeningTime;
            }

            _swingReached = false;
        }

        _opponentSwinging = swinging;
    }

    /// <summary>
    /// 見て覚えた相手の届く距離 [m]: 相手が振っている間（<see cref="WeaponLine.SwingSpeed"/> が守りの読みの速さを超える間）に、相手の武器の線（と拳）の
    /// 握り・先が、相手の胸からこちらの向きへ水平に出た距離のいちばん大きいもの。読み（<see cref="OpponentReach"/>）は武器の長さと腕の長さからの
    /// 見積もりなので、見積もりより遠くまで届く武器・振り方（これから足す武器も）は、1 度見たらその距離を覚えて遠間に入れる。
    /// </summary>
    public float SeenReach { get; private set; }

    private bool _opponentHeld;

    /// <summary>守りの外し方に数える相手の遠間 [m]（自分の方が遠くまで届く間だけ <see cref="HoldTheirs"/>、ほかは 0）。</summary>
    private float _keepAway;

    private void SeeReach(in FighterSense sense)
    {
        // 相手が武器を手放した（落とした・捨てた・腕ごと失った）ら、その武器で見て覚えた届く距離は忘れる（拳の届きを見直す）。
        if (_opponentHeld && !sense.OpponentBlade.Present)
        {
            SeenReach = 0f;
            _seenBlade = 0f;
        }

        _opponentHeld = sense.OpponentBlade.Present;
        var toMe = sense.Self.Origin - sense.OpponentChest;
        toMe.Y = 0f;
        // 立っている相手の振りだけを覚える（倒れる時・武器を落とす時の暴れた動きで遠間を広げない）。
        if (toMe.LengthSquared() < 1e-8f || !sense.OpponentAlive)
        {
            return;
        }

        toMe = Vector3.Normalize(toMe);
        foreach (var line in _lines)
        {
            if (line.SwingSpeed >= _defense.ThreatSpeed * sense.ArmReach)
            {
                SeenReach = MathF.Max(SeenReach, MathF.Max(Vector3.Dot(line.Hilt - sense.OpponentChest, toMe), Vector3.Dot(line.Tip - sense.OpponentChest, toMe)));
            }
        }
    }

    /// <summary>
    /// 自分の届く距離 [m]: 計画の技（遠い技）のいちばん遠い間合い + 踏み込みが胸を運ぶ距離（<see cref="SwordLunge.Reach"/>。踏み込まなければ 0）。
    /// 折れて短くなった武器は <see cref="RangeOf"/> が失った長さだけ縮める。
    /// </summary>
    private float MyReach => PlanPool.Max(RangeOf) + (_lunge is { } lunge && !Exact ? lunge.Reach * _armReach : 0f);

    /// <summary>
    /// 自分の届く距離が、相手の遠間（<see cref="HoldTheirs"/>）より遠いか。武器の種類・素手かで分けず、相手の届く距離（武器の長さ、無ければ拳の届き）と
    /// 自分の届く距離の差だけで決める。剣どうしで届く距離が同じくらいなら false で、今までの立ち合い。
    /// </summary>
    private bool Outreaches(in FighterSense sense)
    {
        var h = HoldingRead;
        HoldMine = _armReach > 0f ? MyReach : 0f;
        // 相手の遠間 = 相手の体と武器から読む届く距離（踏み込みを含む）+ 余裕。見て覚えた距離（SeenReach）は使わない: 飛んだ腕の拳・手放した武器の振りが
        // 残り、届かない相手を遠く見る。相手の武器の長さは、握っている間に見たいちばん長い長さ _seenBlade も見る（構えでは見えている先が柄頭と
        // 入れ替わって短く見え、剣どうしで保つ・保たないが歩ごとに入れ替わっていた）。
        var weapon = sense.OpponentBlade.Present ? MathF.Max(_seenBlade, Vector3.Distance(sense.OpponentBlade.Hilt, sense.OpponentBlade.Tip)) : 0f;
        HoldTheirs = weapon + (sense.ArmReach * (WeaponDefense.ShoulderReach + h.Lunge)) + h.Margin;
        return _armReach > 0f && HoldMine > HoldTheirs;
    }

    /// <summary>直近の <see cref="Outreaches"/> の比べ: 自分の届く距離 [m] と、相手の遠間 [m]（調べ物用）。</summary>
    public float HoldMine { get; private set; }

    public float HoldTheirs { get; private set; }

    /// <summary>
    /// 自分の間合いを保つときの読み: 下がる・待つ・余裕は <see cref="CloseRecovery"/> のまま、相手の踏み込みの見積もりは自分の踏み込み（<see cref="SwordLunge.Reach"/>）と同じ
    /// （同じ人形の体。自分の届く距離 <see cref="MyReach"/> と同じ踏み込みで比べる。踏み込まない剣士は <see cref="HitAndAway.Lunge"/> の既定）。
    /// </summary>
    private HitAndAway HoldingRead => _lunge is { } lunge && !Exact ? CloseRecovery with { Lunge = lunge.Reach } : CloseRecovery;

    /// <summary>遠間（打たれない距離）[m]: 相手の届く距離の読みと、見て覚えた距離（<see cref="SeenReach"/> + 踏み込み）の大きい方 + 余裕。</summary>
    private float SafeDistance(in FighterSense sense, HitAndAway h) =>
        MathF.Max(OpponentReach(sense, h.Lunge), SeenReach + (h.Lunge * sense.ArmReach)) + h.Margin;

    /// <summary>
    /// 打って離れる 1 歩（<see cref="HitAndAway"/>）: 遠間で待つ → 隙・待ちきれない・出端で打ちに出る → 技の間合いで打つ → 遠間へ下がる。
    /// 自分の間合いを保つとき（<c>hold</c>、<see cref="Outreaches"/>）は、技を <c>pool</c>（遠い技）から選び、出端は相手の届く距離（遠間 − 余裕）の外にいる間だけ打つ
    /// （内へ入られたら打たずに下がる）。
    /// </summary>
    private FighterCommand HitAndAwayStep(in FighterSense sense, HitAndAway h, float distance, Vector3 face, IReadOnlyList<MotionTechnique> pool, bool hold = false)
    {
        var reach = sense.ArmReach;
        var safe = hold ? HoldTheirs : SafeDistance(sense, h);
        // 遠間まで下がれたら待つ。追われて下がりきれないまま（ロープ際など）長く続いたら、下がるのをやめて待ち直す。
        if (_retreating && (distance >= safe - 0.05634f || _time - _retreatStart > PlanPatience))
        {
            _retreating = false;
            _waitStart = _time;
            _waitPatience = -1f;
        }

        if (!_attacking)
        {
            // 出端: 相手がこちらへ歩いて詰めてきて、今の間合いで出せる技がある（下がっている最中に追ってきた相手にも）。
            var advancing = Vector3.Dot(sense.OpponentVelocity, -face) > 0.25f * _walkSpeed;
            // 間合いを保つ剣士は、詰めてくる相手を、相手が踏み込まずに届く距離（相手の届く距離、踏み込み 0）へ入る前に、今の間合いで出せるどの技でも迎える。
            var ready = (hold ? Pool : pool).Where(x => Fits(x, distance) && Beats(x, distance)).ToList();
            var outside = !hold || distance >= OpponentReach(sense, 0f);
            if (h.Debana && advancing && outside && ready.Count > 0 && !Passive)
            {
                Debanas++;
                _attacking = true;
                _retreating = false;
                return Strike(PickFrom(ready), sense, face, distance);
            }
        }

        if (!_attacking && !_retreating && !Passive)
        {
            var open = _time < _openUntil;
            if (_waitPatience < 0f)
            {
                _waitPatience = h.PatienceSpread > 0f ? h.Patience * (1f + (h.PatienceSpread * ((2f * _random.NextSingle()) - 1f))) : h.Patience;
            }

            if (open || _time - _waitStart > _waitPatience)
            {
                Openings += open ? 1 : 0;
                Pressures += open ? 0 : 1;
                _attacking = true;
                _waitPatience = -1f;
                _plan = ChoosePlan();
                _plannedAt = _time;
            }
        }

        if (_attacking && _plan is not null && PlanInTime(pool, distance) && _plan is { } plan)
        {
            var fits = pool.Where(x => Fits(x, distance) && Beats(x, distance)).ToList();
            if (fits.Count > 0 && (fits.Contains(plan) || distance < RangeOf(plan) - MotionTechnique.Window))
            {
                return Strike(fits.Contains(plan) ? plan : PickFrom(fits), sense, face, distance);
            }

            if (LungeShare(plan, distance) is { } share)
            {
                return LungeStrike(plan, share, sense, face, distance);
            }

            if (_time - _plannedAt <= PlanPatience)
            {
                // 踏み込むなら、踏み込みで届く所まで歩いて止まる（そこで足が構えに戻ってから踏み込む）。
                var target = RangeOf(plan) + (_lunge is { } lunge ? (lunge.Reach + lunge.Approach) * reach : 0f);
                var step = Approach(distance, target, face);
                return MotionImitation.ToCommand(_guardNow, sense, face, 0f, _walkSpeed, _maxTwist, Footing(sense, step, face, reach));
            }

            // 詰めきれなかった（相手も下がった）: 遠間へ戻って待ち直す。
            _attacking = false;
            _retreating = true;
            _retreatStart = _time;
        }

        // 待つ（遠間で横へ回る）・下がる。
        var lateral = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, face));
        var keep = _retreating || distance < safe - 0.0845f ? -face : distance > safe + 0.0845f ? face * 0.6f : Vector3.Zero;
        // 回る先にロープが近づいたら逆へ回る。決めたら、そのロープから離れるまで変えない（隅で毎フレーム入れ替わると動けない）。
        var ahead = BoxerBot.RopeBehind(sense.Self.Origin, -lateral * _circleSide, face, reach, sense.Arena).Behind;
        if (ahead > 0.5f && !_circleTurned)
        {
            _circleSide = -_circleSide;
            _circleTurned = true;
        }
        else if (ahead < 0.2f)
        {
            _circleTurned = false;
        }

        var circle = _retreating ? Vector3.Zero : lateral * (h.Circle * _circleSide);
        _movedAt = keep + circle == Vector3.Zero ? _movedAt : _time;
        return MotionImitation.ToCommand(_guardNow, sense, face, 0f, _walkSpeed, _maxTwist, Footing(sense, keep + circle, face, reach));
    }

    /// <summary>
    /// ロープを背負わない足の運び（拳のボットと同じ: <see cref="BoxerBot.RopeBehind"/>）: 背中側のロープが近いほど、下がる動きを空いている横への
    /// 動きに替え（逃げる側はロープを感じた時に決めて、離れるまで変えない）、ロープ際では中へ戻る向きを足す。
    /// </summary>
    private Vector3 Footing(in FighterSense sense, Vector3 move, Vector3 face, float reach)
    {
        var ring = sense.Arena;
        var lateral = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, face));
        var (behind, roomy) = BoxerBot.RopeBehind(sense.Self.Origin, face, lateral, reach, ring);
        if (behind <= 0f)
        {
            _ropeSide = 0f;
        }
        else if (_ropeSide == 0f)
        {
            _ropeSide = roomy;
        }

        var approach = Vector3.Dot(move, face);
        if (approach < 0f && behind > 0f)
        {
            var converted = -approach * behind;
            move += (face * converted) + (lateral * (_ropeSide * converted));
        }

        return move + BoxerBot.StayInside(sense.Self.Origin, reach, ring);
    }

    /// <summary>
    /// 武器を選ばない守り（<see cref="WeaponDefense"/>）の 1 歩: 相手の武器の線（と拳）を読み、当たりそうなら <see cref="SwordDefense.Mode"/> に従って
    /// 受け流す・足と頭で外す。読めている間は毎歩、構えと足を読み直す（来る線を追う）。読めなくなっても <see cref="SwordDefense.HoldTime"/> 秒は続ける。
    /// 守っていなければ null。
    /// </summary>
    /// <summary>読むだけの道具用: true なら毎歩、見込みの読み（<see cref="LastGuess"/>）と確かな読みの有無（<see cref="LastRead"/>）を残す。試合には響かない。</summary>
    public bool ProbeReads { get; set; }

    /// <summary>道具用: 直近の歩の見込みの読み（<see cref="ProbeReads"/> が true の間だけ）。</summary>
    public GuessReading LastGuess { get; private set; }

    /// <summary>道具用: 相手の武器の線のうち、届く範囲にいちばん深く入っているもの（正なら範囲の中、先読み込み）[m]。</summary>
    public float LastInside { get; private set; }

    /// <summary>道具用: 直近の歩に、確かな読み（予備動作の読みを含む）が打ちを見つけたか。</summary>
    public bool LastRead { get; private set; }

    /// <summary>この歩に読んだ計画か（守りの間、読みが途切れても <see cref="Plan"/> は前の歩の物が残る）。</summary>
    public bool PlanIsCurrent => Plan is { } p && p.Time == _time;

    /// <summary>実験用（docs/WEAPON_DEFENSE.md §36）: 相手の型と時刻を直接教える口。試合では使わない（null）。型の読みの上限を測るためだけ。</summary>
    public Func<FormCue?>? FormOracle { get; set; }

    /// <summary>今の型の時刻と進む速さ（実験の口 <see cref="FormOracle"/> の相手側）。技を出していなければ null。</summary>
    public FormCue? CueNow => _current is { } c && c.Motion.Kick is null ? new FormCue(c.Motion, Pacing is null ? (_time - _start) * _rate : _phase, _cueRate) : null;

    /// <summary>出している技の次の打ちが着くまでの時間 [s]（調べ物用）。打ちが残っていない（振り終わりの戻り）なら +∞、技を出していない・蹴りなら null。</summary>
    public float? StrikeIn
    {
        get
        {
            if (_current is null || _currentCurve is not { } curve)
            {
                return null;
            }

            var time = Pacing is null ? (_time - _start) * _rate : _phase;
            foreach (var strike in curve.Strikes)
            {
                if (strike.Time >= time)
                {
                    return (strike.Time - time) / MathF.Max(1e-3f, _rate);
                }
            }

            return float.PositiveInfinity;
        }
    }

    private float _cueRate;

    /// <summary>型の続きを読む先の長さ [s]（1 つの打ちの振りかぶりから着くまで）。</summary>
    private const float FormHorizon = 0.8f;

    private FormReader? _reader;

    /// <summary>相手の型の読み（<see cref="SwordDefense.KnowForms"/>。調べ物用）。</summary>
    public FormReader? Reader => _reader;

    /// <summary>相手の刃を 1 歩見る（技の最中も見続ける）。</summary>
    private void WatchForm(in FighterSense sense, float dt)
    {
        if (!_defense.KnowForms || sense.OpponentBlade is not { Present: true, Kind: { } kind } || !FormSwordsman.HasForms(kind))
        {
            _reader?.Reset();
            return;
        }

        if (_reader is null || _reader.Weapon != kind)
        {
            _reader = new FormReader(kind);
        }

        var line = _lines.First(l => l.Length > 1e-4f);
        var origin = FormForecast.OriginOf(sense);
        var toSelf = (sense.Self.Origin - origin) with { Y = 0f };
        if (toSelf.LengthSquared() > 1e-8f)
        {
            _reader.See(line, origin, Vector3.Normalize(toSelf), sense.OpponentArmReach > 0f ? sense.OpponentArmReach : sense.ArmReach, dt);
        }
    }

    /// <summary>来る打ちの読み: 相手の型が分かっていればその続きから、分からなければ今の動きから。</summary>
    private WeaponThreat? ReadThreat(in FighterSense sense) =>
        (FormOracle is { } oracle ? oracle() : _reader?.Cue) is { } cue && _lines.FirstOrDefault(l => l.Length > 1e-4f) is { Length: > 1e-4f } line
            ? WeaponDefense.ReadForm(sense, line, cue, _defense, FormHorizon)
            : WeaponDefense.Read(sense, _lines, _defense);

    private FighterCommand? Guard(in FighterSense sense, Vector3 face)
    {
        var lines = _lines;
        var read = ReadThreat(sense);
        if (ProbeReads)
        {
            LastRead = read is not null;
            LastGuess = WeaponDefense.ReadGuess(sense, lines, _defense, _walkSpeed);
            LastInside = WeaponDefense.ProbeInside(sense, lines, _defense);
        }

        // 見込みの守り: 脳が決めた（guess(action, on)）なら、使うときはいちばん早い見込みの打ちを守る（出る時間との比べは脳がした）。決めていなければ教育の値。
        var useGuess = _guessNow ?? _defense.Guess;
        var guessed = read is null && useGuess ? (_guessNow is true ? WeaponDefense.ReadGuess(sense, lines, _defense, _walkSpeed).Earliest : WeaponDefense.Guess(sense, lines, _defense, _walkSpeed)) : null;
        Guessing = guessed is not null;
        if ((read ?? guessed) is { } threat)
        {
            // 返しの間合いを詰める途中でも、新しい脅威が来たらその計画を取り消す。
            if (_counterPlanned)
            {
                _counterPlanned = false;
                _plan = null;
                _attacking = false;
            }
            var parry = _defense.Mode is DefenseMode.Parry or DefenseMode.ParryAndStep;
            var step = _defense.Mode is DefenseMode.Step or DefenseMode.ParryAndStep;
            var fresh = !Defending;
            // 受け流しの構えは、1 つの打ちに 1 度だけ決めて続ける（毎歩決め直すと刀の向きが揺れ、回る途中で自分を斬る）。
            // 別の打ち（別の武器・拳、来る向きが 60° 以上変わった）が来たら決め直す。
            var direction = threat.Velocity.LengthSquared() > 1e-10f ? Vector3.Normalize(threat.Velocity) : _threatDirection;
            var hiltMoved = Vector3.Distance(threat.Line.Hilt, _threatHilt) > 0.5f * sense.ArmReach;
            var turned = Vector3.Dot(direction, _threatDirection) < 0.5f;
            var newBlow = fresh || hiltMoved || turned;
            var fist = threat.Line.Length < 1e-4f;
            // 自分の方が遠くまで届く（間合いを保つ、Outreaches）間は、相手の遠間の外へ出る向きも外し方に数える。
            // 受けるか（Exposure）と実際の足の運びは同じ足の運びで読む（一つの現象に一つのモデル）。
            _keepAway = _hitAndAway is null && Outreaches(sense) ? HoldTheirs : 0f;
            var footwork = step ? WeaponDefense.BestStep(sense, lines, _defense, _walkSpeed, face, _keepAway, threat) : (Move: Vector3.Zero, Head: Vector3.Zero);
            // 足と頭だけで届く範囲の外へ出られるなら、刃を出さない（BlockWhenExposed）。打ちの途中でも毎歩読み直す: 打ち始めには外せた打ちも、
            // 相手が踏み込む・振りが伸びると外し切れなくなる。そうなった歩で刃を出す（受けない決めを打ちの終わりまで持ち越さない）。
            var exposed = !_defense.BlockWhenExposed || !step || WeaponDefense.Exposure(sense, threat, _defense.BlockMargin > 0f ? _defense with { Margin = _defense.Margin + _defense.BlockMargin } : _defense, footwork.Move, footwork.Head, _walkSpeed) > 0f;
            // 今 BlockWhenExposed を使うのは刀（Cover・Adaptive なし）だけ。盾（Cover）と組むと受けない時も左手の差し入れで _block が非 null になり、
            // Adaptive と組むと実際の足は StepShare で縮むのに Exposure は縮めない足で測る。どちらかと組む前にここを直す（docs/WEAPON_DEFENSE.md §19）。
            // 届かない（MakeParry が null）間は毎歩受けの形を探し直す（外し切れない短い間だけ）。
            var cornered = !newBlow && parry && _block is null && _defense.BlockWhenExposed && step && exposed;
            if (newBlow || cornered)
            {
                _parryThreat = threat;
                _blowTime = _time;
                // 折れて短くなった刀は、残った長さで受ける。
                var blade = MathF.Max(0.1f, _bladeLength - (_lost / MathF.Max(1e-3f, sense.ArmReach)));
                _block = parry && exposed ? MakeParry(sense, threat, blade, _guardNow.Blade, null) : null;
                if (_block is { } parried && _guardNow.LeftFacing != default)
                {
                    _block = parried with { Left = _guardNow.Left, LeftFacing = _guardNow.LeftFacing }; // 左手は盾の位置（剣の握りの後ろではない）
                }

                // 空いた手の物（盾・グローブ）を、来る線が通る所へ差し入れる。受けの構えは、右手の剣の受け（あれば）に左手の目標を足したもの。
                var covering = _defense.Cover && OffhandRadius > 0f;
                if (covering)
                {
                    var basis = _block ?? _guardNow;
                    _block = basis with { Left = WeaponDefense.Cover(sense, threat, basis.Left, basis.LeftFacing, OffhandRadius) };
                }

                var attempted = _block is not null;
                if (cornered)
                {
                    BlockChange = attempted ? "外し切れなくなった・受けた" : BlockChange;
                }
                else if (!fresh)
                {
                    var why = (hiltMoved ? "握りが動いた" : "向きが変わった") + (fist != _threatFist ? "（刃↔拳）" : fist ? "（拳）" : string.Empty);
                    BlockChange = why + "・" + (attempted ? "受け直した" : exposed ? "届かないので解いた" : "外せるので解いた");
                }

                _counter = attempted && _defense.Counter && !Passive;
                Blocks += attempted ? 1 : 0;
                if (newBlow)
                {
                    _readStart = _time;
                    _threatFist = fist;
                    _threatDirection = direction;
                    _evadedThisBlow = false;
                }
            }

            // 置き直し（Track）: 受けを決めた後も、今の読みと今の刀の位置から置き所を直す。ふさげないと読んだ歩は、前の命令を続ける。
            if (_defense.Track && !newBlow && parry && exposed && _block is { } held && !_defense.Adaptive)
            {
                var blade = MathF.Max(0.1f, _bladeLength - (_lost / MathF.Max(1e-3f, sense.ArmReach)));
                if (MakeParry(sense, threat, blade, held.Blade, null, held) is { } again)
                {
                    _parryThreat = threat;
                    _block = _guardNow.LeftFacing != default ? again with { Left = held.Left, LeftFacing = held.LeftFacing } : again;
                    Tracked++;
                }
            }

            if (_defense.Adaptive && parry && _block is not null)
            {
                // 迎える線は打ち始めに固定し、負荷の連続量だけ追う。刀の向きの符号は前の受けを基準にして揺れ返しを避ける。
                var blade = MathF.Max(0.1f, _bladeLength - (_lost / MathF.Max(1e-3f, sense.ArmReach)));
                var adapted = MakeParry(sense, _parryThreat, blade, _block?.Blade ?? _guardNow.Blade, WeaponDefense.Response(sense, threat, _defense)) ?? _block!.Value;
                if (_guardNow.LeftFacing != default)
                {
                    adapted = adapted with { Left = _guardNow.Left, LeftFacing = _guardNow.LeftFacing };
                }

                if (_defense.Cover && OffhandRadius > 0f)
                {
                    adapted = adapted with { Left = WeaponDefense.Cover(sense, threat, adapted.Left, adapted.LeftFacing, OffhandRadius) };
                }
                _block = adapted;
            }

            // 受けの接触が相手の刃を流している間は、受けを解く前に返しへ移る（SwordDefense.CounterOverlap）。
            if (_counter && _block is not null)
            {
                MaxSlide = MathF.Max(MaxSlide, WeaponDefense.SlideShare(sense, _defense));
            }

            if (_counter && _block is not null && _defense.CounterOverlap > 0f && WeaponDefense.SlideShare(sense, _defense) is var slide and > 0f &&
                WeaponDefense.CounterOpening(sense, _defense, _defense.CounterOverlap * slide))
            {
                _defendUntil = _time;
                _block = null;
                _evade = _head = Vector3.Zero;
                Overlaps++;
                BlockChange = "返しへ（流しの重なり）";
                return null;
            }

            _threatHilt = threat.Line.Hilt;
            (_evade, _head) = footwork;
            if (_block is not null && _defense.BlockStay > 0f)
            {
                _evade *= 1f - _defense.BlockStay;
                _head *= 1f - _defense.BlockStay;
            }

            if (_defense.Adaptive && parry && step)
            {
                // 残り時間が短い・届く範囲へ深く入る・負荷が大きいほど、足と頭へ寄せる。
                var share = WeaponDefense.Response(sense, threat, _defense).StepShare;
                _evade *= share;
                _head *= share;
            }
            if (!_evadedThisBlow && (_evade != Vector3.Zero || _head != Vector3.Zero))
            {
                Evasions++;
                _evadedThisBlow = true;
            }

            _counter |= _defense.CounterEvaded && _evadedThisBlow && _defense.Counter && !Passive;

            Plan = new GuardPlan(_time, _blowTime, _evade, _head, sense.Self.Rotate(_head * sense.ArmReach), exposed, _block is not null, threat, _walkSpeed);
            _defendUntil = _time + _defense.HoldTime;
        }
        else if ((_defense.Adaptive || _defense.CounterRelease) && _counter)
        {
            // ただ時間が過ぎたから返すのではなく、刃の向きと動きが体の線から外れたことを確かめる。
            if (WeaponDefense.CounterOpening(sense, _defense))
            {
                _defendUntil = _time;
                _block = null;
                _evade = _head = Vector3.Zero;
                BlockChange = "返しへ（開いた）";
            }
            else if (_defense.Adaptive && !Defending)
            {
                _counter = false;
            }
        }

        if (!Defending)
        {
            return null;
        }

        var guarded = MotionImitation.ToCommand((_block ?? _guardNow) with { Head = _guardNow.Head + _head }, sense, face, 0f, _walkSpeed, _maxTwist, _evade);
        // 相手の遠間の内で受けながら、外し方が下がる向きなら、歩いて下がらず脚のバネを放って一気に下がる（踏み込みの逆。詰めてくる拳の相手は
        // 歩く速さが同じで、歩いて下がるだけでは離れない）。バネが縮め直されるまでの弱さは体（足の運びと筋肉の仕事）から出る。
        var gap = (sense.OpponentChest - sense.Self.Origin) with { Y = 0f };
        if (_defense.Hop > 0f && PlanIsCurrent && Plan is { } plan && plan.Threat.Time <= _defense.Hop && Vector3.Dot(_evade, face) < -0.1f)
        {
            Hops++;
            return guarded with { Step = AwayFrom(sense, Vector3.Normalize(_evade), face) };
        }

        if (_defense.Room && _evade != Vector3.Zero)
        {
            guarded = guarded with { MoveWorld = Footing(sense, guarded.MoveWorld, face, sense.ArmReach) };
        }

        return _keepAway > 0f && gap.Length() < _keepAway && Vector3.Dot(_evade, face) < 0f
            ? guarded with { Step = Vector3.Normalize(_evade), MoveWorld = _defense.StepWalks ? guarded.MoveWorld : Vector3.Zero }
            : guarded;
    }

    /// <summary>
    /// 受けの目標の構え。<see cref="SwordDefense.Reach"/> なら、理想の受けを残り時間のうちに手が届く範囲へ置き直し（<see cref="WeaponDefense.ReachableParry"/>）、
    /// 遮れないなら null（受けずに、足と頭だけで外す）。今の手の位置は、握っている武器の実際の握り（<see cref="WeaponSense.Grip"/>）から。
    /// </summary>
    /// <remarks><c>held</c> は、置き直し（<see cref="SwordDefense.Track"/>）なら直前の命令: ここからの動きを惜しみ、残り時間は今の読みのまま、刀の向きは実際の刀から回す。</remarks>
    private MotionFrame? MakeParry(in FighterSense sense, in WeaponThreat threat, float blade, Vector3 currentBlade, WeaponDefense.ParryResponse? response, MotionFrame? held = null)
    {
        var from = sense.SelfWeapon.Held && sense.SelfWeapon.Grip != default ? sense.Self.WorldToLocal(sense.SelfWeapon.Grip) / sense.ArmReach : _guardNow.Right; // 握っていなければ構えの手から（前の受けの手ではない）
        if (_defense.Reach && _defense.Meet > 0f)
        {
            // 道の途中で迎える受けは理想の受けを使わないので、その重い解（1 回 約 0.5 ms）より先に返す。
            var now = sense.SelfWeapon.Held && sense.SelfWeapon.Blade != default ? Vector3.Normalize(sense.Self.InverseRotate(sense.SelfWeapon.Blade)) : currentBlade;
            return WeaponDefense.InterceptParry(sense, threat, _defense, held ?? _guardNow, from, now, blade, _spacing, RearLength ?? float.NaN);
        }

        var ideal = WeaponDefense.Parry(sense, threat, _defense, blade, _spacing, currentBlade, _guardNow.Right, RearLength ?? float.NaN, response);
        if (!_defense.Reach)
        {
            return ideal;
        }

        if (held is { } last)
        {
            var actual = sense.SelfWeapon.Held && sense.SelfWeapon.Blade != default ? Vector3.Normalize(sense.Self.InverseRotate(sense.SelfWeapon.Blade)) : currentBlade;
            return Lifted(WeaponDefense.ReachableParry(sense, threat, _defense, ideal, from, actual, last, blade, _spacing, RearLength ?? float.NaN), threat);
        }

        return Lifted(WeaponDefense.ReachableParry(sense, threat, _defense, ideal, from, currentBlade, _guardNow, blade, _spacing, RearLength ?? float.NaN, _time - _blowTime), threat);
    }

    /// <summary>
    /// 降る刃を上へ弾く（<see cref="SwordDefense.Lift"/>）: 受けの両手の目標を、来る刃の下向きの割合 × <see cref="SwordDefense.Lift"/> だけ上へずらす（刃の向きは変えない）。
    /// 手が受けの点へ着いて止まるのでなく、上へ動いたまま来る刃に当たる（当たって押し返す速さ）。
    /// </summary>
    private MotionFrame? Lifted(MotionFrame? frame, in WeaponThreat threat)
    {
        if (frame is not { } parry || _defense.Lift <= 0f || threat.Velocity.LengthSquared() < 1e-10f)
        {
            return frame;
        }

        var down = MathF.Max(0f, -Vector3.Normalize(threat.Velocity).Y);
        var shift = new Vector3(0f, _defense.Lift * down, 0f);
        return parry with { Right = parry.Right + shift, Left = parry.Left + shift };
    }

    /// <summary>
    /// 相手の剣先が、この先 <see cref="SwordDefense.Horizon"/> 秒のうちに自分の体の線（頭から腰）へ <see cref="SwordDefense.Margin"/> より
    /// 近づくと読めたら、初めてそこまで近づく所（ワールド。受けるのはそこ: 体へ届く前）と剣先の速度を返す。剣先は今の速度のまま進むとして読む。
    /// </summary>
    private (Vector3 Point, Vector3 Velocity)? Threat(in FighterSense sense)
    {
        var reach = sense.ArmReach;
        var shoulder = sense.OpponentBody.Pelvis == default ? sense.OpponentChest : (sense.OpponentBody.LeftShoulder + sense.OpponentBody.RightShoulder) * 0.5f;
        var blade = sense.OpponentBlade;
        if (blade.Present && Incoming(sense, blade.Tip, blade.TipVelocity, shoulder, _opponentReach * reach) is { } cut)
        {
            return cut;
        }

        // 相手の拳も同じに読む（拳の届く長さは腕の長さ。相手の胴の動きは差し引いて、拳を出した動きだけを見る）。
        if (_defense.WatchFists)
        {
            foreach (var fist in new[] { sense.OpponentLeft, sense.OpponentRight })
            {
                if (fist.Position != default && Incoming(sense, fist.Position, fist.Velocity - sense.OpponentVelocity, shoulder, WeaponDefense.ShoulderReach * reach) is { } punch)
                {
                    return punch;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// <paramref name="tip"/>（剣先や拳）が速度 <paramref name="velocity"/> のまま進むとして、相手の肩から <paramref name="limit"/> の内で、
    /// 自分の体の線（頭から腰）へ <see cref="SwordDefense.Margin"/> より近づく初めての所。
    /// </summary>
    private (Vector3 Point, Vector3 Velocity)? Incoming(in FighterSense sense, Vector3 tip, Vector3 velocity, Vector3 shoulder, float limit)
    {
        var reach = sense.ArmReach;
        if (velocity.Length() < _defense.ThreatSpeed * reach)
        {
            return null;
        }

        var top = sense.SelfHead == default ? sense.Self.Origin + new Vector3(0f, 0.4f * reach, 0f) : sense.SelfHead;
        var bottom = sense.Self.Origin - new Vector3(0f, 1.2f * reach, 0f);
        // 近づいてくる（体の線へ向かう）ときだけ。
        if (Vector3.Dot(velocity, ClosestOnSegment(tip, top, bottom) - tip) <= 0f)
        {
            return null;
        }

        for (var k = 0; k <= 12; k++)
        {
            var p = tip + (velocity * (_defense.Horizon * k / 12f));
            if (Vector3.Distance(p, shoulder) > limit)
            {
                break;
            }

            if (Vector3.Distance(p, ClosestOnSegment(p, top, bottom)) < _defense.Margin * reach)
            {
                return (p, velocity);
            }
        }

        return null;
    }

    private void StartDefense(in FighterSense sense, Vector3 face, (Vector3 Point, Vector3 Velocity) threat)
    {
        var reach = sense.ArmReach;
        _defendUntil = _time + _defense.HoldTime;
        if (_random.NextDouble() < _defense.BlockShare)
        {
            // 受け: 剣先の通り道（読んだ所を、少し自分の側へ寄せた所）へ、剣を剣先の動きに直角に横たえる。刃（鎬）を剣先の来る向きへ。
            var local = sense.Self.WorldToLocal(threat.Point) / reach;
            var v = sense.Self.InverseRotate(threat.Velocity);
            v = v.LengthSquared() > 1e-8f ? Vector3.Normalize(v) : -Vector3.UnitZ;
            var axis = Vector3.Cross(v, Vector3.UnitZ);
            if (axis.LengthSquared() < 1e-4f)
            {
                axis = Vector3.Cross(v, Vector3.UnitY); // 真っすぐ来る突き: 剣を横に寝かせて上から押さえる
            }

            axis = Vector3.Normalize(axis);
            axis = axis.Y < -0.2f || (MathF.Abs(axis.Y) <= 0.2f && axis.X < 0f) ? -axis : axis; // 剣先を上か左へ
            var meet = Vector3.Lerp(new Vector3(0f, -0.2f, 0.3f), local, 0.8f) + new Vector3(0f, 0f, 0.15f);
            var right = meet - (axis * (0.5f * _bladeLength));
            _block = SwordForms.Block(right, axis, -v, _spacing);
            Blocks++;
            _counter = _defense.Counter;
        }
        else
        {
            // 外し: 下がりながら、剣先が横へ進む向きの逆（剣先が通り過ぎた側）へ寄る。進む向きへ寄ると刃の通り道に残る。
            _block = null;
            var lateral = threat.Velocity - (Vector3.Dot(threat.Velocity, face) * face);
            lateral.Y = 0f;
            var side = lateral.LengthSquared() > 1e-6f ? -Vector3.Normalize(lateral) * 0.5f : Vector3.Zero;
            _evade = -face + side;
            Evasions++;
        }
    }

    private static Vector3 ClosestOnSegment(Vector3 p, Vector3 a, Vector3 b)
    {
        var ab = b - a;
        var t = ab.LengthSquared() > 1e-12f ? Math.Clamp(Vector3.Dot(p - a, ab) / ab.LengthSquared(), 0f, 1f) : 0f;
        return a + (ab * t);
    }
}
