using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Aigis.Render;
using MiniRing.Audio;
using MiniRing.Bots;
using MiniRing.Weapons;

namespace MiniRing.Arena;

/// <summary>
/// <c>gunlab --video</c>: 銃の構え・狙い・射撃・装填を大きく写す（音つき）。1 種につき、横から（撃つ）→ スローの 1 発 → 手元（込める）→ 後ろから（また撃つ）。
/// </summary>
internal sealed class GunVideo(int width, int height, int fps)
{
    private const float Dt = 1f / 240f;

    /// <summary>台本: 撃つ弾の数の後に込め直し、続けて撃つ入力元。</summary>
    private sealed class Script(int first, int second) : IFighterControl
    {
        private float _time;

        public GunHandling Handling { get; } = new();

        public int Fired { get; set; }

        public bool Reloaded { get; private set; }

        /// <summary>撃ち終えても込め直さない。</summary>
        public bool Once { get; init; }

        public bool Reloading => Handling.Reloading != GunHandling.Stage.None;

        private bool _asked;

        public FighterCommand Read(in FighterSense sense, float dt)
        {
            _time += dt;
            if (sense.SelfFirearm is not { } gun)
            {
                return new StandGuard().Read(sense, dt);
            }

            var spent = Fired >= first && !Reloaded && !Once;
            if (_asked && !Reloading && gun.Chambered)
            {
                Reloaded = true;
            }

            _asked |= spent && Reloading;
            // 倒れかかってくる相手からは、3.2 m を保って下がる。
            var facing = (sense.OpponentChest - sense.Self.Origin) with { Y = 0f };
            var away = !Once && facing.Length() is > 0.01f and < 3.2f ? -Vector3.Normalize(facing) : Vector3.Zero;
            var fire = _time > 1.6f && !spent && Fired < first + second;
            return Handling.Drive(sense, gun, new GunIntent(_time > 0.6f ? sense.OpponentChest : null, fire, spent && (!_asked || Reloading)), away, facing, dt);
        }
    }

    private static readonly Vector4 White = new(1f, 1f, 1f, 1f);
    private static readonly Vector4 Gold = new(1f, 0.85f, 0.3f, 1f);

