using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Game.Tests
{
    /// <summary>
    /// The air bomb's mushroom cloud: pooled (made at the level's start, taken by a blast, never made in the fight once
    /// warm) and its cubes stepped in Burst (VoxelBlastSmokeStepJob): they keep to the cloud's shape round the blast
    /// and are all gone within their lifetime.
    /// </summary>
    public sealed class VoxelBlastSmokeTests
    {
        private const int CUBES = 900;
        private const float LIFETIME = 6f;
        private const float RADIUS = 6f;
        private const float DT = 0.05f;

        private static readonly BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

        private readonly List<VoxelBlastSmoke> _made = new();
        private Random.State _random;

        [SetUp]
        public void SetUp()
        {
            _random = Random.state;
            Random.InitState(4242);
        }

        [TearDown]
        public void TearDown()
        {
            Random.state = _random;
            foreach (VoxelBlastSmoke smoke in Object.FindObjectsByType<VoxelBlastSmoke>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Object.DestroyImmediate(smoke.gameObject);
            _made.Clear();
        }

        [Test]
        public void Warm_FillsThePool_AndABlastTakesItsCloudFromThere()
        {
            VoxelBlastSmoke.Warm();
            int pooled = VoxelBlastSmoke.Pooled;
            Assert.That(pooled, Is.GreaterThanOrEqualTo(VoxelBlastSmoke.WARM));

            int before = Object.FindObjectsByType<VoxelBlastSmoke>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            VoxelBlastSmoke smoke = VoxelBlastSmoke.Spawn(Vector3.zero, RADIUS);
            int after = Object.FindObjectsByType<VoxelBlastSmoke>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;

            Assert.That(after, Is.EqualTo(before), "no new cloud made while the pool has one");
            Assert.That(VoxelBlastSmoke.Pooled, Is.EqualTo(pooled - 1));
            Assert.That(smoke.gameObject.activeSelf);
            Assert.That(smoke.Count, Is.EqualTo(CUBES));
        }

        [Test]
        public void Cubes_KeepToTheCloudRoundTheBlast_AndAreAllGoneWithinTheirLifetime()
        {
            Vector3 blast = new(10f, 2f, -5f);
            VoxelBlastSmoke smoke = VoxelBlastSmoke.Spawn(blast, RADIUS);
            MethodInfo step = typeof(VoxelBlastSmoke).GetMethod("Step", Private);
            FieldInfo time = typeof(VoxelBlastSmoke).GetField("_time", Private);
            var position = (NativeArray<float3>)typeof(VoxelBlastSmoke).GetField("_position", Private).GetValue(smoke);

            float reach = RADIUS * 4.5f;
            float t = 0f;
            float highest = float.MinValue;
            while (smoke.Count > 0 && t < LIFETIME + 1f)
            {
                t += DT;
                time.SetValue(smoke, t);
                step.Invoke(smoke, new object[] { DT });
                for (int i = 0; i < smoke.Count; i++)
                {
                    float3 p = position[i] - (float3)blast;
                    Assert.That(math.length(p.xz), Is.LessThan(reach), $"cube {i} at {t:0.00} s strays {math.length(p.xz):0.0} m aside");
                    Assert.That(p.y, Is.InRange(-1f, reach), $"cube {i} at {t:0.00} s at {p.y:0.0} m up");
                    highest = math.max(highest, p.y);
                }
            }

            Assert.That(smoke.Count, Is.EqualTo(0), "every cube is gone");
            Assert.That(t, Is.LessThanOrEqualTo(LIFETIME + DT * 2f), "within the lifetime");
            Assert.That(highest, Is.GreaterThan(RADIUS * 0.5f), "the cap rose over the blast");
        }
    }
}
