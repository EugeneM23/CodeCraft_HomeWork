using System.Collections.Generic;
using Game.Voxels;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>
    /// An armour-piercing shell traced through armour (ArmourShotUseCase.Trace): it misses, stops on the ground, glances
    /// off a steep plate, sticks in a thick one, punches through and strikes a module inside, and the far wall stops it.
    /// The tank is a TankArmour root with box-collider voxel bodies (Classify needs only the body), far from anything.
    /// </summary>
    public sealed class ArmourShotUseCaseTests
    {
        private static readonly Vector3 TankAt = new(3900f, 720f, -3900f);

        /// <summary>The shell's numbers: 125 mm, 88 mm; roll 0 gives exactly 125 mm.</summary>
        private static readonly ArmourShell Shell = new(125f, 88f);

        private readonly List<GameObject> _objects = new();
        private readonly List<ArmourHit> _hits = new();
        private readonly List<Vector3> _path = new();
        private TankArmourConfig _config;
        private Transform _tank;

        [SetUp]
        public void SetUp()
        {
            var tank = new GameObject("Tank");
            _objects.Add(tank);
            _tank = tank.transform;
            _tank.position = TankAt;
            TankArmour armour = tank.AddComponent<TankArmour>();
            _config = ScriptableObject.CreateInstance<TankArmourConfig>();
            _config.Set(ArmourRules.Default,
                new[] { new TankArmourConfig.Zone { name = "Ammo", part = "Ammo", kind = ArmourKind.Module, thickness = 0f } },
                40f);
            armour.Config = _config;

            // A 40 mm plate (the fallback) 0.2 m thick across the front, a 1 m module 0.6 m behind its front face, at x 0.
            Body("Hull", Vector3.zero, new Vector3(4f, 4f, 0.2f));
            Body("Ammo", new Vector3(0f, 0f, 0.8f), new Vector3(1f, 1f, 0.4f));
            Physics.SyncTransforms();
            _hits.Add(default);
            _path.Add(Vector3.one);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _objects)
                if (go != null)
                    Object.DestroyImmediate(go);
            _objects.Clear();
            _hits.Clear();
            _path.Clear();
            if (_config != null)
                Object.DestroyImmediate(_config);
        }

        private void Body(string name, Vector3 local, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_tank, false);
            go.transform.localPosition = local;
            go.AddComponent<VoxelBody>();
            go.AddComponent<BoxCollider>().size = size;
        }

        /// <summary>5 m in front of the hull, <paramref name="x"/> m aside (1.2: clear of the module).</summary>
        private static Vector3 Before(float x) => TankAt + new Vector3(x, 0f, -5f);

        private void Trace(Vector3 from, Vector3 direction, ArmourShell shell, int mask = ~0, bool explosive = false)
        {
            Physics.SyncTransforms();
            ArmourShotUseCase.Trace(from, direction, shell, 0f, _hits, _path, mask, explosive);
        }

        // ---------- Nothing struck ----------

        [Test]
        public void Miss_IsAStraightPathOfFullRange_AndNoHits()
        {
            Trace(Before(1.2f), Vector3.back, Shell);

            Assert.That(_hits, Is.Empty, "the lists are cleared first");
            Assert.That(_path.Count, Is.EqualTo(2));
            Assert.That(_path[0], Is.EqualTo(Before(1.2f)));
            Assert.That(Vector3.Distance(_path[1], Before(1.2f) + Vector3.back * ArmourShotUseCase.RANGE), Is.LessThan(1e-2f));
        }

        [Test]
        public void MaskWithoutTheTanksLayer_StrikesNothing()
        {
            Trace(Before(1.2f), Vector3.forward, Shell, mask: 0);

            Assert.That(_hits, Is.Empty);
            Assert.That(_path.Count, Is.EqualTo(2));
        }

        [Test]
        public void UnnormalisedDirection_IsNormalised()
        {
            Trace(Before(1.2f), Vector3.back * 7f, Shell);
            Assert.That(Vector3.Distance(_path[1], Before(1.2f) + Vector3.back * ArmourShotUseCase.RANGE), Is.LessThan(1e-2f));
        }

        // ---------- Not armour ----------

        [Test]
        public void Ground_StopsTheShell_AsANonArmourHit()
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _objects.Add(ground);
            ground.transform.position = TankAt + new Vector3(0f, 0f, -20f);
            Vector3 from = TankAt + new Vector3(0f, 0f, -25f);

            Trace(from, Vector3.forward, Shell);

            Assert.That(_hits.Count, Is.EqualTo(1));
            Assert.That(_hits[0].IsTerrain, Is.True);
            Assert.That(_hits[0].Zone, Is.Null);
            Assert.That(_hits[0].Result.Outcome, Is.EqualTo(ArmourOutcome.NoPenetration));
            Assert.That(_hits[0].Result.Penetration, Is.EqualTo(125f));
            Assert.That(_hits[0].Distance, Is.EqualTo(4.5f).Within(1e-3f));
            Assert.That(_path.Count, Is.EqualTo(2));
            Assert.That(_path[1].z, Is.EqualTo(TankAt.z - 20.5f).Within(1e-3f));
        }

        // ---------- The plate ----------

        [Test]
        public void HeadOn_PunchesThrough_AndIsSpentAShortWayInside()
        {
            Trace(Before(1.2f), Vector3.forward, Shell);

            Assert.That(_hits.Count, Is.EqualTo(1));
            ArmourHit hit = _hits[0];
            Assert.That(hit.Result.Outcome, Is.EqualTo(ArmourOutcome.Penetration));
            Assert.That(hit.Result.Remaining, Is.EqualTo(85f).Within(0.01f), "125 mm less the 40 mm plate");
            Assert.That(hit.Zone, Is.EqualTo("Tank"), "no zone of its own: the part's name");
            Assert.That(hit.Armour, Is.Not.Null);
            Assert.That(hit.Distance, Is.EqualTo(4.9f).Within(1e-3f));
            Assert.That(Vector3.Angle(hit.Normal, Vector3.back), Is.LessThan(1f));

            Assert.That(_path.Count, Is.EqualTo(3));
            Assert.That(_path[1].z, Is.EqualTo(TankAt.z - 0.1f).Within(1e-3f));
            Assert.That(Vector3.Distance(_path[1], _path[2]), Is.EqualTo(ArmourShotUseCase.INSIDE_REACH + 0.01f).Within(1e-3f));
        }

        [Test]
        public void Inside_TheFarWall_StopsIt_Unreported()
        {
            Body("Rear", new Vector3(0f, 0f, 1.5f), new Vector3(4f, 4f, 0.2f));
            Trace(Before(1.2f), Vector3.forward, Shell);

            Assert.That(_hits.Count, Is.EqualTo(1));
            Assert.That(_path.Count, Is.EqualTo(3));
            Assert.That(_path[2].z, Is.EqualTo(TankAt.z + 1.4f).Within(1e-3f), "ends on the far wall's inner face");
        }

        [Test]
        public void HeadOn_TooThick_Holds()
        {
            Trace(Before(1.2f), Vector3.forward, new ArmourShell(30f, 88f));

            Assert.That(_hits.Count, Is.EqualTo(1));
            Assert.That(_hits[0].Result.Outcome, Is.EqualTo(ArmourOutcome.NoPenetration));
            Assert.That(_hits[0].Result.Remaining, Is.EqualTo(0f));
            Assert.That(_path.Count, Is.EqualTo(2));
        }

        [Test]
        public void Module_BehindThePlate_IsStruck_AndTheShellGoesOn()
        {
            Trace(Before(0f), Vector3.forward, Shell);

            Assert.That(_hits.Count, Is.EqualTo(2));
            Assert.That(_hits[0].Result.Outcome, Is.EqualTo(ArmourOutcome.Penetration));
            Assert.That(_hits[1].Result.Outcome, Is.EqualTo(ArmourOutcome.ModuleHit));
            Assert.That(_hits[1].Zone, Is.EqualTo("Ammo"));
            Assert.That(_hits[1].Kind, Is.EqualTo(ArmourKind.Module));
            Assert.That(_hits[1].Result.Remaining, Is.EqualTo(85f).Within(0.01f), "a module costs nothing");
            Assert.That(_path.Count, Is.EqualTo(4));
            Assert.That(Vector3.Distance(_path[1], _path[3]), Is.EqualTo(ArmourShotUseCase.INSIDE_REACH + 0.01f).Within(0.02f),
                "still spent within its reach inside");
        }

        // ---------- Ricochet ----------

        /// <summary>A path <paramref name="degrees"/> from the plate's normal (-z), along +x.</summary>
        private static Vector3 AtAngle(float degrees) =>
            new Vector3(Mathf.Sin(degrees * Mathf.Deg2Rad), 0f, Mathf.Cos(degrees * Mathf.Deg2Rad));

        [Test]
        public void Graze_GlancesOff_AndFliesOnAlongTheReflection()
        {
            Vector3 dir = AtAngle(80f);
            Vector3 point = TankAt + new Vector3(-0.5f, 0f, -0.1f);
            Trace(point - dir * 5f, dir, Shell);

            Assert.That(_hits.Count, Is.EqualTo(1));
            Assert.That(_hits[0].Result.Outcome, Is.EqualTo(ArmourOutcome.Ricochet));
            Assert.That(_hits[0].Result.Angle, Is.EqualTo(80f).Within(0.5f));
            Assert.That(_hits[0].Result.Remaining, Is.EqualTo(125f * ArmourRules.Default.ricochetKeep).Within(0.01f));
            Assert.That(_path.Count, Is.EqualTo(3));
            Vector3 away = (_path[2] - _path[1]).normalized;
            Assert.That(Vector3.Angle(away, Vector3.Reflect(dir, Vector3.back)), Is.LessThan(1f));
        }

        [Test]
        public void Explosive_NeverGlancesOff_AndStopsOnTheFirstPlate()
        {
            Vector3 dir = AtAngle(80f);
            Vector3 point = TankAt + new Vector3(-0.5f, 0f, -0.1f);
            Trace(point - dir * 5f, dir, Shell, explosive: true);

            Assert.That(_hits.Count, Is.EqualTo(1));
            Assert.That(_hits[0].Result.Outcome, Is.Not.EqualTo(ArmourOutcome.Ricochet));
            Assert.That(_path.Count, Is.EqualTo(2));
        }

        [Test]
        public void Explosive_HeadOn_StopsEvenWhenItPenetrates()
        {
            Trace(Before(0f), Vector3.forward, Shell, explosive: true);

            Assert.That(_hits.Count, Is.EqualTo(1), "no module hit behind");
            Assert.That(_hits[0].Result.Outcome, Is.EqualTo(ArmourOutcome.Penetration));
            Assert.That(_path.Count, Is.EqualTo(2));
        }
    }
}
