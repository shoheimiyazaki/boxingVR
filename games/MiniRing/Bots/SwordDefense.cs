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
/// <param name="Sweep">迎え撃つ受け（<paramref name="Meet"/>）で、刀の向きの目標を、受ける所を過ぎて押す向きへこれだけ先まで回す角 [rad]: 刀が受ける所で止まらず、
/// 振り抜く途中で来る刃に当たり、刀が持っている回る勢いで相手の刃をはじく（払い）。押す向き（<paramref name="Deflect"/>: 止める〜横へ流す）は同じ。0 は旧: 受ける所に置いて止まる。</param>
public sealed record SwordDefense(bool Enabled = true, float BlockShare = 0.6f, float Horizon = 0.4196f, float Margin = 0.45f, float ThreatSpeed = 3.575f,
    float HoldTime = 0.5035f, bool Counter = true, bool WatchFists = true, DefenseMode Mode = DefenseMode.Legacy, float Deflect = 0.5f, float Forte = 0.35f,
    float Lead = 0.1f, float StepDelay = 0.08392f, float HeadTime = 0.2518f, float Clearance = 0.6f, float Drive = 0f, float Bind = 1f, bool Flat = false, bool Cover = false,
    bool Adaptive = false, float LoadSpeed = 7.150f, float YieldAngle = 1.1f, float YieldDistance = 0.08f, float CounterClearance = 0.6f, float CounterTime = 0.2014f,
    bool Reach = false, float HandSpeed = 3.575f, float ReactDelay = 0.05035f, float TurnSpeed = 5.958f, float InterceptGap = 0.15f, float Economy = 0f, bool Arc = false, float Follow = 0f,
    bool CounterByReach = false, float CounterOverlap = 0f, float CounterSpring = 0f, ParryShape? Shape = null, bool BlockWhenExposed = false,
    bool Forecast = false, float StrikeSpeed = 12f, bool Race = false, float RaceLead = 0.05f, bool StepWalks = false, bool Guess = false, float GuessAccel = 6f, bool Early = false, float BlockMargin = 0f, float BlockStay = 0f, float Closing = 0f, bool Overhead = false, float Lift = 0f,
    float Meet = 0f, bool Track = false, bool SeePoint = false, float Out = 1f, bool KnowForms = false,
    float Contact = 0.15f, float HandsOut = 0f, int Strikes = 0, float Opening = 0f, float Hop = 0f, float Low = 0f, float Leave = 0f, bool Room = false, float Beat = 0f,
    bool CounterEvaded = false, bool CounterRelease = false, bool CounterByArrival = false, float? Preempt = null, float Sweep = 0f)
{
    /// <summary>左手に 2 本目の武器があるとき、まずそれで受けるか（二刀流。右手の武器は構えに残し、すぐ返せる）。2 本目が無ければ何も変わらない。</summary>
    public bool OffParry { get; init; } = true;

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
        WeaponStyle.InRange(Sweep, 0f, 2f, "Defense.Sweep");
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
