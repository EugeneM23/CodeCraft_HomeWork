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
    /// The tank destruction lab's own steps (TankLab): the orbiting camera, the hint, the game's gun numbers and
    /// machine-gun bullets boring through voxel armour. The stand's rig (aim, tracers, blast) is LabRigUseCase.
    /// </summary>
    public static class TankLabUseCase
    {
        /// <summary>
        /// The game's bullet and blast numbers (private consts of BulletCollisionBehaviour and ExplosionUseCase),
        /// read once; each one not found keeps its value from <paramref name="fallback"/>.
        /// </summary>
        public static LabGunNumbers ReadGunNumbers(LabGunNumbers fallback)
        {
            LabGunNumbers n = fallback;
            System.Type bullet = typeof(BulletCollisionBehaviour);
            n.ChipRadius = LabRigUseCase.ReadConst(bullet, "VOXEL_CHIP_RADIUS", n.ChipRadius);
            n.HoleRadius = LabRigUseCase.ReadConst(bullet, "WALL_HOLE_RADIUS", n.HoleRadius);
            n.Tunnel = LabRigUseCase.ReadConst(bullet, "WALL_TUNNEL_DEPTH", n.Tunnel);
            n.ChipForce = LabRigUseCase.ReadConst(bullet, "CHIP_FORCE", n.ChipForce);
            n.Pierces = LabRigUseCase.ReadConst(bullet, "MAX_WALL_PIERCES", n.Pierces);
            n.Debris = LabRigUseCase.ReadConst(bullet, "BULLET_DEBRIS", n.Debris);
            n.Armour = LabRigUseCase.ReadConst(bullet, "ARMOUR_TOUGHNESS", n.Armour);
            System.Type blast = typeof(ExplosionUseCase);
            n.CraterShare = LabRigUseCase.ReadConst(blast, "VOXEL_CRATER_SHARE", n.CraterShare);
            n.BlastSpeed = LabRigUseCase.ReadConst(blast, "VOXEL_BLAST_SPEED", n.BlastSpeed);
            n.SmokeShare = LabRigUseCase.ReadConst(blast, "VOXEL_SMOKE_SHARE", n.SmokeShare);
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
        public static bool FlyBullet(ref LabBullet b, float speed, float dt, RaycastHit[] hits, in LabGunNumbers n,
            VoxelSparks sparks)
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

                CombatVfxUseCase.Emit(sparks, hit.point, hit.normal, b.Direction);
                // Stopped by armour (or the ground): armour still gets a hole, chips flying in through it.
                if (body != null && !body.IsTerrain)
                    VoxelDamage.Punch(hit.point, b.Direction, n.HoleRadius, n.ChipForce, n.Debris, body);
                else
                    VoxelDamage.Impact(hit.point, b.Direction, n.ChipRadius, n.ChipForce, n.Debris);
                alive = false;
            }

            b.Position = start;
            if (b.Tracer != null)
                LabRigUseCase.PlaceTracer(b.Tracer, start, b.Direction);
            return alive;
        }
    }
}
