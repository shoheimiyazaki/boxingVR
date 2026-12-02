using System.Numerics;
using BepuPhysics;
using BepuPhysics.Constraints.Contact;
using BepuUtilities;

namespace Aigis.Physics;

/// <summary>
/// One contact point's share of what the solver pushed with during the most recent <see cref="PhysicsWorld.Step(float)"/>:
/// the impulse (N·s) the contact gave body <see cref="A"/>; the other side got the negative.
/// </summary>
/// <param name="A">The body this impulse acts on (a body id).</param>
/// <param name="B">The other side's body id, or -1 when it is a static (the floor, a wall).</param>
/// <param name="Point">Where the contact is (world). For a convex manifold the friction acts at the normal-weighted
/// centre of its points, and every point of the manifold reports that same friction share split by its normal share.</param>
/// <param name="Normal">Contact normal (world), pointing from B to A (up for a foot on the floor).</param>
/// <param name="Impulse">Linear impulse on A over the step: normal (penetration) plus friction (N·s).</param>
/// <param name="Twist">Twist-friction angular impulse on A about the normal (N·m·s); zero for nonconvex manifolds.</param>
public readonly record struct ContactForce(int A, int B, Vector3 Point, Vector3 Normal, Vector3 Impulse, Vector3 Twist)
{
    /// <summary>True when the other side is a static collidable.</summary>
    public bool StaticB => B < 0;
}

public sealed partial class PhysicsWorld
{
    /// <summary>
    /// The contact impulses the solver left on every contact constraint touching <paramref name="bodies"/> after the last step
    /// (read-only: the simulation is not changed, so a world that calls this stays bit-identical to one that does not).
    /// Each constraint is reported once even when both of its bodies are in the set. With one substep per step (this world's
    /// <c>SolveDescription</c>), the accumulated impulse is the whole step's impulse; divide by the step to get a force.
    /// <para>Positions are the contact offsets the narrow phase computed at the start of the step, added to body A's position now:
    /// the error is the distance A moved in one step (a few mm), which is what a debugging tool can afford.</para>
    /// </summary>
    public IReadOnlyList<ContactForce> ContactForcesOn(IEnumerable<int> bodies)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(bodies);
        var result = new List<ContactForce>();
        var seen = new HashSet<int>();
        var extractor = new ContactForceExtractor(_simulation.Bodies, result);
        foreach (var id in bodies)
        {
            if (!_masses.ContainsKey(id))
            {
                continue;
            }

            var reference = _simulation.Bodies[new BodyHandle(id)];
            ref var constraints = ref reference.Constraints;
            for (var i = 0; i < constraints.Count; i++)
            {
                var handle = constraints[i].ConnectingConstraintHandle;
                if (seen.Add(handle.Value))
                {
                    _simulation.NarrowPhase.TryExtractSolverContactData(handle, ref extractor);
                }
            }
        }

