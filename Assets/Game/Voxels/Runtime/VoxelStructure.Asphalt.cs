using Unity.Mathematics;

namespace Game.Voxels
{
    /// <summary>
    /// Town ground (VoxelTerrainSettings.Asphalt): a road network, not strips of cobbles. Each street has its own
    /// carriageway and pavement width; where streets meet, the carriageways join with rounded kerb corners (a smooth
    /// union of the streets' distance fields). Asphalt, worn: cracks sunk a voxel, rectangular patches, potholes with
    /// mud, the edge crumbled into grass; paint flaked: a double yellow centre line on a wide street, white dashes on
    /// the rest, edge lines, a zebra and a stop line on every approach to a junction. A granite kerb a voxel high, a
    /// flagstone pavement behind it. Off the street, rectangles of other ground: concrete driveways flush with the road
    /// (a dropped kerb where they cross the pavement), flagstone paths, asphalt parking lots with painted bays, lawns,
    /// dug beds, gravel. All in whole voxels.
    /// </summary>
    public sealed partial class VoxelStructure
    {
        private partial struct BuildVoxelsJob
        {
            /// <summary>Asphalt stone flags (beside the shade, bits 0-1, and the cobble flags they share).</summary>
            private const int ASPHALT_PAINT = 1 << 12;
            private const int ASPHALT_PATCH = 1 << 13;
            private const int ASPHALT_CRACK = 1 << 14;
            private const int ASPHALT_YELLOW = 1 << 15;

            /// <summary>Town zones (soil = SOIL_STREET + zone): the street's own, then the paved kinds after PAVED_ZONE.</summary>
            private const int ZONE_ROAD = 1;
            private const int ZONE_KERB = 2;
            private const int ZONE_PAVEMENT = 3;
            private const int PAVED_ZONE = 10;

            /// <summary>Radius (m) of the rounded corners where two carriageways meet.</summary>
            private const float CORNER = 3f;

            /// <summary>Dash and gap of a centre line, voxels.</summary>
            private const int DASH = 15;

            /// <summary>Pavement flagstones, voxels square.</summary>
            private const int SLAB = 8;

            /// <summary>Beyond the crossing street's carriageway (m): the zebra, then the stop line.</summary>
            private const float ZEBRA_FROM = 0.6f;
            private const float ZEBRA_TO = 3f;
            private const float STOP_FROM = 3.3f;
            private const float STOP_TO = 3.7f;

            /// <summary>A street at least this wide (half, m) is a main street: double yellow centre line, edge lines.</summary>
            private const float MAIN_HALF = 3.2f;

            private static float SMin(float a, float b, float k)
            {
                float h = math.max(k - math.abs(a - b), 0f) / k;
                return math.min(a, b) - h * h * k * 0.25f;
            }

