# 参照元から持ってきたもの

## iTVision 3（`Cardio-Flow-Design/iTVision` → `E:\repos\iTVision3`）

自作の C#/Vulkan/OpenXR エンジンで動く VR アプリです。VR のコードは `VulkanRenderer` の partial クラスに直結しており、独立した層になっていません。そのため**ファイルはコピーせず、OpenXR の手順を移植しました**。

| iTVision 3 | 移植先 / 扱い |
|---|---|
| `VR/VulkanRenderer.Vr.cs` CreateXrInstance / GetXrSystem / CreateXrSession / CreateXrSpace / RecenterAppSpace / EnumerateViewConfig / CreateEyeSwapchains / RenderVrFrame / PollXrEvents | `games/MiniRing.Vr/XrSession.cs`。手順・順序・Stage→Local フォールバック・初回再センタリングはそのまま |
| `VR/VulkanRenderer.VrAttach.cs` の XR_KHR_vulkan_enable（v1）手順 | `XrSession.Create` と `VulkanContext.cs`。iTVision は既存デバイスへ後付けするため拡張を先回りで有効化していたが、こちらは起動時に VR 専用で作るので、**ランタイムが要求する拡張をそのまま使う** |
| `VR/VulkanRenderer.VrInput.cs` アクションセット・Touch/Index/simple のバインド・SyncActions 失敗＝フォーカス喪失・グリップのヒステリシス | `XrSession.CreateActions` / `ReadInput`、`VrPlayerControl.cs`。iTVision に無かった **A/X ボタン（キャリブレーション）と振動出力を追加** |
| 目ごとに 2 パスで描画（マルチビューなし）、要求解像度 | 同じ方式。解像度倍率は `--scale` で指定 |
| `Shared/SteamVrRuntime.cs` の「`XR_RUNTIME_JSON` でこのプロセスだけランタイムを固定」 | `XrRuntimeSelector.cs`。向きを逆にして使い、SteamVR ではなく **Meta Quest Link（→ Virtual Desktop）を優先して固定**する。マシンの設定は変えない |
| 落とし穴（`SESSION_NOTES.md` など）: 拡張の不一致、SteamVR が HMD 無しで instance 作成に失敗する、IDLE のまま止まる、フォーカス喪失、レイアウト | エラーメッセージとコメントに反映。SteamVR の同梱と PICO Connect の起動支援は**未移植** |
| GDI+ で描く VR HUD | 未移植。体力バーはワールド空間の箱で代用 |

## Dr. Tod's Very Good Clinic（Aigis / Triage、`E:\repos\ClaudeProjects\engine`、`shoheimiyazaki/aigis`）

Aigis の CLAUDE.md の規約「別のゲームを作るならリポジトリをコピーする（このリポジトリを広げない）」に従いました。

| 流用元 | 扱い |
|---|---|
| `src/Aigis.Foundation, Physics, Render, Platform, Player, Audio` | **丸ごとコピー**（engine@3aa7250）。`Directory.Build.props`（警告をエラー扱い・アナライザ）と `.editorconfig` も |
| `games/MiniRing/Body/HumanoidRagdoll`（2026-12-06 に Aigis.Physics から移動）（13 剛体・BallSocket + Swing/Twist Limit + 減衰モーター・自己衝突なし） | そのまま使用。`HalfExtents` と `MassDistribution` を 0.355 倍・0.1 倍で渡して 60cm 体格にする |
| `HumanoidRagdoll.AddLegServos`、`PhysicsWorld.AddAngularServo / AddTwistServo`（Hz・減衰比・力上限＝バネ・ダンパ） | 脚・首・肩・肘の駆動に使用 |
| `games/Game.RagdollPlayground` のマウス掴み（BallSocket スプリング） | 掴み（`Fighter.TryGrab`）の参考にした。こちらは拳と相手部位を直接、壊れる関節でつなぐ |
| Triage Writhe の「目標は静止姿勢からの相対で」 | 全サーボ目標を T ポーズ（単位回転）からの相対で与える |
| `Aigis.Player.GameHost / IGame / OrbitCamera` | デスクトップホストに使用 |
| `Aigis.Render.HeadlessRenderer` | GPU スナップショットと **VR 描画**に使用（下の変更を加えた） |
| Unity 版 Triage（`Game4`）の ActiveRagdollMotor 方式（ホバー + 直立 + 水平 P、こらえて崩れる）と BrainDamageCalc の式 | 制御方式とダメージ式を移植 |

### コピーしたエンジンへの変更（上流 Aigis には無い）

