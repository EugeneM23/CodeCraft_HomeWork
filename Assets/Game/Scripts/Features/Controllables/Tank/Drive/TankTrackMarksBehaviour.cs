using System.Collections.Generic;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Presses the tracks into mud, into the MudSurface the wheels stand on. Each side, every frame:
    ///   - the run on the ground — from under the idler, past every grounded road wheel, to under
    ///     the sprocket — is pressed at least one pass deep, so a rut is there the moment a track
    ///     is, turning on the spot included;
    ///   - the ground the leading end swept since last frame is dug one pass deeper, so every
    ///     pass over the same ground digs further: two reach the bottom;
    ///   - clumps of mud fly off the trailing end, more the faster the track runs;
    ///   - in a turn both ends slide sideways and shove chunks of mud aside;
    ///   - the mud churned up cakes onto the tank (TankDirtBehaviour).
    ///
    /// Positions come from the drawn wheels (TankTrackView), not the physics step, so the rut lies
    /// exactly under the drawn track instead of a step behind it.
    /// The rules (track speed, clumps, their flight, dirt) are <see cref="TankTrackMarksUseCase"/>.
    /// </summary>
    public sealed class TankTrackMarksBehaviour : IEntityInit, IEntityTick
    {
        private readonly TankTrackRig _left;
        private readonly TankTrackRig _right;
        private readonly TankDirtBehaviour _dirt;

        private Transform _hull;
        private Rigidbody _body;
        private TankSuspension _suspension;
        private Side _leftSide;
        private Side _rightSide;
        private float _width;

        private readonly List<Vector3> _points = new();

        private sealed class Side
        {
            public TankWheel[] Wheels;
            public Vector3[] Contacts;
            public bool[] Grounded;

            // Per wheel: the collider it was last seen standing on, and that collider's MudSurface
            // (null for none). See SurfaceUnder.
            public Collider[] Grounds;
            public MudSurface[] Surfaces;

            public float HalfTrack;
            public int LeadEnd;
            public Vector3 Lead;
            public float ClumpsOwed;
            public float ScrapeOwed;
        }

        public TankTrackMarksBehaviour(TankTrackRig left, TankTrackRig right, TankDirtBehaviour dirt = null)
        {
            _left = left;
            _right = right;
            _dirt = dirt;
        }

        public void Init(IEntity entity)
        {
            _hull = entity.GetTransform();
            _body = entity.GetRiggedBody();
            _suspension = entity.GetSuspension();

            _leftSide = MakeSide(_suspension.Wheels, -1);
            _rightSide = MakeSide(_suspension.Wheels, 1);

            Transform link = _left?.Links is { Length: > 0 } ? _left.Links[0] : null;
            _width = link != null ? link.localScale.x : TankTrackMarksUseCase.DEFAULT_WIDTH;
        }

        /// <summary>One side's wheels, front to rear, as TankTrackView orders them.</summary>
        private static Side MakeSide(TankWheel[] wheels, int side)
        {
            List<TankWheel> list = new();
            float x = 0f;
            foreach (TankWheel wheel in wheels)
            {
                if (wheel.Side != side)
                    continue;
                list.Add(wheel);
                x += Mathf.Abs(wheel.Mount.localPosition.x);
            }

            list.Sort((a, b) => b.Mount.localPosition.z.CompareTo(a.Mount.localPosition.z));
            return new Side
            {
                Wheels = list.ToArray(),
                Contacts = new Vector3[list.Count],
                Grounded = new bool[list.Count],
                Grounds = new Collider[list.Count],
                Surfaces = new MudSurface[list.Count],
                HalfTrack = list.Count > 0 ? x / list.Count : 0f
            };
        }

        public void Tick(IEntity entity, float deltaTime)
        {
            if (deltaTime <= 0f)
                return;

            Vector3 up = _hull.up;
            Vector3 forward = _hull.forward;
            float speed = Vector3.Dot(_body.linearVelocity, forward);
            float yawRate = Vector3.Dot(_body.angularVelocity, up);

            Stamp(_leftSide, -1, speed, yawRate, up, forward, deltaTime);
            Stamp(_rightSide, 1, speed, yawRate, up, forward, deltaTime);
        }

        private void Stamp(Side side, int sign, float speed, float yawRate, Vector3 up, Vector3 forward, float deltaTime)
        {
            // The first grounded wheel, front to rear, that stands on mud.
            MudSurface surface = null;
            for (int i = 0; i < side.Wheels.Length && surface == null; i++)
                surface = SurfaceUnder(side, i);

            if (surface == null)
            {
                side.LeadEnd = 0;
                return;
            }

            // Only read on mud: off it nothing uses them, and each contact is a native read.
            for (int i = 0; i < side.Wheels.Length; i++)
            {
                TankWheel wheel = side.Wheels[i];
                side.Grounded[i] = wheel.Grounded;
                side.Contacts[i] = wheel.Visual.position - up * _suspension.WheelRadius;
            }

            TrackMarkMath.Points(side.Contacts, side.Grounded, forward, _suspension.WheelRadius, _points);

            for (int i = 1; i < _points.Count; i++)
                surface.Press(_points[i - 1], _points[i], _width, TankTrackMarksUseCase.PASS_DEPTH);

            float trackSpeed = TankTrackMarksUseCase.TrackSpeed(speed, sign, yawRate, side.HalfTrack);
            int end = TrackMarkMath.Lead(_points, trackSpeed, out Vector3 lead);
            if (TrackMarkMath.Sweep(ref side.LeadEnd, ref side.Lead, end, lead, forward, TankTrackMarksUseCase.MAX_STEP, out Vector3 from))
                surface.Dig(from, lead, _width, TankTrackMarksUseCase.PASS_DEPTH);

            if (end != 0)
                ThrowClumps(side, surface, sign, end, trackSpeed, up, forward, deltaTime);

            float slid = ScrapeClumps(side, surface, sign, yawRate, up, forward, deltaTime);
            _dirt?.Splash(TankTrackMarksUseCase.Dirt(trackSpeed, deltaTime, slid));
        }

        /// <summary>
        /// In a turn both ends of a track slide sideways through the mud — the front one way, the
        /// rear the other — and shove it aside in chunks. They always fly out past the track's outer
        /// edge, never back onto the ruts. Returns how far (m) the ends slid this frame.
        /// </summary>
        private float ScrapeClumps(Side side, MudSurface surface, int sign, float yawRate, Vector3 up, Vector3 forward,
            float deltaTime)
        {
            if (!TankTrackMarksUseCase.Slides(yawRate) || _points.Count < 2)
                return 0f;

            Vector3 pivot = _hull.position;
            Vector3 outward = TankTrackMarksUseCase.Outward(up, forward, sign);
            float slid = 0f;

            for (int e = 0; e < 2; e++)
            {
                Vector3 at = e == 0 ? _points[0] : _points[^1];
                Vector3 slide = TankTrackMarksUseCase.EndSlide(at, pivot, up, yawRate);
                float speed = slide.magnitude;
                if (speed < TankTrackMarksUseCase.MIN_SPEED)
                    continue;

                float distance = speed * deltaTime;
                slid += distance;
                int count = TankTrackMarksUseCase.ClumpsToScrape(ref side.ScrapeOwed, distance);
                for (int i = 0; i < count; i++)
                {
                    TankTrackMarksUseCase.ScrapedClump(at, slide, speed, up, forward, outward, _width,
                        out Vector3 from, out Vector3 velocity);
                    surface.Throw(from, velocity, TankTrackMarksUseCase.CLUMP_SPREAD, 1, 1.15f);
                }
            }

            return slid;
        }

        /// <summary>
        /// The MudSurface wheel <paramref name="i"/> stands on, or null. Looked up only when the wheel
        /// has come onto another collider: it was a GetComponent for every grounded wheel every frame,
        /// ten a frame off mud, which is all of the Playground.
        /// </summary>
        private static MudSurface SurfaceUnder(Side side, int i)
        {
            TankWheel wheel = side.Wheels[i];
            if (!wheel.Grounded || wheel.Ground == null)
                return null;

            if (wheel.Ground != side.Grounds[i])
            {
                side.Grounds[i] = wheel.Ground;
                wheel.Ground.TryGetComponent(out side.Surfaces[i]);
            }

            return side.Surfaces[i];
        }

        /// <summary>
        /// Mud flung off the track where it leaves the ground — the sprocket going forward, the
        /// idler in reverse — back against the way it moves, fanned out to the side and up, in a
        /// steady stream whenever it rolls, thicker the faster it runs.
        /// </summary>
        private void ThrowClumps(Side side, MudSurface surface, int sign, int end, float trackSpeed, Vector3 up,
            Vector3 forward, float deltaTime)
        {
            int count = TankTrackMarksUseCase.ClumpsToThrow(ref side.ClumpsOwed, trackSpeed, deltaTime);
            if (count == 0)
                return;

            Vector3 trailing = end > 0 ? _points[^1] : _points[0];
            Vector3 back = -forward * end;
            Vector3 outward = TankTrackMarksUseCase.Outward(up, forward, sign);
            float speed = Mathf.Abs(trackSpeed);

            for (int i = 0; i < count; i++)
            {
                TankTrackMarksUseCase.ThrownClump(trailing, up, outward, back, speed, _width, out Vector3 at, out Vector3 velocity);
                surface.Throw(at, velocity, TankTrackMarksUseCase.CLUMP_SPREAD, 1);
            }
        }
    }
}
