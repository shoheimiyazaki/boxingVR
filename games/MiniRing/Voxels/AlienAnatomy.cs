using System.Numerics;
using Aigis.Foundation.Voxels;
using MiniRing.Body;

namespace MiniRing.Voxels;

/// <summary>
/// 多足の体のボクセル: 外骨格の板・継ぎ目の膜・頭・脚の先を、キャラの形の値（<see cref="Morphology"/>）から彫る。種ごとの分岐は無い（違いは値だけ）。
/// 中身（骨・臓器・脊髄）は人の部位の格子をそのまま写し、外側の 1 層だけを殻（骨の材質）と膜（皮膚の材質）にする。
/// </summary>
internal static class AlienAnatomy
{
    /// <summary>牙の材質: 人の表の後ろに足す 1 つ（番号は人の表の数。人の表に材質が増えても、その番号を取らない）。</summary>
    private static readonly byte Fang = (byte)BoxerAnatomy.Palette.Count;

    public static VoxelPalette Palette { get; } = ArmorPalette(Morphology.Default);

    /// <summary>人の材質の表に牙だけを足した表（持ち主の分からない欠片の色）。</summary>
    public static VoxelPalette DebrisPalette { get; } = new([.. Enumerable.Range(0, BoxerAnatomy.Palette.Count).Select(i => BoxerAnatomy.Palette[(byte)i]),
        BoxerAnatomy.Palette[BoxerAnatomy.Bone] with { Name = "fang" }]);

    /// <summary>この形の体の材質の表（違うのは色だけ。強さ・密度は同じ）。</summary>
    public static VoxelPalette PaletteOf(Morphology form) => ReferenceEquals(form, Morphology.Default) ? Palette : ArmorPalette(form);

    private static VoxelPalette ArmorPalette(Morphology form)
    {
        static Vector4 Opaque(Vector3 c) => new(c, 1f);
        var original = BoxerAnatomy.Palette;
        var enamel = original[BoxerAnatomy.Bone] with { Name = "fang", SurfaceColor = Opaque(Vector3.Lerp(form.Claw, Vector3.One, 0.35f)) };
        var cells = Enumerable.Range(0, original.Count).Select(i => original[(byte)i]).Append(enamel).ToArray();
        cells[BoxerAnatomy.Bone] = cells[BoxerAnatomy.Bone] with { SurfaceColor = Opaque(form.Shell), Color = Opaque(Vector3.Lerp(form.Rim, Vector3.One, 0.3f)) };
        cells[BoxerAnatomy.HandBone] = cells[BoxerAnatomy.HandBone] with { SurfaceColor = Opaque(form.Band) };
        cells[BoxerAnatomy.Skin] = cells[BoxerAnatomy.Skin] with { SurfaceColor = Opaque(form.Membrane), Color = Opaque(form.Membrane) };
        cells[BoxerAnatomy.JointSkin] = cells[BoxerAnatomy.JointSkin] with { SurfaceColor = Opaque(form.Membrane), Color = Opaque(form.Membrane) };
        cells[BoxerAnatomy.Pupil] = cells[BoxerAnatomy.Pupil] with { SurfaceColor = Opaque(form.Pupil), Color = Opaque(form.Pupil) };
        // 筋肉・心臓・肺はエイリアンの材質（削れ方は人と同じ、働きの値は TissuePhysiology）。
        cells[BoxerAnatomy.Muscle] = cells[BoxerAnatomy.Muscle] with { Name = TissuePhysiology.AlienNames.Muscle, SurfaceColor = Opaque(form.Flesh), Color = Opaque(form.Flesh) };
        cells[BoxerAnatomy.Heart] = cells[BoxerAnatomy.Heart] with { Name = TissuePhysiology.AlienNames.Heart };
        cells[BoxerAnatomy.Lung] = cells[BoxerAnatomy.Lung] with { Name = TissuePhysiology.AlienNames.Lung };
        // 筋が引く応力は、その筋を骨・関節につなぐ肉を通る（つなぎが耐えない力は出せない）。人の MuscleStress 倍で引く体の肉は、引っぱりに同じ倍だけ耐える。
        // 人の値のままだと、無傷の肘（保持力 818 N）が自分の鎌の振りの引きでちぎれた（VFC、2026-12-23）。圧縮の強さ・削れ・刃の入り方は人と同じまま。
        for (var i = 0; i < cells.Length; i++)
        {
            if (cells[i] is { Tissue: VoxelTissue.Flesh, Mechanics: { } m })
            {
                cells[i] = cells[i] with { Mechanics = m with { Rupture = (m.Rupture ?? m.Strength) * TissuePhysiology.Alien.MuscleStress } };
            }
        }

        cells[BoxerAnatomy.Eye] = cells[BoxerAnatomy.Eye] with { SurfaceColor = new Vector4(form.Eye, 0.5f) }; // W 0.5: 明るい面として描く
        return new VoxelPalette(cells);
    }

