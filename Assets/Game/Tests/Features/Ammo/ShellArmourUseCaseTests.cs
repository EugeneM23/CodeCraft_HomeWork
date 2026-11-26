using System.Collections.Generic;
using Atomic.Elements;
using Atomic.Entities;
using Game.Voxels;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>
    /// A real armour-piercing shell striking an armoured tank (ShellArmourUseCase.Resolve): not armour, a ricochet, a
    /// plate that holds, a penetration, a module inside, the far wall. The tank is a TankArmour root with box-collider
    /// voxel bodies (no grid: Classify needs only the body, and a punch into an empty body is a no-op), far from anything.
    /// </summary>
    public sealed class ShellArmourUseCaseTests
    {
        private static readonly Vector3 TankAt = new(-3700f, 640f, 3700f);

        /// <summary>The hull plate's front face (z), facing -z: 0.2 m thick, centred on the tank.</summary>
        private static readonly Vector3 Front = TankAt + new Vector3(0f, 0f, -0.1f);

        private readonly List<GameObject> _objects = new();
        private sealed class TestContext : Entity, IGameContext
        {
        }

        private readonly List<ArmourHit> _reported = new();
        private readonly TestContext _context = new();
        private Subscription<ArmourHit> _listener;
        private TankArmour _armour;
        private TankArmourConfig _config;
        private Collider _hull;
        private Collider _module;

        [SetUp]
        public void SetUp()
        {
            TearDown();
            var tank = new GameObject("Tank");
            _objects.Add(tank);
            tank.transform.position = TankAt;
            _armour = tank.AddComponent<TankArmour>();
            _config = ScriptableObject.CreateInstance<TankArmourConfig>();
            _config.Set(ArmourRules.Default,
                new[] { new TankArmourConfig.Zone { name = "Ammo", part = "Ammo", kind = ArmourKind.Module, thickness = 0f } },
                40f);
            _armour.Config = _config;

            _hull = Body("Hull", tank.transform, Vector3.zero, new Vector3(4f, 4f, 0.2f));
            _module = Body("Ammo", tank.transform, new Vector3(0f, 0f, 0.8f), new Vector3(1f, 1f, 0.4f));
            Physics.SyncTransforms();
            _listener = TankArmourEventsUseCase.Hit(_context).Subscribe(_reported.Add);
        }

        [TearDown]
        public void TearDown()
        {
            _listener.Dispose();
            _reported.Clear();
            foreach (GameObject go in _objects)
                if (go != null)
                    Object.DestroyImmediate(go);
            _objects.Clear();
            if (_config != null)
                Object.DestroyImmediate(_config);
            GameObject sparks = GameObject.Find("<VoxelSparks>");
            if (sparks != null)
                Object.DestroyImmediate(sparks);
        }

        private static Collider Body(string name, Transform parent, Vector3 local, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.AddComponent<VoxelBody>();
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.size = size;
            return box;
        }

        private IEntity Shell(ShellKind? kind, Vector3 direction, int ricochets = 0)
        {
            var go = new GameObject("Shell");
            _objects.Add(go);
            go.transform.position = Front - direction.normalized;
            IEntity shell = new Entity();
            shell.AddGameObject(go);
            shell.AddTransform(go.transform);
            shell.AddMoveDirection(new ReactiveVector3(direction.normalized));
            shell.AddMoveSpeed(new ReactiveFloat(95f));
            shell.AddRicochetCount(ricochets);
            if (kind.HasValue)
                shell.AddShellAmmoKind(new Variable<ShellKind>(kind.Value));
            return shell;
        }

        /// <summary>A path <paramref name="degrees"/> from the plate's normal (-z), along +x.</summary>
        private static Vector3 AtAngle(float degrees) =>
            new Vector3(Mathf.Sin(degrees * Mathf.Deg2Rad), 0f, Mathf.Cos(degrees * Mathf.Deg2Rad));

        private static ShellAmmo Ap => TankAmmoConfig.Load().Get(ShellKind.ArmourPiercing);

        // ---------- Not armour ----------

        [Test]
        public void HighExplosiveOrUntypedShell_IsNotArmoursBusiness()
        {
            ShellArmourUseCase.State state = ShellArmourUseCase.State.Fresh;
            Assert.That(ShellArmourUseCase.Resolve(_context, Shell(ShellKind.HighExplosive, Vector3.forward), _hull, Front, Vector3.back,
                TankAmmoConfig.Load(), null, ref state), Is.EqualTo(ShellArmourUseCase.Step.NotArmour));
            Assert.That(ShellArmourUseCase.Resolve(_context, Shell(null, Vector3.forward), _hull, Front, Vector3.back, TankAmmoConfig.Load(), null, ref state),
                Is.EqualTo(ShellArmourUseCase.Step.NotArmour));
            Assert.That(state.Penetration, Is.LessThan(0f), "nothing rolled");
            Assert.That(_reported, Is.Empty);
        }

        [Test]
        public void NoCollider_OrOneWithoutATank_IsNotArmour()
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _objects.Add(wall);
            wall.transform.position = TankAt + new Vector3(20f, 0f, 0f);
            Physics.SyncTransforms();
            IEntity shell = Shell(ShellKind.ArmourPiercing, Vector3.forward);

            ShellArmourUseCase.State state = ShellArmourUseCase.State.Fresh;
            Assert.That(ShellArmourUseCase.Resolve(_context, shell, null, Front, Vector3.back, TankAmmoConfig.Load(), null, ref state),
                Is.EqualTo(ShellArmourUseCase.Step.NotArmour));
            Assert.That(ShellArmourUseCase.Resolve(_context, shell, wall.GetComponent<Collider>(), wall.transform.position, Vector3.back,
                TankAmmoConfig.Load(), null, ref state), Is.EqualTo(ShellArmourUseCase.Step.NotArmour));
            Assert.That(_reported, Is.Empty);
        }

        [Test]
        public void ColliderOfTheTankThatIsNoVoxelBody_IsNotArmour()
        {
            var plain = new GameObject("Plain");
            plain.transform.SetParent(_armour.transform, false);
            plain.transform.localPosition = new Vector3(0f, 6f, 0f);
            BoxCollider box = plain.AddComponent<BoxCollider>();
            Physics.SyncTransforms();

            ShellArmourUseCase.State state = ShellArmourUseCase.State.Fresh;
            Assert.That(ShellArmourUseCase.Resolve(_context, Shell(ShellKind.ArmourPiercing, Vector3.forward), box,
                plain.transform.position + new Vector3(0f, 0f, -0.5f), Vector3.back, TankAmmoConfig.Load(), null, ref state),
                Is.EqualTo(ShellArmourUseCase.Step.NotArmour));
            Assert.That(_reported, Is.Empty);
        }

        // ---------- The plate ----------

        [Test]
        public void HeadOn_FreshShell_PunchesThrough_AndIsInsideTheTank()
        {
            ShellArmourUseCase.State state = ShellArmourUseCase.State.Fresh;
            ShellArmourUseCase.Step step = ShellArmourUseCase.Resolve(_context, Shell(ShellKind.ArmourPiercing, Vector3.forward), _hull,
                Front, Vector3.back, TankAmmoConfig.Load(), null, ref state);

            Assert.That(step, Is.EqualTo(ShellArmourUseCase.Step.PassedOn));
            Assert.That(state.Inside, Is.SameAs(_armour));
            Assert.That(Vector3.Distance(state.Entry, Front), Is.LessThan(1e-4f));
            // Rolled within ±8 % of the type's penetration, less the 40 mm plate.
            Assert.That(state.Penetration, Is.InRange(Ap.penetration * 0.92f - 40f - 0.01f, Ap.penetration * 1.08f - 40f + 0.01f));
            Assert.That(_reported.Count, Is.EqualTo(1));
            Assert.That(_reported[0].Result.Outcome, Is.EqualTo(ArmourOutcome.Penetration));
            Assert.That(_reported[0].Armour, Is.SameAs(_armour));
            Assert.That(_reported[0].Zone, Is.EqualTo("Tank"), "no zone of its own: the part's name, the fallback plate");
        }

        [Test]
        public void PenetrationAlreadyRolled_IsNotRolledAgain()
        {
            var state = new ShellArmourUseCase.State { Penetration = 100f };
            ShellArmourUseCase.Resolve(_context, Shell(ShellKind.ArmourPiercing, Vector3.forward), _hull, Front, Vector3.back, TankAmmoConfig.Load(), null, ref state);
            Assert.That(state.Penetration, Is.EqualTo(60f).Within(0.01f), "100 mm less the 40 mm plate head-on");
        }

        [Test]
        public void SpentShell_StopsInThePlate()
        {
            var state = new ShellArmourUseCase.State { Penetration = 30f };
            ShellArmourUseCase.Step step = ShellArmourUseCase.Resolve(_context, Shell(ShellKind.ArmourPiercing, Vector3.forward), _hull,
                Front, Vector3.back, TankAmmoConfig.Load(), null, ref state);

            Assert.That(step, Is.EqualTo(ShellArmourUseCase.Step.Stopped));
            Assert.That(state.Inside, Is.Null);
            Assert.That(_reported.Count, Is.EqualTo(1));
            Assert.That(_reported[0].Result.Outcome, Is.EqualTo(ArmourOutcome.NoPenetration));
        }

        [Test]
        public void Graze_GlancesOff_ReflectedAndWeaker()
        {
            Vector3 dir = AtAngle(80f);
            IEntity shell = Shell(ShellKind.ArmourPiercing, dir);
            var state = new ShellArmourUseCase.State { Penetration = 100f };
            ShellArmourUseCase.Step step = ShellArmourUseCase.Resolve(_context, shell, _hull, Front, Vector3.back, TankAmmoConfig.Load(), null, ref state);

            Assert.That(step, Is.EqualTo(ShellArmourUseCase.Step.Ricocheted));
            Assert.That(state.Penetration, Is.EqualTo(100f * ArmourRules.Default.ricochetKeep).Within(0.01f));
            Assert.That(shell.GetRicochetCount(), Is.EqualTo(1));
            Vector3 after = shell.GetMoveDirection().Value;
            Assert.That(after.z, Is.LessThan(0f), "it flies back off the plate");
            Assert.That(Vector3.Angle(after, Vector3.Reflect(dir, Vector3.back)), Is.LessThan(1f));
            Assert.That(shell.GetMoveSpeed().Value, Is.EqualTo(95f * Ap.ricochetSpeedKeep).Within(1e-3f));
            Assert.That(_reported[0].Result.Outcome, Is.EqualTo(ArmourOutcome.Ricochet));
        }

        [Test]
        public void Graze_WithNoRicochetsLeft_Stops()
        {
            Vector3 dir = AtAngle(80f);
            IEntity shell = Shell(ShellKind.ArmourPiercing, dir, Ap.maxRicochets);
            var state = new ShellArmourUseCase.State { Penetration = 100f };
            ShellArmourUseCase.Step step = ShellArmourUseCase.Resolve(_context, shell, _hull, Front, Vector3.back, TankAmmoConfig.Load(), null, ref state);

            Assert.That(step, Is.EqualTo(ShellArmourUseCase.Step.Stopped));
            Assert.That(shell.GetRicochetCount(), Is.EqualTo(Ap.maxRicochets), "no ricochet counted");
            Assert.That(Vector3.Angle(shell.GetMoveDirection().Value, dir), Is.LessThan(1e-3f), "not turned");
        }

        // ---------- Inside ----------

        [Test]
        public void ModuleInside_IsHit_AndTheShellGoesOn()
        {
            Vector3 face = TankAt + new Vector3(0f, 0f, 0.6f);
            var state = new ShellArmourUseCase.State { Penetration = 80f, Inside = _armour, Entry = Front };
            ShellArmourUseCase.Step step = ShellArmourUseCase.Resolve(_context, Shell(ShellKind.ArmourPiercing, Vector3.forward), _module,
                face, Vector3.back, TankAmmoConfig.Load(), null, ref state);

            Assert.That(step, Is.EqualTo(ShellArmourUseCase.Step.PassedOn));
            Assert.That(state.Penetration, Is.EqualTo(80f), "a module costs no penetration");
            Assert.That(_reported[0].Result.Outcome, Is.EqualTo(ArmourOutcome.ModuleHit));
            Assert.That(_armour.ModuleHits.TryGetValue("Ammo", out int hits), Is.True);
            Assert.That(hits, Is.EqualTo(1));
        }

        [Test]
        public void Inside_ThePlateItJustCameThrough_LetsItBy()
        {
            var state = new ShellArmourUseCase.State { Penetration = 80f, Inside = _armour, Entry = Front };
            Vector3 farFace = Front + new Vector3(0f, 0f, 0.2f);
            ShellArmourUseCase.Step step = ShellArmourUseCase.Resolve(_context, Shell(ShellKind.ArmourPiercing, Vector3.forward), _hull,
                farFace, Vector3.forward, TankAmmoConfig.Load(), null, ref state);

            Assert.That(step, Is.EqualTo(ShellArmourUseCase.Step.PassedOn));
            Assert.That(_reported, Is.Empty, "not reported again");
        }

        [Test]
        public void Inside_TheFarWall_StopsIt()
        {
            var state = new ShellArmourUseCase.State { Penetration = 80f, Inside = _armour, Entry = Front - new Vector3(0f, 0f, 2f) };
            ShellArmourUseCase.Step step = ShellArmourUseCase.Resolve(_context, Shell(ShellKind.ArmourPiercing, Vector3.forward), _hull,
                Front, Vector3.back, TankAmmoConfig.Load(), null, ref state);

            Assert.That(step, Is.EqualTo(ShellArmourUseCase.Step.Stopped));
            Assert.That(_reported, Is.Empty);
        }
    }
}
