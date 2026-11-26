using System.Reflection;
using Game.Voxels;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The rig of a test stand (TankLab, TankArmourLab): a gun held by the camera, aiming at the cursor, tracers, the
    /// cannon's blast as the game does it, the game's private numbers read once, and objects torn down in play and in tests.
    /// </summary>
    public static class LabRigUseCase
    {
        /// <summary>How far (m) a lab aims: a point under the cursor this close, else this far along the ray.</summary>
        private const float AIM_REACH = 200f;
        private const float AIM_MISS = 60f;

        /// <summary>
        /// Where a camera-held gun fires from: <paramref name="offset"/> m to the camera's right and as far down,
        /// so the tracer is seen flying off rather than straight away from the eye.
        /// </summary>
        public static Vector3 ComputeMuzzle(Transform camera, float offset) =>
            camera.position + camera.right * offset - camera.up * offset;

        /// <summary>What the cursor's <paramref name="ray"/> points at (solid colliders within 200 m), else a point 60 m along it.</summary>
        public static Vector3 PickAimPoint(Ray ray) =>
            Physics.Raycast(ray, out RaycastHit aim, AIM_REACH, ~0, QueryTriggerInteraction.Ignore) ? aim.point : ray.GetPoint(AIM_MISS);

        /// <summary>
        /// A blast as the cannon's own (ExplosionUseCase): a voxel crater of <paramref name="craterShare"/> of
        /// <paramref name="radius"/> at <paramref name="blastSpeed"/>, and the smoke blown out over
        /// <paramref name="smokeShare"/> of it.
        /// </summary>
        public static void Blast(Vector3 point, float radius, float craterShare, float blastSpeed, float smokeShare)
        {
            VoxelDamage.Blast(point, radius * craterShare, blastSpeed);
            VoxelSmoke.Blast(point, radius * smokeShare);
        }

        /// <summary>An unlit material of <paramref name="colour"/> (URP's, or the built-in one).</summary>
        public static Material CreateUnlitMaterial(Color colour)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            return new Material(shader) { color = colour };
        }

        /// <summary>A tracer: a cube of <paramref name="scale"/> with no collider, drawn with <paramref name="material"/>.</summary>
        public static Transform CreateTracer(Material material, Vector3 scale, string name = null)
        {
            var tracer = GameObject.CreatePrimitive(PrimitiveType.Cube);
            if (name != null)
                tracer.name = name;
            Discard(tracer.GetComponent<Collider>());
            tracer.transform.localScale = scale;
            tracer.GetComponent<Renderer>().sharedMaterial = material;
            return tracer.transform;
        }

        /// <summary>Puts a tracer at <paramref name="position"/>, its long side along <paramref name="direction"/>.</summary>
        public static void PlaceTracer(Transform tracer, Vector3 position, Vector3 direction)
        {
            tracer.position = position;
            tracer.rotation = Quaternion.LookRotation(direction);
        }

        /// <summary>
        /// A private const <paramref name="name"/> of <paramref name="type"/> (reflection; once, not per frame),
        /// or <paramref name="fallback"/> when it has none of that name.
        /// </summary>
        public static T ReadConst<T>(System.Type type, string name, T fallback)
        {
            FieldInfo field = type.GetField(name, BindingFlags.NonPublic | BindingFlags.Static);
            return field != null && field.IsLiteral ? (T)field.GetRawConstantValue() : fallback;
        }

        /// <summary>Destroys <paramref name="target"/>: at the frame's end in play, at once in the editor (tests).</summary>
        public static void Discard(Object target)
        {
            if (Application.isPlaying)
                Object.Destroy(target);
            else
                Object.DestroyImmediate(target);
        }
    }
}