    // ── 頭

    public static VoxelGrid Head(Vector3 half, Morphology form, VoxelPalette palette)
    {
        var grid = new VoxelGrid(palette, half, 0.0045f, (_, n) => HeadCell(n, form));
        KeepLargest(grid);
        return grid;
    }

    private static byte HeadCell(Vector3 n, Morphology form)
    {
        var (x, y, z) = (MathF.Abs(n.X), n.Y, n.Z);
        var (_, roof, floor) = SkullSection(x, z, form);
        var skull = Skull(x, y, z, form); // 前の面に目
        if (skull <= 1.12f && z > -0.68f && EyeCell(x, y, z, form) is var eye and not 0 && skull > 0.62f)
        {
            return eye;
        }

        if (skull <= 1f)
        {
            var brain = new Vector3(x / 0.48f, (y - 0.08f) / 0.30f, (z + 0.20f) / 0.40f);
            return brain.LengthSquared() < 1f ? BoxerAnatomy.Brain : BoxerAnatomy.Bone;
        }

        // 盾: 頭の後ろから立ち上がる薄い板（首を覆う）。縁は扇の骨で波打つ。
        if (form.Frill > 0f)
        {
            var angle = MathF.Atan2(y - 0.02f, x);
            var reach = form.Frill * (0.90f + (0.09f * MathF.Cos(9f * angle)));
            var r = MathF.Sqrt((x * x) + ((y - 0.02f) * (y - 0.02f)));
            if (r < reach && y > -0.42f && MathF.Abs(z + 0.52f + (0.38f * r * r)) < 0.085f)
            {
                return BoxerAnatomy.Bone;
            }
        }

        // 頭頂のひれ: 後ろへ流れる。
        if (form.Crest > 0f && x < 0.075f && z is > -0.92f and < 0.35f)
        {
            var sweep = Math.Clamp((0.35f - z) / 1.0f, 0f, 1f);
            if (y > 0f && y < roof + (form.Crest * MathF.Sin(MathF.PI * MathF.Pow(sweep, 1.6f))))
            {
                return BoxerAnatomy.Bone;
            }
        }

        // 大あご: 左右の牙が前へ弧を描いて閉じる。
        if (form.Tusks > 0f && z is > 0.10f)
        {
            var along = (z - 0.10f) / (0.25f + (0.62f * form.Tusks));
            if (along <= 1f)
            {
                var cx = 0.36f + (0.20f * MathF.Sin(MathF.PI * along)) - (0.18f * along);
                var cy = floor - 0.10f - (0.42f * form.Tusks * along * along);
                var radius = 0.115f * (1f - (0.75f * along));
                if (((x - cx) * (x - cx)) + ((y - cy) * (y - cy)) < radius * radius)
                {
                    return along < 0.25f ? BoxerAnatomy.Bone : Fang;
                }
            }
        }

        // 下あごと、向かい合う歯の列。
        var jawWidth = 0.46f - (0.26f * MathF.Max(0f, z));
        if (z is > -0.35f and < 0.72f && x < jawWidth)
        {
            var chin = -0.66f + (0.20f * MathF.Max(0f, z));
            if (y > chin && y <= chin + 0.15f)
            {
                return BoxerAnatomy.Bone;
            }

            var phase = (7f * z) - MathF.Floor(7f * z);
            var tooth = 1f - (2f * MathF.Abs(phase - 0.5f));
            if (z > 0.02f && x > 0.62f * jawWidth && y > chin && y < floor + 0.06f && (tooth > 0.5f ? y > floor - (0.24f * tooth) : y < chin + 0.30f - (0.2f * tooth)))
            {
                return Fang;
            }

            // あごの関節（下あごを頭蓋につなぐ）。
            if (z < 0f && x > 0.45f * jawWidth && y > chin && y <= floor + 0.10f)
            {
                return BoxerAnatomy.Bone;
            }
        }

        var neck = (x * x) + (2.2f * (z + 0.19f) * (z + 0.19f));
        return y < -0.10f && neck < 0.18f
            ? neck < 0.10f ? BoxerAnatomy.Muscle : BoxerAnatomy.Skin
            : (byte)0;
    }

