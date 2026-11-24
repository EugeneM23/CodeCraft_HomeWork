using Unity.Mathematics;

namespace Game.Voxels
{
    /// <summary>
    /// Town streets (VoxelTerrainSettings.Asphalt): the road is asphalt, not cobbles — worn grey with a dashed centre line,
    /// solid edge lines and zebra crossings before every junction, the paint flaked; cracks sunk a voxel, rectangular
    /// patches of newer asphalt, potholes with mud standing in them, whole stretches broken up. The kerb is the same
    /// granite as the cobbled streets. Beyond it, where a village street frays into the verge, a town street has a
    /// pavement of 80 cm flagstones a kerb high, the odd slab gone to earth, grass in the joints. All in whole voxels.
    /// </summary>
    public sealed partial class VoxelStructure
    {
        private partial struct BuildVoxelsJob
        {
            /// <summary>Asphalt stone flags (beside the shade, bits 0-1, and the cobble flags they share).</summary>
            private const int ASPHALT_PAINT = 1 << 12;
            private const int ASPHALT_PATCH = 1 << 13;
            private const int ASPHALT_CRACK = 1 << 14;

            /// <summary>Dash and gap of the centre line, voxels.</summary>
            private const int DASH = 15;

            /// <summary>Pavement flagstones, voxels square.</summary>
            private const int SLAB = 8;

            /// <summary>How far before a junction (m beyond the crossing street's kerb) the zebra runs, and how wide it is.</summary>
            private const float ZEBRA_FROM = 0.4f;
            private const float ZEBRA_WIDTH = 2f;

            /// <summary>A column of town street: what lies on top and how high, like StreetColumn does it for cobbles.</summary>
            private void AsphaltColumn(int zone, float2 at, float along, float across, float distance,
                ref int top, ref int soil, ref int stone)
            {
                int3 spot = new int3((int)math.floor(at.x / VoxelSize), 0, (int)math.floor(at.y / VoxelSize));
                float chance = VoxelMath.Hash01(spot, Seed + 61u);

                if (zone == VoxelTerrain.STREET_VERGE)
                {
                    // The pavement: from the kerb's outer edge, in slabs; level with the kerb top.
                    float outward = distance - RoadHalf - VoxelTerrain.KERB;
                    int a = (int)math.floor(along / SLAB);
                    int b = (int)math.floor(outward / VoxelSize / SLAB);
                    bool joint = Mod((int)math.floor(along), SLAB) == 0 || Mod((int)math.floor(outward / VoxelSize), SLAB) == 0;
                    float slab = VoxelMath.Hash01(new int3(a, b, 31), Seed);
                    soil = SOIL_STREET + VoxelTerrain.STREET_VERGE;
                    stone = (int)(VoxelMath.Hash01(new int3(a, b, 32), Seed) * 4f) & 3;

                    float wear = noise.snoise(at * 0.06f + 21.3f) * 0.7f + noise.snoise(at * 0.19f - 5.2f) * 0.3f;
                    float broken = math.smoothstep(0.1f, 0.5f, wear);
                    if (slab < 0.05f + broken * 0.3f)
                    {
                        // A slab gone: earth, or grass where it has been gone long.
                        stone = slab < 0.02f + broken * 0.12f ? STONE_GRASS : STONE_MISSING;
                        return;
                    }

                    top += 1;
                    if (joint)
                        stone |= chance < 0.25f + broken * 0.5f ? STONE_GRASS : STONE_JOINT;
                    return;
                }

                if (zone == VoxelTerrain.STREET_KERB)
                {
                    int kerbStone = (int)math.floor(along / 8f);
                    if (VoxelMath.Hash01(new int3(kerbStone, 0, 79), Seed) < 0.06f)
                    {
                        soil = SOIL_STREET + VoxelTerrain.STREET_ROAD;
                        stone = STONE_MISSING;
                        return;
                    }

                    soil = SOIL_STREET + VoxelTerrain.STREET_KERB;
                    stone = (int)(VoxelMath.Hash01(new int3(kerbStone, 0, 80), Seed) * 4f) & 3;
                    if (Mod((int)math.floor(along), 8) == 0)
                        stone |= STONE_JOINT;
                    top += 1;
                    return;
                }

                soil = SOIL_STREET + VoxelTerrain.STREET_ROAD;
                // The asphalt's grain: one shade per 3 x 3 voxels.
                stone = (int)(VoxelMath.Hash01(new int3(spot.x / 3, 5, spot.z / 3), Seed) * 4f) & 3;

                float wearRoad = noise.snoise(at * 0.06f + 21.3f) * 0.7f + noise.snoise(at * 0.19f - 5.2f) * 0.3f;
                float brokenRoad = math.smoothstep(0.1f, 0.5f, wearRoad);
                float edge = math.saturate((distance / math.max(0.01f, RoadHalf) - 0.75f) / 0.25f);

                // Potholes: a slow noise, many more where the road has broken up; mud stands in them.
                float hole = noise.snoise(at * 0.45f + 3.7f) * 0.7f + noise.snoise(at * 1.3f - 1.1f) * 0.3f;
                if (hole > 0.62f - brokenRoad * 0.4f)
                {
                    top -= math.min(3, 1 + (int)((hole - 0.62f + brokenRoad * 0.4f) * 10f));
                    stone = STONE_POTHOLE | (stone & 3);
                    return;
                }

                // Broken edges: the asphalt has crumbled off along the kerb, grass in the gap.
                if (edge > 0.3f && chance < edge * (0.15f + brokenRoad * 0.6f))
                {
                    top -= 1;
                    stone = (chance < edge * 0.08f ? STONE_GRASS : STONE_MISSING) | (stone & 3);
                    return;
                }

                // Cracks: thin wandering lines sunk a voxel; more of them where the road is worn.
                float crack = math.abs(noise.snoise(at * 0.55f + 17.1f) + noise.snoise(at * 1.7f - 3.3f) * 0.25f);
                if (crack < 0.015f + brokenRoad * 0.035f)
                {
                    top -= 1;
                    stone = ASPHALT_CRACK | (stone & 3);
                    return;
                }

                // Patches of newer asphalt: rectangles 2 m along the road, 1.2 m across, here and there.
                int pa = (int)math.floor(along / 20f);
                int pb = (int)math.floor(across / 12f);
                if (VoxelMath.Hash01(new int3(pa, pb, 41), Seed) < 0.1f)
                    stone |= ASPHALT_PATCH;

                // Paint: none in a junction; zebras before it; dashes down the middle; solid lines along the edges.
                if (InJunction(at, out float beyond))
                    return;
                bool paint = false;
                if (beyond > ZEBRA_FROM && beyond < ZEBRA_FROM + ZEBRA_WIDTH)
                    paint = Mod((int)math.floor(across), 6) < 3 && math.abs(across) * VoxelSize < RoadHalf - 0.3f;
                else if (math.abs(across) < 1f)
                    paint = Mod((int)math.floor(along), 2 * DASH) < DASH;
                else if (distance > RoadHalf - 0.4f && distance < RoadHalf - 0.25f)
                    paint = true;
                if (paint && chance > 0.2f + brokenRoad * 0.6f)
                    stone |= ASPHALT_PAINT;
            }

