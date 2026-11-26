using System.Collections.Generic;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary>
    /// A bare spider for the spider's and the centipede's UseCase tests: a root, its <see cref="SpiderBodyState"/>, eight
    /// legs laid out as <see cref="SpiderBoss"/> lays them, and boxes to stand on - far off the scene's origin, cleaned up
    /// on <see cref="Dispose"/>.
    /// </summary>
    internal sealed class SpiderTestRig : System.IDisposable
    {
        public static readonly Vector3 Origin = new(4000f, 0f, 4000f);

        public readonly Transform Root;
        public readonly SpiderBodyState State;
        public readonly SpiderFootholdSearch Search = new();
        public SpiderLeg[] Legs;

        private readonly List<GameObject> _made = new();

        public SpiderTestRig()
        {
            SpiderTuning.Reset();
            Root = new GameObject("SpiderTestRoot").transform;
            Root.position = Origin + Vector3.up * SpiderTuning.BodyHeight;
            _made.Add(Root.gameObject);
            State = new SpiderBodyState { root = Root, hits = new RaycastHit[24], sweep = new RaycastHit[16] };
        }

        /// <summary>A box of <paramref name="size"/> with its middle at <paramref name="at"/> (from <see cref="Origin"/>).</summary>
        public Transform Box(Vector3 at, Vector3 size)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.transform.position = Origin + at;
            box.transform.localScale = size;
            _made.Add(box);
            Physics.SyncTransforms();
            return box.transform;
        }

        /// <summary>Flat ground, its top at the origin's height.</summary>
        public void Ground() => Box(new Vector3(0f, -0.5f, 0f), new Vector3(60f, 1f, 60f));

        /// <summary>The spider's eight legs (SpiderLeg builds its bones with Object.Destroy, an edit-mode error: ignored here).</summary>
        public SpiderLeg[] MakeLegs()
        {
            LogAssert.ignoreFailingMessages = true;
            float h = SpiderTuning.BodyHeight;
            Legs = new[]
            {
                Leg(-1, 0.85f, new Vector3(-2.6f, -h, 3.8f), 2.7f, 3.1f), Leg(1, 0.85f, new Vector3(2.6f, -h, 3.8f), 2.7f, 3.1f),
                Leg(-1, 0.6f, new Vector3(-3.7f, -h, 1.6f), 2.3f, 2.6f), Leg(1, 0.6f, new Vector3(3.7f, -h, 1.6f), 2.3f, 2.6f),
                Leg(-1, 0.3f, new Vector3(-3.5f, -h, -1.4f), 2.2f, 2.5f), Leg(1, 0.3f, new Vector3(3.5f, -h, -1.4f), 2.2f, 2.5f),
                Leg(-1, 0.05f, new Vector3(-2.5f, -h, -3.6f), 2.6f, 3.0f), Leg(1, 0.05f, new Vector3(2.5f, -h, -3.6f), 2.6f, 3.0f),
            };
            for (int i = 0; i < Legs.Length; i++)
            {
                Legs[i].Ahead = i >= 2 ? Legs[i - 2] : null;
                Legs[i].Behind = i + 2 < Legs.Length ? Legs[i + 2] : null;
            }
            // Object.Destroy does nothing in edit mode: the bones' colliders are still there, and the rays would hit them.
            foreach (Collider c in Root.GetComponentsInChildren<Collider>())
                Object.DestroyImmediate(c);
            Physics.SyncTransforms();
            return Legs;
        }

        private SpiderLeg Leg(int side, float z, Vector3 rest, float femur, float tibia) =>
            new(Root, new Vector3(side * (SpiderLookUseCase.THORAX_R.x - 0.05f), SpiderLookUseCase.THORAX_AT.y, z),
                new Vector3(rest.x * 1.12f, rest.y, rest.z * 1.12f), 0f, null, null, femur, tibia, 0.5f);

        public void Dispose()
        {
            foreach (GameObject go in _made)
                if (go != null)
                    Object.DestroyImmediate(go);
            Physics.SyncTransforms();
            SpiderTuning.Reset();
        }
    }
}