    /// <summary>頭蓋の前の面の z（目を面の上に丸く置くため）。</summary>
    private static float SkullFront(float x, float y, Morphology form)
    {
        for (var z = 0.93f; z > 0f; z -= 0.02f)
        {
            if (Skull(x, y, z, form) <= 1f)
            {
                return z;
            }
        }

        return 0f;
    }

    /// <summary>頭蓋（丸めた楔）の内外: 1 以下が内側。</summary>
    private static float Skull(float x, float y, float z, Morphology form)
    {
        var (width, roof, floor) = SkullSection(x, z, form);
        var u = x / width;
        var v = (y - (0.5f * (roof + floor))) / (0.5f * (roof - floor));
        var w = z > 0f ? z / 0.93f : z / 0.66f;
        return (u * u * MathF.Abs(u)) + (v * v * MathF.Abs(v)) + (w * w * MathF.Abs(w));
    }

    private static (float Width, float Roof, float Floor) SkullSection(float x, float z, Morphology form)
    {
        var fore = Math.Clamp((z + 0.1f) / 1f, 0f, 1f);
        return (0.70f * (1f - (form.Snout * fore * fore)), 0.50f - (0.42f * form.Snout * fore) - (0.22f * x * x), -0.30f + (0.12f * fore));
    }

    /// <summary>目の面のセルか（主眼と、その上から後ろへ並ぶ副眼）。0 なら目でない。</summary>
    private static byte EyeCell(float x, float y, float z, Morphology form)
    {
        for (var i = 0; i <= form.MinorEyes; i++)
        {
            var radius = i == 0 ? form.EyeSize : form.EyeSize * 0.46f;
            var (ex, ey) = i switch
            {
                0 => (form.EyeX, form.EyeY),
                1 => (form.EyeX - (0.62f * form.EyeSize), form.EyeY + (1.42f * form.EyeSize)),
                2 => (form.EyeX + (0.72f * form.EyeSize), form.EyeY + (1.36f * form.EyeSize)),
                _ => (form.EyeX + (1.52f * form.EyeSize), form.EyeY + (0.42f * form.EyeSize)),
            };
            var (dx, dy, dz) = ((x - ex) / radius, (y - ey) / (radius * 1.05f), (z - SkullFront(ex, ey, form)) / (radius * 1.5f));
            if ((dx * dx) + (dy * dy) + (dz * dz) < 1f)
            {
                var (px, py) = (dx / form.PupilWidth, dy / form.PupilHeight);
                return (px * px) + (py * py) < (i == 0 ? 1f : 1.3f) ? BoxerAnatomy.Pupil : BoxerAnatomy.Eye;
            }
        }

        return 0;
    }

    // ── 脚の付け根・跗節

