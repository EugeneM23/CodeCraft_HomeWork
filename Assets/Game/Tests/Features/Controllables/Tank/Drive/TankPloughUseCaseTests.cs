using System.Collections.Generic;
using Game.Voxels;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The plough's rules (TankPloughUseCase). The hull faces +Z.</summary>
    public sealed class TankPloughUseCaseTests
    {
        // Far from anything a scene open in the editor might hold.
        private static readonly Vector3 Origin = new(-4800f, 300f, 4800f);

        private readonly List<Object> _objects = new();
        private TankPloughConfig _config;

        /// <summary>Digs and throws nothing; remembers where it was asked to dig.</summary>
        private sealed class FakeEarth : IEarthThrow
        {
            public readonly List<Vector3> Digs = new();
            public readonly List<float> Radii = new();
            public int Thrown;

            public int Dig(VoxelBody ground, Vector3 point, float radius)
            {
                Digs.Add(point);
                Radii.Add(radius);
                return 10;
            }

            public int Throw(in EarthThrow earth)
            {
                Thrown++;
                return 0;
            }
        }

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<TankPloughConfig>();
            _objects.Add(_config);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object item in _objects)
                if (item != null)
                    Object.DestroyImmediate(item);
            _objects.Clear();
        }

        private GameObject Make(string name)
        {
            var gameObject = new GameObject(name);
            _objects.Add(gameObject);
            return gameObject;
        }

        private BoxCollider Hull()
        {
            GameObject tank = Make("Hull");
            tank.transform.position = Origin;
            var hull = tank.AddComponent<BoxCollider>();
            hull.size = new Vector3(2f, 1f, 4f);
            return hull;
        }

        // Sweep

        [Test]
        public void Sweep_FindsTheGroundAhead_NotWhenStill()
        {
            BoxCollider hull = Hull();
            GameObject wall = Make("Wall");
            wall.layer = PhysicsLayers.Ground;
            wall.transform.position = Origin + new Vector3(0f, 0f, 4f);
            wall.AddComponent<BoxCollider>().size = new Vector3(10f, 10f, 1f);
            Physics.SyncTransforms();
            var hits = new RaycastHit[8];

            Assert.IsTrue(TankPloughUseCase.Sweep(hull, new Vector3(0f, 0f, 10f), 3f, hits, out RaycastHit nearest));
            Assert.That(nearest.distance, Is.EqualTo(1.5f + TankPloughUseCase.SHRINK).Within(0.01f));
            Assert.IsFalse(TankPloughUseCase.Sweep(hull, Vector3.zero, 3f, hits, out _));
            Assert.IsFalse(TankPloughUseCase.Sweep(hull, new Vector3(0f, 0f, -10f), 3f, hits, out _), "nothing behind");
        }

        // IsMissedHit

        [Test]
        public void IsMissedHit_AFastStepThatLostMuchOfItsSpeed()
        {
            var last = new Vector3(0f, 0f, 10f);

            Assert.IsTrue(TankPloughUseCase.IsMissedHit(true, last, 5f, 3f));
            Assert.IsFalse(TankPloughUseCase.IsMissedHit(true, last, 7f, 3f), "lost too little");
            Assert.IsFalse(TankPloughUseCase.IsMissedHit(false, last, 0f, 3f), "no step before");
            Assert.IsFalse(TankPloughUseCase.IsMissedHit(true, new Vector3(0f, 0f, 2f), 0f, 3f), "too slow before");
        }

        // TryGetBounce, Impact

        [Test]
        public void TryGetBounce_TheNoseIntoAFace_BouncesUpTheRamp()
        {
            var velocity = new Vector3(0f, 0f, 10f);

            Assert.IsTrue(TankPloughUseCase.TryGetBounce(new Vector3(0f, -0.3f, 1.5f), Vector3.back, Vector3.forward, velocity,
                _config, out Vector3 ramp, out float strength));

            Vector3 expected = TankPloughMath.RampAhead(velocity, _config.MaxRamp);
            Assert.That(Vector3.Distance(ramp, expected), Is.LessThan(1e-5f));
            Assert.That(strength, Is.EqualTo(TankPloughMath.Strength(-Vector3.Dot(velocity, expected), _config.MinClosing,
                _config.FullClosing)).Within(1e-6f));
            Assert.That(strength, Is.GreaterThan(0f));
        }

        [Test]
        public void TryGetBounce_NoneForTheBackHalf_ASlowTouchOrAGlance()
        {
            Assert.IsFalse(TankPloughUseCase.TryGetBounce(new Vector3(0f, -0.3f, -1.5f), Vector3.back, Vector3.forward,
                new Vector3(0f, 0f, 10f), _config, out _, out _), "the back half");
            Assert.IsFalse(TankPloughUseCase.TryGetBounce(new Vector3(0f, -0.3f, 1.5f), Vector3.back, Vector3.forward,
                new Vector3(0f, 0f, 1f), _config, out _, out _), "too slow into it");
            Assert.IsFalse(TankPloughUseCase.TryGetBounce(new Vector3(0f, -0.3f, 1.5f), Vector3.back, Vector3.forward,
                new Vector3(0f, 5f, 5f), _config, out _, out float strength), "already climbing off the ramp");
            Assert.That(strength, Is.EqualTo(0f));
        }

        [Test]
        public void Impact_IsOnTheSharedScale()
        {
            var velocity = new Vector3(0f, 0f, 12f);

            Assert.That(TankPloughUseCase.Impact(velocity, _config), Is.EqualTo(
                TankPloughMath.ImpactStrength(TankPloughMath.ImpactClosing(velocity), _config.ImpactScale)).Within(1e-6f));
            Assert.That(TankPloughUseCase.Impact(new Vector3(0f, 0f, 1f), _config), Is.EqualTo(0f));
        }

        // Bounce, HoldClimb, HasLanded, TryCapClimb

        [Test]
        public void Bounce_DeflectsTheHull_AndCapsTheClimbAtLeastAtTheHop()
        {
            BoxCollider hull = Hull();
            var body = hull.gameObject.AddComponent<Rigidbody>();
            body.useGravity = false;
            var velocity = new Vector3(0f, 0f, 10f);
            Vector3 ramp = TankPloughMath.RampAhead(velocity, _config.MaxRamp);

            float climb = TankPloughUseCase.Bounce(body, hull, velocity, ramp, 0.5f, _config);

            Vector3 deflected = TankPloughMath.Deflect(velocity, ramp, 0.5f, _config.SpeedLoss, _config.Deflect);
            Assert.That(Vector3.Distance(body.linearVelocity, deflected), Is.LessThan(1e-4f));
            Vector3 spin = TankPloughMath.NoseUpSpin(Vector3.zero, hull.transform.right, _config.PitchKick * 0.5f);
            Assert.That(Vector3.Distance(body.angularVelocity, spin), Is.LessThan(1e-4f), "the nose spins up");
            Assert.That(climb, Is.GreaterThanOrEqualTo(_config.Hop * 0.5f - 1e-6f));
        }

        [Test]
        public void HoldClimb_ANewCap_ThenOnlyRaised()
        {
            float cap = 0f, until = 0f;
            bool airborne = true;

            TankPloughUseCase.HoldClimb(1f, 2f, 0.6f, ref cap, ref until, ref airborne);
            Assert.That(cap, Is.EqualTo(2f));
            Assert.That(until, Is.EqualTo(1.6f).Within(1e-6f));
            Assert.IsFalse(airborne);

            TankPloughUseCase.HoldClimb(1.2f, 1f, 0.6f, ref cap, ref until, ref airborne);
            Assert.That(cap, Is.EqualTo(2f), "a lower one does not lower it");
            TankPloughUseCase.HoldClimb(1.3f, 3f, 0.6f, ref cap, ref until, ref airborne);
            Assert.That(cap, Is.EqualTo(3f));
            Assert.That(until, Is.EqualTo(1.6f).Within(1e-6f), "nor makes it last longer");
        }

        [Test]
        public void HasLanded_OnlyAfterBeingOffTheGround()
        {
            bool airborne = false;

            Assert.IsFalse(TankPloughUseCase.HasLanded(true, 4, ref airborne));
            Assert.IsFalse(TankPloughUseCase.HasLanded(true, 0, ref airborne));
            Assert.IsTrue(airborne);
            Assert.IsTrue(TankPloughUseCase.HasLanded(true, 2, ref airborne));
            Assert.IsFalse(TankPloughUseCase.HasLanded(false, 2, ref airborne), "no suspension to tell");
        }

        [Test]
        public void TryCapClimb_CutsOnlyTheClimb()
        {
            Assert.IsTrue(TankPloughUseCase.TryCapClimb(new Vector3(1f, 5f, 2f), 3f, out Vector3 capped));
            Assert.That(capped, Is.EqualTo(new Vector3(1f, 3f, 2f)));
            Assert.IsFalse(TankPloughUseCase.TryCapClimb(new Vector3(1f, 2f, 2f), 3f, out capped));
            Assert.That(capped, Is.EqualTo(new Vector3(1f, 2f, 2f)));
        }

        // PresetAt, NextPreset

        [Test]
        public void Presets_RoundAndRound_NoneWithoutAny()
        {
            TankPloughConfig other = ScriptableObject.CreateInstance<TankPloughConfig>();
            _objects.Add(other);
            var presets = new[] { _config, other };

            Assert.That(TankPloughUseCase.PresetAt(presets, 3), Is.SameAs(other));
            Assert.That(TankPloughUseCase.NextPreset(presets, 1), Is.EqualTo(0));
            Assert.IsNull(TankPloughUseCase.PresetAt(null, 0));
            Assert.IsNull(TankPloughUseCase.PresetAt(new TankPloughConfig[0], 0));
            Assert.That(TankPloughUseCase.NextPreset(null, 2), Is.EqualTo(2));
        }

        // Hit, TryRespond, ShouldShake, CapClimb

        private RaycastHit HitAhead(BoxCollider hull, float z)
        {
            GameObject wall = Make("Wall");
            wall.layer = PhysicsLayers.Ground;
            wall.transform.position = Origin + new Vector3(0f, 0f, z);
            wall.AddComponent<BoxCollider>().size = new Vector3(10f, 10f, 1f);
            Physics.SyncTransforms();
            var hits = new RaycastHit[8];
            Assert.IsTrue(TankPloughUseCase.Sweep(hull, new Vector3(0f, 0f, 10f), 3f, hits, out RaycastHit hit));
            return hit;
        }

        [Test]
        public void Hit_NoNoseHitOnTerrain_NoBiteNoBounce()
        {
            BoxCollider hull = Hull();
            var body = hull.gameObject.AddComponent<Rigidbody>();
            body.useGravity = false;
            RaycastHit hit = HitAhead(hull, 4f);
            var earth = new FakeEarth();
            var state = new TankPloughUseCase.PloughState { Time = 1f, LastDug = 10 };

            float impact = TankPloughUseCase.Hit(ref state, earth, body, hull, hit, new Vector3(0f, 0f, 10f), _config, true);

            Assert.That(impact, Is.EqualTo(0f));
            Assert.That(earth.Digs, Is.Empty);
            Assert.That(state.Impacts, Is.EqualTo(0));
            Assert.That(state.NextBite, Is.EqualTo(0f), "the bite timer untouched");
        }

        [Test]
        public void Hit_TooSlowIntoIt_NothingAtAll()
        {
            BoxCollider hull = Hull();
            var body = hull.gameObject.AddComponent<Rigidbody>();
            RaycastHit hit = HitAhead(hull, 4f);
            var state = new TankPloughUseCase.PloughState { Time = 1f, LastDug = 10 };

            Assert.That(TankPloughUseCase.Hit(ref state, new FakeEarth(), body, hull, hit, new Vector3(0f, 0f, 1f), _config, true),
                Is.EqualTo(0f));
            Assert.That(state.Impacts, Is.EqualTo(0));
        }

        [Test]
        public void TryRespond_OnlyAfterADig_OncePerCooldown()
        {
            var state = new TankPloughUseCase.PloughState { Time = 1f, LastDug = 0 };
            Assert.IsFalse(TankPloughUseCase.TryRespond(ref state, 0.3f), "nothing dug");

            state.LastDug = 5;
            Assert.IsTrue(TankPloughUseCase.TryRespond(ref state, 0.3f));
            Assert.That(state.Impacts, Is.EqualTo(1));
            Assert.That(state.NextResponse, Is.EqualTo(1.3f).Within(1e-6f));

            state.Time = 1.2f;
            Assert.IsFalse(TankPloughUseCase.TryRespond(ref state, 0.3f), "cooling down");
            state.Time = 1.3f;
            Assert.IsTrue(TankPloughUseCase.TryRespond(ref state, 0.3f));
            Assert.That(state.Impacts, Is.EqualTo(2));
        }

        [Test]
        public void ShouldShake_ADriversCamera_WhenThePresetShakes()
        {
            Assert.IsTrue(TankPloughUseCase.ShouldShake(true, _config));
            Assert.IsFalse(TankPloughUseCase.ShouldShake(false, _config));
            _config.ShakeStrength = 0f;
            Assert.IsFalse(TankPloughUseCase.ShouldShake(true, _config));
        }

        [Test]
        public void CapClimb_CutsTheClimb_UntilTheHullLandsAgain()
        {
            BoxCollider hull = Hull();
            var body = hull.gameObject.AddComponent<Rigidbody>();
            body.useGravity = false;
            body.linearVelocity = new Vector3(0f, 5f, 3f);
            var state = new TankPloughUseCase.PloughState { Climb = 2f, ClimbUntil = 1f };

            TankPloughUseCase.CapClimb(ref state, body, null);
            Assert.That(body.linearVelocity.y, Is.EqualTo(2f).Within(1e-5f));
            Assert.That(body.linearVelocity.z, Is.EqualTo(3f).Within(1e-5f));
            Assert.That(state.ClimbUntil, Is.EqualTo(1f));

            var mounts = new[] { hull.transform };
            var suspension = new TankSuspension(mounts, mounts, 0.3f, 1.5f, 0.3f, 0.5f, 0.5f) { GroundedCount = 1 };
            state.ClimbAirborne = true;
            TankPloughUseCase.CapClimb(ref state, body, suspension);
            Assert.That(state.ClimbUntil, Is.EqualTo(0f), "landed: the cap is over");
        }

        // RipChunk, ColorAt, WarmUp, FindGround

        [Test]
        public void RipChunk_DigsThreeAcrossTheNose_OnItsCentreLine()
        {
            BoxCollider hull = Hull();
            VoxelBody ground = Make("Ground").AddComponent<VoxelBody>();
            var earth = new FakeEarth();
            var velocity = new Vector3(0f, 0f, 10f);
            Vector3 ramp = TankPloughMath.RampAhead(velocity, _config.MaxRamp);
            Vector3 point = Origin + new Vector3(0.7f, -0.4f, 2f);

            int dug = TankPloughUseCase.RipChunk(earth, ground, hull, point, Vector3.back, velocity, ramp, 0.5f, _config,
                out int cubes, out bool thrown);

            Assert.That(dug, Is.EqualTo(30));
            Assert.That(earth.Digs.Count, Is.EqualTo(3));
            float radius = Mathf.Lerp(_config.BiteRadiusMin, _config.BiteRadiusMax, 0.5f);
            Assert.That(earth.Radii[0], Is.EqualTo(radius).Within(1e-6f));
            Assert.That(earth.Radii[1], Is.EqualTo(radius * 0.85f).Within(1e-6f));
            Assert.That(earth.Digs[0].x, Is.EqualTo(Origin.x).Within(1e-3f), "the middle dig on the centre line");
            Assert.That(earth.Digs[1].x - Origin.x, Is.EqualTo(Origin.x - earth.Digs[2].x).Within(1e-3f), "the sides alike");
            // A ground with no voxels to measure gives no volume: nothing is thrown.
            Assert.IsFalse(thrown);
            Assert.That(cubes, Is.EqualTo(0));
        }

        [Test]
        public void ColorAt_GroundWithNoColour_GivesTheFallback()
        {
            VoxelBody ground = Make("Ground").AddComponent<VoxelBody>();
            var fallback = new Color32(1, 2, 3, 255);

            Assert.That(TankPloughUseCase.ColorAt(ground, Origin, Vector3.up, 0.2f, fallback), Is.EqualTo(fallback));
        }

        [Test]
        public void WarmUp_NoTerrainReady_DoesNothing()
        {
            var earth = new FakeEarth();
            bool ready = false;
            foreach (VoxelBody body in VoxelWorld.Bodies)
                ready |= body != null && body.IsTerrain && body.IsCreated && body.SolidCount > 0;
            Assume.That(ready, Is.False, "a terrain body is loaded in the editor");

            Assert.IsFalse(TankPloughUseCase.WarmUp(earth, 1f));
            Assert.That(earth.Digs, Is.Empty);
            Assert.That(earth.Thrown, Is.EqualTo(0));
        }

        [Test]
        public void FindGround_NoTerrainThere_IsNone()
        {
            Assert.IsNull(TankPloughUseCase.FindGround(Origin + Vector3.up * 1000f));
        }
    }
}
