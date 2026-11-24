using Unity.Mathematics;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The blueprints of the town props: each PolygonApocalypse piece measured from the pack (Logs/TestTown/survey.txt)
    /// and redrawn on our 10 cm grid. Fronts face -Z, runs go along +X; the seed varies the details (missing boards,
    /// paint, rust). Prototype: drawn by hand in code, no voxelizer, nothing of the pack is needed at run time.
    /// </summary>
    public static partial class TownPropCatalog
    {
        /// <summary>The kind's voxels: a new grid each call (seed 1 and up; length in metres for runs, 0 — default).</summary>
        public static TownPropBlueprint Make(TownPropKind kind, uint seed, float length = 0f)
        {
            int run = length > 0f ? math.max(8, Mathf.RoundToInt(length / TownPropBlueprint.VOXEL_SIZE)) : 0;
            return kind switch
            {
                TownPropKind.FenceWood => FenceWood(seed, run > 0 ? run : 40, false),
                TownPropKind.FenceWoodBroken => FenceWood(seed, run > 0 ? run : 40, true),
                TownPropKind.FencePicket => FencePicket(seed, run > 0 ? run : 36),
                TownPropKind.FenceChain => FenceChain(seed, run > 0 ? run : 50, false),
                TownPropKind.FenceChainBroken => FenceChain(seed, run > 0 ? run : 50, true),
                TownPropKind.StreetLamp => StreetLamp(seed),
                TownPropKind.PowerPole => PowerPole(seed),
                TownPropKind.PowerPoleBroken => PowerPoleBroken(seed),
                TownPropKind.PowerLine => PowerLine(seed, run > 0 ? run : 160),
                TownPropKind.TrafficLight => TrafficLight(seed),
                TownPropKind.StopSign => StopSign(seed),
                TownPropKind.Mailbox => Mailbox(seed),
                TownPropKind.TrashCan => TrashCan(seed),
                TownPropKind.Dumpster => Dumpster(seed),
                TownPropKind.Barrel => Barrel(seed),
                TownPropKind.Crate => Crate(seed),
                TownPropKind.Pallet => Pallet(seed),
                TownPropKind.Barricade => Barricade(seed),
                TownPropKind.RoadBarrier => RoadBarrier(seed),
                TownPropKind.ConcreteBarrier => ConcreteBarrier(seed),
                TownPropKind.Sandbags => Sandbags(seed, run > 0 ? run : 30),
                TownPropKind.CarWreck => Car(seed, CarShape.Sedan),
                TownPropKind.SuvWreck => Car(seed, CarShape.Suv),
                TownPropKind.VanWreck => Car(seed, CarShape.Van),
                TownPropKind.Bench => Bench(seed),
                TownPropKind.Hydrant => Hydrant(seed),
                TownPropKind.TirePile => TirePile(seed),
                TownPropKind.Cone => Cone(seed),
                TownPropKind.DeadTree => DeadTree(seed),
                TownPropKind.Bush => Bush(seed),
                TownPropKind.Rubble => Rubble(seed),
                TownPropKind.TreeStump => TreeStump(seed),
                _ => Crate(seed)
            };
        }

        /// <summary>The prop's box in metres (for gizmos and placing).</summary>
        public static Vector3 Footprint(TownPropKind kind, float length = 0f)
        {
            int3 s = Make(kind, 1, length).Size;
            return new Vector3(s.x, s.y, s.z) * TownPropBlueprint.VOXEL_SIZE;
        }

        /// <summary>Faded car paints: beige, blue-grey, oxblood, olive, the white gone grey.</summary>
        private static readonly Color[] CarPaints =
        {
            new(0.42f, 0.39f, 0.32f), new(0.24f, 0.29f, 0.33f), new(0.36f, 0.16f, 0.14f), new(0.3f, 0.31f, 0.22f), new(0.55f, 0.54f, 0.5f)
        };
    }
}