    public static VoxelGrid LegSegment(BodyPartKind kind, Vector3 half, VoxelPalette palette)
    {
        // The distal tarsus converges to a tip. The other shells have a muscle core and broad joint ends.
        return new VoxelGrid(palette, half, 0.0045f, (_, n) =>
        {
            var radial = kind == BodyPartKind.Coxa ? new Vector2(n.Y, n.Z) : new Vector2(n.X, n.Z);
            var length = kind == BodyPartKind.Coxa ? n.X : n.Y;
            var width = kind == BodyPartKind.Toe ? 0.26f + (0.71f * (length + 1f) * 0.5f)
                : 0.70f + (0.24f * MathF.Sin((length + 1f) * MathF.PI * 0.5f));
            var r = radial.LengthSquared() / (width * width);
            if (r > 1f)
            {
                return 0;
            }

            return kind == BodyPartKind.Toe || r > 0.65f || MathF.Abs(length) > 0.82f ? BoxerAnatomy.Bone : BoxerAnatomy.Muscle;
        });
    }

    // ── 胴・胸・腕・腿・すね

    /// <summary>部位の軸に沿った座標: 体に近い端 −1 → 遠い端 +1（胴は前 → 尾、胸は上 → 下）、横、背（背の側が +）。</summary>
    private static (float Along, float Side, float Back) Axes(BodyPartKind kind, Vector3 n, bool mirrorX) => kind switch
    {
        BodyPartKind.Pelvis => (-n.Z, n.X, n.Y),
        BodyPartKind.Chest => (-n.Y, n.X, -n.Z),
        BodyPartKind.UpperArm or BodyPartKind.Forearm => (n.X * (mirrorX ? 1f : -1f), n.Y, n.Z),
        _ => (-n.Y, n.X, n.Z),
    };

    /// <summary>その点が体の外形の内側か（形の値から）。</summary>
    private static bool Inside(BodyPartKind kind, float a, float side, float back, Morphology form)
    {
        static float Super(float u, float v) => (u * u * MathF.Abs(u)) + (v * v * MathF.Abs(v)); // 角を丸めた箱（指数 3）
        var s = MathF.Abs(side);
        switch (kind)
        {
            case BodyPartKind.Pelvis:
                {
                    var waist = form.Waist * MathF.Exp(-(a + 0.62f) * (a + 0.62f) / 0.05f);
                    var tail = form.TailTaper * MathF.Max(0f, a) * MathF.Max(0f, a);
                    var width = 0.98f - form.RimSpines - waist - tail;
                    var top = 0.98f - form.DorsalFin;
                    // 丸い背: 前後の端へ下がる。平らな背は端まで同じ高さ。
                    top *= 1f - (form.Dome * 0.62f * a * a) - (0.35f * waist);
                    top *= 1f - (0.5f * tail);
                    // 両端は丸く閉じる（尾は長く、胸の側は短く）。
                    var end = a > 0f ? MathF.Max(0f, (a - 0.55f) / 0.45f) : MathF.Max(0f, (-a - 0.80f) / 0.20f);
                    var close = MathF.Max(a > 0f ? 0.30f : 0.62f, MathF.Sqrt(MathF.Max(0f, 1f - (end * end))));
                    width *= close;
                    top *= close;
                    var bottom = (0.86f - (0.20f * MathF.Max(0f, a))) * close;
                    if (Super(s / width, back >= 0f ? back / top : back / bottom) <= 1f)
                    {
                        return true;
                    }

                    // 甲羅の縁の棘: 横の縁から外・後ろへ。
                    if (form.RimSpines > 0f && MathF.Abs(back + 0.05f) < 0.17f && s <= width + (form.RimSpines * Teeth(a, form.Plates)))
                    {
                        return true;
                    }

                    // 背のひれ: 歯の間は膜がたわんで低い。
                    var ray = 0.62f + (0.38f * Teeth(a, form.FinRays));
                    var envelope = MathF.Sqrt(MathF.Max(0f, 1f - (a * a)));
                    return form.DorsalFin > 0f && s < FinHalfWidth && back > 0f && back < top + (form.DorsalFin * ray * envelope);
                }

            case BodyPartKind.Chest:
                {
                    var narrow = 1f - (form.ThoraxTaper * MathF.Exp(-(a - 0.15f) * (a - 0.15f) / 0.18f));
                    return Super(s / (0.97f * narrow), back / (0.97f * (0.5f + (0.5f * narrow)))) <= 1f;
                }

            default:
                {
                    // 腿・上腕は付け根の 1/3 が太く先が細い。すね・前腕は関節の近くが太く先へ細る。両端は関節を受けるので絞りすぎない。
                    var thick = 0.96f - (form.LimbTaper * Math.Clamp((a + 0.35f) / 1.0f, 0f, 1f)) - (0.55f * form.LimbTaper * MathF.Max(0f, -a - 0.55f));
                    thick = MathF.Max(thick, MathF.Abs(a) > 0.86f ? 0.72f : 0.5f);
                    if (Super(s / thick, back / thick) <= 1f)
                    {
                        return true;
                    }

                    return form.LimbSpines > 0f && kind is BodyPartKind.Shin or BodyPartKind.Forearm or BodyPartKind.Thigh && s < 0.26f && back > 0f && MathF.Abs(a) < 0.8f
                        && back < thick + (form.LimbSpines * Teeth(a, 5));
                }
        }
    }