            /// <summary>One column of town ground: which zone it is, how high its top lies and its stone.</summary>
            private void TownColumn(float2 at, ref int top, ref int soil, ref int stone)
            {
                int n = StreetCount;
                float f1 = 1e6f, f2 = 1e6f, smoothF = 1e6f, smoothG = 1e6f;
                int i1 = -1, i2 = -1;
                for (int i = 0; i < n; i++)
                {
                    float4 s = Streets[i];
                    float2 w = Streets[n + i].xy;
                    float2 ab = s.zw - s.xy;
                    float t = math.saturate(math.dot(at - s.xy, ab) / math.max(math.lengthsq(ab), 1e-4f));
                    float f = math.distance(at, s.xy + ab * t) - w.x;
                    if (f < f1)
                    {
                        f2 = f1;
                        i2 = i1;
                        f1 = f;
                        i1 = i;
                    }
                    else if (f < f2)
                    {
                        f2 = f;
                        i2 = i;
                    }

                    smoothF = SMin(smoothF, f, CORNER);
                    smoothG = SMin(smoothG, f - VoxelTerrain.KERB - w.y, CORNER);
                }

                if (i1 < 0)
                    return;

                if (smoothF < 0f)
                {
                    RoadColumn(at, i1, i2, f2, ref top, ref soil, ref stone);
                    return;
                }

                int rects = (Streets.Length - 2 * n) / 2;
                for (int r = 0; r < rects; r++)
                {
                    float4 rect = Streets[2 * n + 2 * r];
                    if (at.x < rect.x || at.x >= rect.z || at.y < rect.y || at.y >= rect.w)
                        continue;
                    PavedColumn((int)Streets[2 * n + 2 * r + 1].x, rect, at, ref top, ref soil, ref stone);
                    return;
                }

                int3 spot = new int3((int)math.floor(at.x / VoxelSize), 0, (int)math.floor(at.y / VoxelSize));
                float chance = VoxelMath.Hash01(spot, Seed + 61u);
                if (smoothF < VoxelTerrain.KERB)
                {
                    // The kerb: granite stones 80 cm long, laid on the world grid (the streets run along it); the odd one gone.
                    int kx = (int)math.floor(at.x / 0.8f), kz = (int)math.floor(at.y / 0.8f);
                    if (VoxelMath.Hash01(new int3(kx, kz, 79), Seed) < 0.04f)
                    {
                        soil = SOIL_STREET + ZONE_ROAD;
                        stone = STONE_MISSING;
                        return;
                    }

                    soil = SOIL_STREET + ZONE_KERB;
                    stone = (int)(VoxelMath.Hash01(new int3(kx, kz, 80), Seed) * 4f) & 3;
                    top += 1;
                    return;
                }

                if (smoothG < 0f)
                {
                    // The pavement: flagstones on the world grid, level with the kerb; slabs gone, grass in the joints.
                    int a = (int)math.floor(spot.x / (float)SLAB), b = (int)math.floor(spot.z / (float)SLAB);
                    bool joint = Mod(spot.x, SLAB) == 0 || Mod(spot.z, SLAB) == 0;
                    float slab = VoxelMath.Hash01(new int3(a, b, 31), Seed);
                    soil = SOIL_STREET + ZONE_PAVEMENT;
                    stone = (int)(VoxelMath.Hash01(new int3(a, b, 32), Seed) * 4f) & 3;
                    float broken = math.smoothstep(0.1f, 0.5f, Wear(at));
                    if (slab < 0.04f + broken * 0.25f)
                    {
                        stone = slab < 0.015f + broken * 0.1f ? STONE_GRASS : STONE_MISSING;
                        return;
                    }

                    top += 1;
                    if (joint)
                        stone |= chance < 0.2f + broken * 0.5f ? STONE_GRASS : STONE_JOINT;
                }
            }

            private static float Wear(float2 at) => noise.snoise(at * 0.06f + 21.3f) * 0.7f + noise.snoise(at * 0.19f - 5.2f) * 0.3f;

            /// <summary>
            /// A column of carriageway, of street <paramref name="i"/> (the nearest); <paramref name="other"/> is the
            /// next nearest street and <paramref name="beyond"/> how far this point lies outside its carriageway.
            /// </summary>
            private void RoadColumn(float2 at, int i, int other, float beyond, ref int top, ref int soil, ref int stone)
            {
                int n = StreetCount;
                float4 s = Streets[i];
                float half = Streets[n + i].x;
                float2 dir = math.normalizesafe(s.zw - s.xy);
                float along = math.dot(at - s.xy, dir) / VoxelSize;
                float acrossM = math.dot(at - s.xy, new float2(-dir.y, dir.x));
                float across = acrossM / VoxelSize;

                int3 spot = new int3((int)math.floor(at.x / VoxelSize), 0, (int)math.floor(at.y / VoxelSize));
                float chance = VoxelMath.Hash01(spot, Seed + 61u);
                soil = SOIL_STREET + ZONE_ROAD;
                // The asphalt's grain: one shade per 3 x 3 voxels.
                stone = (int)(VoxelMath.Hash01(new int3(spot.x / 3, 5, spot.z / 3), Seed) * 4f) & 3;

                float broken = math.smoothstep(0.1f, 0.5f, Wear(at));
                float edge = math.saturate((math.abs(acrossM) / math.max(0.01f, half) - 0.8f) / 0.2f);

                float hole = noise.snoise(at * 0.45f + 3.7f) * 0.7f + noise.snoise(at * 1.3f - 1.1f) * 0.3f;
                if (hole > 0.64f - broken * 0.4f)
                {
                    top -= math.min(3, 1 + (int)((hole - 0.64f + broken * 0.4f) * 10f));
                    stone = STONE_POTHOLE | (stone & 3);
                    return;
                }

                if (edge > 0.3f && chance < edge * (0.12f + broken * 0.5f))
                {
                    top -= 1;
                    stone = (chance < edge * 0.06f ? STONE_GRASS : STONE_MISSING) | (stone & 3);
                    return;
                }

                float crack = math.abs(noise.snoise(at * 0.55f + 17.1f) + noise.snoise(at * 1.7f - 3.3f) * 0.25f);
                if (crack < 0.015f + broken * 0.035f)
                {
                    top -= 1;
                    stone = ASPHALT_CRACK | (stone & 3);
                    return;
                }

                // Patches of newer asphalt: rectangles 2 m along the road, 1.2 m across.
                if (VoxelMath.Hash01(new int3((int)math.floor(along / 20f), (int)math.floor(across / 12f), 41), Seed) < 0.1f)
                    stone |= ASPHALT_PATCH;

                // Paint. None inside a junction.
                if (other >= 0 && beyond < 0.3f)
                    return;
                bool main = half >= MAIN_HALF;
                bool paint = false, yellow = false;
                if (other >= 0 && beyond > ZEBRA_FROM && beyond < ZEBRA_TO)
                    paint = Mod((int)math.floor(across), 6) < 3 && math.abs(acrossM) < half - 0.3f;
                else if (other >= 0 && beyond >= STOP_FROM && beyond < STOP_TO)
                {
                    // The stop line: across the lane that runs toward the junction (traffic keeps right).
                    float4 o = Streets[other];
                    float2 oab = o.zw - o.xy;
                    float ot = math.saturate(math.dot(at - o.xy, oab) / math.max(math.lengthsq(oab), 1e-4f));
                    float toward = math.sign(math.dot(o.xy + oab * ot - at, dir));
                    paint = acrossM * toward < 0f && math.abs(acrossM) < half - 0.2f;
                }
                else if (main && math.abs(across) >= 1f && math.abs(across) < 2f)
                {
                    paint = true;
                    yellow = true;
                }
                else if (!main && math.abs(across) < 1f)
                    paint = Mod((int)math.floor(along), 2 * DASH) < DASH;
                else if (main && math.abs(acrossM) > half - 0.45f && math.abs(acrossM) < half - 0.3f)
                    paint = true;

                if (paint && chance > 0.15f + broken * 0.6f)
                    stone |= yellow ? ASPHALT_YELLOW : ASPHALT_PAINT;
            }

