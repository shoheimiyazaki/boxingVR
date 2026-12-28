using MiniRing.Arena;

/// <summary>動きの記録（VR・モーションキャプチャ）をなぞる。</summary>
internal partial class Program
{
    private static int VrFormsCommand(Options o)
    {
        // VR の記録から選んだ振りを刀の剣士の型にして、教科書の型の剣士と戦わせる（docs/arena/vrforms_*.md、docs/VR_MOTION.md）。
        var lab = new VrFormsLab(o.Int("seed", 1), o.Int("bouts", 8, min: 1), o.Float("seconds", 60f, min: 1f), o.List("only", []), o.Get("confirm") == "yes"); // --only kote,nuki-do: 差し替える型だけ。--confirm yes: 比べ直しの台帳へ
        var dir = o.Get("dir") ?? "docs/vrmotion";
        var rank = o.Int("rank", 1, min: 1);
        if (o.Get("char") is { } characterId)
        {
            // キャラの教育に VR の振りを重ねて、名簿の相手と比べる。--forms 型=組み込みの振りの名前,…（MiniRing/Motion/VrForms/）
            var vrForms = o.List("forms", []).Select(p => p.Split('=', 2))
                .ToDictionary(p => p[0], p => p.Length > 1 ? p[1] : throw new ArgumentException($"--forms は 型=振りの名前: '{p[0]}'"));
            var charReport = lab.RunCharacter(characterId, vrForms, o.List("vs", []), Referee(o), Console.Out);
            if (o.Get("out") is { } charOut)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(charOut))!);
                File.WriteAllText(charOut, charReport);
            }
            else
            {
                Console.Write(charReport);
            }

            return 0;
        }

        if (o.Get("video") is { } video)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(video))!);
            lab.Video(dir, rank, o.Int("seed", 1), video, o.Int("width", 1280, min: 160), o.Int("height", 720, min: 90), o.Int("fps", 30, min: 10), o.Float("slow", 1f, min: 0.25f), Console.Out);
            return 0;
        }

        var report = lab.Run(dir, rank, Console.Out);
        if (o.Get("out") is { } outPath)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath))!);
            File.WriteAllText(outPath, report);
        }
        else
        {
            Console.Write(report);
        }

        return 0;
    }

    private static int VrMotionSynthCommand(Options o)
    {
        // VR の実機なしで、記録 → なぞりの道を確かめる合成の記録（棒の突き）を書く。
        var output = o.Get("out") ?? "motions/synthetic_staff_thrust.vrmotion";
        var clip = MiniRing.Motion.VrMotionSynth.StaffThrust();
        clip.Save(output);
        Console.WriteLine($"wrote {output}: {clip.Frames.Count} frames, {clip.Duration:0.00} s, arm {clip.Header.PlayerArmReach:0.000} m");
        return 0;
    }

    private static int ImitateCommand(Options o)
    {
        if (o.Get("vrmotion") is { } vrPath)
        {
            // 記録した VR の動き（.vrmotion）を、人形がなぞる動画。武器は見出しのもの（--weapon で上書き）。
            var vrClip = MiniRing.Motion.VrMotionClip.Load(vrPath);
            var weaponName = o.Get("weapon") ?? vrClip.Header.Weapon;
            MiniRing.Weapons.WeaponKind? vrWeapon = weaponName is null ? null
                : Enum.TryParse<MiniRing.Weapons.WeaponKind>(weaponName, ignoreCase: true, out var kind) ? kind
                : throw new ArgumentException($"Unknown weapon '{weaponName}'.");
            var vrOut = o.Get("out") ?? "videos/vrmotion.mp4";
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(vrOut))!);
            var vrWear = o.Get("wear") is { } wearName // --wear shield: 左手に盾（片手剣と盾の稽古の記録）
                ? Enum.TryParse<MiniRing.Weapons.HandWear>(wearName, ignoreCase: true, out var w) ? w : throw new ArgumentException($"Unknown hand wear '{wearName}'.")
                : MiniRing.Weapons.HandWear.Glove;
            var vrVideo = new VrMotionVideo(o.Int("width", 1280, min: 160), o.Int("height", 720, min: 90), o.Int("fps", 30, min: 10), o.Float("slow", 1f, min: 0.25f), vrWear);
            var vrRate = o.Float("rate", 1f, min: 0.1f);
            var vrTitle = Path.GetFileNameWithoutExtension(vrPath);
            if (o.Get("measure") is not null)
            {
                var r = vrVideo.Run(vrClip, vrWeapon, vrRate, vrTitle, null);
                Console.WriteLine(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{vrTitle}: right hand error {r.MeanRightError:0.00} left {r.MeanLeftError:0.00} ({r.Steps} steps), self cells lost {r.SelfCellsLost}"));
                return 0;
            }

            vrVideo.Make(vrClip, vrWeapon, vrRate, vrTitle, vrOut, Console.Out);
            return 0;
        }

        // 日本刀（剣道のモーションキャプチャ）とロングソード（型のキー）の基本を、ラグドールがなぞる動画。
        var output = o.Get("out") ?? "videos/sword_basics.mp4";
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
        var rate = o.Float("rate", 1.055f, min: 0.1f); // 人形の 1.77（体の大きさの比 0.32 の 1/√）を実物大の時間 ×1.678 で割った値（挙動を保つ）。実物大の人の手本ならほぼ 1
        var shots = (o.Get("weapon") switch
        {
            "katana" => MiniRing.Bots.FormSwordsman.Forms(MiniRing.Weapons.WeaponKind.Katana).Select(f => new ImitationVideo.Shot(f.Name, MiniRing.Weapons.WeaponKind.Katana, f, rate)).ToList(),
            "longsword" => MiniRing.Bots.FormSwordsman.Forms(MiniRing.Weapons.WeaponKind.Longsword).Select(f => new ImitationVideo.Shot(f.Name, MiniRing.Weapons.WeaponKind.Longsword, f, rate)).ToList(),
            "bat" => MiniRing.Bots.FormSwordsman.Forms(MiniRing.Weapons.WeaponKind.Bat).Select(f => new ImitationVideo.Shot(f.Name, MiniRing.Weapons.WeaponKind.Bat, f, rate)).ToList(),
            "staff" => SwordBasics.StaffShots(rate), "jo" => SwordBasics.JoShots(rate), _ => SwordBasics.Shots(rate),
        }).Where(s => o.Get("only") is not { } only || (o.Get("weapon") is "katana" or "longsword" or "bat" ? s.Title == only : s.Title.Contains(only, StringComparison.Ordinal))).ToList();
        if (shots.Count == 0)
        {
            throw new ArgumentException("指定された型がありません。");
        }
        // 調べもの: 手首の強さ・固さを変えて、なぞれ方がどう変わるか（--measure なら動画を作らずに数字だけ）。
        var tuning = ImitationVideo.SwordStance with
        {
            WristMaxTorque = ImitationVideo.SwordStance.WristMaxTorque * o.Float("wrist", 1f, min: 0.01f),
            WristServoHz = o.Float("wrist-hz", ImitationVideo.SwordStance.WristServoHz, min: 1f),
        };
        var video = new ImitationVideo(o.Int("width", 1280, min: 160), o.Int("height", 720, min: 90), o.Int("fps", 30, min: 10), o.Float("slow", 1f, min: 0.25f), tuning, hitSelf: o.Get("self") != "0", anticipation: o.Float("lead", 0f, min: 0f));
        if (o.Get("measure") is not null)
        {
            var results = new ImitationVideo.Tracking[shots.Count];
            if (o.Get("measure") == "trace")
            {
                results[0] = video.Run(shots[0], null, Console.Out);
                return 0;
            }

            Parallel.For(0, shots.Count, i => results[i] = video.Run(shots[i], null));
            for (var i = 0; i < shots.Count; i++)
            {
                Console.WriteLine(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{shots[i].Title}: tip mean {results[i].MeanTipError:0.00} max {results[i].MaxTipError:0.00} hand {results[i].MeanHandError:0.00}"));
            }

            return 0;
        }

        video.Make(shots, output, Console.Out);
        return 0;
    }

    private static int MocapCommand(Options o)
    {
        if (o.Get("strikes") is not null)
        {
            // 打ちの一覧: どの時刻に、どんな打ちが、どれだけ速く。
            foreach (var file in Directory.GetFiles("data/mocap/sfu_kendo", "*.bvh"))
            {
                var clip = MiniRing.Motion.BvhClip.Load(file);
                var motion = MiniRing.Motion.MotionRetarget.FromBvh(clip, Path.GetFileName(file), 0f, clip.Duration);
                Console.WriteLine($"== {Path.GetFileName(file)}");
                foreach (var s in MiniRing.Motion.StrikeFinder.Find(motion))
                {
                    Console.WriteLine(string.Create(System.Globalization.CultureInfo.InvariantCulture,
                        $"{s.Kind,-8} {s.Start,6:0.00}-{s.End,6:0.00} peak {s.Peak,6:0.00} speed {s.PeakSpeed,5:0.0} arm/s  tip@peak ({s.TipAtPeak.X:0.00},{s.TipAtPeak.Y:0.00},{s.TipAtPeak.Z:0.00}) end ({s.TipAtEnd.X:0.00},{s.TipAtEnd.Y:0.00},{s.TipAtEnd.Z:0.00}) advance {s.Advance:0.00}"));
                }
            }

            return 0;
        }

        // モーションキャプチャ（BVH）を棒人間の動画にして、読めているか・何が入っているかを見る。
        var bvh = o.Get("bvh") ?? throw new ArgumentException("--bvh が要ります。");
        var output = o.Get("out") ?? "videos/mocap.mp4";
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
        new MocapVideo(o.Int("width", 960, min: 160), o.Int("height", 540, min: 90), o.Int("fps", 30, min: 10))
            .Make(bvh, output, o.Float("from", 0f, min: 0f), o.Float("to", 1e6f, min: 0f), o.Float("speed", 1f, min: 0.05f), Console.Out);
        return 0;
    }
}
