using System.Numerics;
using MiniRing.Materials;
using MiniRing.Venues;
using MiniRing.Voxels;
using MiniRing.Weapons;
using MiniRing.Gimmicks.Kinds;

namespace MiniRing.Gimmicks.Kinds
{
    /// <summary>
    /// 壊れる板（壁・床の板）: 足元を動かない点へ溶接で留めたボクセルの板。体・武器・鉄球とはほかの物と同じボクセルの当たり（応力と材質の強さ）で触れ、削れてつながりの切れた塊だけが、
    /// 折れた武器と同じ道で別の剛体になって落ちる。
    /// </summary>
    internal sealed class SlabGimmick : IGimmick, IGimmickSurface, IGimmickState<Weapon>
    {
        /// <summary>足元の留め（溶接の継手）のばねの固さ [Hz]: 歩 240 Hz の 1/8（数 t の壁が鉄球に押されても mm しか動かない）。</summary>
        internal const float FootingFrequency = 30f;

        private readonly IGimmickHost _host;
        private bool _loose;

        public SlabGimmick(VenueWall wall, IGimmickHost host)
        {
            (Name, _host) = (wall.Name, host);
            var world = host.World;
            var center = host.Origin + wall.CenterVector;
            Body = host.AddFixture(WeaponKind.Wall, SiteShapes.Wall(wall.HalfVector, wall.Cell, wall.MaterialIndex), center, wall.Orientation, wall.Name, SurfaceMaterials.Concrete, footed: true);
            // 壁の足元は床に留まっている（目地・差し筋で床の版とつながる）: 動かない点へ固く留める。削れてつながりの切れた塊だけが落ちる
            // （残る側は足元につながった塊: FootingOf）。留めは切れない近道（docs/DEBT.md「解体現場」）。
            var footing = world.AddKinematicSphere(center, 0.05f);
            world.SetCollisionEnabled(footing, false);
            Weld = world.AddWeld(footing, Body.Body.BodyId, FootingFrequency, 1f);
            if (wall.Bond == "mortar")
            {
                // 留めはモルタルの目地: 支えに載っている面（水平の断面 2 Hx × 2 Hz）× モルタルの引張の強さを越える力で切れる（切れた板は支えを離れて落ちる）。
                world.MakeBreakable(Weld, 4f * wall.Half[0] * wall.Half[2] * MaterialTable.Mortar.Tensile!.Value);
            }
        }

        public string Name { get; }

        /// <summary>部品: 板（body）。</summary>
        public GimmickView View
        {
            get
            {
                var state = _host.World.GetState(Body.Body.BodyId);
                return new GimmickView(Name, _host.World.HasConstraint(Weld) ? GimmickPhase.Idle : GimmickPhase.Spent,
                    [new GimmickPart("body", state.Position, state.Orientation, Body.Body.Grid.HalfExtents)]);
            }
        }

        public Weapon Body { get; }

        public Weapon State => Body;

        /// <summary>足元の留めの継手の番号。</summary>
        public int Weld { get; }

        /// <summary>今の当たりの箱の上面。削り切れた板・留めが切れて支えを離れた板は面を持たない。材質は板に依らずコンクリート（近道、docs/DEBT.md「解体現場」）。</summary>
        public bool TryGetSurface(out (Vector3 Center, Vector3 Half, Quaternion Inverse, float Y, SurfaceMaterial Material) box)
        {
            var body = Body.Body;
            if (body.Grid.FilledCount == 0 || !_host.World.HasConstraint(Weld))
            {
                box = default;
                return false;
            }

            var state = _host.World.GetState(body.BodyId);
            var (local, half) = body.ColliderBox;
            var center = state.Position + Vector3.Transform(local, state.Orientation);
            box = (center, half, Quaternion.Conjugate(state.Orientation), center.Y + half.Y, SurfaceMaterials.Concrete);
            return true;
        }

        /// <summary>目地が切れたら 1 度だけ音にする: 支えに載っている面の、厚さ 1 セルぶんのモルタルが砕けた。</summary>
        public void Effects(float dt)
        {
            if (_loose || _host.World.HasConstraint(Weld))
            {
                return;
            }

            _loose = true;
            var (cell, half) = (Body.Body.Grid.CellSize, Body.Body.Grid.HalfExtents);
            var mass = 4f * half.X * half.Z * cell.Y * MaterialTable.Mortar.Density;
            _host.Sound(new StructureSound(StructureSoundKind.Crumble, -1, _host.World.GetState(Body.Body.BodyId).Position, BoxerAnatomy.Mortar, mass, 0f, 0f, 0f));
        }
    }
}

namespace MiniRing
{
    /// <summary>置いた壊れる板の様子を試合から読む（試験・研究の道具用）。</summary>
    public static class WallReadout
    {
        extension(BoxingGame game)
        {
            /// <summary>会場の壁（作ったときの板。壊れて落ちた塊は <see cref="BoxingGame.Weapons"/> に入る）。</summary>
            public IReadOnlyList<Weapon> Walls => game.GimmickStates<Weapon>();

            /// <summary>壁・床の板ごとの足元の留めの継手の番号（<c>Walls</c> と同じ並び）。</summary>
            internal IReadOnlyList<int> WallWelds => [.. game.Gimmicks.OfType<SlabGimmick>().Select(s => s.Weld)];
        }
    }
}