            /// <summary>A column of one of the paved or planted rectangles.</summary>
            private void PavedColumn(int kind, float4 rect, float2 at, ref int top, ref int soil, ref int stone)
            {
                int3 spot = new int3((int)math.floor(at.x / VoxelSize), 0, (int)math.floor(at.y / VoxelSize));
                float chance = VoxelMath.Hash01(spot, Seed + 71u);
                soil = SOIL_STREET + PAVED_ZONE + kind;
                stone = (int)(chance * 4f) & 3;
                switch (kind)
                {
                    case VoxelTerrain.PAVED_DRIVEWAY:
                    {
                        // Concrete in 1.5 m slabs on the world grid, the joints dark, the odd crack.
                        bool joint = Mod(spot.x, 15) == 0 || Mod(spot.z, 15) == 0;
                        stone = (int)(VoxelMath.Hash01(new int3(spot.x / 15, spot.z / 15, 33), Seed) * 4f) & 3;
                        if (joint)
                            stone |= chance < 0.25f ? STONE_GRASS : STONE_JOINT;
                        else if (math.abs(noise.snoise(at * 0.9f + 4.4f)) < 0.02f)
                            stone |= ASPHALT_CRACK;
                        return;
                    }
                    case VoxelTerrain.PAVED_PATH:
                    {
                        // Flagstones 60 cm, a voxel up, grass between them.
                        bool joint = Mod(spot.x, 6) == 0 || Mod(spot.z, 6) == 0;
                        stone = (int)(VoxelMath.Hash01(new int3(spot.x / 6, spot.z / 6, 34), Seed) * 4f) & 3;
                        if (joint)
                            stone |= STONE_GRASS;
                        else
                            top += 1;
                        return;
                    }
                    case VoxelTerrain.PAVED_LOT:
                    {
                        // Asphalt; bays 2.5 m wide, 5 m deep along both long sides (one, if the lot is narrow).
                        stone = (int)(VoxelMath.Hash01(new int3(spot.x / 3, 6, spot.z / 3), Seed) * 4f) & 3;
                        float w = rect.z - rect.x, d = rect.w - rect.y;
                        bool alongX = w >= d;
                        float l = alongX ? at.x - rect.x : at.y - rect.y;
                        float c = alongX ? at.y - rect.y : at.x - rect.x;
                        float shortSide = alongX ? d : w;
                        bool bay = c < 5f || (shortSide >= 10f && c > shortSide - 5f);
                        bool line = bay && (Mod((int)math.floor(l / VoxelSize), 25) == 0 || math.abs(c - 5f) < 0.1f
                            || (shortSide >= 10f && math.abs(c - (shortSide - 5f)) < 0.1f));
                        if (line && chance > 0.25f)
                            stone |= ASPHALT_PAINT;
                        else if (math.abs(noise.snoise(at * 0.55f + 9.1f)) < 0.02f)
                        {
                            top -= 1;
                            stone |= ASPHALT_CRACK;
                        }

                        return;
                    }
                    case VoxelTerrain.PAVED_BED:
                        // Dug earth in ridges along the bed's long side.
                        if (Mod(rect.z - rect.x >= rect.w - rect.y ? spot.z : spot.x, 3) != 0)
                            top += 1;
                        return;
                    default:
                        return;
                }
            }