        return result;
    }

    /// <summary>
    /// The body's angular momentum about its own centre of mass, in world axes (N·m·s): world inertia × angular velocity.
    /// A read primitive for whole-body balance accounting (the rate of change of Σ (r × m v + I ω) is the net external moment).
    /// </summary>
    public Vector3 GetAngularMomentum(int id)
    {
        ThrowIfDisposed();
        if (!_masses.TryGetValue(id, out var mass) || mass <= 0f)
        {
            return Vector3.Zero;
        }

        var body = _simulation.Bodies[new BodyHandle(id)];
        return WorldInertiaTimes(body, body.Velocity.Angular);
    }

    /// <summary>World inertia × <paramref name="angular"/> for a body (R I_local Rᵀ ω).</summary>
    private static Vector3 WorldInertiaTimes(BodyReference body, Vector3 angular)
    {
        Symmetric3x3.Invert(in body.LocalInertia.InverseInertiaTensor, out var local);
        var orientation = body.Pose.Orientation;
        var inLocal = Vector3.Transform(angular, Quaternion.Conjugate(orientation));
        Symmetric3x3.TransformWithoutOverlap(inLocal, local, out var momentumLocal);
        return Vector3.Transform(momentumLocal, orientation);
    }

    /// <summary>Reads lane 0 of the solver's contact prestep and accumulated impulses (Bepu's documented extraction path).</summary>
    private struct ContactForceExtractor(Bodies bodies, List<ContactForce> into) : ISolverContactDataExtractor
    {
        private readonly Bodies _bodies = bodies;
        private readonly List<ContactForce> _into = into;

        public void ConvexOneBody<TPrestep, TAccumulatedImpulses>(BodyHandle bodyHandle, ref TPrestep prestep, ref TAccumulatedImpulses impulses)
            where TPrestep : struct, IConvexContactPrestep<TPrestep>
            where TAccumulatedImpulses : struct, IConvexContactAccumulatedImpulses<TAccumulatedImpulses>
            => Convex(bodyHandle, -1, ref prestep, ref impulses);

        public void ConvexTwoBody<TPrestep, TAccumulatedImpulses>(BodyHandle bodyHandleA, BodyHandle bodyHandleB, ref TPrestep prestep, ref TAccumulatedImpulses impulses)
            where TPrestep : struct, ITwoBodyConvexContactPrestep<TPrestep>
            where TAccumulatedImpulses : struct, IConvexContactAccumulatedImpulses<TAccumulatedImpulses>
            => Convex(bodyHandleA, bodyHandleB.Value, ref prestep, ref impulses);

        public void NonconvexOneBody<TPrestep, TAccumulatedImpulses>(BodyHandle bodyHandle, ref TPrestep prestep, ref TAccumulatedImpulses impulses)
            where TPrestep : struct, INonconvexContactPrestep<TPrestep>
            where TAccumulatedImpulses : struct, INonconvexContactAccumulatedImpulses<TAccumulatedImpulses>
            => Nonconvex(bodyHandle, -1, ref prestep, ref impulses);

        public void NonconvexTwoBody<TPrestep, TAccumulatedImpulses>(BodyHandle bodyHandleA, BodyHandle bodyHandleB, ref TPrestep prestep, ref TAccumulatedImpulses impulses)
            where TPrestep : struct, ITwoBodyNonconvexContactPrestep<TPrestep>
            where TAccumulatedImpulses : struct, INonconvexContactAccumulatedImpulses<TAccumulatedImpulses>
            => Nonconvex(bodyHandleA, bodyHandleB.Value, ref prestep, ref impulses);

        private readonly void Convex<TPrestep, TAccumulatedImpulses>(BodyHandle a, int b, ref TPrestep prestep, ref TAccumulatedImpulses impulses)
            where TPrestep : struct, IConvexContactPrestep<TPrestep>
            where TAccumulatedImpulses : struct, IConvexContactAccumulatedImpulses<TAccumulatedImpulses>
        {
            var origin = _bodies[a].Pose.Position;
            ref var normalWide = ref prestep.GetNormal(ref prestep);
            Vector3Wide.ReadFirst(normalWide, out var normal);
            // The friction basis is the one the solver itself builds from the normal (TangentFriction), so the tangent impulse maps back exactly.
            Helpers.BuildOrthonormalBasis(normalWide, out var tangentXWide, out var tangentYWide);
            Vector3Wide.ReadFirst(tangentXWide, out var tangentX);
            Vector3Wide.ReadFirst(tangentYWide, out var tangentY);
            ref var tangentWide = ref impulses.GetTangentFriction(ref impulses);
            var friction = (tangentX * tangentWide.X[0]) + (tangentY * tangentWide.Y[0]);
            var twist = normal * impulses.GetTwistFriction(ref impulses)[0];
            var count = prestep.ContactCount;
            var total = 0f;
            for (var i = 0; i < count; i++)
            {
                total += MathF.Max(0f, impulses.GetPenetrationImpulseForContact(ref impulses, i)[0]);
            }

            for (var i = 0; i < count; i++)
            {
                ref var contact = ref prestep.GetContact(ref prestep, i);
                Vector3Wide.ReadFirst(contact.OffsetA, out var offset);
                var penetration = impulses.GetPenetrationImpulseForContact(ref impulses, i)[0];
                var share = total > 0f ? MathF.Max(0f, penetration) / total : 1f / count;
                _into.Add(new ContactForce(a.Value, b, origin + offset, normal, (normal * penetration) + (friction * share), twist * share));
            }
        }

        private readonly void Nonconvex<TPrestep, TAccumulatedImpulses>(BodyHandle a, int b, ref TPrestep prestep, ref TAccumulatedImpulses impulses)
            where TPrestep : struct, INonconvexContactPrestep<TPrestep>
            where TAccumulatedImpulses : struct, INonconvexContactAccumulatedImpulses<TAccumulatedImpulses>
        {
            var origin = _bodies[a].Pose.Position;
            var count = prestep.ContactCount;
            for (var i = 0; i < count; i++)
            {
                ref var contact = ref prestep.GetContact(ref prestep, i);
                ref var accumulated = ref impulses.GetImpulsesForContact(ref impulses, i);
                Vector3Wide.ReadFirst(contact.Offset, out var offset);
                Vector3Wide.ReadFirst(contact.Normal, out var normal);
                Helpers.BuildOrthonormalBasis(contact.Normal, out var tangentXWide, out var tangentYWide);
                Vector3Wide.ReadFirst(tangentXWide, out var tangentX);
                Vector3Wide.ReadFirst(tangentYWide, out var tangentY);
                var impulse = (normal * accumulated.Penetration[0]) + (tangentX * accumulated.Tangent.X[0]) + (tangentY * accumulated.Tangent.Y[0]);
                _into.Add(new ContactForce(a.Value, b, origin + offset, normal, impulse, Vector3.Zero));
            }
        }
    }
}
