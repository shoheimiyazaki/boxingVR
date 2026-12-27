using System.Numerics;
using Aigis.Render;
using Aigis.Render.Voxels;
using MiniRing.Attire;
using MiniRing.Voxels;

namespace MiniRing;

/// <summary>選手の服（viewer。docs/CLOTHING.md）: 着せる・揺らす・裂く・描く。体の状態を読むだけで、試合の計算・記録・チェックサムに入らない。</summary>
public sealed partial class BoxingGame
{
    /// <summary>布の 1 歩 [s]。</summary>
    private const float ClothStep = 1f / 120f;

    /// <summary>刃とみなす物の、いちばん薄い半幅 [m]（これより細い物は布を断ち、太い物は押す）。</summary>
    private const float KeenHalfWidth = 0.011f;

    private readonly List<(Fighter Wearer, ClothPanel Panel)> _panels = [];
    private readonly Dictionary<VoxelBodyKey, (Vector3 A, Vector3 B)> _bladeBefore = [];
    private readonly List<ClothSweep> _sweeps = [];
    private readonly List<ClothCollider> _clothBody = [];
    private readonly List<(Fighter Wearer, ClothGarment Garment)> _garments = [];
    private readonly List<(Fighter Wearer, TasukiCloth Cloth)> _tasuki = [];
    private bool _dressed;
    private string? _occasion;
    private float _clothClock;
    private int _scraps;

    private readonly record struct VoxelBodyKey(object Body);

    /// <summary>
    /// 選手に場に合った服を着せるか（描画だけ。既定は偽 = 今までのトランクス）。描くホストが試合の前に真にする: 計算だけの試合は布の時間を払わない。
    /// 途中で真にすると、もう傷んだ体に傷の無い服を着せることになるので、始まる前に決める。
    /// </summary>
    public bool Dressed
    {
        get => _dressed;
        set
        {
            _dressed = value;
            Dress();
        }
    }

    /// <summary>
    /// 上着とズボンを、体に沿うボクセルの殻（<see cref="ClothCover"/>）でなく布（PBD、<see cref="ClothGarment"/>）で作るか。<see cref="Dressed"/> の前に決める（描画だけ）。
    /// 遊ぶときは偽（布は 1 コマに約 20 ms 掛かる）。撮影の道具は真が既定（docs/CLOTHING.md §6）。
    /// </summary>
    public bool AllCloth { get; set; }

    /// <summary>全部が布の服（調べ用）。</summary>
    internal IReadOnlyList<(Fighter Wearer, ClothGarment Garment)> Garments => _garments;

    /// <summary>赤・青のコーナーの 2 人の服を、コーナーの色に染めるか（描画だけ）。<see cref="Dressed"/> の前に決める。</summary>
    public bool CornerColors { get; set; }

    /// <summary>コーナーの色（赤・青）。血の赤黒さと紛れない、明るい赤。</summary>
    internal static readonly string[] CornerCloth = ["#d3202b", "#1f57c9"];

    /// <summary>場（<see cref="Wardrobe"/>）。null なら会場の見せ方（<see cref="Venues.VenueStaging.Attire"/>）から。どちらも無ければトランクスのまま。</summary>
    public string? Occasion
    {
        get => _occasion ?? (Venue is { } venue ? Venues.StagingCatalog.For(venue.Id)?.Attire : null);
        set
        {
            _occasion = value;
            Dress();
        }
    }

    /// <summary>席ごとの、いま着ている服（着ていなければ空）。</summary>
    public IReadOnlyList<Costume> Costumes { get; private set; } = [];

    /// <summary>揺れる布（テスト・調べ用）。</summary>
    internal IReadOnlyList<(Fighter Wearer, ClothPanel Panel)> Panels => _panels;

    /// <summary>たすき（テスト・調べ用）。</summary>
    internal IReadOnlyList<(Fighter Wearer, TasukiCloth Cloth)> Tasuki => _tasuki;

