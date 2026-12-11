using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// The sandbox's geometry, all of plain Unity boxes: floor, ramps, stairs, a low passage, ledges and gaps,
    /// moving platforms, crates to push, columns and a wall for the camera.
    /// </summary>
    public static class SandboxGeometryBuilder
    {
        private const float NORTH_Z = 8f;
        private const float SOUTH_Z = -12f;
        private const float LANE_WIDTH = 3f;
        private const float RAMP_HEIGHT = 2f;
        private const float RAMP_THICKNESS = 0.2f;

        private static readonly float[] RampAngles = { 20f, 35f, 45f, 55f };
        private static readonly float[] StepRises = { 0.2f, 0.35f, 0.5f };
        private static readonly float[] StepDepths = { 0.3f, 0.35f, 0.4f };
        private static readonly int[] StepCounts = { 8, 5, 4 };
        private static readonly float[] LedgeHeights = { 0.5f, 1f, 1.5f };
        private static readonly float[] Gaps = { 2f, 3f, 4f };

        public static void Build(SandboxMaterials materials)
        {
            Transform root = new GameObject("Sandbox").transform;
            int ground = LayerMask.NameToLayer("Ground");

            Box(root, "Floor", new Vector3(0f, -0.5f, 0f), new Vector3(60f, 1f, 60f), materials.ground, ground);
            Ramps(root, materials.block, ground);
            Stairs(root, materials.block, ground);
            Passage(root, materials.block, ground);
            Ledges(root, materials.block, ground);
            GapRun(root, materials.block, ground);
            CameraObstacles(root, materials.block, ground);
            Platforms(root, materials, ground, LayerMask.NameToLayer("Platform"));
            Crates(root, materials.prop, LayerMask.NameToLayer("Prop"));
        }

        public static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Material material, int layer)
        {
            return Box(parent, name, center, size, Quaternion.identity, material, layer);
        }

        public static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Quaternion rotation,
            Material material, int layer)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.layer = layer;
            box.transform.SetParent(parent, false);
            box.transform.SetPositionAndRotation(center, rotation);
            box.transform.localScale = size;
            box.GetComponent<MeshRenderer>().sharedMaterial = material;
            return box;
        }

        private static void Ramps(Transform root, Material material, int layer)
        {
            for (int i = 0; i < RampAngles.Length; i++)
            {
                float angle = RampAngles[i];
                float x = -24f + i * 4f;
                float radians = angle * Mathf.Deg2Rad;
                float run = RAMP_HEIGHT / Mathf.Tan(radians);
                float length = RAMP_HEIGHT / Mathf.Sin(radians);
                Quaternion tilt = Quaternion.Euler(-angle, 0f, 0f);
                Vector3 surface = new(x, RAMP_HEIGHT * 0.5f, NORTH_Z + run * 0.5f);
                Vector3 center = surface - tilt * Vector3.up * (RAMP_THICKNESS * 0.5f);

                Box(root, $"Ramp_{angle:0}deg", center, new Vector3(LANE_WIDTH, RAMP_THICKNESS, length), tilt, material, layer);
                Box(root, $"RampTop_{angle:0}deg", new Vector3(x, RAMP_HEIGHT * 0.5f, NORTH_Z + run + 1.5f),
                    new Vector3(LANE_WIDTH, RAMP_HEIGHT, 3f), material, layer);
            }
        }

        private static void Stairs(Transform root, Material material, int layer)
        {
            for (int f = 0; f < StepRises.Length; f++)
            {
                float rise = StepRises[f];
                float depth = StepDepths[f];
                int count = StepCounts[f];
                float x = -6f + f * 4f;
                string flight = $"{rise * 100f:0}cm";

                for (int s = 1; s <= count; s++)
                {
                    float height = rise * s;
                    Box(root, $"Step_{flight}_{s:00}", new Vector3(x, height * 0.5f, NORTH_Z + depth * (s - 0.5f)),
                        new Vector3(LANE_WIDTH, height, depth), material, layer);
                }

                float top = rise * count;
                Box(root, $"Landing_{flight}", new Vector3(x, top * 0.5f, NORTH_Z + depth * count + 1.5f),
                    new Vector3(LANE_WIDTH, top, 3f), material, layer);
            }
        }

        private static void Passage(Transform root, Material material, int layer)
        {
            const float x = 8f;
            const float z = NORTH_Z + 2f;
            const float length = 4f;
            const float clear = 1.2f;
            const float width = 2.4f;

            Box(root, "Passage_WallLeft", new Vector3(x - width * 0.5f - 0.15f, 1f, z), new Vector3(0.3f, 2f, length), material, layer);
            Box(root, "Passage_WallRight", new Vector3(x + width * 0.5f + 0.15f, 1f, z), new Vector3(0.3f, 2f, length), material, layer);
            Box(root, "Passage_Roof", new Vector3(x, clear + 0.4f, z), new Vector3(width + 0.6f, 0.8f, length), material, layer);
        }

        private static void Ledges(Transform root, Material material, int layer)
        {
            for (int i = 0; i < LedgeHeights.Length; i++)
            {
                float height = LedgeHeights[i];
                Box(root, $"Ledge_{height * 100f:0}cm", new Vector3(14f, height * 0.5f, NORTH_Z + 1f + i * 2f),
                    new Vector3(LANE_WIDTH, height, 2f), material, layer);
            }
        }

        private static void GapRun(Transform root, Material material, int layer)
        {
            const float x = 20f;
            Box(root, "Gap_Step", new Vector3(x, 0.25f, NORTH_Z - 1f), new Vector3(LANE_WIDTH, 0.5f, 2f), material, layer);

            float z = NORTH_Z;
            Box(root, "Gap_Platform_1", new Vector3(x, 0.5f, z + 1.5f), new Vector3(LANE_WIDTH, 1f, 3f), material, layer);
            z += 3f;
            for (int i = 0; i < Gaps.Length; i++)
            {
                z += Gaps[i];
                Box(root, $"Gap_Platform_{i + 2}_After{Gaps[i]:0}m", new Vector3(x, 0.5f, z + 1.5f),
                    new Vector3(LANE_WIDTH, 1f, 3f), material, layer);
                z += 3f;
            }
        }

        private static void CameraObstacles(Transform root, Material material, int layer)
        {
            for (int i = 0; i < 3; i++)
                Box(root, $"Column_{i + 1:00}", new Vector3(5f + i * 3f, 1.5f, NORTH_Z + 8f), new Vector3(0.6f, 3f, 0.6f),
                    material, layer);
            Box(root, "Wall", new Vector3(8f, 1.5f, NORTH_Z + 11f), new Vector3(8f, 3f, 0.3f), material, layer);
        }

        private static void Platforms(Transform root, SandboxMaterials materials, int groundLayer, int platformLayer)
        {
            // Shuttle: a dock 1 m high reached by two 0.33 m steps, a platform 6 m there and back in 6 s, a far dock.
            Box(root, "Shuttle_Step_1", new Vector3(-15f, 0.165f, SOUTH_Z + 3f), new Vector3(LANE_WIDTH, 0.33f, 1f),
                materials.block, groundLayer);
            Box(root, "Shuttle_Step_2", new Vector3(-15f, 0.33f, SOUTH_Z + 2f), new Vector3(LANE_WIDTH, 0.66f, 1f),
                materials.block, groundLayer);
            Box(root, "Shuttle_DockStart", new Vector3(-15f, 0.5f, SOUTH_Z), new Vector3(LANE_WIDTH, 1f, 3f), materials.block, groundLayer);
            Box(root, "Shuttle_DockEnd", new Vector3(-3f, 0.5f, SOUTH_Z), new Vector3(LANE_WIDTH, 1f, 3f), materials.block, groundLayer);
            MovingPlatform(root, "Shuttle", new Vector3(-12f, 0.85f, SOUTH_Z), new Vector3(LANE_WIDTH, 0.3f, 3f),
                new Vector3(6f, 0f, 0f), 6f, 0f, materials.platform, platformLayer);

            // Carousel: 4×4 m, 0.3 m high (one step up), turning 30 °/s.
            MovingPlatform(root, "Carousel", new Vector3(8f, 0.15f, SOUTH_Z), new Vector3(4f, 0.3f, 4f),
                Vector3.zero, 0f, 30f, materials.platform, platformLayer);
        }

        private static void MovingPlatform(Transform root, string name, Vector3 center, Vector3 size, Vector3 offset,
            float period, float spinSpeed, Material material, int layer)
        {
            GameObject platform = Box(root, name, center, size, material, layer);
            Rigidbody body = platform.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;

            MovingPlatformInstaller installer = platform.AddComponent<MovingPlatformInstaller>();
            EntityWiring.SetReference(installer, "_body", body);
            EntityWiring.SetVector3(installer, "_offset", offset);
            EntityWiring.SetFloat(installer, "_period", period);
            EntityWiring.SetFloat(installer, "_spinSpeed", spinSpeed);
            EntityWiring.AddEntity(platform, installer);
        }

        private static void Crates(Transform root, Material material, int layer)
        {
            Crate(root, "Crate_10kg", new Vector3(16f, 0.5f, SOUTH_Z + 2f), 1f, 10f, material, layer);
            Crate(root, "Crate_50kg", new Vector3(19f, 0.5f, SOUTH_Z + 2f), 1f, 50f, material, layer);
            Crate(root, "Crate_500kg", new Vector3(23f, 0.75f, SOUTH_Z + 2f), 1.5f, 500f, material, layer);
        }

        private static void Crate(Transform root, string name, Vector3 center, float size, float mass, Material material, int layer)
        {
            GameObject crate = Box(root, name, center, Vector3.one * size, material, layer);
            Rigidbody body = crate.AddComponent<Rigidbody>();
            body.mass = mass;
            body.interpolation = RigidbodyInterpolation.Interpolate;
        }
    }
}
