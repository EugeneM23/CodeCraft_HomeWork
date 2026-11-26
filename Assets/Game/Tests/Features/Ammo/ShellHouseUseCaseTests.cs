using System;
using System.Collections.Generic;
using System.Reflection;
using Atomic.Elements;
using Atomic.Entities;
using Game.Voxels;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Tests
{
    /// <summary>
    /// An armour-piercing shell through a house (ShellHouseUseCase): which bodies are houses, a wall measured along
    /// the shot in the body's voxels, and the shell going through it, stopping in it or being let by. The house is a
    /// bare voxel grid (no chunks are built in Edit Mode, so the bites are skipped: Application.isPlaying is false).
    /// </summary>
    public sealed class ShellHouseUseCaseTests
    {
        private const float VOXEL = 0.1f;
        private const byte BRICK = 1;
        private const byte PIER = 2;

        private static readonly Vector3 HouseAt = new(-4100f, 300f, 4100f);

        private static readonly MethodInfo OnDestroy =
            typeof(VoxelBody).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic);

        private readonly List<VoxelBody> _bodies = new();
        private readonly List<GameObject> _objects = new();
        private Material _material;

        [SetUp]
        public void SetUp() => _material = new Material(Shader.Find("Hidden/InternalErrorShader"));

        [TearDown]
        public void TearDown()
        {
            // Edit Mode sends a body no OnDestroy: its grid and tables are let go by hand, or they leak.
            foreach (VoxelBody body in _bodies)
                if (body != null)
                    OnDestroy.Invoke(body, null);
            _bodies.Clear();
            foreach (GameObject go in _objects)
                if (go != null)
                    Object.DestroyImmediate(go);
            _objects.Clear();
            if (_material != null)
                Object.DestroyImmediate(_material);
        }

        /// <summary>
        /// 3 × 1 × 1 m: a 0.4 m brick wall at x 0..0.4, air to 1.0, a 0.2 m load-bearing pier at 1.0..1.2, air beyond.
        /// </summary>
        private VoxelBody House(float scale = 1f, bool terrain = false) =>
            Spawn(new int3(30, 10, 10), p => p.x < 4 ? BRICK : (p.x >= 10 && p.x < 12) ? PIER : (byte)0, scale, terrain);

        /// <summary>4 m of solid brick along x: deeper than a shell measures.</summary>
        private VoxelBody Block() => Spawn(new int3(40, 10, 10), _ => BRICK, 1f, false);

        private VoxelBody Spawn(int3 size, Func<int3, byte> fill, float scale, bool terrain, bool strength = true)
        {
            var go = new GameObject("House");
            _objects.Add(go);
            go.transform.position = HouseAt;
            go.transform.localScale = Vector3.one * scale;
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.center = (Vector3)(float3)size * (VOXEL * 0.5f);
            box.size = (Vector3)(float3)size * VOXEL;

            var voxels = new NativeArray<byte>(size.x * size.y * size.z, Allocator.Persistent);
            for (int z = 0; z < size.z; z++)
            for (int y = 0; y < size.y; y++)
            for (int x = 0; x < size.x; x++)
                voxels[x + size.x * (y + size.y * z)] = fill(new int3(x, y, z));
            var palette = new NativeArray<Color32>(256, Allocator.Persistent);
            palette[BRICK] = new Color32(150, 60, 40, 255);
            palette[PIER] = new Color32(90, 90, 90, 255);
            VoxelBodySettings settings = VoxelBodySettings.Default(VOXEL);
            settings.Anchor = VoxelAnchor.Ground;
            settings.Terrain = terrain;
            settings.Material = _material;

            VoxelBody body = go.AddComponent<VoxelBody>();
            _bodies.Add(body);
            body.Init(size, voxels, palette, settings);
            if (strength)
            {
                var strengths = new NativeArray<float3>(256, Allocator.Persistent);
                for (int i = 0; i < strengths.Length; i++)
                    strengths[i] = new float3(100000f, 100000f, 4f);
                body.SetStrength(strengths);
                var hardness = new NativeArray<float>(256, Allocator.Persistent);
                for (int i = 0; i < hardness.Length; i++)
                    hardness[i] = 1f;
                hardness[PIER] = ShellHouseUseCase.HARD_COST;
                body.SetHardness(hardness);
            }

            return body;
        }

        /// <summary>A point <paramref name="x"/> m into the house along x, in the middle of a voxel row.</summary>
        private static Vector3 At(float x, float scale = 1f) => HouseAt + new Vector3(x, 0.55f, 0.55f) * scale;

        private IEntity Shell(ShellKind? kind, Vector3 point, Vector3 direction, float? speed = 95f)
        {
            var go = new GameObject("Shell");
            _objects.Add(go);
            go.transform.position = point - direction.normalized * 0.1f;
            IEntity shell = new Entity();
            shell.AddGameObject(go);
            shell.AddTransform(go.transform);
            shell.AddMoveDirection(new ReactiveVector3(direction));
            if (speed.HasValue)
                shell.AddMoveSpeed(new ReactiveFloat(speed.Value));
            if (kind.HasValue)
                shell.AddShellAmmoKind(new Variable<ShellKind>(kind.Value));
            return shell;
        }

        private static ShellAmmo Ap => TankAmmoConfig.Load().Get(ShellKind.ArmourPiercing);

        private static ShellHouseUseCase.Step Resolve(IEntity shell, Collider collider, Vector3 point, ref float penetration,
            out Vector3 exit) =>
            ShellHouseUseCase.Resolve(shell, collider, point, TankAmmoConfig.Load(), null, ref penetration, out exit);

        // ---------- IsHouse ----------

        [Test]
        public void IsHouse_ABuildingWithAStrengthTable()
        {
            Assert.That(ShellHouseUseCase.IsHouse(House()), Is.True);
        }

        [Test]
        public void IsHouse_NotNull_NorABodyWithoutStrength_NorTheGround()
        {
            Assert.That(ShellHouseUseCase.IsHouse(null), Is.False);
            Assert.That(ShellHouseUseCase.IsHouse(Spawn(new int3(4, 4, 4), _ => BRICK, 1f, false, strength: false)), Is.False);
            Assert.That(ShellHouseUseCase.IsHouse(House(terrain: true)), Is.False);
        }

        // ---------- Measure ----------

        [Test]
        public void Measure_AWall_ToItsFarFace()
        {
            ShellHouseUseCase.Wall wall = ShellHouseUseCase.Measure(House(), At(0f), Vector3.right);

            Assert.That(wall.Solid, Is.True);
            Assert.That(wall.Through, Is.True);
            Assert.That(wall.Thickness, Is.EqualTo(0.4f).Within(1e-3f));
            Assert.That(wall.Hard, Is.EqualTo(0f));
            Assert.That(wall.Depth, Is.EqualTo(0.4f).Within(1e-3f));
        }

        [Test]
        public void Measure_FromTheOtherSide_IsTheSameWall()
        {
            ShellHouseUseCase.Wall wall = ShellHouseUseCase.Measure(House(), At(0.4f), Vector3.left);

            Assert.That(wall.Through, Is.True);
            Assert.That(wall.Thickness, Is.EqualTo(0.4f).Within(1e-3f));
            Assert.That(wall.Depth, Is.EqualTo(0.4f).Within(1e-3f));
        }

        [Test]
        public void Measure_APier_CountsItLoadBearing()
        {
            ShellHouseUseCase.Wall wall = ShellHouseUseCase.Measure(House(), At(1f), Vector3.right);

            Assert.That(wall.Through, Is.True);
            Assert.That(wall.Thickness, Is.EqualTo(0.2f).Within(1e-3f));
            Assert.That(wall.Hard, Is.EqualTo(wall.Thickness).Within(1e-4f));
            Assert.That(wall.Depth, Is.EqualTo(0.2f).Within(1e-3f));
        }

        [Test]
        public void Measure_NothingBehindTheStruckPoint_IsNotSolid()
        {
            ShellHouseUseCase.Wall wall = ShellHouseUseCase.Measure(House(), At(0.5f), Vector3.right);

            Assert.That(wall.Solid, Is.False);
            Assert.That(wall.Through, Is.False);
            Assert.That(wall.Thickness, Is.EqualTo(0f));
        }

        [Test]
        public void Measure_SolidDeeperThanMaxDepth_IsNotThrough()
        {
            ShellHouseUseCase.Wall wall = ShellHouseUseCase.Measure(Block(), At(0f), Vector3.right);

            Assert.That(wall.Solid, Is.True);
            Assert.That(wall.Through, Is.False);
            Assert.That(wall.Depth, Is.EqualTo(ShellHouseUseCase.MAX_DEPTH));
            Assert.That(wall.Thickness, Is.EqualTo(ShellHouseUseCase.MAX_DEPTH).Within(0.06f));
        }

        [Test]
        public void Measure_AScaledHouse_InWorldMetres()
        {
            ShellHouseUseCase.Wall wall = ShellHouseUseCase.Measure(House(2f), At(0f, 2f), Vector3.right);

            Assert.That(wall.Through, Is.True);
            Assert.That(wall.Thickness, Is.EqualTo(0.8f).Within(2e-3f));
            Assert.That(wall.Depth, Is.EqualTo(0.8f).Within(2e-3f));
        }

        // ---------- Resolve: not a house ----------

        [Test]
        public void Resolve_NotAnArmourPiercingShell_IsNotAHouse()
        {
            VoxelBody house = House();
            Collider collider = house.GetComponent<Collider>();
            float penetration = -1f;

            Assert.That(Resolve(Shell(null, At(0f), Vector3.right), collider, At(0f), ref penetration, out Vector3 exit),
                Is.EqualTo(ShellHouseUseCase.Step.NotAHouse), "an untyped bullet");
            Assert.That(exit, Is.EqualTo(At(0f)));
            Assert.That(Resolve(Shell(ShellKind.HighExplosive, At(0f), Vector3.right), collider, At(0f), ref penetration, out _),
                Is.EqualTo(ShellHouseUseCase.Step.NotAHouse), "HE bursts on the wall");
            Assert.That(penetration, Is.EqualTo(-1f), "nothing rolled");
        }

        [Test]
        public void Resolve_NoColliderOrNoHouse_IsNotAHouse()
        {
            IEntity shell = Shell(ShellKind.ArmourPiercing, At(0f), Vector3.right);
            float penetration = -1f;

            Assert.That(Resolve(shell, null, At(0f), ref penetration, out _), Is.EqualTo(ShellHouseUseCase.Step.NotAHouse));
            Collider ground = House(terrain: true).GetComponent<Collider>();
            Assert.That(Resolve(shell, ground, At(0f), ref penetration, out _), Is.EqualTo(ShellHouseUseCase.Step.NotAHouse));
            Assert.That(penetration, Is.EqualTo(-1f));
        }

        [Test]
        public void Resolve_AShellGoingNowhere_IsNotAHouse()
        {
            float penetration = -1f;
            Assert.That(Resolve(Shell(ShellKind.ArmourPiercing, At(0f), Vector3.zero), House().GetComponent<Collider>(), At(0f),
                ref penetration, out _), Is.EqualTo(ShellHouseUseCase.Step.NotAHouse));
        }

        // ---------- Resolve: hollow ----------

        [Test]
        public void Resolve_NoVoxelsBehindThePoint_LetsItBy()
        {
            float penetration = -1f;
            Assert.That(Resolve(Shell(ShellKind.ArmourPiercing, At(0.5f), Vector3.right), House().GetComponent<Collider>(),
                At(0.5f), ref penetration, out _), Is.EqualTo(ShellHouseUseCase.Step.Hollow));
            Assert.That(penetration, Is.EqualTo(-1f), "nothing rolled for a hole");
        }

        [Test]
        public void Resolve_StruckBehindTheShell_LetsItBy()
        {
            IEntity shell = Shell(ShellKind.ArmourPiercing, At(0f), Vector3.right);
            shell.GetTransform().position = At(0f) + Vector3.right;
            float penetration = 100f;

            Assert.That(Resolve(shell, House().GetComponent<Collider>(), At(0f), ref penetration, out _),
                Is.EqualTo(ShellHouseUseCase.Step.Hollow));
            Assert.That(penetration, Is.EqualTo(100f));
        }

        // ---------- Resolve: through or stopped ----------

        [Test]
        public void Resolve_ThroughAWall_CostsPenetrationAndSpeed_AndPutsTheShellPastIt()
        {
            IEntity shell = Shell(ShellKind.ArmourPiercing, At(0f), Vector3.right);
            float penetration = 100f;
            ShellHouseUseCase.Step step = Resolve(shell, House().GetComponent<Collider>(), At(0f), ref penetration,
                out Vector3 exit);

            Assert.That(step, Is.EqualTo(ShellHouseUseCase.Step.PassedThrough));
            Assert.That(penetration, Is.EqualTo(100f - 0.4f * Ap.wallCost).Within(0.05f));
            Assert.That(shell.GetMoveSpeed().Value, Is.EqualTo(95f * (1f - Ap.wallSlow * 0.4f)).Within(0.05f));
            Assert.That(Vector3.Distance(exit, At(0.4f)), Is.LessThan(1e-3f));
        }

        [Test]
        public void Resolve_AFreshShell_RollsItsPenetration()
        {
            float penetration = -1f;
            ShellHouseUseCase.Step step = Resolve(Shell(ShellKind.ArmourPiercing, At(0f), Vector3.right),
                House().GetComponent<Collider>(), At(0f), ref penetration, out _);

            Assert.That(step, Is.EqualTo(ShellHouseUseCase.Step.PassedThrough));
            float cost = 0.4f * Ap.wallCost;
            Assert.That(penetration, Is.InRange(Ap.penetration * 0.92f - cost - 0.05f, Ap.penetration * 1.08f - cost + 0.05f));
        }

        [Test]
        public void Resolve_WithoutASpeed_UsesTheTypesSpeed()
        {
            float penetration = 100f;
            Assert.That(Resolve(Shell(ShellKind.ArmourPiercing, At(0f), Vector3.right, null), House().GetComponent<Collider>(),
                At(0f), ref penetration, out _), Is.EqualTo(ShellHouseUseCase.Step.PassedThrough));
        }

        [Test]
        public void Resolve_SpentShell_StopsInTheWall()
        {
            IEntity shell = Shell(ShellKind.ArmourPiercing, At(0f), Vector3.right);
            float penetration = 10f;
            ShellHouseUseCase.Step step = Resolve(shell, House().GetComponent<Collider>(), At(0f), ref penetration,
                out Vector3 exit);

            Assert.That(step, Is.EqualTo(ShellHouseUseCase.Step.Stopped));
            Assert.That(penetration, Is.EqualTo(10f), "spent: left as it was");
            Assert.That(shell.GetMoveSpeed().Value, Is.EqualTo(95f));
            Assert.That(exit, Is.EqualTo(At(0f)));
        }

        [Test]
        public void Resolve_TooSlowAfterTheWall_Stops()
        {
            // 35 m/s × (1 - 0.5 × 0.4) = 28 m/s, under MIN_SPEED.
            float penetration = 100f;
            Assert.That(Resolve(Shell(ShellKind.ArmourPiercing, At(0f), Vector3.right, 35f), House().GetComponent<Collider>(),
                At(0f), ref penetration, out _), Is.EqualTo(ShellHouseUseCase.Step.Stopped));
            Assert.That(penetration, Is.EqualTo(100f));
        }

        [Test]
        public void Resolve_APier_StopsTheShell()
        {
            float penetration = Ap.penetration;
            Assert.That(Resolve(Shell(ShellKind.ArmourPiercing, At(1f), Vector3.right), House().GetComponent<Collider>(),
                At(1f), ref penetration, out _), Is.EqualTo(ShellHouseUseCase.Step.Stopped));
        }

        [Test]
        public void Resolve_SolidDeeperThanMaxDepth_Stops()
        {
            float penetration = 1000f;
            Assert.That(Resolve(Shell(ShellKind.ArmourPiercing, At(0f), Vector3.right), Block().GetComponent<Collider>(),
                At(0f), ref penetration, out _), Is.EqualTo(ShellHouseUseCase.Step.Stopped));
        }
    }
}