    /// <summary>背のひれの厚み（箱の半分に対する割合）: 胴の格子で 2 セル（薄くするとセルの並びで消える）。</summary>
    private const float FinHalfWidth = 0.2f;

    /// <summary>後ろへ傾いた歯（0..1）: 軸に沿って <paramref name="count"/> 本。</summary>
    private static float Teeth(float along, int count)
    {
        var phase = (along + 1f) * 0.5f * count;
        phase -= MathF.Floor(phase);
        return phase * phase;
    }

    /// <summary>板の中の位置（0 = 板の前の継ぎ目、1 = 自由な縁）。横へ行くほど後ろへ流れる。</summary>
    private static float PlatePhase(BodyPartKind kind, float a, float side, Morphology form)
    {
        var count = kind switch { BodyPartKind.Pelvis => form.Plates, BodyPartKind.Chest => Math.Max(2, form.Plates / 2), _ => 3 };
        var band = (a - (0.16f * MathF.Abs(side)) + 1f) * 0.5f * count;
        return band - MathF.Floor(band);
    }

    /// <summary>人の部位の格子 <paramref name="source"/> を、形 <paramref name="form"/> の外骨格の部位へ彫り直す。</summary>
    public static VoxelGrid Sculpt(BodyPartKind kind, VoxelGrid source, Morphology form, VoxelPalette palette, bool mirrorX)
    {
        var (sx, sy, sz) = source.Dimensions;
        // 胴だけ前後に長く引き伸ばされているので（BodyPlan の 2.6 倍）、前後のセルを倍にして板の形が出る細かさにする。
        var dims = kind == BodyPartKind.Pelvis ? (X: sx, Y: sy, Z: sz * 2) : (X: sx, Y: sy, Z: sz);
        var (nx, ny, nz) = dims;
        Vector3 Norm(int x, int y, int z) => new((((x + 0.5f) / nx) * 2f) - 1f, (((y + 0.5f) / ny) * 2f) - 1f, (((z + 0.5f) / nz) * 2f) - 1f);
        var inside = new bool[nx * ny * nz];
        int At(int x, int y, int z) => x + (nx * (y + (ny * z)));
        for (var z = 0; z < nz; z++)
        {
            for (var y = 0; y < ny; y++)
            {
                for (var x = 0; x < nx; x++)
                {
                    var (a, side, back) = Axes(kind, Norm(x, y, z), mirrorX);
                    inside[At(x, y, z)] = Inside(kind, a, side, back, form);
                }
            }
        }

        bool Filled(int x, int y, int z) => x >= 0 && y >= 0 && z >= 0 && x < nx && y < ny && z < nz && inside[At(x, y, z)];
        var grid = new VoxelGrid(palette, source.HalfExtents, dims, (_, n) =>
        {
            var x = Math.Clamp((int)((n.X + 1f) * 0.5f * nx), 0, nx - 1);
            var y = Math.Clamp((int)((n.Y + 1f) * 0.5f * ny), 0, ny - 1);
            var z = Math.Clamp((int)((n.Z + 1f) * 0.5f * nz), 0, nz - 1);
            if (!inside[At(x, y, z)])
            {
                return 0;
            }

            var core = source.At(Math.Min(x * sx / nx, sx - 1), Math.Min(y * sy / ny, sy - 1), Math.Min(z * sz / nz, sz - 1));
            var (a, side, back) = Axes(kind, n, mirrorX);
            // 軸に沿った隣は見ない（部位の端の切り口は関節の面で、殻で塞がない）。
            var axis = kind == BodyPartKind.Pelvis ? 2 : kind is BodyPartKind.UpperArm or BodyPartKind.Forearm ? 0 : 1;
            var exposed = (axis != 0 && (!Filled(x - 1, y, z) || !Filled(x + 1, y, z))) || (axis != 1 && (!Filled(x, y - 1, z) || !Filled(x, y + 1, z)))
                || (axis != 2 && (!Filled(x, y, z - 1) || !Filled(x, y, z + 1)));
            if (!exposed && (axis switch { 0 => x == 0 || x == nx - 1, 1 => y == 0 || y == ny - 1, _ => !Filled(x, y, z - 1) || !Filled(x, y, z + 1) }))
            {
                return BoxerAnatomy.Skin; // 部位の端は関節の膜で閉じる（肉をむき出しにしない）
            }

            if (!exposed)
            {
                return core is 0 or BoxerAnatomy.Skin ? BoxerAnatomy.Muscle : core;
            }

            // 殻: 背と横は板。腹の側（胴・胸）と、板の継ぎ目・関節の近くは薄い膜。
            var soft = PlatePhase(kind, a, side, form) < (kind is BodyPartKind.Pelvis or BodyPartKind.Chest ? form.Seam : 0.5f * form.Seam)
                || (kind is BodyPartKind.Pelvis or BodyPartKind.Chest && back < -0.42f)
                || (kind is not (BodyPartKind.Pelvis or BodyPartKind.Chest) && MathF.Abs(a) > 0.92f);
            return soft && back < 0.98f - form.DorsalFin ? BoxerAnatomy.Skin : BoxerAnatomy.Bone;
        });
        KeepLargest(grid);
        return grid;
    }