| ファイル | 変更 |
|---|---|
| `src/Aigis.Render/HeadlessRenderer.External.cs`（新規） | 外部の Vulkan デバイスで動くコンストラクタと、`RenderPrimitiveSceneToImage`（描いた結果を外部画像へ GPU コピー） |
| `src/Aigis.Render/HeadlessRenderer.cs` | 外部デバイスのときはデバイスとインスタンスを破棄しない（`_ownsDevice`） |
| `src/Aigis.Render/HeadlessRenderer.Primitives.cs` | 出力先が外部画像なら、読み戻さずにコピーして終える |
| `src/Aigis.Render/Camera.cs` | `OffCenterViewProjection(Matrix4x4 view, …)` オーバーロードを追加（トラッキング姿勢から投影を作る）。既存のオーバーロードはこれに委譲 |
| 一部の doc コメント | オーバーロード追加で曖昧になった `cref` を明示 |
| `src/Aigis.Physics/BepuCallbacks.cs`・`PhysicsWorld.cs`（2026-12-04、枝 `claude/ragdoll-walking-model-6425d0` の dffa73ab から） | `PhysicsWorld(totalFriction: true)`: 凸の接触の係数に接点の数を掛け、摩擦の上限をクーロンの法則（係数 × 垂直の力の合計）に戻す（Bepu 2.4 は接点の垂直の力積の平均）。既定は偽（既存の世界は変わらない）。MiniRing の試合の世界は BodyVersion 116 から真（`FighterTuning.TotalFriction`） |
| `src/Aigis.Foundation/Voxels/VoxelGrid.cs`・`src/Aigis.Physics/Voxels/VoxelBody.cs`（2026-12-04、体の版 117） | `VoxelMechanics.Friction`（材質の表面の摩擦係数）と `VoxelGrid.IsOriginalSurfaceAt`。`VoxelBody` が、もとの外側の面のセルの摩擦の平均を `PhysicsWorld.SetFriction` で体へ入れる（質量を数える体は `MassAndInertia`、数えない体は生成と `UpdateMass`）。言う材質を持たない体は世界の既定のまま |
| `src/Aigis.Foundation/Voxels/VoxelGrid.cs`（2026-12-22、体の版 158・材料の版 7） | `VoxelMechanics.Rupture`（引っぱられてちぎれる応力。null なら `Strength`）。エンジンは読まない（ゲームの関節の保持力だけが使う） |
| `src/Aigis.Render/Voxels/VoxelSnapshot.cs` | `VoxelSnapshot.Blend`（同じボクセルの体の 2 枚の間の置き場所を補間。色は近い方）。リプレイが貯めた場面の間を描く（docs/REPLAY.md） |
| `src/Aigis.Physics/PhysicsWorld.Joints.cs`（2026-11-17） | `SetTwistLimitRange`（動いている TwistLimit の角度の範囲を変える: 靭帯が伸び・切れた肘）、`SetTwistLimitSpring`（TwistLimit のばねの固さ: 肘の止まり）、`GetTwistAngle`（関節が測るのと同じねじれ角）。`docs/GRAPPLING.md` §6 |
| `src/Aigis.Physics/PhysicsWorld.Joints.cs`（2026-12-12、掴みの段 G） | `GetBallSocketImpulse`（球関節が前の解きで出した撃力の和）。握った手が持ち上げている重さ `Fighter.HandLoad` を測る（`docs/GRAB.md`） |

- `PhysicsWorld.SetAngularServoSettings` / `SetTwistServoSettings` に任意の `maxSpeed`（サーボの最大の速さ）を足した（2026-11-17。MiniRing が膝の制御で蹴る脚のサーボの速さの上限だけを上げるため。渡さなければ今まで通り速さの上限は変えない）。
既存の呼び出しの挙動は変わりません（既定の経路は従来どおり）。

## DotGothic16（UI の文字）

