using System.Reflection;
using Game.Voxels;
using UnityEngine;

namespace Game
{
    /// <summary>The game's bullet and blast numbers the lab plays by (BulletCollisionBehaviour's and ExplosionUseCase's).</summary>
    public struct LabGunNumbers
    {
        public float ChipRadius;
        public float HoleRadius;
        public float Tunnel;
        public float ChipForce;
        public int Pierces;
        public int Debris;
        public float Armour;
        public float CraterShare;
        public float BlastSpeed;
        public float SmokeShare;

        /// <summary>The numbers as they stood when the lab was written, kept if the game's cannot be read.</summary>
        public static LabGunNumbers Default => new()
        {
            ChipRadius = 0.13f, HoleRadius = 0.3f, Tunnel = 0.9f, ChipForce = 9f, Pierces = 3, Debris = 40, Armour = 0.7f,
            CraterShare = 0.32f, BlastSpeed = 9f, SmokeShare = 0.7f
        };
    }

    /// <summary>One machine-gun bullet in the lab.</summary>
    public struct LabBullet
    {
        public Vector3 Position;
        public Vector3 Direction;
        public float Life;
        public int Pierced;
        public Collider Last;
        public Transform Tracer;
    }

    /// <summary>
    /// The tank destruction lab's steps (TankLab, and TankArmourLab on the same stand): the orbiting camera,
    /// aiming at the cursor, a fresh target on the table, machine-gun bullets boring through voxel armour and
    /// the cannon's blast, as the game does them.
    /// </summary>
    public static class TankLabUseCase
    {
        /// <summary>How far (m) the lab aims: a point under the cursor this close, else this far along the ray.</summary>
        private const float AIM_REACH = 200f;
        private const float AIM_MISS = 60f;

        /// <summary>
        /// The game's bullet and blast numbers (private consts of BulletCollisionBehaviour and ExplosionUseCase),
        /// read once; each one not found keeps its value from <paramref name="fallback"/>.
        /// </summary>
        public static LabGunNumbers ReadGunNumbers(LabGunNumbers fallback)
        {
            LabGunNumbers n = fallback;
            System.Type bullet = typeof(BulletCollisionBehaviour);
            n.ChipRadius = ReadConst(bullet, "VOXEL_CHIP_RADIUS", n.ChipRadius);
            n.HoleRadius = ReadConst(bullet, "WALL_HOLE_RADIUS", n.HoleRadius);
            n.Tunnel = ReadConst(bullet, "WALL_TUNNEL_DEPTH", n.Tunnel);
            n.ChipForce = ReadConst(bullet, "CHIP_FORCE", n.ChipForce);
            n.Pierces = ReadConst(bullet, "MAX_WALL_PIERCES", n.Pierces);
            n.Debris = ReadConst(bullet, "BULLET_DEBRIS", n.Debris);
            n.Armour = ReadConst(bullet, "ARMOUR_TOUGHNESS", n.Armour);
            System.Type blast = typeof(ExplosionUseCase);
            n.CraterShare = ReadConst(blast, "VOXEL_CRATER_SHARE", n.CraterShare);
            n.BlastSpeed = ReadConst(blast, "VOXEL_BLAST_SPEED", n.BlastSpeed);
            n.SmokeShare = ReadConst(blast, "VOXEL_SMOKE_SHARE", n.SmokeShare);
            return n;
        }

        // ---------- Camera ----------

        /// <summary>Right mouse drag flies the camera round: yaw with the mouse across, pitch (−5..70°) with it up and down.</summary>
        public static void TurnOrbit(Vector2 mouseDelta, ref float yaw, ref float pitch)
        {
            yaw += mouseDelta.x * 0.3f;
            pitch = Mathf.Clamp(pitch - mouseDelta.y * 0.15f, -5f, 70f);
        }