            /// <summary>
            /// Whether a point of road lies where two streets cross (within another street's road and kerb), and if
            /// not, how far it is beyond the nearest crossing street's kerb (m; large with none near).
            /// </summary>
            private bool InJunction(float2 at, out float beyond)
            {
                float near = float.MaxValue, second = float.MaxValue;
                for (int i = 0; i < StreetCount; i++)
                {
                    float4 s = Streets[i];
                    float2 ab = s.zw - s.xy;
                    float t = math.saturate(math.dot(at - s.xy, ab) / math.max(math.lengthsq(ab), 1e-4f));
                    float d = math.distance(at, s.xy + ab * t);
                    if (d < near)
                    {
                        second = near;
                        near = d;
                    }
                    else if (d < second)
                        second = d;
                }

                // The street we are on is the nearest; a crossing one is the second nearest (a street's own next
                // segment along the same line is as near as this one, so it reads as a crossing only past its end).
                beyond = second - RoadHalf - VoxelTerrain.KERB;
                return beyond < 0f;
            }

            /// <summary>A town street voxel: the asphalt, the kerb or the pavement on top, their beds beneath.</summary>
            private int AsphaltVoxel(int zone, int stone, int depth)
            {
                int shade = (stone & 3) + 1;
                if (depth == 0)
                {
                    if ((stone & STONE_GRASS) != 0)
                        return GrassTop(stone);
                    if ((stone & STONE_POTHOLE) != 0)
                        return (stone & 1) == 0 ? (int)Material.MudWet : (int)Material.MudDry;
                    if ((stone & STONE_MISSING) != 0)
                        return (int)Material.Dirt;
                    if (zone == VoxelTerrain.STREET_KERB)
                        return (stone & STONE_JOINT) != 0 ? (int)Material.Joint : (int)Material.Kerb | (shade << 8);
                    if (zone == VoxelTerrain.STREET_VERGE)
                        return (stone & STONE_JOINT) != 0 ? (int)Material.Joint : (int)Material.Flagstone | (shade << 8);
                    if ((stone & ASPHALT_CRACK) != 0)
                        return (int)Material.Iron;
                    if ((stone & ASPHALT_PAINT) != 0)
                        return (int)Material.Linen;
                    if ((stone & ASPHALT_PATCH) != 0)
                        return (int)Material.CobbleDark | (shade << 8);
                    return (int)Material.Joint | (shade << 8);
                }

                if (zone == VoxelTerrain.STREET_KERB && depth <= 2)
                    return (int)Material.Kerb | (shade << 8);
                if (zone == VoxelTerrain.STREET_ROAD && depth == 1 && (stone & (STONE_POTHOLE | STONE_MISSING)) == 0)
                    return (int)Material.Joint | (shade << 8);
                if ((stone & STONE_POTHOLE) != 0 && depth == 1)
                    return (int)Material.MudWet;
                if (depth <= 2)
                    return (int)Material.Concrete;
                return depth >= EARTH_DEPTH ? (int)Material.Rock : (int)Material.Dirt;
            }

            private static int GrassTop(int stone) => (stone & 2) == 0 ? (int)Material.Grass : (int)Material.MuddyGrass;
        }
    }
}
