# ラボで作る、新しい型に足りない武器の技（ラボのセッションへの頼み文、2026-12-10）

始め方: デスクトップで、フォルダ `E:/repos/ClaudeProjects/RagdollBalanceVGV`、枝 `claude/agitated-mestorf-c12da2` から切ったワークツリーで新しいセッションを開き、下の「頼み文」を貼る。

## 背景

本体（myvrgame1、枝 `claude/lab-weapon-motions`）は、武器の型をラボの流れる型へ置き換えている。ラボの流れる型は、`BoxingTrack.Flow` の端だけで止まる 3 次エルミート・部位ごとの時間差・`Planar`/`Join` で作る。これはユーザーの指示「本体のモーションは退避してラボを優先」による。
- 刀は置き換え済み。写し方は本体の `docs/plans/LAB_WEAPON_MOTIONS_PLAN.md` の §2 と §5 にある。
- ロングソード・剣と盾・こん棒・バットは、本体のセッションが置き換えている最中。
- 置き換えると、本体の旧型にあってラボに無い技が抜ける。そこでユーザーは「足りない技はラボで新しく作り、ラボのセッションでユーザーが確かめてから本体へ写す」と決めた。

## 状況（本体へ写した物）

- **2026-12-11 済**（ラボ `lab/weapon-forms` の 4b90eaa・7fc752f、ユーザーが確かめた刀の分。本体の `LAB_WEAPON_MOTIONS_PLAN.md` §5 第 3 段、LogicVersion 85）:
  - 1. 刀の近間の技 5 つ（柄当て・押し斬り・引き胴・前蹴り・片手突き）→ `flow-tsuka-ate`・`flow-oshi-giri`・`flow-hiki-do`・`flow-mae-geri`・`flow-katate-tsuki`。片手突きは両手のまま、前蹴りの足は本体の前蹴り（DEBT「刀の流れる型の写し」(3)）。
  - 2. 逆胴・胴 → 逆胴の届き（0.63 → 1.00 m）、袈裟 → 逆袈裟 → 面・袈裟 → 逆袈裟・突き → 逆袈裟の自分を斬る道（目標の刃は体の箱の外。ドリルの袈裟 → 逆袈裟 → 面はまだ 6 セル）。
  - 6 の片刃（つないだ型・燕返し・切り返しの全部の当たりで刃が先）。
- まだ: 3 ロングソードのリヒテナウアーの型、4 バット、5 剣と盾・こん棒の残り、6 のバットの長さ・ロングソードと片手剣の自傷（刀の表の直しで目標の経路は直ったが、ドリルの自傷は残る: `docs/arena/labweapons/*_flow_v2.tsv`）・盾の押し出し。

## 頼み文

ラボの枝 `claude/agitated-mestorf-c12da2` から切ったワークツリーで、本体の旧型にあってラボに無い武器の技を新しく作ってください。作り方はラボの今のやり方です: `BoxingMoves.*.cs` で BoxingPose の部位ごとに鍵を置き、Flow・Planar・Join で組み、StrikeDrill / CutDrill で測る。先にラボの CLAUDE.md と `docs/notes/2026-12-10-*.md` を読んでください。

旧型の中身は本体の次のファイルで分かります。読むだけにして、本体には書かないでください。
- フォルダ `E:/repos/ClaudeProjects/myvrgame1/.claude/worktrees/lab-weapon-motions/games/MiniRing/Motion/` の `SwordForms*.cs`・`BatForms.cs`・`SwordShieldForms.cs`
- `games/MiniRing/Bots/FormSwordsman.cs`

作る技:
1. **刀の近い間合いの技**（最優先）
   - 柄頭打ち（tsuka-ate）・前蹴り（mae-geri）・押し斬り（oshi-giri）・引き胴（hiki-do）・片手突き（katate-tsuki）。
   - 本体の試合で、胸が付く近さでも大きく振りかぶる場面が出ています。その間合いで出せる技が要ります。
2. **刀の直し**
   - 逆胴（gyaku-do）と、胴 → 逆胴のつなぎ（do-gyaku-do）: 本体の体では物打ちが 0.63 m までしか届かず、最小の届き 0.93 m に足りません。届くように直してください。
   - 袈裟 → 逆袈裟 → 面（kesa-gyaku-kesa-men）: 自分の体を斬ります（本体のドリルで 119 セル）。
   - kesa-gyaku-kesa と tsuki-gyaku-kesa: 刃の線が自分の体の中を通ります。
   - この 3 つは、自分を斬らない経路にしてください。
