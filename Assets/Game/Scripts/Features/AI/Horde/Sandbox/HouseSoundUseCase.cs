using System.Collections.Generic;
using Game.Voxels;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Something in the houses (<see cref="SandboxHouseSounds"/>, the user): which house sounds as our tanks drive by, when, which
    /// voice, where in it, and how a voice fades. No state: the lists, the house timers and the voice bag are the caller's;
    /// the random rolls are UnityEngine.Random's, in the order the sounds always drew them.
    /// </summary>
    public static class HouseSoundUseCase
    {
        /// <summary>Metres from a house our tank sets it off.</summary>
        public const float NEAR = 15f;
        /// <summary>Seconds between any two.</summary>
        public const float GAP_MIN = 8f, GAP_MAX = 16f;
        /// <summary>Seconds before the same house sounds again.</summary>
        public const float HOUSE_GAP_MIN = 40f, HOUSE_GAP_MAX = 90f;
        /// <summary>A house in reach sounds only so often when the time comes.</summary>
        public const float CHANCE = 0.8f;
        /// <summary>The user: louder (1 was still lost under the music); PlayOneShot amplifies past 1.</summary>
        public const float VOLUME = 2.5f;
        /// <summary>Seconds a whisper lasts at most (the user heard only the 41 s one).</summary>
        public const float MAX_MIN = 6f, MAX_MAX = 8f;
        /// <summary>The houses are looked up again this often, s.</summary>
        public const float HOUSES_EVERY = 3f;
        /// <summary>A static voxel body with at least this many solid voxels is a house.</summary>
        public const int HOUSE_SOLIDS = 2000;

        /// <summary>The next voice: every one in turn, shuffled into <paramref name="bag"/> (the caller's), never the same twice running.</summary>
        public static AudioClip NextClip(List<AudioClip> bag, AudioClip[] clips, AudioClip lastClip)
        {
            if (bag.Count == 0)
            {
                bag.AddRange(clips);
                for (int i = bag.Count - 1; i > 0; i--)
                {
                    int j = Random.Range(0, i + 1);
                    (bag[i], bag[j]) = (bag[j], bag[i]);
                }
                if (bag.Count > 1 && bag[bag.Count - 1] == lastClip)
                    (bag[0], bag[bag.Count - 1]) = (bag[bag.Count - 1], bag[0]);
            }
            AudioClip next = bag[bag.Count - 1];
            bag.RemoveAt(bag.Count - 1);
            return next;
        }

        /// <summary>The houses among <paramref name="bodies"/> into <paramref name="houses"/> (cleared first): static bodies, not terrain, big enough.</summary>
        public static void CollectHouses(IReadOnlyList<VoxelBody> bodies, List<VoxelBody> houses)
        {
            houses.Clear();
            for (int i = 0; i < bodies.Count; i++)
            {
                VoxelBody body = bodies[i];
                if (body != null && body.IsCreated && !body.IsTerrain && body.IsStatic && body.SolidCount >= HOUSE_SOLIDS)
                    houses.Add(body);
            }
        }

        /// <summary>
        /// Our tanks into <paramref name="ours"/> (cleared first): the player's (<paramref name="player"/>, when there is one) and the
        /// allies on duty (the user: a house near an ally whispers too, and every searchlight looks - SearchlightCues).
        /// </summary>
        public static void CollectOurs(Transform player, IReadOnlyList<AllyTankBrain> allies, List<Transform> ours)
        {
            ours.Clear();
            if (player != null)
                ours.Add(player);
            for (int i = 0; i < allies.Count; i++)
                if (allies[i] != null && allies[i].enabled)
                    ours.Add(allies[i].transform);
        }

        /// <summary>The nearest house within <see cref="NEAR"/> of one of <paramref name="ours"/> that has kept quiet long enough by <paramref name="time"/>; null when none.</summary>
        public static VoxelBody PickHouse(List<VoxelBody> houses, List<Transform> ours, Dictionary<VoxelBody, float> quietUntil, float time)
        {
            VoxelBody pick = null;
            float best = NEAR * NEAR;
            foreach (VoxelBody house in houses)
            {
                if (house == null || (quietUntil.TryGetValue(house, out float quiet) && time < quiet))
                    continue;
                foreach (Transform tank in ours)
                {
                    Vector3 d = house.WorldBounds.ClosestPoint(tank.position) - tank.position;
                    d.y = 0f;
                    if (d.sqrMagnitude < best)
                    {
                        best = d.sqrMagnitude;
                        pick = house;
                    }
                }
            }

            return pick;
        }

        /// <summary>
        /// A playing voice's volume this frame: it fades out when monsters are on the player (<paramref name="fight"/>, in 0.4 s) or it
        /// has gone on long enough (<paramref name="pastCut"/>, in 1.2 s), else it comes back to full.
        /// </summary>
        public static float FadedVolume(float volume, bool fight, bool pastCut, float deltaTime)
        {
            bool hush = fight || pastCut;
            return Mathf.MoveTowards(volume, hush ? 0f : 1f, deltaTime / (fight ? 0.4f : 1.2f));
        }

        /// <summary>A random spot within the house <paramref name="bounds"/>, a metre in from its walls, floor and roof.</summary>
        public static Vector3 SpotIn(Bounds bounds) =>
            new(Random.Range(bounds.min.x + 1f, bounds.max.x - 1f), Mathf.Lerp(bounds.min.y + 1f, bounds.max.y - 1f, Random.value),
                Random.Range(bounds.min.z + 1f, bounds.max.z - 1f));
    }
}
