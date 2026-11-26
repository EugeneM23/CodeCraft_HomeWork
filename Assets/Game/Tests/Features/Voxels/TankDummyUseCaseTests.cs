using System.Collections.Generic;
using Game.Voxels;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace Game.Tests
{
    public sealed class TankDummyUseCaseTests
    {
        private MeshVoxelizer.Result _grid;
        private NativeArray<bool> _hollow;
        private NativeArray<byte> _voxels;
        private GameObject _ground;

        [TearDown]
        public void TearDown()
        {
            if (_grid.Voxels.IsCreated)
                _grid.Voxels.Dispose();
            if (_hollow.IsCreated)
                _hollow.Dispose();
            if (_voxels.IsCreated)
                _voxels.Dispose();
            _grid = default;
            _hollow = default;
            _voxels = default;
            if (_ground != null)
                Object.DestroyImmediate(_ground);
        }

        /// <summary>A grid of <paramref name="size"/>, every voxel <paramref name="fill"/>, and a hollow of <paramref name="hollow"/>.</summary>
        private void MakeGrid(int3 size, float3 origin, byte fill, bool hollow)
        {
            int count = size.x * size.y * size.z;
            _grid = new MeshVoxelizer.Result { Size = size, Origin = origin, Voxels = new NativeArray<byte>(count, Allocator.Persistent) };
            _hollow = new NativeArray<bool>(count, Allocator.Persistent);
            for (int i = 0; i < count; i++)
            {
                _grid.Voxels[i] = fill;
                _hollow[i] = hollow;
            }
        }

        private static int Index(int3 s, int x, int y, int z) => x + s.x * (y + s.y * z);

        private static int Count(NativeArray<bool> cells)
        {
            int n = 0;
            for (int i = 0; i < cells.Length; i++)
                if (cells[i])
                    n++;
            return n;
        }

        [Test]
        public void HollowOut_SolidCube_TakesTheCoreUnderTwoVoxelsOfArmour()
        {
            var s = new int3(7, 7, 7);
            MakeGrid(s, float3.zero, 1, false);
            _hollow.Dispose();

            // 0.1 m of armour in 0.05 m voxels: two voxels; the deep core is x, y, z in 2..4.
            _hollow = TankDummyUseCase.HollowOut(_grid, 0.1f, 0.05f);

            Assert.That(Count(_hollow), Is.EqualTo(27));
            Assert.That(_hollow[Index(s, 3, 3, 3)], Is.True);
            Assert.That(_grid.Voxels[Index(s, 3, 3, 3)], Is.EqualTo(0));
            Assert.That(_hollow[Index(s, 1, 1, 1)], Is.False);
            Assert.That(_grid.Voxels[Index(s, 1, 1, 1)], Is.EqualTo(1));
        }

        [Test]
        public void HollowOut_ThinShell_MarksTheShutInEmptyCellsHollow()
        {
            var s = new int3(7, 7, 7);
            MakeGrid(s, float3.zero, 0, false);
            _hollow.Dispose();
            for (int z = 0; z < 7; z++)
            for (int y = 0; y < 7; y++)
            for (int x = 0; x < 7; x++)
                if (x == 0 || y == 0 || z == 0 || x == 6 || y == 6 || z == 6)
                    _grid.Voxels[Index(s, x, y, z)] = 1;

            _hollow = TankDummyUseCase.HollowOut(_grid, 0.1f, 0.05f);

            // The 5×5×5 inside is shut in; the one-voxel shell is not deep anywhere.
            Assert.That(Count(_hollow), Is.EqualTo(125));
            Assert.That(_hollow[Index(s, 0, 0, 0)], Is.False);
        }

        [Test]
        public void OpenHullRoof_ClearsOnlyTheColumnInsideTheRing_AboveItsHollow()
        {
            var s = new int3(3, 4, 3);
            MakeGrid(s, float3.zero, 1, false);
            _hollow[Index(s, 1, 1, 1)] = true;

            // 1 m cells: only the middle column's centre is within 0.75 m of the pivot.
            TankDummyUseCase.OpenHullRoof(_grid, _hollow, new Vector3(1.5f, 0f, 1.5f), 1f);

            Assert.That(_grid.Voxels[Index(s, 1, 2, 1)], Is.EqualTo(0));
            Assert.That(_grid.Voxels[Index(s, 1, 3, 1)], Is.EqualTo(0));
            Assert.That(_hollow[Index(s, 1, 3, 1)], Is.True);
            Assert.That(_grid.Voxels[Index(s, 1, 0, 1)], Is.EqualTo(1));
            Assert.That(_grid.Voxels[Index(s, 0, 3, 0)], Is.EqualTo(1));
            Assert.That(Count(_hollow), Is.EqualTo(3));
        }

        [Test]
        public void OpenTurretFloor_ClearsUnderTheHollow_AndSeatsInTheMiddle()
        {
            var s = new int3(3, 4, 3);
            MakeGrid(s, float3.zero, 1, false);
            _hollow[Index(s, 1, 2, 1)] = true;
            _hollow[Index(s, 2, 3, 1)] = true;

            bool seated = TankDummyUseCase.OpenTurretFloor(_grid, _hollow, 1f, out float3 seat);

            Assert.That(seated, Is.True);
            Assert.That(_grid.Voxels[Index(s, 1, 0, 1)], Is.EqualTo(0));
            Assert.That(_grid.Voxels[Index(s, 1, 1, 1)], Is.EqualTo(0));
            Assert.That(_grid.Voxels[Index(s, 2, 2, 1)], Is.EqualTo(0));
            Assert.That(_grid.Voxels[Index(s, 0, 0, 0)], Is.EqualTo(1));
            Assert.That(Count(_hollow), Is.EqualTo(7));
            // Columns x 1..2, z 1: the middle is x 1.5, z 1.
            Assert.That(seat.x, Is.EqualTo(1.5f).Within(1e-5f));
            Assert.That(seat.y, Is.EqualTo(0f).Within(1e-5f));
            Assert.That(seat.z, Is.EqualTo(1f).Within(1e-5f));
        }

        [Test]
        public void OpenTurretFloor_NoHollow_NoSeat()
        {
            MakeGrid(new int3(3, 4, 3), float3.zero, 1, false);

            Assert.That(TankDummyUseCase.OpenTurretFloor(_grid, _hollow, 1f, out _), Is.False);
        }

        [Test]
        public void IsInHollow_ReadsTheCellUnderThePoint()
        {
            var s = new int3(2, 2, 2);
            MakeGrid(s, new float3(1f, 0f, 0f), 1, false);
            _hollow[Index(s, 1, 0, 1)] = true;

            Assert.That(TankDummyUseCase.IsInHollow(_grid, _hollow, 0.5f, new float3(1.75f, 0.25f, 0.75f)), Is.True);
            Assert.That(TankDummyUseCase.IsInHollow(_grid, _hollow, 0.5f, new float3(1.25f, 0.25f, 0.25f)), Is.False);
            Assert.That(TankDummyUseCase.IsInHollow(_grid, _hollow, 0.5f, new float3(0.9f, 0.25f, 0.75f)), Is.False);
        }

        [Test]
        public void FurnishInside_LaysOutEngineSeatsAndPanel()
        {
            var s = new int3(12, 10, 22);
            MakeGrid(s, float3.zero, 0, true);
            var seats = new List<int3>();

            bool furnished = TankDummyUseCase.FurnishInside(_grid, _hollow, 0.05f, seats, out float3 min, out int3 size,
                out _voxels);

            Assert.That(furnished, Is.True);
            Assert.That(size, Is.EqualTo(new int3(12, 10, 22)));
            Assert.That(min, Is.EqualTo(float3.zero));
            // engine = 22·3/10 = 6, front = 21: seats at z 21−12 = 9 and 6 + 22/4 = 11, x 12/4 = 3 and 12·3/4 = 9.
            CollectionAssert.AreEqual(new[] { new int3(3, 0, 9), new int3(9, 0, 9), new int3(3, 0, 11), new int3(9, 0, 11) }, seats);
            Assert.That(_voxels[Index(size, 2, 0, 0)], Is.EqualTo(9)); // engine metal
            Assert.That(_voxels[Index(size, 3, 0, 9)], Is.EqualTo(6)); // seat leather
            Assert.That(_voxels[Index(size, 5, 6, 21)], Is.EqualTo(7)); // panel
            Assert.That(_voxels[Index(size, 3, 7, 19)], Is.EqualTo(8)); // dial glow
        }

        [Test]
        public void FurnishInside_TooSmallHollow_Nothing()
        {
            MakeGrid(new int3(5, 5, 5), float3.zero, 0, true);

            bool furnished = TankDummyUseCase.FurnishInside(_grid, _hollow, 0.05f, new List<int3>(), out _, out _, out _voxels);

            Assert.That(furnished, Is.False);
            Assert.That(_voxels.IsCreated, Is.False);
        }

        [Test]
        public void PlaceOnSeat_FourVoxelsUpFromTheSeat()
        {
            float3 at = TankDummyUseCase.PlaceOnSeat(new float3(1f, 0f, 0f), new int3(3, 0, 9));

            Assert.That(at.x, Is.EqualTo(1.15f).Within(1e-5f));
            Assert.That(at.y, Is.EqualTo(0.2f).Within(1e-5f));
            Assert.That(at.z, Is.EqualTo(0.45f).Within(1e-5f));
        }

        [Test]
        public void TryLayOutCrewman_InAWideHollow_IsSeatedWithFaceAndHelmet()
        {
            MakeGrid(new int3(20, 20, 20), float3.zero, 0, true);

            bool laid = TankDummyUseCase.TryLayOutCrewman(_grid, _hollow, 0.05f, new float3(0.5f, 0.1f, 0.5f), out float3 at,
                out _voxels);

            Assert.That(laid, Is.True);
            // Half his width (4) and 3 voxels back from the seat.
            Assert.That(at.x, Is.EqualTo(0.3f).Within(1e-5f));
            Assert.That(at.y, Is.EqualTo(0.1f).Within(1e-5f));
            Assert.That(at.z, Is.EqualTo(0.35f).Within(1e-5f));
            int3 c = TankDummyUseCase.CrewmanSize;
            Assert.That(_voxels.Length, Is.EqualTo(8 * 16 * 12));
            Assert.That(_voxels[Index(c, 1, 0, 3)], Is.EqualTo(2)); // thighs
            Assert.That(_voxels[Index(c, 2, 12, 6)], Is.EqualTo(13)); // eyes
            Assert.That(_voxels[Index(c, 1, 14, 1)], Is.EqualTo(4)); // helmet
        }

        [Test]
        public void TryLayOutCrewman_NoHollow_NoCrewman()
        {
            MakeGrid(new int3(20, 20, 20), float3.zero, 0, false);

            bool laid = TankDummyUseCase.TryLayOutCrewman(_grid, _hollow, 0.05f, new float3(0.5f, 0.1f, 0.5f), out _, out _voxels);

            Assert.That(laid, Is.False);
            Assert.That(_voxels.IsCreated, Is.False);
        }

        [Test]
        public void BuildPalette_HoldsTheInsideColours()
        {
            NativeArray<Color32> palette = TankDummyUseCase.BuildPalette();
            try
            {
                Assert.That(palette.Length, Is.EqualTo(256));
                Assert.That(palette[1], Is.EqualTo(new Color32(96, 92, 58, 255)));
                Assert.That(palette[13], Is.EqualTo(new Color32(40, 40, 40, 255)));
                Assert.That(palette[14], Is.EqualTo(default(Color32)));
            }
            finally
            {
                palette.Dispose();
            }
        }

        [Test]
        public void MakeArmourSettings_IsToughHeavySteel()
        {
            VoxelBodySettings settings = TankDummyUseCase.MakeArmourSettings(0.1f, new float3(1f, 2f, 3f), 9);

            Assert.That(settings.VoxelSize, Is.EqualTo(0.1f));
            Assert.That(settings.Origin, Is.EqualTo(new float3(1f, 2f, 3f)));
            Assert.That(settings.Anchor, Is.EqualTo(VoxelAnchor.Largest));
            Assert.That(settings.Colliders, Is.True);
            Assert.That(settings.Layer, Is.EqualTo(9));
            Assert.That(settings.Toughness, Is.EqualTo(0.45f));
            Assert.That(settings.Density, Is.EqualTo(7800f));
            Assert.That(settings.FractureSpeed, Is.EqualTo(4f));
        }

        [Test]
        public void MakeInsideSettings_IsWaterHeavy_AtTheInsideVoxel()
        {
            VoxelBodySettings settings = TankDummyUseCase.MakeInsideSettings(new float3(1f, 2f, 3f), 9);

            Assert.That(settings.VoxelSize, Is.EqualTo(TankDummyUseCase.VOXEL));
            Assert.That(settings.Origin, Is.EqualTo(new float3(1f, 2f, 3f)));
            Assert.That(settings.Anchor, Is.EqualTo(VoxelAnchor.Largest));
            Assert.That(settings.Colliders, Is.True);
            Assert.That(settings.Layer, Is.EqualTo(9));
            Assert.That(settings.Density, Is.EqualTo(1000f));
        }

        [Test]
        public void FlattenAxes_DropsTheClimb_AndRightIsCrossUp()
        {
            TankDummyUseCase.FlattenAxes(new Vector3(1f, 1f, 0f), out Vector3 forward, out Vector3 right);

            Assert.That(Vector3.Distance(forward, new Vector3(1f, 0f, 0f)), Is.LessThan(1e-5f));
            Assert.That(Vector3.Distance(right, new Vector3(0f, 0f, -1f)), Is.LessThan(1e-5f));
        }

        [Test]
        public void FindGroundUnder_ReadsTheTopOfTheGround_OrNaN()
        {
            _ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _ground.transform.position = new Vector3(5000f, 0f, 5000f);
            _ground.transform.localScale = new Vector3(60f, 1f, 60f);
            Physics.SyncTransforms();

            Assert.That(TankDummyUseCase.FindGroundUnder(new Vector3(5000f, 3f, 5000f)), Is.EqualTo(0.5f).Within(1e-4f));
            Assert.That(float.IsNaN(TankDummyUseCase.FindGroundUnder(new Vector3(-7000f, 3f, -7000f))), Is.True);
        }

        [Test]
        public void PlaceSandboxTarget_WithoutGround_AheadAndToTheSides_AtThePlayersHeight()
        {
            Vector3 left = TankDummyUseCase.PlaceSandboxTarget(new Vector3(0f, 2f, 0f), Vector3.forward, Vector3.right, float.NaN, 0);
            Vector3 right = TankDummyUseCase.PlaceSandboxTarget(new Vector3(0f, 2f, 0f), Vector3.forward, Vector3.right, float.NaN, 1);

            Assert.That(Vector3.Distance(left, new Vector3(-5f, 2f, 18f)), Is.LessThan(1e-4f));
            Assert.That(Vector3.Distance(right, new Vector3(5f, 2f, 24f)), Is.LessThan(1e-4f));
        }

        [Test]
        public void PlaceSandboxTarget_OverGround_KeepsTheHeightOverIt()
        {
            _ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _ground.transform.position = new Vector3(5000f, 0f, 5000f);
            _ground.transform.localScale = new Vector3(60f, 1f, 60f);
            Physics.SyncTransforms();

            // The player stands over ground at 0.2; the target's ground is at 0.5: 0.3 higher.
            Vector3 at = TankDummyUseCase.PlaceSandboxTarget(new Vector3(5000f, 3f, 5000f), Vector3.forward, Vector3.right, 0.2f, 0);

            Assert.That(at.y, Is.EqualTo(3.3f).Within(1e-4f));
            Assert.That(at.x, Is.EqualTo(4995f).Within(1e-3f));
            Assert.That(at.z, Is.EqualTo(5018f).Within(1e-3f));
        }
    }
}