        /// <summary>The wheel moves the camera 0.8 m nearer or farther a notch, 4..25 m off.</summary>
        public static float ZoomOrbit(float distance, float scroll) =>
            Mathf.Abs(scroll) > 0.01f ? Mathf.Clamp(distance - Mathf.Sign(scroll) * 0.8f, 4f, 25f) : distance;

        /// <summary>The camera on its orbit round the focus: the yaw, pitch and distance the mouse set.</summary>
        public static void PlaceOrbit(Transform camera, Vector3 focus, float pitch, float yaw, float distance)
        {
            Quaternion look = Quaternion.Euler(pitch, yaw, 0f);
            camera.position = focus + look * new Vector3(0f, 0f, -distance);
            camera.rotation = look;
        }

        /// <summary>With the armour stand on (TankArmourLab) the left button fires its shells; the machine gun takes Shift.</summary>
        public static bool IsGunOnLeftButton(bool armourStandOn, bool shift) => !armourStandOn || shift;

        /// <summary>The help line in the lab's corner.</summary>
        public static string PickHint(bool armourStandOn) => armourStandOn
            ? "Space — фугасный снаряд   R — новая мишень\nПКМ + мышь — облёт камерой вокруг танка   колесо — ближе/дальше"
            : "ЛКМ — пулемёт   Space — снаряд пушки   R — новая мишень\nПКМ + мышь — облёт камерой вокруг танка   колесо — ближе/дальше";

        // ---------- Machine gun ----------

        /// <summary>A new bullet from the camera's muzzle toward <paramref name="to"/>, living 2 s.</summary>
        public static LabBullet MakeBullet(Vector3 from, Vector3 to, Transform tracer) =>
            new() { Position = from, Direction = (to - from).normalized, Life = 2f, Tracer = tracer };

        /// <summary>
        /// Flies a bullet on for <paramref name="dt"/> s: a voxel wall tough enough to be armour is bored through
        /// (up to the pierce count), the last thing struck is chipped and stops it. False once it is spent.
        /// </summary>
        public static bool FlyBullet(ref LabBullet b, float speed, float dt, RaycastHit[] hits, in LabGunNumbers n)
        {
            float step = speed * dt;
            b.Life -= dt;
            bool alive = b.Life > 0f;
            Vector3 start = b.Position;
            while (alive && step > 0f)
            {
                int count = Physics.RaycastNonAlloc(start, b.Direction, hits, step, ~0, QueryTriggerInteraction.Ignore);
                int best = -1;
                for (int h = 0; h < count; h++)
                    if (hits[h].collider != b.Last && (best < 0 || hits[h].distance < hits[best].distance))
                        best = h;
                if (best < 0)
                {
                    start += b.Direction * step;
                    break;
                }

                RaycastHit hit = hits[best];
                VoxelBody body = hit.collider.GetComponentInParent<VoxelBody>();
                if (body != null && !body.IsTerrain && body.Toughness >= n.Armour && b.Pierced < n.Pierces)
                {
                    b.Pierced++;
                    VoxelDamage.Punch(hit.point, b.Direction, n.HoleRadius, n.ChipForce, n.Debris, body);
                    b.Last = hit.collider;
                    step -= hit.distance;
                    start = hit.point + b.Direction * 0.01f;
                    continue;
                }

                VoxelSparks.Emit(hit.point, hit.normal, b.Direction);
                // Stopped by armour (or the ground): armour still gets a hole, chips flying in through it.
                if (body != null && !body.IsTerrain)
                    VoxelDamage.Punch(hit.point, b.Direction, n.HoleRadius, n.ChipForce, n.Debris, body);
                else
                    VoxelDamage.Impact(hit.point, b.Direction, n.ChipRadius, n.ChipForce, n.Debris);
                alive = false;
            }

            b.Position = start;
            if (b.Tracer != null)
                PlaceTracer(b.Tracer, start, b.Direction);
            return alive;
        }

        #region Generic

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

        #endregion
    }
}