    /// <summary>いまの体に服を着せ直す（ラウンドで体を作り直した後にも呼ぶ）。</summary>
    private void Dress()
    {
        _panels.Clear();
        _garments.Clear();
        _tasuki.Clear();
        _bladeBefore.Clear();
        Costumes = [];
        foreach (var part in AllFighters.SelectMany(f => f.Voxels?.Layers ?? []))
        {
            part.Cover = null;
            part.Shelter = null;
        }

        if (!_dressed || Occasion is not { } occasion || _corners.Armor != ArmorKind.None)
        {
            return; // 防具の試合は道着が服
        }

        var people = Enumerable.Range(0, AllFighters.Count).Select(PersonOf).ToList();
        Costumes = Wardrobe.Shipped.For(occasion, people);
        if (CornerColors)
        {
            Costumes = [.. Costumes.Select((c, seat) => seat < CornerCloth.Length ? c.InCorner(CornerCloth[seat]) : c)];
        }

        for (var seat = 0; seat < AllFighters.Count; seat++)
        {
            var fighter = AllFighters[seat];
            if (fighter.Voxels is not { } body || !fighter.Build.Plan.Anatomy.WearsOutfit)
            {
                continue; // 多足の体は服を着ない
            }

            var costume = Costumes[seat];
            if (AllCloth)
            {
                _garments.AddRange(ClothGarment.Wear(fighter, costume).Select(g => (fighter, g)));
            }

            foreach (var part in body.Layers)
            {
                var top = part.Kind is BodyPartKind.Chest or BodyPartKind.Abdomen or BodyPartKind.UpperArm or BodyPartKind.Forearm;
                // 布（PBD）が覆う部位は靴だけ。上が裸・ボクセルの上着なら、上は殻で描く（T シャツ）。
                var sewn = AllCloth && (top ? costume is { TopThick: > 0, Sleeve: >= 0f, VoxelTop: false } : costume.LegThick > 0);
                part.Cover = ClothCover.For(part, costume, faceLayer: part.CellColors is not null, shoesOnly: sewn);
                if (part.Kind == BodyPartKind.Chest && costume.Tasuki is { } color)
                {
                    var cell = part.Body.Grid.CellSize; // 上着の上に掛ける: 殻は体の表から TopThick セル、丸い肩では角（対角）がその 1.7 倍まで出る
                    _tasuki.Add((fighter, TasukiCloth.Tie(part, color, costume.Sleeve >= 0f ? 1.7f * costume.TopThick * MathF.Max(cell.X, MathF.Max(cell.Y, cell.Z)) : 0f)));
                }

                foreach (var spec in costume.Panels)
                {
                    if (spec.Part == part.Kind && !(part.Kind == BodyPartKind.Head && part.CellColors is not null) && ClothPanel.Hang(part, spec) is { } panel)
                    {
                        _panels.Add((fighter, panel));
                    }
                }
            }
        }
    }

    /// <summary>席の人の名前（名簿の id。名簿の人でなければ呼び名）。</summary>
    private string PersonOf(int seat) => _corners.Packages?.FirstOrDefault(p => p.Seat == seat)?.Id
        ?? (seat == 0 ? RedLabel : seat == 1 ? BlueLabel : _corners.Others![seat - 2].Label);

    private void StepAttire(float dt)
    {
        if (Costumes.Count == 0)
        {
            return;
        }

        _clothClock += MathF.Min(dt, 0.05f);
        while (_clothClock >= ClothStep)
        {
            _clothClock -= ClothStep;
            foreach (var fighter in AllFighters)
            {
                foreach (var part in fighter.Voxels?.Layers ?? [])
                {
                    if (part.Cover is not { } cover)
                    {
                        continue;
                    }

                    cover.Update(part.Body.Grid);
                    foreach (var tear in cover.TakeTears())
                    {
                        var at = Vector3.Transform(tear, part.Body.GridToWorld());
                        foreach (var (wearer, panel) in _panels)
                        {
                            if (ReferenceEquals(wearer, fighter))
                            {
                                panel.Burst(at, 0.035f, ClothStep, blood: true, Scrap);
                            }
                        }
                    }
                }
            }

            GatherSweeps();
            foreach (var (wearer, garment) in _garments)
            {
                garment.Step(wearer, ClothStep, wearer.Voxels!.Fragments, _sweeps, Terrain.GroundAt, ClothWind, Scrap);
            }

            ShelterBodies();

            foreach (var wearer in AllFighters)
            {
                if (!_panels.Any(p => ReferenceEquals(p.Wearer, wearer)) && !_tasuki.Any(t => ReferenceEquals(t.Wearer, wearer)))
                {
                    continue;
                }

                _clothBody.Clear();
                foreach (var part in wearer.Voxels!.Layers)
                {
                    if (part.Kind is BodyPartKind.Chest or BodyPartKind.Abdomen or BodyPartKind.Pelvis or BodyPartKind.Thigh or BodyPartKind.Shin)
                    {
                        var toWorld = part.Body.GridToWorld();
                        Matrix4x4.Invert(toWorld, out var toLocal);
                        _clothBody.Add(new ClothCollider(toWorld, toLocal, part.Body.Grid.HalfExtents, 1));
                    }
                }

                foreach (var (_, panel) in _panels.Where(p => ReferenceEquals(p.Wearer, wearer)))
                {
                    panel.Step(wearer, ClothStep, _clothBody, _sweeps, Terrain.GroundAt, ClothWind, Scrap);
                }

                foreach (var (_, tasuki) in _tasuki.Where(t => ReferenceEquals(t.Wearer, wearer)))
                {
                    tasuki.Step(wearer, ClothStep, _clothBody, _sweeps, Terrain.GroundAt, ClothWind, Scrap);
                }
            }
        }
    }

    /// <summary>会場の風（見た目だけ）。</summary>
    private Vector3 ClothWind => Staging is { } staging ? new Vector3(3f * staging.Weather.Wind, 0f, 0.8f * staging.Weather.Wind) : Vector3.Zero;

