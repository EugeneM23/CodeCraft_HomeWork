using Game.Voxels;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The puff cloud of see-through cubes (PuffCloudUseCase): one cube on plain values, and over a buffer.</summary>
    public sealed class PuffCloudUseCaseTests
    {
        private static PuffLook Look() => new()
        {
            cubes = 10, size = 0.5f, life = 2f, opacity = 0.2f, speed = 3f, radius = 0.25f, drag = 3f, settle = -0.2f,
            grid = 0f, colour = Color.red, fadeColour = Color.black
        };

        // ---------- One cube ----------

        [Test]
        public void NewCube_StartsNearThePoint_HeadsAlongTheAim_WithinItsRanges()
        {
            PuffLook look = Look();

            PuffCloudUseCase.NewCube(new Vector3(5f, 1f, 0f), Vector3.forward, Vector3.zero, new Vector3(1f, 0f, 0f),
                new float4(1f, 0f, 0f, 1f), look, out Vector3 position, out Vector3 velocity, out float life, out float size);

            Assert.That(position, Is.EqualTo(new Vector3(5.25f, 1f, 0f)));
            Assert.That(velocity.z, Is.EqualTo(3f).Within(1e-5f), "full speed along the aim, no lift");
            Assert.That(velocity.y, Is.EqualTo(0f).Within(1e-5f));
            Assert.That(life, Is.EqualTo(2f * 0.6f).Within(1e-5f));
            Assert.That(size, Is.EqualTo(0.5f * 1.3f).Within(1e-5f));
        }

        [Test]
        public void NewCube_ScatterCancelsTheAim_StillHeadsAlongIt()
        {
            PuffCloudUseCase.NewCube(Vector3.zero, Vector3.up, Vector3.down * PuffCloudUseCase.AIM_SHARE, Vector3.zero,
                new float4(1f, 0f, 0.5f, 0.5f), Look(), out _, out Vector3 velocity, out _, out _);

            Assert.That(velocity.normalized, Is.EqualTo(Vector3.up));
        }

        [Test]
        public void StepCube_AgesBrakesDriftsMoves()
        {
            PuffLook look = Look();
            Vector3 position = Vector3.zero;
            Vector3 velocity = new(1f, 0f, 0f);
            float age = 0f;

            bool alive = PuffCloudUseCase.StepCube(ref position, ref velocity, ref age, 2f, 0.1f, look);

            Assert.That(alive, Is.True);
            Assert.That(age, Is.EqualTo(0.1f).Within(1e-6f));
            Assert.That(velocity.x, Is.EqualTo(Mathf.Exp(-0.3f)).Within(1e-5f));
            Assert.That(velocity.y, Is.EqualTo(-0.02f).Within(1e-6f));
            Assert.That(position.x, Is.GreaterThan(0f));
        }

        [Test]
        public void StepCube_PastItsLife_IsDone()
        {
            Vector3 p = Vector3.zero, v = Vector3.zero;
            float age = 1.95f;

            Assert.That(PuffCloudUseCase.StepCube(ref p, ref v, ref age, 2f, 0.1f, Look()), Is.False);
        }

        [Test]
        public void StepCube_NoDrag_KeepsItsSpeed()
        {
            PuffLook look = Look();
            look.drag = 0f;
            look.settle = 0f;
            Vector3 p = Vector3.zero, v = new(2f, 0f, 0f);
            float age = 0f;

            PuffCloudUseCase.StepCube(ref p, ref v, ref age, 2f, 0.5f, look);

            Assert.That(v, Is.EqualTo(new Vector3(2f, 0f, 0f)));
            Assert.That(p, Is.EqualTo(new Vector3(1f, 0f, 0f)));
        }

        [Test]
        public void Edge_SwellsFromFortyPercent_ThenShrinksByHalf()
        {
            Assert.That(PuffCloudUseCase.Edge(0f, 1f), Is.EqualTo(0.4f).Within(1e-5f));
            Assert.That(PuffCloudUseCase.Edge(0.4f, 1f), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(PuffCloudUseCase.Edge(1f, 2f), Is.EqualTo(1f).Within(1e-5f));
        }

        [Test]
        public void Alpha_FullAtFirst_NoneAtTheEnd()
        {
            Assert.That(PuffCloudUseCase.Alpha(0f, 0.2f), Is.EqualTo(0.2f).Within(1e-5f));
            Assert.That(PuffCloudUseCase.Alpha(1f, 0.2f), Is.EqualTo(0f).Within(1e-5f));
        }

        [Test]
        public void Snap_ToTheGrid_OrAsItIsWithNone()
        {
            Assert.That(PuffCloudUseCase.Snap(new Vector3(0.13f, 0.02f, -0.11f), 0.1f).x, Is.EqualTo(0.1f).Within(1e-5f));
            Assert.That(PuffCloudUseCase.Snap(new Vector3(0.13f, 0f, 0f), 0f), Is.EqualTo(new Vector3(0.13f, 0f, 0f)));
        }

        [Test]
        public void CubeLook_PlacesTheCube_ColourFadesWithAge()
        {
            PuffLook look = Look();

            PuffCloudUseCase.CubeLook(new Vector3(1f, 2f, 3f), 0f, 1f, 1f, look, out Matrix4x4 m, out Vector4 c);
            PuffCloudUseCase.CubeLook(Vector3.zero, 1f, 1f, 1f, look, out _, out Vector4 end);

            Assert.That((Vector3)m.GetColumn(3), Is.EqualTo(new Vector3(1f, 2f, 3f)));
            Assert.That(m.m00, Is.EqualTo(0.4f).Within(1e-5f));
            Assert.That(c, Is.EqualTo(new Vector4(1f, 0f, 0f, 0.2f)));
            Assert.That(end.x, Is.EqualTo(0f).Within(1e-5f));
            Assert.That(end.w, Is.EqualTo(0f).Within(1e-5f));
        }

        // ---------- Over a buffer ----------

        [Test]
        public void Puff_PutsCubesTimesTheAmount_NearThePoint()
        {
            var cubes = new PuffCubes(64);
            PuffLook look = Look();

            int put = PuffCloudUseCase.Puff(cubes, new Vector3(5f, 1f, 0f), Vector3.forward, 2f, look);

            Assert.That(put, Is.EqualTo(20));
            Assert.That(cubes.Count, Is.EqualTo(20));
            for (int i = 0; i < cubes.Count; i++)
            {
                Assert.That(Vector3.Distance(cubes.Position[i], new Vector3(5f, 1f, 0f)), Is.LessThanOrEqualTo(look.radius + 1e-4f));
                Assert.That(cubes.Age[i], Is.EqualTo(0f));
                Assert.That(cubes.Life[i], Is.InRange(look.life * 0.6f, look.life * 1.15f));
            }
        }

        [Test]
        public void Puff_IntoAFullBuffer_KeepsItsCount()
        {
            var cubes = new PuffCubes(8);

            PuffCloudUseCase.Puff(cubes, Vector3.zero, Vector3.up, 3f, Look());

            Assert.That(cubes.Count, Is.EqualTo(8));
        }

        [Test]
        public void Step_TakesOutCubesPastTheirLife_AndMovesTheRest()
        {
            var cubes = new PuffCubes(4) { Count = 2 };
            cubes.Life[0] = 0.05f;
            cubes.Life[1] = 5f;
            cubes.Velocity[1] = new Vector3(1f, 0f, 0f);

            PuffCloudUseCase.Step(cubes, 0.1f, Look());

            Assert.That(cubes.Count, Is.EqualTo(1));
            Assert.That(cubes.Life[0], Is.EqualTo(5f));
            Assert.That(cubes.Position[0].x, Is.GreaterThan(0f));
        }

        [Test]
        public void Look_IsTheCubesOwnLook()
        {
            var cubes = new PuffCubes(1) { Count = 1 };
            cubes.Position[0] = new Vector3(1f, 2f, 3f);
            cubes.Life[0] = 1f;
            cubes.Size[0] = 1f;

            PuffCloudUseCase.Look(cubes, 0, Look(), out Matrix4x4 m, out Vector4 c);

            Assert.That((Vector3)m.GetColumn(3), Is.EqualTo(new Vector3(1f, 2f, 3f)));
            Assert.That(c.w, Is.EqualTo(0.2f).Within(1e-5f));
        }
    }
}
