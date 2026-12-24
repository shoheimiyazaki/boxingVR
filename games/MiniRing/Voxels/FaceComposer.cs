namespace MiniRing.Voxels;

/// <summary>組み立てた顔: 任意の解像度の材質の格子。添字は x + nx * (y + ny * z)、y は上、z は顔の前、x は +X（本人の左 = 正面から見て右）。</summary>
public sealed record FaceVolume(int Nx, int Ny, int Nz, FaceMaterial[] Cells)
{
    public FaceMaterial At(int x, int y, int z) => Cells[x + (Nx * (y + (Ny * z)))];

    public int Count(FaceMaterial material) => Cells.Count(c => c == material);
}

/// <summary>
/// 顔の組み立て（見た目と接触の形。強さは変えない）: <see cref="FaceDesign"/>（実寸の設計値）から、任意の解像度のセルの格子を作る。
/// <list type="number">
/// <item>頭と首（<see cref="HeadShape"/>）を詰め、前の面の 1 セルだけの出っ張り・へこみをならす（<c>Level</c>。セルより小さい起伏は、丸めるとボコボコに見える）。</item>
/// <item>鼻を足す（頭の面からの高さとして滑らかな式で）。</item>
/// <item>髪とひげ（<see cref="HairShape"/>）、その上に耳。</item>
/// <item>目・眉・唇を前の面に塗る。左右は必ず鏡写し、目はセルの格子へそろえる。</item>
/// </list>
/// 計算は頭の箱の実寸で、解像度は引数だけ。同じ入力から同じ出力（乱数は座標のハッシュだけ）。
/// </summary>
public static class FaceComposer
{
    /// <summary>目の白目の奥行き [cm]（潰れる体積 = 見える度合いの材料を持たせる）。</summary>
    private const float EyeDepth = 1.5f;

    /// <summary>これより小さい、まわりより 1 セルだけ高い（低い）平らな所は、起伏ではなく丸めの跡としてならす [cm²]。</summary>
    private const float SmallestPlateau = 3.2f;

    /// <summary>顔 <paramref name="spec"/> を nx × ny × nz のセルで組み立てる。</summary>
    public static FaceVolume Compose(FaceSpec spec, int nx, int ny, int nz, FacePartLibrary? library = null)
    {
        ArgumentNullException.ThrowIfNull(spec);
        if (nx < 1 || ny < 1 || nz < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(nx), "格子の大きさは 1 以上にしてください。");
        }

