using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public sealed class SpringUseCaseTests
    {
        private const float DT = 1f / 60f;

        [Test]
        public void FromFrequency_StiffnessAndDamping()
        {
            SpringUseCase.FromFrequency(1f, 0.5f, out float stiffness, out float damping);
            float w = 2f * Mathf.PI;
            Assert.AreEqual(w * w, stiffness, 1e-4f);
            Assert.AreEqual(w, damping, 1e-5f);
        }

        [Test]
        public void Step_ANudgedSpring_SettlesBackToRest()
        {
            SpringUseCase.FromFrequency(2f, 0.3f, out float k, out float c);
            float x = 0f, v = 1f;
            for (int i = 0; i < 600; i++)
                SpringUseCase.Step(ref x, ref v, 0f, k, c, DT);
            Assert.AreEqual(0f, x, 1e-4f);
            Assert.AreEqual(0f, v, 1e-3f);
        }

        [Test]
        public void Step_ASteadyForce_HoldsItOffRestByForceOverStiffness()
        {
            SpringUseCase.FromFrequency(2f, 1f, out float k, out float c);
            float x = 0f, v = 0f;
            for (int i = 0; i < 600; i++)
                SpringUseCase.Step(ref x, ref v, 3f, k, c, DT);
            Assert.AreEqual(3f / k, x, 1e-4f);
        }

        [Test]
        public void Step_OneStepIsSemiImplicitEuler()
        {
            float x = 0.1f, v = 0.2f;
            SpringUseCase.Step(ref x, ref v, 1f, 10f, 2f, 0.1f);
            Assert.AreEqual(0.2f + (1f - 1f - 0.4f) * 0.1f, v, 1e-6f);
            Assert.AreEqual(0.1f + v * 0.1f, x, 1e-6f);
        }

        [Test]
        public void StepVector_EachAxisAsTheScalar()
        {
            Vector3 x = new(0.1f, -0.2f, 0.3f), v = new(0.2f, 0f, -0.1f);
            var force = new Vector3(1f, 2f, -1f);
            SpringUseCase.Step(ref x, ref v, force, 10f, 2f, 0.1f);
            for (int axis = 0; axis < 3; axis++)
            {
                float sx = new Vector3(0.1f, -0.2f, 0.3f)[axis], sv = new Vector3(0.2f, 0f, -0.1f)[axis];
                SpringUseCase.Step(ref sx, ref sv, force[axis], 10f, 2f, 0.1f);
                Assert.AreEqual(sx, x[axis], 1e-6f);
                Assert.AreEqual(sv, v[axis], 1e-6f);
            }
        }

        [Test]
        public void BounceOffStops_HeldAtTheStop_RateTurnedAndCut()
        {
            float x = 0.5f, v = 2f;
            Assert.IsFalse(SpringUseCase.BounceOffStops(ref x, ref v, 1f, 0.4f));
            Assert.AreEqual(0.5f, x);
            Assert.AreEqual(2f, v);

            x = -1.2f;
            v = -2f;
            Assert.IsTrue(SpringUseCase.BounceOffStops(ref x, ref v, 1f, 0.4f));
            Assert.AreEqual(-1f, x);
            Assert.AreEqual(0.8f, v, 1e-6f);
        }

        [Test]
        public void BounceOffStops_NaN_IsLeftAlone()
        {
            float x = float.NaN, v = 1f;
            Assert.IsFalse(SpringUseCase.BounceOffStops(ref x, ref v, 1f, 0.4f), "as the old check: NaN is not past a stop");
            Assert.AreEqual(1f, v);
        }

        [Test]
        public void SmoothFactor_SameEaseWhateverTheFrameRate()
        {
            float one = SpringUseCase.SmoothFactor(0.1f, 0.2f);
            float half = SpringUseCase.SmoothFactor(0.05f, 0.2f);
            Assert.AreEqual(1f - Mathf.Exp(-0.5f), one, 1e-6f);
            Assert.AreEqual(one, 1f - (1f - half) * (1f - half), 1e-6f, "two half frames go as far as one");
            Assert.AreEqual(0f, SpringUseCase.SmoothFactor(0f, 0.2f));
        }
    }
}
