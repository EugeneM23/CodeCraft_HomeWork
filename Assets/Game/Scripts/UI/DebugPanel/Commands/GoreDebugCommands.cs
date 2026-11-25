using Game.Voxels;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The zombie's death on the debug panel's «Враги» tab (the user tunes it on the shooting range): the torn body's
    /// cubes on or off, and the blood stain's size and pattern (VoxelBlood.Stain*). Live; not saved.
    /// </summary>
    public static class GoreDebugCommands
    {
        private const string TAB = WorldDebugCommands.ENEMIES;

        public static void Register()
        {
            DebugPanelRegistry.AddToggle(TAB, "Смерть: куски-кубики от снаряда", () => VoxelSpray.TornChunks,
                v => VoxelSpray.TornChunks = v, 30);
            DebugPanelRegistry.AddSlider(TAB, "Смерть: размер пятна крови ×", 0.5f, 4f, () => VoxelBlood.StainScale,
                v => VoxelBlood.StainScale = v, 31);
            DebugPanelRegistry.AddSlider(TAB, "Смерть: разброс размера пятна ±", 0f, 0.9f, () => VoxelBlood.StainJitter,
                v => VoxelBlood.StainJitter = v, 32);
            DebugPanelRegistry.AddSlider(TAB, "Смерть: клякс вокруг пятна, до", 0f, 6f, () => VoxelBlood.StainBlots,
                v => VoxelBlood.StainBlots = Mathf.RoundToInt(v), 33);
            DebugPanelRegistry.AddSlider(TAB, "Смерть: кляксы дальше всего, радиусов", 0.5f, 4f, () => VoxelBlood.StainBlotReach,
                v => VoxelBlood.StainBlotReach = v, 34);
            DebugPanelRegistry.AddSlider(TAB, "Смерть: плотность пятна, от", 0.1f, 1f, () => VoxelBlood.StainSolidMin,
                v => VoxelBlood.StainSolidMin = Mathf.Min(v, VoxelBlood.StainSolidMax), 35);
            DebugPanelRegistry.AddSlider(TAB, "Смерть: плотность пятна, до", 0.1f, 1f, () => VoxelBlood.StainSolidMax,
                v => VoxelBlood.StainSolidMax = Mathf.Max(v, VoxelBlood.StainSolidMin), 36);
        }
    }
}