    /// <summary>離れて残ったセルを除く（最初の歩で黙って破片になるので、作る時に落とす）。</summary>
    private static void KeepLargest(VoxelGrid grid)
    {
        if (grid.IsConnected())
        {
            return;
        }

        var parts = grid.ConnectedComponents();
        var main = parts.MaxBy(p => p.Length);
        var removed = new List<RemovedVoxel>();
        foreach (var i in parts.Where(p => !ReferenceEquals(p, main)).SelectMany(p => p))
        {
            grid.Break(i, removed);
        }
    }

    // ── 体色（描画だけ）

    /// <summary>セルごとの体色: 背は濃く腹は淡い影消し、暗い帯、板の縁の明るい擦れ、光る斑点。材質のセルは変えない。</summary>
    public static FaceCellColors Paint(BodyPartKind kind, VoxelGrid grid, Morphology form, bool mirrorX)
    {
        var colors = new Vector4[grid.CellCount];
        var materials = new byte[grid.CellCount];
        for (var i = 0; i < grid.CellCount; i++)
        {
            var m = grid.AtIndex(i);
            materials[i] = m;
            var (x, y, z) = grid.Coordinates(i);
            if (m is not (BoxerAnatomy.Bone or BoxerAnatomy.Skin) || !grid.IsOriginalSurface(x, y, z))
            {
                continue;
            }

            var n = grid.CellCenter(x, y, z) / grid.HalfExtents;
            var h = unchecked((uint)((x * 73856093) ^ (y * 19349663) ^ (z * 83492791) ^ ((int)kind * 2654435)));
            h ^= h >> 13;
            h *= 0x5bd1e995;
            h ^= h >> 15;
            var grain = 0.90f + (0.2f * ((h & 0xffff) / 65535f));
            var (a, side, back) = kind == BodyPartKind.Head ? (-n.Z, n.X, n.Y)
                : kind == BodyPartKind.Coxa ? (MathF.Abs(n.X), n.Z, n.Y)
                : Axes(kind, n, mirrorX);
            if (m == BoxerAnatomy.Skin)
            {
                var belly = kind is BodyPartKind.Pelvis or BodyPartKind.Chest && back < -0.42f;
                colors[i] = new Vector4(Clamp((belly ? Vector3.Lerp(form.Membrane, form.Belly, 0.7f) : form.Membrane) * grain), 1f);
                continue;
            }

            var phase = kind is BodyPartKind.Head or BodyPartKind.Coxa or BodyPartKind.Foot or BodyPartKind.Toe ? 0.5f : PlatePhase(kind, a, side, form);
            var shell = Vector3.Lerp(form.Belly, form.Shell, Math.Clamp(0.75f + (0.7f * back), 0f, 1f));
            if (form.Bands > 0 && kind != BodyPartKind.Head)
            {
                // 帯: 胴・胸は軸に沿った縞（背で太く、横へ細る）。手足は先へ行くほど暗い（腿・上腕は先の 1/3、すね・前腕は根元の輪を残して全部）。
                var dark = kind switch
                {
                    BodyPartKind.Pelvis or BodyPartKind.Chest => (MathF.Sin(a * MathF.PI * (kind == BodyPartKind.Pelvis ? form.Bands : 0.6f * form.Bands)) - 0.1f - (0.5f * MathF.Abs(side)) + (0.3f * back)) * 4f,
                    BodyPartKind.Thigh or BodyPartKind.UpperArm => (a - 0.30f) * 6f,
                    BodyPartKind.Shin or BodyPartKind.Forearm => MathF.Abs(a + 0.45f) < 0.13f ? 0f : 1f,
                    _ => 1f,
                };
                shell = Vector3.Lerp(shell, form.Band, form.BandStrength * Math.Clamp(dark, 0f, 1f));
            }

            if (kind == BodyPartKind.Head && form.Bands > 0)
            {
                // 頭は帯の代わりに、目の間から後ろへ流れる暗い筋（目の輪郭を読みにくくする）。
                shell = Vector3.Lerp(shell, form.Band, form.BandStrength * Math.Clamp((0.16f - MathF.Abs(MathF.Abs(side) - 0.12f - (0.25f * (a + 1f)))) * 8f, 0f, 1f));
            }

            shell = Vector3.Lerp(shell, form.Rim, phase > 0.80f ? kind is BodyPartKind.Pelvis or BodyPartKind.Chest ? 0.65f : 0.3f : 0f); // 板の自由な縁は擦れて明るい
            shell = kind == BodyPartKind.Toe ? Vector3.Lerp(form.Band, form.Claw, Math.Clamp(-n.Y, 0f, 1f)) : shell;
            var glows = form.GlowSpots > 0f && Glows(kind, a, side, back, phase, form);
            colors[i] = glows ? new Vector4(form.Glow, 0.55f) : new Vector4(Clamp(shell * grain), 1f);
        }

        return new FaceCellColors(colors, materials) { OwnBrightness = true };
    }

    /// <summary>光る斑点の並び: 胴の両脇と背の中線、手足の外側の列、頭の盾の縁。</summary>
    private static bool Glows(BodyPartKind kind, float a, float side, float back, float phase, Morphology form)
    {
        var s = MathF.Abs(side);
        return kind switch
        {
            BodyPartKind.Pelvis => phase is > 0.45f and < 0.72f && back > 0.05f && (MathF.Abs(s - 0.62f) < 0.10f || (s < 0.10f && form.GlowSpots > 0.6f)),
            BodyPartKind.Chest => phase is > 0.42f and < 0.70f && MathF.Abs(s - 0.55f) < 0.16f,
            BodyPartKind.UpperArm or BodyPartKind.Forearm or BodyPartKind.Thigh or BodyPartKind.Shin => phase is > 0.50f and < 0.66f && s < 0.24f && back > 0.3f,
            BodyPartKind.Head => a > 0.45f && MathF.Sqrt((side * side) + (back * back)) is > 0.66f and < 0.80f && MathF.Cos(9f * MathF.Atan2(back, s)) > 0.55f,
            _ => false,
        };
    }

    private static Vector3 Clamp(Vector3 c) => Vector3.Clamp(c, Vector3.Zero, Vector3.One);
}
