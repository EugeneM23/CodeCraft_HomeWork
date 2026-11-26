using Game.Voxels;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// How a blast's mushroom cloud is laid out (VoxelBlastSmoke): each blast's own cloud (height, widths, lean, lopsided
    /// outline), its lumps of cubes in the cap, the stem and the skirt, and each cube's place, life and size. Stateless:
    /// the cubes' arrays belong to the component; their frame runs in Burst (VoxelBlastSmokeStepJob, VoxelBlastSmokeDrawJob).
    /// </summary>
    public static class VoxelBlastSmokeUseCase
    {
        public const float LIFETIME = 6f; // the user: gone twice as fast (was 12)

        public const byte ROLE_CAP = VoxelBlastSmokeStepJob.ROLE_CAP;
        public const byte ROLE_STEM = VoxelBlastSmokeStepJob.ROLE_STEM;
        public const byte ROLE_SKIRT = 2;

        /// <summary>The radius (m) the cloud's lumps are sized for.</summary>
        private const float REFERENCE_RADIUS = 3.4f;

        /// <summary>A blast's own cloud: a light wind's lean, its height, widths, rise, the cap's tilt and two outline waves.</summary>
        public struct Cloud
        {
            public Vector2 Drift;
            public float Height;
            public float CapWidth;
            public float StemWidth;
            public float SkirtReach;
            public float Rise;
            public Vector2 Tilt;
            public int Lobes;
            public Vector4 Waves; // cap wave: amplitude, phase; skirt wave: amplitude, phase
        }

        /// <summary>A lump of cubes sharing a place in the shape and scattering round it.</summary>
        public struct Lump
        {
            public float Phi;    // round the vertical axis
            public float Theta;  // round the cap's tube, or height in the stem
            public float Tube;   // distance from the tube's core (the skirt: its reach)
            public float Spin;
            public float Size;   // how far its cubes scatter
            public int Count;
        }

        /// <summary>A new blast's cloud: no two alike.</summary>
        public static Cloud RollCloud()
        {
            var cloud = new Cloud
            {
                Drift = Random.insideUnitCircle * 0.25f,
                Height = Random.Range(0.8f, 1.2f),
                CapWidth = Random.Range(0.75f, 1.3f),
                StemWidth = Random.Range(0.7f, 1.35f),
                SkirtReach = Random.Range(0.8f, 1.2f),
                Rise = Random.Range(0.8f, 1.25f),
                Tilt = Random.insideUnitCircle * Random.Range(0.05f, 0.22f) // the cap sits off the stem's axis
            };
            cloud.Lobes = Random.Range(2, 4);
            cloud.Waves = new Vector4(Random.Range(0.1f, 0.3f), Random.Range(0f, 6.3f), Random.Range(0.12f, 0.35f), Random.Range(0f, 6.3f));
            return cloud;
        }

        /// <summary>A lump of the cap's ring: 8–15 cubes, no more than <paramref name="left"/>.</summary>
        public static Lump CapLump(float radius, int left)
        {
            var lump = new Lump
            {
                Phi = Random.Range(0f, Mathf.PI * 2f),
                Theta = Random.Range(0f, Mathf.PI * 2f),
                Tube = Random.Range(0.35f, 1f),
                Spin = Random.Range(0.8f, 1.2f)
            };
            lump.Size = Random.Range(0.35f, 0.6f) * radius / REFERENCE_RADIUS;
            lump.Count = Mathf.Min(Random.Range(8, 16), left);
            return lump;
        }

        /// <summary>A lump of the stem: 6–11 cubes at a height up it.</summary>
        public static Lump StemLump(float radius, int left)
        {
            var lump = new Lump
            {
                Phi = Random.Range(0f, Mathf.PI * 2f),
                Theta = Random.Range(0.05f, 0.95f),
                Tube = Random.Range(0.2f, 1f)
            };
            lump.Size = Random.Range(0.25f, 0.45f) * radius / REFERENCE_RADIUS;
            lump.Count = Mathf.Min(Random.Range(6, 12), left);
            return lump;
        }

        /// <summary>A lump of the skirt running out over the ground: 6–11 cubes, its reach out from the axis.</summary>
        public static Lump SkirtLump(float radius, int left)
        {
            var lump = new Lump
            {
                Phi = Random.Range(0f, Mathf.PI * 2f),
                Tube = Mathf.Sqrt(Random.Range(0.02f, 1f))
            };
            lump.Size = Random.Range(0.45f, 0.8f) * radius / REFERENCE_RADIUS;
            lump.Count = Mathf.Min(Random.Range(6, 12), left);
            return lump;
        }

        /// <summary>A cube's own spin (stem and skirt cubes take their own).</summary>
        public static float CubeSpin() => Random.Range(0.8f, 1.2f);

        /// <summary>A skirt cube's own place along its roll.</summary>
        public static float SkirtTheta() => Random.Range(0f, 1f);

        /// <summary>A cube's scatter round its lump.</summary>
        public static Vector3 Scatter(float lumpSize) => Random.insideUnitSphere * lumpSize;

        /// <summary>A cube's place round the axis: its lump's, a little off.</summary>
        public static float JitterPhi(float phi) => phi + Random.Range(-0.12f, 0.12f);

        /// <summary>How long a cube lives: the cap longest, the stem shortest.</summary>
        public static float Life(byte role) => role switch
        {
            ROLE_CAP => LIFETIME * Random.Range(0.75f, 1f),
            ROLE_STEM => LIFETIME * Random.Range(0.6f, 0.9f),
            _ => LIFETIME * Random.Range(0.6f, 0.95f)
        };

        /// <summary>A cube's size: the stem's are smaller.</summary>
        public static float Size(byte role) => role == ROLE_STEM ? Random.Range(0.25f, 0.45f) : Random.Range(0.35f, 0.6f);
    }
}