        return new Builder(new FaceDesign(spec, library), nx, ny, nz).Build();
    }

    private sealed class Builder(FaceDesign d, int nx, int ny, int nz)
    {
        private readonly float _sx = 2f * FaceDesign.HalfWidth / nx;
        private readonly float _sy = 2f * FaceDesign.HalfHeight / ny;
        private readonly float _sz = 2f * FaceDesign.HalfDepth / nz;
        private readonly HeadShape _head = new(d);
        private readonly FaceMaterial[] _cells = new FaceMaterial[nx * ny * nz];

        /// <summary>皮膚の前の面（柱ごとのいちばん前の詰まったセル。無ければ −1）。鼻・耳・髪・ひげの前。</summary>
        private readonly int[] _front = new int[nx * ny];

        /// <summary>毛を生やす前の頭（皮膚の詰まった所）。</summary>
        private bool[] _bare = [];

        private int Index(int x, int y, int z) => x + (nx * (y + (ny * z)));

        private float X(int x) => ((x + 0.5f) * _sx) - FaceDesign.HalfWidth;

        private float Y(int y) => ((y + 0.5f) * _sy) - FaceDesign.HalfHeight;

        private float Z(int z) => ((z + 0.5f) * _sz) - FaceDesign.HalfDepth;

        public FaceVolume Build()
        {
            var skull = new float[_cells.Length]; // 頭と首の土台の面（顔の起伏の無い）からの距離: 髪・ひげの厚みを測る
            Fill((x, y, z, i) =>
            {
                skull[i] = _head.Base(X(x), Y(y), Z(z));
                _cells[i] = _head.Distance(X(x), Y(y), Z(z)) <= 0f ? FaceMaterial.Skin : FaceMaterial.Empty;
            });
            Level();
            Nose();
            Hair(skull);
            TidyHair();
            Ears();
            Features();
            return new FaceVolume(nx, ny, nz, _cells);
        }

        private void Fill(Action<int, int, int, int> cell)
        {
            for (var z = 0; z < nz; z++)
            {
                for (var y = 0; y < ny; y++)
                {
                    for (var x = 0; x < nx; x++)
                    {
                        cell(x, y, z, Index(x, y, z));
                    }
                }
            }
        }

        private int Top(int x, int y)
        {
            for (var z = nz - 1; z >= 0; z--)
            {
                if (_cells[Index(x, y, z)] != FaceMaterial.Empty)
                {
                    return z;
                }
            }

            return -1;
        }

        /// <summary>
        /// 前の面を「柱ごとの高さ」の地図として見て、まわりのすべてより高い（低い）、<see cref="SmallestPlateau"/> より小さい平らな島を、いちばん近い隣の高さへそろえる。
        /// 残る起伏は、どれも面として読める大きさだけになる。
        /// </summary>
        private void Level()
        {
            for (var y = 0; y < ny; y++)
            {
                for (var x = 0; x < nx; x++)
                {
                    _front[x + (nx * y)] = Top(x, y);
                }
            }

            var small = Math.Max(1, (int)MathF.Round(SmallestPlateau / (_sx * _sy)));
            for (var pass = 0; pass < 3; pass++)
            {
                var seen = new bool[nx * ny];
                var island = new List<int>();
                for (var start = 0; start < seen.Length; start++)
                {
                    if (seen[start] || _front[start] < 0)
                    {
                        continue;
                    }

                    island.Clear();
                    island.Add(start);
                    seen[start] = true;
                    var height = _front[start];
                    int above = int.MaxValue, below = -1;
                    var edge = false;
                    for (var k = 0; k < island.Count; k++)
                    {
                        var (cx, cy) = (island[k] % nx, island[k] / nx);
                        foreach (var (ax, ay) in new[] { (cx - 1, cy), (cx + 1, cy), (cx, cy - 1), (cx, cy + 1) })
                        {
                            var j = ax + (nx * ay);
                            if (ax < 0 || ay < 0 || ax >= nx || ay >= ny || _front[j] < 0)
                            {
                                edge = true; // 顔の縁
                            }
                            else if (_front[j] == height)
                            {
                                if (!seen[j])
                                {
                                    seen[j] = true;
                                    island.Add(j);
                                }
                            }
                            else if (_front[j] > height)
                            {
                                above = Math.Min(above, _front[j]);
                            }
                            else
                            {
                                below = Math.Max(below, _front[j]);
                            }
                        }
                    }

                    var bump = above == int.MaxValue && below >= 0;
                    var pit = below < 0 && above != int.MaxValue && !edge;
                    if (island.Count > small || (!bump && !pit))
                    {
                        continue;
                    }

                    var level = bump ? below : above;
                    foreach (var j in island)
                    {
                        for (var z = Math.Min(level, height) + 1; z <= Math.Max(level, height); z++)
                        {
                            _cells[j + (nx * ny * z)] = z <= level ? FaceMaterial.Skin : FaceMaterial.Empty;
                        }

                        _front[j] = level;
                    }
                }
            }
        }

        /// <summary>
        /// 鼻: 鼻筋（付け根から鼻先へ高くなるくさび）・鼻先・小鼻を、顔の面からの高さの滑らかな最大で作る。下の端の行に、鼻柱をはさんで 2 つの穴。
        /// </summary>
        private void Nose()
        {
            var root = d.EyeY + 0.7f;
            var tip = d.NoseBase + 0.95f - (0.5f * d.NoseTipDrop);
            float Height(float x, float y)
            {
                if (y > root + 1.2f || y < d.NoseBase - (0.35f * MathF.Max(0f, d.NoseTipDrop) * (1f - HeadShape.Smooth(MathF.Abs(x), 0.4f, 1f))))
                {
                    return 0f;
                }

                var t = Math.Clamp((root - y) / (root - tip), 0f, 1f);
                var bend = d.NoseCrook * HeadShape.Bump(t, 0.5f, 0.25f);
                var ax = MathF.Abs(x - bend);
                var spine = d.NoseRoot + (((d.NoseHeight * 0.92f) - d.NoseRoot) * MathF.Pow(t, 1.1f)) + (d.NoseHump * HeadShape.Bump(t, 0.42f, 0.2f));
                spine *= 1f - HeadShape.Smooth(y, root, root + 1.2f);
                var half = d.NoseBridge + ((d.NoseTip - d.NoseBridge) * t * t);
                var ridge = spine * (1f - HeadShape.Smooth(ax, half * 0.75f, (half * 1.25f) + 0.55f));
                var (bx, by) = (ax / (d.NoseTip * 1.25f), (y - tip) / 1.35f);
                var ball = d.NoseHeight * MathF.Sqrt(MathF.Max(0f, 1f - (bx * bx) - (by * by)));
                var (wx, wy) = ((MathF.Abs(x) - (d.NoseWing - 0.8f)) / 0.85f, (y - d.NoseBase - 0.6f) / 1.1f);
                var wing = d.NoseHeight * 0.62f * MathF.Sqrt(MathF.Max(0f, 1f - (wx * wx) - (wy * wy)));
                var skirt = d.NoseHeight * 0.62f * (MathF.Abs(x) < d.NoseWing - 0.8f && y < d.NoseBase + 1.2f ? 1f : 0f);
                return MathF.Max(MathF.Max(ridge, ball), MathF.Max(wing, skirt));
            }

            var bottom = new int[nx];
            Array.Fill(bottom, -1);
            for (var y = 0; y < ny; y++)
            {
                for (var x = 0; x < nx; x++)
                {
                    var surface = _front[x + (nx * y)];
                    var cells = surface < 0 ? 0 : (int)MathF.Round(Height(X(x), Y(y)) / _sz);
                    for (var z = surface + 1; z <= Math.Min(nz - 1, surface + cells); z++)
                    {
                        _cells[Index(x, y, z)] = FaceMaterial.Skin;
                    }

                    if (cells > 0 && bottom[x] < 0)
                    {
                        bottom[x] = y;
                    }
                }
            }

            // 鼻の穴: 下の端の行の前の面。真ん中（鼻柱）は必ず皮膚。
            for (var x = 0; x < nx; x++)
            {
                var ax = MathF.Abs(X(x));
                if (bottom[x] >= 0 && ax > 0.45f && MathF.Abs(ax - (d.NoseWing * 0.5f)) <= MathF.Max(0.5f * _sx, 0.38f))
                {
                    var z = Top(x, bottom[x]);
                    _cells[Index(x, bottom[x], z)] = FaceMaterial.Nostril;
                }
            }
        }

        /// <summary>耳: 頭の横の面から外へ出る、だ円の板。後ろの縁ほど外へ開き、真ん中のくぼみは影の色。</summary>
        private void Ears()
        {
            const float middle = -2.6f; // 耳の前後の中心（あごの角の上）
            for (var z = 0; z < nz; z++)
            {
                for (var y = 0; y < ny; y++)
                {
                    var (ez, ey) = ((Z(z) - middle) / d.EarDepth, (Y(y) - d.EarY) / d.EarHeight);
                    // 上が広く、耳たぶへ細る卵形。耳たぶ・とがりは下・上の端の形。
                    var narrow = 1f - (0.32f * HeadShape.Smooth(-ey, 0f, 1f) * (1f - d.EarLobe)) - (0.45f * d.EarPoint * HeadShape.Smooth(ey, 0.1f, 1f));
                    var lean = ez + (0.25f * ey); // 上が後ろへ傾く
                    var r = MathF.Sqrt((lean * lean / (narrow * narrow)) + (ey * ey));
                    if (r > 1f)
                    {
                        continue;
                    }

                    var open = d.EarOut * (0.55f + (0.45f * HeadShape.Smooth(-lean, -0.6f, 0.7f)));
                    var cup = r < 0.55f && lean > -0.45f; // くぼみ
                    var height = open * (cup ? 0.45f + (0.55f * d.EarSwell) : 1f);
                    foreach (var side in new[] { 1, -1 })
                    {
                        var edge = side > 0 ? nx - 1 : 0;
                        while (edge >= 0 && edge < nx && !_bare[Index(edge, y, z)])
                        {
                            if (r < 0.95f && _cells[Index(edge, y, z)] != FaceMaterial.Empty)
                            {
                                _cells[Index(edge, y, z)] = FaceMaterial.Empty; // 耳の上に被さる毛は、耳の後ろへ流す
                            }

                            edge -= side;
                        }

                        if (edge < 0 || edge >= nx)
                        {
                            continue;
                        }

                        var cells = Math.Max(1, (int)MathF.Round(height / _sx));
                        for (var k = 1; k <= cells && edge + (k * side) >= 0 && edge + (k * side) < nx; k++)
                        {
                            _cells[Index(edge + (k * side), y, z)] = cup && k == cells && d.EarSwell < 0.5f ? FaceMaterial.Shadow : FaceMaterial.Skin;
                        }
                    }
                }
            }
        }

        /// <summary>頭から離れて浮いたセル（とげを取った跡の毛の先）を消す: 頭の中心から面でつながるセルだけを残す。</summary>
        private void DropLoose()
        {
            var held = new bool[_cells.Length];
            var queue = new Queue<int>();
            void Visit(int i)
            {
                if (!held[i] && _cells[i] != FaceMaterial.Empty)
                {
                    held[i] = true;
                    queue.Enqueue(i);
                }
            }

            Visit(Index(nx / 2, ny / 2, nz / 2));
            while (queue.TryDequeue(out var i))
            {
                var (x, y, z) = (i % nx, i / nx % ny, i / (nx * ny));
                if (x > 0)
                {
                    Visit(i - 1);
                }

                if (x < nx - 1)
                {
                    Visit(i + 1);
                }

                if (y > 0)
                {
                    Visit(i - nx);
                }

                if (y < ny - 1)
                {
                    Visit(i + nx);
                }

                if (z > 0)
                {
                    Visit(i - (nx * ny));
                }

                if (z < nz - 1)
                {
                    Visit(i + (nx * ny));
                }
            }

            for (var i = 0; i < _cells.Length; i++)
            {
                _cells[i] = held[i] ? _cells[i] : FaceMaterial.Empty;
            }
        }

        /// <summary>
        /// 毛の 1 セルだけのとげを取る（縮れの揺らぎが丸めで残した跡）: まわりの毛に 1 面しか付いていない殻のセルと、額の生え際から 1 列だけ下へ垂れた毛。
        /// </summary>
        private void TidyHair()
        {
            bool Shell(int x, int y, int z) => x >= 0 && y >= 0 && z >= 0 && x < nx && y < ny && z < nz && IsHair(_cells[Index(x, y, z)]) && !_bare[Index(x, y, z)];
            var spurs = new List<int>();
            Fill((x, y, z, i) =>
            {
                if (Shell(x, y, z) && (Shell(x + 1, y, z) ? 1 : 0) + (Shell(x - 1, y, z) ? 1 : 0) + (Shell(x, y + 1, z) ? 1 : 0) + (Shell(x, y - 1, z) ? 1 : 0)
                    + (Shell(x, y, z + 1) ? 1 : 0) + (Shell(x, y, z - 1) ? 1 : 0) <= 1)
                {
                    spurs.Add(i);
                }
            });
            foreach (var i in spurs)
            {
                _cells[i] = FaceMaterial.Empty;
            }

            DropLoose();
            bool HairInFront(int x, int y) => x >= 0 && x < nx && Top(x, y) is >= 0 and var z && IsHair(_cells[Index(x, y, z)]);
            for (var y = (int)((d.BrowY + FaceDesign.HalfHeight) / _sy); y < ny; y++)
            {
                for (var x = 0; x < nx; x++)
                {
                    if (MathF.Abs(X(x)) > 3.5f || !HairInFront(x, y) || HairInFront(x - 1, y) || HairInFront(x + 1, y) || Top(x, y) < nz / 2)
                    {
                        continue;
                    }

                    for (var z = Top(x, y); z >= nz / 2 && IsHair(_cells[Index(x, y, z)]); z--)
                    {
                        _cells[Index(x, y, z)] = _bare[Index(x, y, z)] ? FaceMaterial.Skin : FaceMaterial.Empty;
                    }
                }
            }
        }

        private static bool IsHair(FaceMaterial m) => m is FaceMaterial.Hair or FaceMaterial.HairDark or FaceMaterial.HairLight;

        private void Hair(float[] skull)
        {
            var hair = new HairShape(d, _head);
            var skin = (FaceMaterial[])_cells.Clone();
            _bare = [.. skin.Select(c => c != FaceMaterial.Empty)];
            var deep = 1.5f * MathF.Max(_sx, MathF.Max(_sy, _sz));
            var shortBeard = d.Beard("density") < 0.5f;
            Fill((x, y, z, i) =>
            {
                var (px, py, pz, s) = (X(x), Y(y), Z(z), skull[i]);
                var empty = skin[i] == FaceMaterial.Empty;
                if (!empty && (skin[i] != FaceMaterial.Skin || s < -deep))
                {
                    return; // 鼻の穴・頭の奥は毛に替えない
                }

                if (hair.Covers(px, py, pz, s))
                {
                    var strand = hair.Strand(px, py, pz);
                    var below = d.Hair("fade") > 0.5f ? hair.FadeRow - py : -1f; // 刈り上げの境目からの深さ
                    var clipped = hair.Density < 0.5f || below > 0f;
                    if (!empty || !clipped || s <= 0.3f)
                    {
                        _cells[i] = clipped ? (hair.Density >= 0.5f && below < 1.7f ? FaceMaterial.Clipped : FaceMaterial.Stubble) : strand < 0.36f ? FaceMaterial.HairDark : strand > 0.66f ? FaceMaterial.HairLight : FaceMaterial.Hair;
                    }
                }
                else if (!empty && hair.Shaved(px, py, pz))
                {
                    _cells[i] = FaceMaterial.Stubble;
                }
                else if (hair.Beard(px, py, pz, MathF.Max(0f, MathF.Min(s, _head.Distance(px, py, pz)))) && (!empty || !shortBeard))
                {
                    _cells[i] = shortBeard ? FaceMaterial.Stubble : hair.Strand(px, py, pz) < 0.36f ? FaceMaterial.HairDark : FaceMaterial.Hair;
                }
            });
        }

        /// <summary>目・眉・唇・そばかす（前の面）。片側（x が小さい側）で決めて、反対側へ鏡に写す。</summary>
        private void Features()
        {
            // 目の中心をセルの格子へそろえる（左右・上下で同じ形に見える）。
            var eyeCell = MathF.Round(((FaceDesign.HalfWidth - d.EyeX) / _sx) - 0.5f);
            var eyeX = -X((int)eyeCell);
            var eyeY = Y((int)MathF.Round(((FaceDesign.HalfHeight + d.EyeY) / _sy) - 0.5f));
            for (var y = 0; y < ny; y++)
            {
                for (var x = 0; x < (nx + 1) / 2; x++)
                {
                    var (px, py) = (-X(x), Y(y)); // 真ん中からの幅
                    var paint = Eye(px - eyeX, py - eyeY) ?? Brow(px, py) ?? Lips(px, py);
                    foreach (var side in new[] { x, nx - 1 - x })
                    {
                        var freckle = paint is null && Freckle(side, y, px, py);
                        if (paint is { } material)
                        {
                            Paint(side, y, material);
                        }
                        else if (freckle)
                        {
                            Paint(side, y, FaceMaterial.Freckle);
                        }
                    }
                }
            }
        }

        private void Paint(int x, int y, FaceMaterial material)
        {
            var surface = _front[x + (nx * y)];
            if (surface < 0 || (surface + 1 < nz && _cells[Index(x, y, surface + 1)] is var above && above != FaceMaterial.Empty && !IsHair(above)))
            {
                return; // 鼻の下
            }

            var eye = material is FaceMaterial.White or FaceMaterial.Iris or FaceMaterial.Pupil;
            var covered = surface + 1 < nz && _cells[Index(x, y, surface + 1)] != FaceMaterial.Empty;
            if (covered && !eye && material is not (FaceMaterial.Lip or FaceMaterial.MouthLine))
            {
                return; // 前髪の下の眉
            }

            for (var z = surface + 1; z < nz && covered; z++)
            {
                _cells[Index(x, y, z)] = FaceMaterial.Empty; // 目・唇の前の毛は除く
            }

            _cells[Index(x, y, surface)] = material;

            // 横の列との段差で見える側面も同じ色にする（斜めから見て、眉・唇に肌の筋が入らない）。
            var outer = x + (X(x) < 0f ? -1 : 1);
            var step = outer >= 0 && outer < nx ? surface - Math.Max(0, _front[outer + (nx * y)]) : 0;
            var depth = eye ? Math.Max(2, (int)MathF.Round(EyeDepth / _sz)) : Math.Clamp(step, 1, 2);
            for (var k = 1; k < depth && surface - k >= 0; k++)
            {
                _cells[Index(x, y, surface - k)] = eye ? FaceMaterial.White : material;
            }
        }

        /// <summary>目（目の中心からのずれ [cm]。<paramref name="u"/> は外が正）。上下のまぶたの線に挟まれた所が眼球、その上の 1 行がまつげの線、さらに上が折れ目。</summary>
        private FaceMaterial? Eye(float u, float v)
        {
            var t = u / d.EyeWidth;
            if (MathF.Abs(t) > 1.12f)
            {
                return null;
            }

            var axis = MathF.Tan(d.EyeTilt) * u;
            var round = MathF.Sqrt(MathF.Max(0f, 1f - (t * t)));
            var inner = d.EyeFold * 0.45f * HeadShape.Smooth(-t, 0.35f, 1f); // 蒙古ひだ: 目頭の上を覆う
            var upper = axis + (d.EyeOpen * MathF.Pow(round, 0.8f)) - inner;
            var lower = axis - (d.EyeLower * MathF.Pow(round, 0.6f));
            // どんなに細い目でも、真ん中に 1 行は開く。
            var open = MathF.Abs(t) <= 1f && ((v <= upper && v >= lower) || (MathF.Abs(v - axis) <= 0.5f * _sy && MathF.Abs(t) < 0.85f));
            if (open)
            {
                var (iu, iv) = (u + 0.05f, v - (0.1f * d.EyeOpen));
                var r = MathF.Sqrt((iu * iu) + (iv * iv));
                return r <= 0.5f * MathF.Min(_sx, _sy) || r <= FaceDesign.PupilRadius ? FaceMaterial.Pupil : r <= FaceDesign.IrisRadius ? FaceMaterial.Iris : FaceMaterial.White;
            }

            var top = MathF.Max(upper, axis + (0.5f * _sy * (MathF.Abs(t) < 0.85f ? 1f : 0f)));
            if (v > top && v <= top + _sy && MathF.Abs(t) <= 1.1f)
            {
                return FaceMaterial.Lash;
            }

            return d.EyeCrease > 0.45f && v > top + _sy && v <= top + (2f * _sy) && MathF.Abs(t) < 0.9f ? FaceMaterial.Shadow : null;
        }

        private FaceMaterial? Brow(float x, float y)
        {
            if (!d.HasBrows)
            {
                return null;
            }

            var center = MathF.Max(d.EyeX + 0.15f, 1f + d.BrowLength);
            var t = (x - center) / d.BrowLength;
            if (MathF.Abs(t) > 1f || x > 0.86f * _head.Width(d.BrowY))
            {
                return null;
            }

            // 目（まつげと折れ目まで）から 1 行は離す。
            var floor = d.EyeY + d.EyeOpen + (2.6f * _sy);
            var thick = MathF.Max(_sy * 0.95f, d.BrowThick * (1f - (d.BrowTaper * 0.7f * HeadShape.Smooth(t, 0.1f, 1f))));
            var line = MathF.Max(d.BrowY, floor + (0.5f * d.BrowThick) - _sy) + (MathF.Tan(d.BrowTilt) * t * d.BrowLength) + (d.BrowArch * HeadShape.Bump(t, 0.35f, 0.4f));
            return MathF.Abs(y - line) <= 0.5f * thick ? FaceMaterial.Brow : null;
        }

        private FaceMaterial? Lips(float x, float y)
        {
            var t = x / d.MouthWidth;
            if (t > 1f)
            {
                return null;
            }

            var line = d.MouthY + (d.MouthCorner * t * t);
            if (MathF.Abs(y - line) <= 0.5f * _sy)
            {
                return FaceMaterial.MouthLine;
            }

            // 上唇の縁は平らに近い弓（セルより細い山は、唇の上の点に見える）。
            var upper = line + (0.5f * _sy) + (d.LipUpper * MathF.Pow(1f - (t * t), 0.4f));
            var lower = line - (0.5f * _sy) - (d.LipLower * MathF.Pow(1f - (t * t), 0.7f) * (1f - (0.35f * t)));
            return y <= upper && y >= lower ? FaceMaterial.Lip : null;
        }

        /// <summary>そばかす: 頬と鼻の上の皮膚に、座標のハッシュで点を散らす。</summary>
        private bool Freckle(int x, int y, float px, float py)
        {
            if (d.Freckles <= 0f || _front[x + (nx * y)] is var z && (z < 0 || _cells[Index(x, y, z)] != FaceMaterial.Skin))
            {
                return false;
            }

            var zone = HeadShape.Bump(py, -1.4f, 1.6f) * (1f - HeadShape.Smooth(px, 4.4f, 6f));
            return HairShape.Hash(x, y, 7) < d.Freckles * 0.22f * zone;
        }
    }
}
