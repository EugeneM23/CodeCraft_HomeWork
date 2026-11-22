using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace Game.Voxels.Tests
{
    /// <summary>
    /// A cannon's voxel smoke, one Burst step at a time (VoxelMuzzleSmokeStepJob): a jet cube flies from the muzzle to
    /// its place and then drifts and rises, dead cubes leave (the last one takes the slot), the colours stay see-through.
    /// </summary>
    public sealed class VoxelMuzzleSmokeStepJobTests
    {
        private const int CUBES = 8;
        private const float DT = 0.02f;

        private NativeArray<float3> _position, _velocity, _start, _offset;
        private NativeArray<float> _age, _life, _size, _extend, _burst;
        private NativeArray<int> _shot, _count;
        private NativeArray<Matrix4x4> _matrices;
        private NativeArray<Vector4> _colors;

        [SetUp]
        public void SetUp()
        {
            _position = new NativeArray<float3>(CUBES, Allocator.Persistent);
            _velocity = new NativeArray<float3>(CUBES, Allocator.Persistent);
            _start = new NativeArray<float3>(CUBES, Allocator.Persistent);
            _offset = new NativeArray<float3>(CUBES, Allocator.Persistent);
            _age = new NativeArray<float>(CUBES, Allocator.Persistent);
            _life = new NativeArray<float>(CUBES, Allocator.Persistent);
            _size = new NativeArray<float>(CUBES, Allocator.Persistent);
            _extend = new NativeArray<float>(CUBES, Allocator.Persistent);
            _burst = new NativeArray<float>(CUBES, Allocator.Persistent);
            _shot = new NativeArray<int>(CUBES, Allocator.Persistent);
            _count = new NativeArray<int>(1, Allocator.Persistent);
            _matrices = new NativeArray<Matrix4x4>(CUBES, Allocator.Persistent);
            _colors = new NativeArray<Vector4>(CUBES, Allocator.Persistent);
        }

        [TearDown]
        public void TearDown()
        {
            _position.Dispose(); _velocity.Dispose(); _start.Dispose(); _offset.Dispose();
            _age.Dispose(); _life.Dispose(); _size.Dispose(); _extend.Dispose(); _burst.Dispose();
            _shot.Dispose(); _count.Dispose(); _matrices.Dispose(); _colors.Dispose();
        }

        private void Step()
        {
            new VoxelMuzzleSmokeStepJob
            {
                DeltaTime = DT,
                Damp = math.exp(-1.5f * DT),
                Rise = new float3(0f, 0.3f * DT, 0f),
                Grid = 0.08f,
                Creep = 0.2f,
                BurstCreep = 2f,
                BurstSwell = 2f,
                EjectSharpness = 3f,
                Opacity = 0.08f,
                FadeStart = 0.3f,
                HotTime = 0.12f,
                HotColor = new float4(4f, 2.2f, 0.6f, 1f),
                SmokeColor = new float4(0.85f, 0.85f, 0.88f, 1f),
                FadeColor = new float4(0.95f, 0.95f, 0.97f, 1f),
                Count = _count,
                Position = _position,
                Velocity = _velocity,
                Age = _age,
                Life = _life,
                Size = _size,
                Start = _start,
                Offset = _offset,
                Extend = _extend,
                Burst = _burst,
                Shot = _shot,
                Matrices = _matrices,
                Colors = _colors
            }.RunNow();
        }

        [Test]
        public void AJetCube_FliesToItsPlace_ThenDriftsUp()
        {
            _count[0] = 1;
            _start[0] = new float3(1f, 2f, 3f);
            _offset[0] = new float3(0f, 0f, 4f);
            _extend[0] = 0.3f;
            _life[0] = 5f;
            _size[0] = 0.3f;
            _position[0] = _start[0];

            for (int i = 0; i < 5; i++)
                Step();
            Assert.That(_position[0].z, Is.GreaterThan(3f).And.LessThan(7f), "on its way out along the jet");

            for (int i = 0; i < 20; i++)
                Step();
            Assert.That(_extend[0], Is.EqualTo(0f), "the jet phase is over");
            float y = _position[0].y;
            for (int i = 0; i < 50; i++)
                Step();
            Assert.That(_position[0].y, Is.GreaterThan(y), "then it rises");
            Assert.That(_matrices[0].m00, Is.GreaterThan(0f));
            Assert.That(_colors[0].w, Is.InRange(0f, 1f));
        }

        [Test]
        public void DeadCubes_Leave_AndTheLastOneTakesTheSlot()
        {
            _count[0] = 3;
            for (int i = 0; i < 3; i++)
            {
                _life[i] = 1f;
                _size[i] = 0.2f;
                _shot[i] = i + 10;
            }
            _age[0] = 0.995f; // dies this step
            _age[1] = 0.1f;
            _age[2] = 0.2f;

            Step();

            Assert.That(_count[0], Is.EqualTo(2));
            Assert.That(_shot[0], Is.EqualTo(12), "the last cube moved into the dead one's slot");
            Assert.That(_shot[1], Is.EqualTo(11));
            for (int i = 0; i < 2; i++)
                Assert.That(_colors[i].w, Is.InRange(0f, 1f));
        }
    }
}