            /// <summary>A town ground voxel: what lies on top of the column's zone, and its bed beneath.</summary>
            private int AsphaltVoxel(int zone, int stone, int depth)
            {
                int shade = (stone & 3) + 1;
                if (zone >= PAVED_ZONE)
                    return PavedVoxel(zone - PAVED_ZONE, stone, depth, shade);

                if (depth == 0)
                {
                    if ((stone & STONE_GRASS) != 0)
                        return GrassTop(stone);
                    if ((stone & STONE_POTHOLE) != 0)
                        return (stone & 1) == 0 ? (int)Material.MudWet : (int)Material.MudDry;
                    if ((stone & STONE_MISSING) != 0)
                        return (int)Material.Dirt;
                    if (zone == ZONE_KERB)
                        return (int)Material.Kerb | (shade << 8);
                    if (zone == ZONE_PAVEMENT)
                        return (stone & STONE_JOINT) != 0 ? (int)Material.Joint : (int)Material.Flagstone | (shade << 8);
                    if ((stone & ASPHALT_CRACK) != 0)
                        return (int)Material.Iron;
                    if ((stone & ASPHALT_YELLOW) != 0)
                        return (int)Material.DryGrass;
                    if ((stone & ASPHALT_PAINT) != 0)
                        return (int)Material.Linen;
                    if ((stone & ASPHALT_PATCH) != 0)
                        return (int)Material.CobbleDark | (shade << 8);
                    return (int)Material.Joint | (shade << 8);
                }

                if (zone == ZONE_KERB && depth <= 2)
                    return (int)Material.Kerb | (shade << 8);
                if (zone == ZONE_ROAD && depth == 1 && (stone & (STONE_POTHOLE | STONE_MISSING)) == 0)
                    return (int)Material.Joint | (shade << 8);
                if ((stone & STONE_POTHOLE) != 0 && depth == 1)
                    return (int)Material.MudWet;
                if (depth <= 2)
                    return (int)Material.Concrete;
                return depth >= EARTH_DEPTH ? (int)Material.Rock : (int)Material.Dirt;
            }

            private int PavedVoxel(int kind, int stone, int depth, int shade)
            {
                switch (kind)
                {
                    case VoxelTerrain.PAVED_DRIVEWAY:
                        if (depth == 0 && (stone & STONE_GRASS) != 0)
                            return GrassTop(stone);
                        if (depth == 0 && (stone & (STONE_JOINT | ASPHALT_CRACK)) != 0)
                            return (int)Material.Joint;
                        return depth <= 2 ? (int)Material.Concrete | (shade << 8) : (int)Material.Dirt;
                    case VoxelTerrain.PAVED_PATH:
                        if (depth == 0 && (stone & STONE_GRASS) != 0)
                            return GrassTop(stone);
                        return depth <= 1 ? (int)Material.Flagstone | (shade << 8) : (int)Material.Dirt;
                    case VoxelTerrain.PAVED_LOT:
                        if (depth == 0 && (stone & ASPHALT_CRACK) != 0)
                            return (int)Material.Iron;
                        if (depth == 0 && (stone & ASPHALT_PAINT) != 0)
                            return (int)Material.Linen;
                        return depth <= 1 ? (int)Material.Joint | (shade << 8) : depth <= 2 ? (int)Material.Concrete : (int)Material.Dirt;
                    case VoxelTerrain.PAVED_LAWN:
                        return depth == 0 ? ((stone & 3) == 0 ? (int)Material.Grass : (int)Material.GrassLush) : (int)Material.Dirt;
                    case VoxelTerrain.PAVED_BED:
                        return depth == 0 && (stone & 3) == 0 ? (int)Material.MudDry : (int)Material.Dirt;
                    case VoxelTerrain.PAVED_GRAVEL:
                        return depth == 0 ? ((stone & 1) == 0 ? (int)Material.Rock : (int)Material.Stone) | (shade << 8)
                            : (int)Material.Dirt;
                    default:
                        return (int)Material.Dirt;
                }
            }

            private static int GrassTop(int stone) => (stone & 2) == 0 ? (int)Material.Grass : (int)Material.MuddyGrass;
        }
    }
}