| 元 | 扱い |
|---|---|
| [DotGothic16](https://github.com/fontworks-fonts/DotGothic16)（Fontworks、16 ドットの格子の日本語フォント、JIS 第 1・2 水準）。Google Fonts の配布 `github.com/google/fonts` の `ofl/dotgothic16/DotGothic16-Regular.ttf`（2026-11-26 に取得） | `games/MiniRing/Assets/Fonts/DotGothic16-Regular.ttf` に改変せずに置き、`MiniRing.csproj` で組み込む。ライセンスは SIL Open Font License 1.1（配布の `OFL.txt` を `Assets/Fonts/DotGothic16_OFL.txt` として一緒に置く）: フォント単体を売らない・予約名で改変版を出さない範囲で、ゲームへの組み込み・再配布は自由。2026-11-26 までは美咲フォント（8×8）を使っていたが、8×8 では漢字が潰れて読みづらいので替え、美咲のファイルは消した |

使い方: `games/MiniRing/UiFont.cs` が読み、エンジンに足した `Aigis.Render.PixelFont`（TrueType の cmap・hmtx を読み、字形を 16 px（em = 16 ドット）で 1 ビットに描いて持つ）を `ScreenText.PixelFont` に置く。`ScreenTextDraw` の `Font = TextFont.Pixel` の文字は、高さを 16 px の一番近い整数倍（最小 16 px）に寄せ、1 ドットを n×n の四角で描く（ニアレスト）。DotGothic16 に無い字は OS の日本語のフォント（MS Gothic → Yu Gothic UI → Segoe UI）を同じ 16 px の格子に 1 ビットで描いて補う。メニュー（`MenuView`）・デスクトップの試合の HUD（`BoxingGame`・`DownCountHud`）・試合の準備中の文字に使い、テレビ中継（`TvHud`・Arena の動画）・リプレイの HUD・エンジンの知らせは OS のフォントのまま。

### コピーしたエンジンへの変更（2026-11-26、ドットのフォント。美咲 → DotGothic16）

| ファイル | 変更 |
|---|---|
| `src/Aigis.Render/PixelFont.cs`（新規） | ドットのフォント（TrueType の cmap 4/12・hmtx を読む・字形を 1 ビットで描いてキャッシュ・無い字は OS のフォントで同じ格子に） |
| `src/Aigis.Render/ScreenText.cs` | `ScreenTextDraw` に任意の `Font`（`TextFont.System` が既定）、`ScreenText.PixelFont`、整数倍・整数の画素に乗せるドットの描き方、`MeasurePixelWidth` の `font`・`RenderedHeight`。既定の経路（OS のフォント）は変えない |

## ILGPU（GPU の当たりの道）

| 元 | 扱い |
|---|---|
| [ILGPU](https://github.com/m4rs-mt/ILGPU) 1.5.3（NuGet `ILGPU`、2025-07-12 公開。C# のカーネルを CUDA の PTX・OpenCL・CPU で回す JIT）。ライセンスは University of Illinois/NCSA Open Source License（MIT・BSD 系: 著作権の表示と免責を残せば、改変・再配布・組み込みは自由）。依存は System.Collections.Immutable などの .NET の標準のパッケージだけ | `src/Aigis.Compute`（当たりのカーネル `src/Aigis.Physics/Voxels/Kernels` を CUDA で回す。2026-11-29〜）と `tools/gpu-probe`（測る道具）が参照する。Aigis.Physics・試合のプロジェクトは参照しない（テストは GPU との一致を見るために参照する）。PTX の掛け算・足し算に丸めの指定が無く ptxas が融合積和にまとめるので、読み込む前に `.rn` を付ける書き換えをする（`tools/gpu-probe/ExactPtx.cs`、ILGPU 本体は改変しない）。docs/plans/GPU_VOXEL_PLAN.md §6 |

## 前回の Unity 版について

最初の試作では、参照先を `Nathon-rtgo/iTVision`（旧 Unity 版）と `Game4/Triage`（Unity 版の旧プロトタイプ）と取り違えていました。このとき作った Unity プロジェクトは削除済みです。ただし、制御の考え方（バネ・ダンパでの駆動、体フレームでの写像、ダメージ式）と、その時に受けたレビューの指摘は、このバージョンに引き継いでいます。具体的には、重力補償を常に満額にする、捻りの基準を曲げ平面の法線にする、衝突直前の速度でダメージを判定する、目標速度に上限を設ける、の 4 点です。

## 消したエンジンのファイル（2026-12-26）

どのゲーム・テスト・道具からも使われていなかったので消した: `AudioMixer`・`CachingClipSource`・`ClipResolver`・`ClipSlot`・`FileClipSource`・`IClipSource`・`RecordingAudioBackend`・`EventPayload`・`RejectionCooldownTracker`・`SessionEventLog`・`Aabb`・`CatmullRomSpline`・`MarchingCubes`・`MarchingCubesTables`・`MeshVoxelizer`・`StlMeshReader`・`Language`・`Localizer`・`StringCatalog`・`Mathf`・`StageFitCamera`・`StageFitGameCamera`・`BitmapFont`・`IrradianceBaker`・`MultiViewHeadlessRenderer`・`ParticleEffects`・`ParticleSystem`・`PrimitiveTessellator`・`HumanoidRagdoll.Pose`（と `ReplayGame`・NVorbis / NLayer への依存）。要るときは git の履歴（消したコミットの親）か、元のエンジンのリポジトリから取り戻す。
