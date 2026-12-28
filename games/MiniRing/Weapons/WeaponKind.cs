namespace MiniRing.Weapons;

/// <summary>武器の種類。</summary>
public enum WeaponKind
{
    /// <summary>鉄の剣: 菱形の断面の刃（中央の鎬が厚く、両側の刃先は 1 セルの薄さ）と尖った切っ先、鍔、木の握り、柄頭。</summary>
    IronSword,

    /// <summary>木の棍棒: 握りから先へ太くなる丸い棒。刃はない。</summary>
    WoodenClub,

    /// <summary>
    /// 日本刀（両手）: 反りのある片刃の刀身（刃は −Y、峰は +Y。断面は峰が厚く刃先へ薄くなる楔）、切っ先、鍔、長い柄。
    /// 右手は鍔のすぐ下、左手は柄頭を握る。
    /// </summary>
    Katana,

    /// <summary>
    /// ロングソード（両手）: まっすぐな両刃の刀身（菱形の断面）、十字の鍔、長い握り、柄頭。右手は鍔のすぐ下、左手は柄頭の手前を握る。
    /// </summary>
    Longsword,

    /// <summary>
    /// ボクシンググローブ: 拳を包む球。表は革（コーナーの色）、中は詰め物（発泡材）、芯は拳（骨）。拳（前腕の先）に付けて打つ。
    /// 当たりは武器と同じ圧力のモデルで、詰め物が広い面でたわんで衝撃を和らげる。
    /// </summary>
    Glove,

    /// <summary>
    /// 素手の拳（<see cref="HandWear.None"/>）: 薄い皮膚の下に骨の指を握り込み、人さし指・中指の拳頭を前へ出す。
    /// 皮膚同士は強さが同じなので、打った拳の皮膚も削れる。
    /// </summary>
    Fist,

    /// <summary>
    /// メリケンサック（<see cref="HandWear.KnuckleDuster"/>）: 素手の拳の前に、拳頭の 4 つの突起を持つ鉄の棒。両端の板で掌の側の握りの棒へつながる。
    /// 硬く狭い面（突起）に力が集まるので、同じ打撃でも皮膚と肉を押し潰す。
    /// </summary>
    KnuckleDuster,

    /// <summary>
    /// カタール（<see cref="HandWear.Katar"/>）: 拳で握る H 字の鉄の枠（拳の両脇の棒と、拳の前の横木）から、拳の向きへまっすぐ伸びる菱形の断面の鉄の刃。
    /// 拳を突き出すとそのまま刺さる。
    /// </summary>
    Katar,

    /// <summary>
    /// 籠手（<see cref="HandWear.Gauntlet"/>）: 拳の前半分（拳頭と指）を覆う鉄の板、その下に詰め物、掌の側は革（コーナーの色）、手首に鉄の輪。
    /// 刃は無く、グローブより小さく硬い面で打つ。
    /// </summary>
    Gauntlet,

    /// <summary>
    /// 木の棒（六尺棒、両手）: 丸い断面がほぼ一定の太さで、両端が打つ所（どちらの端も同じ形）。両手を肩幅ほど離して中ほどを握る。
    /// 刃はない。長さは基準体格の身長ほど。
    /// </summary>
    Staff,

    /// <summary>
    /// トンファー（<see cref="HandWear.Tonfa"/>、両手に 1 本ずつ）: 拳で握る横の握り（短い柄）と、その端から直角に前腕の外側に沿って後ろへ伸びる
    /// 長い木の棒。棒の前の端は拳の少し前へ出る。素手の拳が握りを握る。材質は棍棒・棒と同じ木。
    /// </summary>
    Tonfa,

    /// <summary>
    /// 盾（<see cref="HandWear.Shield"/>、空いた手にはめる）: 拳が握る横の握り棒と、拳の前半分を覆う鉄の椀（ボス）、拳の中心の面にある丸い木の板、
    /// 板の縁を巻く鉄の輪。素手の拳が握りを握る。材質は木と鉄（今の武器と同じ値）。
    /// </summary>
    Shield,

    /// <summary>
    /// 杖（じょう、両手。合気道・杖道で使う 4 尺 2 寸 ≒ 128〜130 cm の木の丸棒）: 六尺棒（<see cref="Staff"/>）と同じ作りで、短く細い。
    /// 両端が打つ所。握りを手の中で滑らせて持ち替える（<see cref="HandCommand.Slide"/>）。
    /// </summary>
    Jo,

