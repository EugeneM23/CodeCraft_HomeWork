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
                TownPropKind.PowerSpan => PowerLine(seed, run > 0 ? run : 240, false),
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
                TownPropKind.Gate => Gate(seed, run > 0 ? run : 14),
                TownPropKind.Garage => Garage(seed),
                TownPropKind.Shed => Shed(seed),
                TownPropKind.WashingLine => WashingLine(seed),
                TownPropKind.LetterBox => LetterBox(seed),
                TownPropKind.WheelieBin => WheelieBin(seed),
                TownPropKind.Hedge => Hedge(seed, run > 0 ? run : 30),
                TownPropKind.GasPumps => GasPumps(seed),
                TownPropKind.ParkLamp => ParkLamp(seed),
                TownPropKind.Fountain => Fountain(seed),
                TownPropKind.Swing => Swing(seed),
                TownPropKind.PicnicTable => PicnicTable(seed),
                TownPropKind.Kennel => Kennel(seed),
                TownPropKind.TrashBags => TrashBags(seed),
                TownPropKind.Billboard => Billboard(seed),
                _ => Crate(seed)
            };
        }

        /// <summary>The prop's box in metres (for gizmos and placing).</summary>
        public static Vector3 Footprint(TownPropKind kind, float length = 0f)
        {
            int3 s = Make(kind, 1, length).Size;
            return new Vector3(s.x, s.y, s.z) * TownPropBlueprint.VOXEL_SIZE;
        }

        /// <summary>A traffic light's three lamps (red, amber, green), local metres from its foot, in front of the glass.</summary>
        public static readonly Vector3[] TrafficLamps = { new(0f, 4.1f, -0.15f), new(0f, 3.7f, -0.15f), new(0f, 3.3f, -0.15f) };

        /// <summary>Where a lamp kind's glass is, local metres from the prop's foot (none for other kinds): a light goes there at night.</summary>
        public static Vector3[] LampHeads(TownPropKind kind) => kind switch
        {
            TownPropKind.StreetLamp => new[] { new Vector3(-0.4f, 4.45f, 0f), new Vector3(0.4f, 4.45f, 0f) },
            TownPropKind.ParkLamp => new[] { new Vector3(0f, 3.25f, 0f) },
            _ => System.Array.Empty<Vector3>()
        };

        /// <summary>
        /// Smaller than a car (fences, hedges, bushes, poles, signs, bins, benches...): the tank drives straight through it
        /// (the user, 2026-11-24): it stands on the Flimsy layer, which the tank's hull does not collide with, and
        /// TownPropCrusher breaks it where the hull passes. Wrecks, garages, sheds, the fountain, concrete blocks and
        /// rubble heaps still stop the tank until it rams them apart.
        /// </summary>
        public static bool Flimsy(TownPropKind kind) => kind is not (TownPropKind.CarWreck or TownPropKind.SuvWreck or TownPropKind.VanWreck
            or TownPropKind.Garage or TownPropKind.Shed or TownPropKind.Fountain or TownPropKind.ConcreteBarrier or TownPropKind.Rubble);

        /// <summary>Faded car paints: beige, blue-grey, oxblood, olive, the white gone grey.</summary>
        private static readonly Color[] CarPaints =
        {
            new(0.42f, 0.39f, 0.32f), new(0.24f, 0.29f, 0.33f), new(0.36f, 0.16f, 0.14f), new(0.3f, 0.31f, 0.22f), new(0.55f, 0.54f, 0.5f)
        };
    }
}