3. **ロングソード**（リヒテナウアー）
   - ラボのロングソードは刀の表を倍率で回しています。それでは形が出ない旧型（zornhau・zwerchhau(-left)・unterhau・oberhau・stich・krumphau・schielhau・scheitelhau）を作ってください。
   - 特に次の技です: 横に水平に打つ zwerchhau、下から打つ unterhau、下段の突き、手首を返す krumphau と schielhau。
4. **バット**
   - ラボのバットの振りに無い旧型: scoop-left/right（すくい上げ）・poke-body/face（突き）・butt（柄尻打ち）・snap（手首の返し）・chop(-left/right)・swing-low。
5. **剣と盾・こん棒**
   - 本体の旧型と比べて、ラボに無い物があれば足してください。本体の剣と盾は tsuki・kiri-oroshi・yoko-barai です。こん棒は型でなく `ClubBot` で動いています。

6. **本体へ写して分かった直し**（本体のコミット a8855ef9。測りは本体の `docs/arena/labweapons/*_flow.tsv`）
   - **バットの長さ**: 本体のバットは 0.59 m、ラボのこん棒は 0.85 m。写した 19 型はすべて届きが 0.90 m 以下で、本体では内側の技としてしか出ない。本体のバットの長さで、鍵の表をバット用に作ってほしい。
   - **ロングソードと片手剣の自傷**: 本体のドリルで自分を斬ったセルの数。
     - ロングソード: gyaku-do 291・do-gyaku-do 79・gyaku-kesa 59・kesa-gyaku-kesa-men 37・do 23・tsuki-gyaku-kesa 18・tsubame 14・kesa 13・kesa-gyaku-kesa 11・men-do 7・men-do-tsuki 7・men-tsuki 1。
     - 片手剣（剣と盾）: gyaku-do 158・gyaku-kesa 41・kesa-gyaku-kesa-men 40・do 30・kesa-gyaku-kesa 16・kesa 11・do-gyaku-do 7・tsubame 5。
     - 武器ごとの倍率で回すと、刀では斬らなかった型も斬る。武器の長さと持ち方ごとに、自分を斬らない経路を作ってほしい。
   - **ロングソードの届き**: do・gyaku-do・do-gyaku-do が最小の届き 0.93 m に足りない。
   - **片刃（最優先の直し）**: ラボの刃は両刃と同じ形だが、本体の刀は片刃（刃は 1 セルの厚み、峰は 3 セル）。ラボの `Join` は、2 つ目の斬りの刃の向きの符号を反転させる。そのため本体のつないだ型 6 本と燕返しでは、2 つ目の当たりが峰で入る（刃の向きと切先の進む向きの内積が −1）。
     - 該当: flow-kesa-gyaku-kesa・men-do・do-gyaku-do・men-do-tsuki・kesa-gyaku-kesa-men・tsuki-gyaku-kesa・tsubame。
     - 直し方: ラボでも刀を片刃として扱い、刃の向きの符号は変えない。斬りと斬りの間で手を返して刃を返す（返す速さが足りなければ間を延ばす）。燕返しの戻りの弧には、別の `Planar` を使う。
     - テスト: どの当たりの時刻でも、刃が先に立って進むことを確かめる。
   - **盾**: 盾を突き出す打ち（シールドバッシュ）は本体へ写していない。理由は 2 つ。ラボの盾の動きが鍵ごとに止まる経路で、流れる経路でないこと。本体に、空いた手の届きを測る口が無いこと。流れる経路で作り直してほしい。

各技でやること:
- ラボの測り（握りの道のり・切先の速さ・当たり・自分を斬らないか）を `docs/notes/` に記録する。
- 寄りの動画か、コマを並べた 1 枚を撮って、自分で見る。

終わったら:
- ユーザーが確かめられるよう、技ごとの動画か、コマを並べた 1 枚を SendUserFile で送る。技の一覧と見どころを日本語で書き、ユーザーの確認を待つ。
- ユーザーが OK した技だけを枝にコミットし、最後のコミットの番号をユーザーに伝える。本体のセッションは、それを見て本体へ写す。
- ラボの master へはマージしない。本体（myvrgame1）には書かない。