    public void Make(IReadOnlyList<WeaponKind> kinds, int seed, string outPath, bool wounds = false, bool recoil = false)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath))!);
        var (silent, wav) = (Path.ChangeExtension(outPath, ".silent.mp4"), Path.ChangeExtension(outPath, ".wav"));
        var audio = new float[HitSound.SampleRate * 40 * kinds.Count];
        var frames = 0;
        using (var renderer = new HeadlessRenderer((uint)width, (uint)height))
        using (var ffmpeg = Process.Start(new ProcessStartInfo("ffmpeg", $"-y -loglevel error -f rawvideo -pix_fmt rgba -s {width}x{height} -r {fps} -i - -c:v libx264 -pix_fmt yuv420p -crf 20 -preset medium \"{silent}\"")
        { RedirectStandardInput = true, UseShellExecute = false }) ?? throw new IOException("ffmpeg を起動できません。"))
        {
            foreach (var kind in kinds)
            {
                if (wounds)
                {
                    FilmWounds(kind, seed, renderer, ffmpeg.StandardInput.BaseStream, audio, ref frames);
                    continue;
                }

                if (recoil)
                {
                    FilmRecoil(kind, seed, renderer, ffmpeg.StandardInput.BaseStream, audio, ref frames);
                    continue;
                }

                Film(kind, seed, renderer, ffmpeg.StandardInput.BaseStream, audio, ref frames);
            }

            ffmpeg.StandardInput.Close();
            ffmpeg.WaitForExit();
        }

        VideoMaker.WriteWav(wav, audio, (float)frames / fps);
        using var mux = Process.Start("ffmpeg", $"-y -loglevel error -i \"{silent}\" -i \"{wav}\" -c:v copy -c:a aac -b:a 160k -shortest \"{outPath}\"");
        mux.WaitForExit();
        File.Delete(silent);
        File.Delete(wav);
        Console.WriteLine($"動画: {outPath}（{(float)frames / fps:0.0} s）");
    }

    private void Film(WeaponKind kind, int seed, HeadlessRenderer renderer, Stream sink, float[] audio, ref int frames)
    {
        var spec = FirearmSpec.For(kind);
        var first = spec.Automatic ? 12 : spec.Feed == FeedKind.Chambers ? spec.Capacity : spec.Feed == FeedKind.Tube ? 5 : Math.Clamp((int)(30f / spec.RecoilImpulse), 3, 4); // 筒の銃は、2 回つかむだけ撃つ
        var second = spec.Automatic ? 14 : Math.Min(first, spec.Pellets > 1 ? 2 : 4);
        var name = FirearmCatalog.Find(kind)!.Name;
        var script = new Script(first, second);
        using var game = new BoxingGame(seed: seed, corners: new BoxingCorners("champion", _ => new StandGuard(), _ => script, PlayerWeapon: kind, PlayerTwoHanded: true, Ring: RingLayout.Weapons, Referee: false));
        var hits = new ImpactAudio();
        var instances = new List<PrimitiveInstance>();
        var lines = new List<DebugLine>();
        var (nextFrame, slowUntil, endAt, lastShot, lastFired) = (0f, -1f, 34f, 0f, 0f);
        var pumpUntil = -1f;
        for (var step = 0; step * Dt < endAt; step++)
        {
            var t = step * Dt;
            game.Step(default, Dt);
            var at = (float)frames / fps;
            foreach (var cue in GunAudio.Gather(game))
            {
                VideoMaker.Mix(audio, cue.Synthesize(step), at, cue.Kind == GunCueKind.Shot ? 0.75f : 0.85f);
            }

            foreach (var voice in hits.Push(t, ImpactAudio.Gather(game.RecentHits, game.RecentContacts, game.RecentShatters, true, game.WeaponHits)))
            {
                VideoMaker.Mix(audio, voice.Pcm, at, 0.6f);
            }

            if (game.Shots.Count > 0)
            {
                script.Fired += game.Shots.Count;
                (lastShot, lastFired) = (t, t);
                if (script.Fired == 1)
                {
                    slowUntil = t + (spec.Feed == FeedKind.Tube ? 0.09f : 0.25f); // 初めの 1 発だけスロー（先台を引き始める前に等速へ戻す）
                    pumpUntil = spec.Feed == FeedKind.Tube ? t + 0.65f : -1f; // 続けて、先台を引いて戻すまで（音と拍子が合うように、等速で大きく写す）
                }

                if (script.Fired >= first + second)
                {
                    endAt = MathF.Min(endAt, t + 1.2f);
                }
            }

            lastShot = script.Reloaded ? lastShot : t; // 込め終わってから数える
            if (t > lastShot + 1.6f)
            {
                endAt = MathF.Min(endAt, t); // 的が足元へ倒れて撃ち切れないときは、そこで終える
            }

            if (t < nextFrame)
            {
                continue;
            }

            var pumping = t >= slowUntil && t < pumpUntil;
            var slow = t < slowUntil ? 8f : 1f;
            nextFrame += 1f / (fps * slow);
            var gun = game.FirearmSenseOf(game.Player);
            var label = script.Fired >= first && !script.Reloaded ? "装填" : t < 1.6f ? "構え・狙い" : pumping ? "先台を引いて戻す" : slow > 1f ? "射撃（8 倍スロー）" : "射撃";
            Render(game, renderer, sink, instances, lines, script.Reloading || (script.Fired >= first && !script.Reloaded && t > lastFired + 0.3f), script.Reloaded, pumping, spec.Butt is null,
                $"{name}　{label}", gun is { } g ? string.Create(CultureInfo.InvariantCulture, $"残り {g.Rounds}{(g.Chambered ? " ＋ 薬室 1" : "")}") : "銃を放した");
            frames++;
        }

        Console.WriteLine($"{name}: 撃った {script.Fired}、込め直し {(script.Reloaded ? "済み" : "未")}、{endAt:0.0} s");
    }

    /// <summary>1 発の着弾を部位ごとに大写しで撮る（<c>--wound --video</c>）: 出口の側の斜め後ろから、当たる前後だけ 8 倍スロー。</summary>
    private void FilmWounds(WeaponKind kind, int seed, HeadlessRenderer renderer, Stream sink, float[] audio, ref int frames)
    {
        var (instances, lines) = (new List<PrimitiveInstance>(), new List<DebugLine>());
        var name = FirearmCatalog.Find(kind)!.Name;
        foreach (var place in GunLab.Places)
        {
            using var game = new BoxingGame(seed: seed, corners: new BoxingCorners("champion", _ => new StandGuard(), _ => new StandGuard(), Ring: RingLayout.Weapons, Referee: false));
            var hits = new ImpactAudio();
            for (var n = 0; n < 240; n++)
            {
                game.Step(default, Dt);
            }

            var (part, way) = GunLab.ShootAt(game, kind, place);
            var focus = game.World.GetState(part.Body.BodyId).Position;
            var side = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, way));
            var (eye, next) = (focus + (way * 1.0f) + (side * 1.25f) + new Vector3(0f, 0.25f, 0f), 0f);
            for (var step = 0; step * Dt < 1.8f; step++)
            {
                var t = step * Dt;
                game.Step(default, Dt);
                var at = (float)frames / fps;
                foreach (var cue in GunAudio.Gather(game))
                {
                    VideoMaker.Mix(audio, cue.Synthesize(step), at, 0.75f);
                }

                foreach (var voice in hits.Push(t, ImpactAudio.Gather(game.RecentHits, game.RecentContacts, game.RecentShatters, true, game.WeaponHits)))
                {
                    VideoMaker.Mix(audio, voice.Pcm, at, 0.6f);
                }

                if (t < next)
                {
                    continue;
                }

                next += 1f / (fps * (t < 0.2f ? 8f : 1f));
                Shoot(game, renderer, sink, instances, lines, eye, focus, $"{name}　{place}", t < 0.2f ? "8 倍スロー" : "");
                frames++;
            }
        }
    }

    /// <summary>1 発だけ撃つ人の全身を、動かないカメラで横から撮る（<c>--recoil --video</c>）: 反動でどれだけ下がるかを、撃った時の胸の位置の柱と比べて見る。</summary>
    private void FilmRecoil(WeaponKind kind, int seed, HeadlessRenderer renderer, Stream sink, float[] audio, ref int frames)
    {
        var (instances, lines) = (new List<PrimitiveInstance>(), new List<DebugLine>());
        var script = new Script(1, 0) { Once = true };
        using var game = new BoxingGame(seed: seed, corners: new BoxingCorners("champion", _ => new StandGuard(), _ => script, PlayerWeapon: kind, PlayerTwoHanded: true, Ring: RingLayout.Weapons, Referee: false));
        var name = FirearmCatalog.Find(kind)!.Name;
        var (next, shotAt, chest0, way, eye, target) = (1.2f, float.MaxValue, Vector3.Zero, Vector3.Zero, Vector3.Zero, Vector3.Zero);
        for (var step = 0; step * Dt < MathF.Min(6f, shotAt + 1.6f); step++)
        {
            var t = step * Dt;
            game.Step(default, Dt);
            foreach (var cue in GunAudio.Gather(game))
            {
                VideoMaker.Mix(audio, cue.Synthesize(step), (float)frames / fps, 0.75f);
            }

            if (script.Fired == 0 && game.Shots.Count > 0)
            {
                (script.Fired, shotAt, chest0) = (1, t, game.Player.ChestPosition);
            }

            if (t < next)
            {
                continue;
            }

            next += 1f / fps;
            if (eye == Vector3.Zero)
            {
                way = Vector3.Normalize((game.Cpu.ChestPosition - game.Player.ChestPosition) with { Y = 0f });
                target = game.Player.ChestPosition + new Vector3(0f, -0.35f, 0f);
                eye = target + (Vector3.Cross(Vector3.UnitY, way) * 2.6f) + new Vector3(0f, 0.35f, 0f);
            }

            var back = shotAt < t ? -100f * Vector3.Dot(game.Player.ChestPosition - chest0, way) : 0f;
            Shoot(game, renderer, sink, instances, lines, eye, target, $"{name}　反動 {FirearmSpec.For(kind).RecoilImpulse:0.0} N·s", string.Create(CultureInfo.InvariantCulture, $"撃ってから {back:0} cm 後ろ"));
            frames++;
        }
    }

    private void Render(BoxingGame game, HeadlessRenderer renderer, Stream sink, List<PrimitiveInstance> instances, List<DebugLine> lines, bool hands, bool behind, bool close, bool small, string title, string status)
    {
        var chest = game.Player.ChestPosition;
        var facing = Vector3.Normalize((game.Cpu.ChestPosition - chest) with { Y = 0f } + new Vector3(1e-5f, 0f, 0f));
        var side = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, facing));
        var (eye, target) = hands
            ? small ? (chest + (facing * 0.85f) + (side * 0.6f) + new Vector3(0f, 0.18f, 0f), chest + (facing * 0.3f) - (side * 0.05f))
                : (chest + (facing * 0.95f) + (side * 1.05f) + new Vector3(0f, 0.22f, 0f), chest + (facing * 0.3f) - new Vector3(0f, 0.1f, 0f))
            : behind
                ? (chest - (facing * 1.15f) - (side * 0.75f) + new Vector3(0f, 0.4f, 0f), chest + (facing * 1.2f))
                : close ? (chest + (facing * 0.75f) + (side * 1.05f) + new Vector3(0f, 0.2f, 0f), chest + (facing * 0.42f) + new Vector3(0f, 0.05f, 0f))
                : small ? (chest + (facing * 0.85f) + (side * 1.1f) + new Vector3(0f, 0.2f, 0f), chest + (facing * 0.42f) + new Vector3(0f, 0.08f, 0f))
                : (chest + (facing * 0.75f) + (side * 1.9f) + new Vector3(0f, 0.15f, 0f), chest + (facing * 0.6f) - new Vector3(0f, 0.05f, 0f));
        Shoot(game, renderer, sink, instances, lines, eye, target, title, status);
    }

    private void Shoot(BoxingGame game, HeadlessRenderer renderer, Stream sink, List<PrimitiveInstance> instances, List<DebugLine> lines, Vector3 eye, Vector3 target, string title, string status)
    {
        BoxingRenderer.Fill(game, showTargetGhosts: false, instances, lines);
        var (vp, displayEye) = DisplaySpace.Standard.Camera(eye, target, Vector3.UnitY, 45f * MathF.PI / 180f, (float)width / height, 0.02f, 30f);
        ScreenTextDraw[] text = [new(title, new Vector2(40f, 40f), 36f, White, TextAnchor.Left), new(status, new Vector2(40f, 88f), 28f, Gold, TextAnchor.Left)];
        sink.Write(renderer.RenderPrimitiveScene(ArenaLook.Background, vp, instances, lines, text, particles: game.BuildParticles(), lighting: game.BuildLighting(),
            shadow: game.BuildShadow(), cameraPosition: displayEye, postProcess: game.BuildPostProcess(), voxels: game.BuildVoxelVolumes()));
    }
}