    /// <summary>
    /// バット（両手）: 木の棍棒（<see cref="WoodenClub"/>）と同じ形・材質の物を、両手で握って型（<see cref="MiniRing.Motion.BatForms"/>）で振る種類。
    /// 握りの端（柄頭の側）も打つ所（グリップエンド）。片手で振る棍棒（こんぼう）とは別の種類にして、こんぼうの試合・記録を変えない。
    /// </summary>
    Bat,

    /// <summary>前腕につながった、曲がった骨の手。</summary>
    SickleClaw,

    /// <summary>拾える物: 鉄パイプ（鋼の管、外径 27 mm・長さ 90 cm）。形は <see cref="PropShapes"/>（docs/GRAB.md）。</summary>
    IronPipe,

    /// <summary>拾える物: 木の椅子（高さ 85 cm）。背の柱を握り、脚の先で打つ。</summary>
    Chair,

    /// <summary>拾える物: ガラスの瓶（長さ 30 cm、中は空）。首を握る。</summary>
    Bottle,

    /// <summary>拾える物: 樫の板（長さ 1 m・幅 9 cm・厚さ 2.1 cm）。</summary>
    Plank,

    /// <summary>店の物: 木の机（天板 80 × 80 cm・高さ 75 cm、4 本脚）。天板の縁を握る（docs/plans/STAGES_PLAN.md §5.2）。</summary>
    Table,

    /// <summary>店の物: 陶器の皿（直径 24 cm）。縁を握る。</summary>
    Plate,

    /// <summary>店の物: 陶器のコップ（直径 8 cm・高さ 9 cm、口は開き、底は閉じる）。胴を握る。</summary>
    Cup,

    /// <summary>店の物: 木のトレイ（44 × 32 cm、縁 1.5 cm）。店員が両手で運ぶ。</summary>
    Tray,

    /// <summary>解体現場の備え付け: クレーンから吊った鉄球（docs/plans/STAGES_PLAN.md 段 S1c）。大きさは会場のファイル（<see cref="MiniRing.Venues.VenueSwing"/>）、形は <see cref="SiteShapes"/>。握れない。</summary>
    WreckingBall,

    /// <summary>解体現場の備え付け: コンクリート・れんがの壁（段 S1c）。大きさ・材質は会場のファイル（<see cref="MiniRing.Venues.VenueWall"/>）。握れない。壊れて落ちた破片も同じ種類。</summary>
    Wall,

    /// <summary>
    /// ライトセーバー（両手、docs/LIGHTSABER.md）: 鋼の柄（握り・刃を出す口）と、口から伸びるプラズマの刃（<see cref="PlasmaBlade"/>）。
    /// 柄の寸法・握る所・切っ先の位置は日本刀と同じ（<see cref="Weapon.HandlingOf(WeaponKind)"/>: 刀の型・握り・構えをそのまま使う）で、刃はまっすぐな円柱。
    /// 刃は押す当たりを持たず、触れたセルを熱で取り去る。刃どうしは閉じ込めの場で押し合う。質量は柄だけ（プラズマはほぼ質量が無い）。
    /// </summary>
    Lightsaber,

    /// <summary>試し斬りの的: 木の台に立てた竹 1 本（径 3 cm の中空の稈・節あり、台の上 1 m。docs/TAMESHIGIRI.md）。ローカル X の −X が台、+X が竹の先。</summary>
    BambooStalk,

    /// <summary>拳銃（docs/FIREARMS.md）: 弾倉 15 発、撃つたびに遊底が動いて次の弾が入る。架空の銃。</summary>
    Pistol,

    /// <summary>ショットガン（両手）: 1 発で 9 粒。先台を手で引いて次の弾を入れる。下の口から 1 発ずつ込める。</summary>
    Shotgun,

    /// <summary>サブマシンガン（両手）: 引き金を引いている間、撃ち続ける。弾倉 30 発。</summary>
    SubmachineGun,

    /// <summary>.45 口径の自動拳銃: 重く遅い弾、弾倉 7 発、鋼の枠と木の握り。</summary>
    Pistol45,

    /// <summary>9 mm の軍用拳銃: 鋼の枠、弾倉 15 発。</summary>
    Pistol9,

    /// <summary>回転式の拳銃: 弾倉を横へ振り出して 6 発を込める。</summary>
    Revolver,

    /// <summary>上下二連のショットガン（両手）: 銃身を折って 2 発を込める。</summary>
    OverUnder,

    /// <summary>7.62 mm のアサルトライフル（両手）: 連射、弾倉 30 発。撃ち尽くしてもボルトは後ろで止まらない。</summary>
    AssaultRifle,

    /// <summary>12.7 mm の対物ライフル（両手）: 1 発ごとに引く、弾倉 10 発。</summary>
    AntiMaterielRifle,
}