    /// <summary>持っている物が、前の布の歩からどこを通ったか（格子ごとの、いちばん長い向きの線分）。</summary>
    private void GatherSweeps()
    {
        _sweeps.Clear();
        foreach (var weapon in Weapons)
        {
            if (MiniRing.Weapons.Weapon.IsWorn(weapon.Kind) || weapon.Kind == MiniRing.Weapons.WeaponKind.Fist)
            {
                continue; // はめる物・素手は体の一部
            }

            var grid = weapon.Body.Grid;
            if (grid.OccupiedBounds() is not { } box)
            {
                continue;
            }

            var (center, half) = box;
            var axis = half.X >= half.Y && half.X >= half.Z ? new Vector3(half.X, 0f, 0f) : half.Y >= half.Z ? new Vector3(0f, half.Y, 0f) : new Vector3(0f, 0f, half.Z);
            var toWorld = weapon.Body.GridToWorld();
            var (a, b) = (Vector3.Transform(center - axis, toWorld), Vector3.Transform(center + axis, toWorld));
            var key = new VoxelBodyKey(weapon.Body);
            if (_bladeBefore.TryGetValue(key, out var before))
            {
                var thin = MathF.Min(half.X, MathF.Min(half.Y, half.Z));
                _sweeps.Add(new ClothSweep(before.A, before.B, a, b, thin + 0.02f, thin < KeenHalfWidth, HolderOf(weapon) ?? _wielders.GetValueOrDefault(weapon)));
            }

            _bladeBefore[key] = (a, b);
        }
    }

    /// <summary>ちぎれた布の切れ端を落とす（破片と同じ粒。布なので軽く回る）。</summary>
    private void Scrap(Vector3 at, Vector3 velocity, Vector2 size, Vector4 color)
    {
        _scraps++;
        Vector3 Loose(int k) => new Vector3(ClothCover.Noise(_scraps, k, 1), ClothCover.Noise(_scraps, k, 2), ClothCover.Noise(_scraps, k, 3)) - new Vector3(0.5f);
        _debris.Spawn(at, (velocity * 0.5f) + (Loose(0) * 1.2f), Quaternion.CreateFromYawPitchRoll(6f * Loose(1).X, 6f * Loose(1).Y, 0f), new Vector3(MathF.Min(size.X, 0.08f), 0.005f, MathF.Min(size.Y, 0.08f)),
            Loose(2) * 9f, color, life: 9f, tag: BoxerAnatomy.WhiteShirt, trail: 0f);
    }

    /// <summary>布の掛かっているセルを奥へ沈めて描く深さ [m]（布の服の試合だけ）。印の付いていないセルには効かない。</summary>
    internal float UnderCloth => _garments.Count > 0 ? ClothGarment.Sink : 0f;

    /// <summary>布が破れたら、体のどのセルの上に布が残っているかを取り直す。</summary>
    private void ShelterBodies()
    {
        foreach (var group in _garments.GroupBy(g => g.Wearer))
        {
            if (!group.Any(g => g.Garment.Changed))
            {
                continue;
            }

            var parts = group.Key.Voxels!.Layers.Concat(group.Key.Voxels.Fragments).ToDictionary(p => p, p => new bool[p.Body.Grid.CellCount]);
            foreach (var (_, garment) in group)
            {
                garment.Shelter(parts);
                garment.Changed = false;
            }

            foreach (var (part, cells) in parts)
            {
                if (part.Shelter is not { } before || !before.Cells.AsSpan().SequenceEqual(cells))
                {
                    part.Shelter = (cells, (part.Shelter?.Revision ?? 0) + 1);
                }
            }
        }
    }

    /// <summary>体に沿う布の殻を足す（<see cref="BoxingRenderer.FillVoxels"/>）。</summary>
    internal void AddCover(VoxelPart part, float opacity, List<VoxelVolumeDraw> voxels)
    {
        if (!FlatBodies && part.Cover is { } cover)
        {
            cover.Update(part.Body.Grid);
            if (cover.Draw(part.Body) is { } draw)
            {
                voxels.Add(draw with { Opacity = opacity });
            }
        }
    }

    /// <summary>体の中を見せている人・描かない人か。服（布も板も）は描かない。</summary>
    private bool Opened(Fighter wearer) => ReferenceEquals(wearer, Unseen) || Anatomy is { } view && (view.Depth > 0 || view.Cut is not null) && (view.Seat < 0 || view.Seat == SeatOf(wearer));

    internal void AddPanels(List<PrimitiveInstance> instances)
    {
        if (FlatBodies)
        {
            return;
        }

        foreach (var (wearer, garment) in _garments)
        {
            if (!Opened(wearer))
            {
                garment.Draw(instances);
            }
        }

        foreach (var (wearer, tasuki) in _tasuki)
        {
            if (!Opened(wearer) && !(HidePlayerHead && ReferenceEquals(wearer, Player) && PlayerBodyOpacity <= 0f))
            {
                tasuki.Draw(instances);
            }
        }

        foreach (var (wearer, panel) in _panels)
        {
            if (!Opened(wearer) && !(HidePlayerHead && ReferenceEquals(wearer, Player) && PlayerBodyOpacity <= 0f))
            {
                panel.Draw(instances);
            }
        }
    }
}
