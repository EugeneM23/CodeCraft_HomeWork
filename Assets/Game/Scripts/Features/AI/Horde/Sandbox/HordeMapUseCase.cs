using Game.Horde;
using Unity.Mathematics;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The map a horde's level grid must cover (the run's arena director moves the grid over its arena and leaves the rest of the
    /// map off it: the crowd then stops at the grid's edge): whether the grid still covers the map, and the box to rebuild it
    /// over. No state.
    /// </summary>
    public static class HordeMapUseCase
    {
        /// <summary>The grid counts as over the map within this of its edges, m.</summary>
        public const float SLACK = 0.5f;

        /// <summary>The level grid <paramref name="grid"/> covers the map <paramref name="mapMin"/>..<paramref name="mapMax"/> (XZ, within <see cref="SLACK"/>).</summary>
        public static bool CoversMap(in HordeNavGridSettings grid, Vector2 mapMin, Vector2 mapMax)
        {
            float2 min = grid.Origin;
            float2 max = grid.Origin + (float2)grid.Size * grid.CellSize;
            return min.x <= mapMin.x + SLACK && min.y <= mapMin.y + SLACK && max.x >= mapMax.x - SLACK && max.y >= mapMax.y - SLACK;
        }

        /// <summary>The map as the box the level grid is rebuilt over: its XZ rect from the ground's <paramref name="bottom"/> to its <paramref name="top"/>.</summary>
        public static Bounds MapBounds(Vector2 mapMin, Vector2 mapMax, float bottom, float top)
        {
            var bounds = new Bounds();
            bounds.SetMinMax(new Vector3(mapMin.x, bottom, mapMin.y), new Vector3(mapMax.x, top, mapMax.y));
            return bounds;
        }
    }
}
