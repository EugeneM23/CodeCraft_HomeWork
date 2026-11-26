using UnityEngine;
using Game.Voxels;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Crumbs (the user): a foot of <see cref="SpiderBoss"/> set down on a house knocks a few tiny bits of it loose - its
    /// own colour there - and a little lighter dust; they trickle down to the ground (VoxelDebris crumbs: cheap, they lie
    /// a while and go). The house itself is not cut.
    /// </summary>
    public static class SpiderCrumbsUseCase
    {
        public const float CRUMB_CHANCE = 0.7f;   // of a footfall on a house
        public static readonly Color32 DUST = new(200, 195, 185, 255);

        /// <summary>The bits a footfall at <paramref name="foot"/> on a surface of <paramref name="normal"/> knocks loose, if any.</summary>
        public static void Shed(Vector3 foot, Vector3 normal)
        {
            if (Random.value > CRUMB_CHANCE)
                return;
            VoxelWorld world = VoxelWorld.Instance;
            VoxelDebris debris = world != null ? world.Debris : null;
            if (debris == null || !Physics.Raycast(foot + normal * 0.25f, -normal, out RaycastHit hit, 0.6f, ~0,
                    QueryTriggerInteraction.Ignore))
                return;
            VoxelBody house = hit.collider.GetComponentInParent<VoxelBody>();
            if (house == null || house.IsTerrain || !house.TryGetColor(hit.point - hit.normal * 0.05f, out Color32 colour))
                return; // the ground, a lamp post: none
            Vector3 at = hit.point + hit.normal * 0.06f;
            int bits = Random.Range(3, 8);
            for (int i = 0; i < bits; i++)
            {
                Vector3 velocity = hit.normal * Random.Range(0.3f, 1.1f) + Random.insideUnitSphere * 0.7f + Vector3.down * 0.4f;
                debris.Spawn(at + Random.insideUnitSphere * 0.1f, velocity, colour, Random.Range(0.06f, 0.12f));
            }
            Color32 dust = DustOf(colour);
            for (int i = 0; i < 3; i++)
                debris.Spawn(at + Random.insideUnitSphere * 0.1f, hit.normal * 0.4f + Random.insideUnitSphere * 0.4f, dust, 0.045f);
        }

        /// <summary>The dust's colour off a house's colour: lighter.</summary>
        public static Color32 DustOf(Color32 colour) => Color32.Lerp(colour, DUST, 0.55f);
    }
}
