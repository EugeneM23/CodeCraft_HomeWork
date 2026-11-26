using Atomic.Entities;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Where and how the sandbox puts an AI tank or a boss down (<see cref="EnemyTankSpawner"/>): the map inside its edge,
    /// a spot on the ground round the player, the way it faces, and the tank itself — painted and lit by its side.
    /// </summary>
    public static class EnemyTankSpawnUseCase
    {
        public const float MAP_INSET = 4f;       // spots stay this far inside the map's edge, m
        public const float DROP_HEIGHT = 60f;
        public const float LIFT = 0.6f;          // a spot is this high over the ground, m
        public const float ENEMY_HUE = 0.28f;    // green
        private const int SIDES = 12;

        /// <summary>The map's corners moved <see cref="MAP_INSET"/> inside.</summary>
        public static void InsetMap(Vector2 mapMin, Vector2 mapMax, out Vector2 min, out Vector2 max)
        {
            min = mapMin + Vector2.one * MAP_INSET;
            max = mapMax - Vector2.one * MAP_INSET;
        }

        /// <summary>
        /// A spot round <paramref name="player"/> (none — round the world's origin), inside the map, <see cref="LIFT"/> over
        /// the ground. <paramref name="randomSide"/> — from a random side (one <c>Random.value</c>); otherwise behind the
        /// player first. Twelve sides at <paramref name="distance"/>, then twelve at 0.6 of it.
        /// </summary>
        public static bool TryFindSpot(Transform player, float distance, bool randomSide, Vector2 mapMin, Vector2 mapMax,
            out Vector3 at, out Vector3 center)
        {
            center = player != null ? player.position : Vector3.zero;
            Vector3 back = player != null ? -player.forward : Vector3.back;
            float behind = Mathf.Atan2(back.z, back.x);
            // Inside the map and over ground: off the map's edge it fell through the void.
            at = default;
            bool found = false;
            float start = randomSide ? Random.value * Mathf.PI * 2f : behind;
            for (int i = 0; i < SIDES * 2 && !found; i++)
            {
                // Round from the start: a random side for the enemy, behind the player first for the ally.
                int step = (i % SIDES + 1) / 2 * (i % 2 == 0 ? 1 : -1);
                float a = start + step * Mathf.PI * 2f / 12f;
                float d = i < SIDES ? distance : distance * 0.6f;
                Vector3 p = center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * d;
                if (p.x < mapMin.x || p.x > mapMax.x || p.z < mapMin.y || p.z > mapMax.y)
                    continue;
                if (!Physics.Raycast(p + Vector3.up * DROP_HEIGHT, Vector3.down, out RaycastHit ground, DROP_HEIGHT * 2f,
                        ~0, QueryTriggerInteraction.Ignore))
                    continue;
                at = ground.point + Vector3.up * LIFT;
                found = true;
            }

            return found;
        }

        /// <summary>
        /// How a tank put at <paramref name="at"/> faces: from a random side — the player (<paramref name="center"/>);
        /// otherwise the way the player looks. Flat; none — world forward.
        /// </summary>
        public static Quaternion Facing(bool randomSide, Vector3 at, Vector3 center, Transform player)
        {
            Vector3 look = randomSide ? center - at : (player != null ? player.forward : Vector3.forward);
            look.y = 0f;
            return Quaternion.LookRotation(look.sqrMagnitude > 0.01f ? look : Vector3.forward);
        }

        /// <summary>A boss stands on the ground itself: the spot taken back down by <see cref="LIFT"/>.</summary>
        public static Vector3 BossSpot(Vector3 at) => at - Vector3.up * LIFT;

        /// <summary>
        /// A tank from <paramref name="prefab"/> at <paramref name="at"/>, named, with <typeparamref name="T"/> driving it.
        /// Enemies in green (the user), the player and allies keep the steel blue-grey; lamps for all, a searchlight for allies.
        /// </summary>
        public static T SpawnTank<T>(MonoEntity prefab, string name, Vector3 at, Quaternion rotation) where T : TankAIBrain
        {
            MonoEntity tank = Object.Instantiate(prefab, at, rotation); // perf-ok: sandbox hotkey spawn (J/K), moved from EnemyTankSpawner
            tank.name = name;
            bool enemy = typeof(T) == typeof(EnemyTankBrain);
            // Painted before the skin is built.
            if (enemy)
                Paint(tank, ENEMY_HUE);
            // Lamps (the user): enemies headlights and brake lights, allies a searchlight too.
            tank.gameObject.AddComponent<TankLamps>().Init(!enemy);
            return tank.gameObject.AddComponent<T>();
        }

        /// <summary>Every voxel model of <paramref name="tank"/> (inactive too) repainted to <paramref name="hue"/>.</summary>
        public static void Paint(MonoEntity tank, float hue)
        {
            foreach (Game.Voxels.VoxelizedModel model in tank.GetComponentsInChildren<Game.Voxels.VoxelizedModel>(true))
                model.RepaintHue = hue;
        }
    }
}
