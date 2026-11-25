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

            DebugPanelRegistry.AddToggle(TAB, "Кровь от фугаса: от танка (выкл. — на танк)", () => ShellHitSparksUseCase.FleshAway,
                v => ShellHitSparksUseCase.FleshAway = v, 37);
            DebugPanelRegistry.AddSlider(TAB, "Кровь от фугаса: ширина веера", 0f, 1.5f, () => ShellHitSparksUseCase.FleshAwaySpread,
                v => ShellHitSparksUseCase.FleshAwaySpread = v, 38);
            DebugPanelRegistry.AddToggle(TAB, "Кровавая дымка", () => VoxelSpray.MistOn, v => VoxelSpray.MistOn = v, 39);
            DebugPanelRegistry.AddSlider(TAB, "Дымка: капель", 0f, 200f, () => VoxelSpray.MistDrops,
                v => VoxelSpray.MistDrops = Mathf.RoundToInt(v), 40);
            DebugPanelRegistry.AddSlider(TAB, "Дымка: размер капли, см", 0.3f, 5f, () => VoxelSpray.MistSize * 100f,
                v => VoxelSpray.MistSize = v / 100f, 41);
            DebugPanelRegistry.AddSlider(TAB, "Дымка: скорость, м/с", 0.5f, 12f, () => VoxelSpray.MistSpeed,
                v => VoxelSpray.MistSpeed = v, 42);
            DebugPanelRegistry.AddSlider(TAB, "Дымка: разлёт (0 — струя)", 0f, 2f, () => VoxelSpray.MistSpread,
                v => VoxelSpray.MistSpread = v, 43);
            DebugPanelRegistry.AddSlider(TAB, "Дымка: воздух держит (больше — висит дольше)", 0f, 8f, () => VoxelDebris.MistDrag,
                v => VoxelDebris.MistDrag = v, 44);
            DebugPanelRegistry.AddSlider(TAB, "Дымка: тяжесть (доля g)", 0.02f, 1f, () => VoxelDebris.MistGravity,
                v => VoxelDebris.MistGravity = v, 45);
            DebugPanelRegistry.AddSlider(TAB, "Смерть: дымка на месте зомби ×", 0f, 5f, () => VoxelSpray.DeathMist,
                v => VoxelSpray.DeathMist = v, 46);
            DebugPanelRegistry.AddSlider(TAB, "Смерть: капель лужи под зомби", 0f, 60f, () => VoxelSpray.PoolDrops,
                v => VoxelSpray.PoolDrops = Mathf.RoundToInt(v), 47);
            DebugPanelRegistry.AddSlider(TAB, "Смерть: радиус лужи, м", 0.1f, 1.5f, () => VoxelSpray.PoolRadius,
                v => VoxelSpray.PoolRadius = v, 48);
            DebugPanelRegistry.AddSlider(TAB, "Смерть: унос крови по выстрелу (1 — как было)", 0f, 1f, () => VoxelSpray.ShotCarry,
                v => VoxelSpray.ShotCarry = v, 49);
            DebugPanelRegistry.AddSlider(TAB, "Смерть: наклон ленты (1 — как было)", 0f, 1f, () => VoxelDebris.SheetLean,
                v => VoxelDebris.SheetLean = v, 50);
            DebugPanelRegistry.AddToggle(TAB, "Дым снаряда только при попадании в землю", () => ExplosionUseCase.SmokeOnlyOnGround,
                v => ExplosionUseCase.SmokeOnlyOnGround = v, 51);

            DebugPanelRegistry.AddToggle(TAB, "Туман-облако (как дым выстрела)", () => BloodMistCloud.On, v => BloodMistCloud.On = v, 52);
            DebugPanelRegistry.AddToggle(TAB, "Туман: старые мелкие капли", () => VoxelSpray.MistDropsOn, v => VoxelSpray.MistDropsOn = v, 53);
            DebugPanelRegistry.AddSlider(TAB, "Облако: кубиков", 0f, 200f, () => BloodMistCloud.Cubes,
                v => BloodMistCloud.Cubes = Mathf.RoundToInt(v), 54);
            DebugPanelRegistry.AddSlider(TAB, "Облако: размер кубика, м", 0.05f, 1f, () => BloodMistCloud.Size, v => BloodMistCloud.Size = v, 55);
            DebugPanelRegistry.AddSlider(TAB, "Облако: живёт, с", 0.5f, 12f, () => BloodMistCloud.Life, v => BloodMistCloud.Life = v, 56);
            DebugPanelRegistry.AddSlider(TAB, "Облако: плотность", 0.02f, 1f, () => BloodMistCloud.Opacity, v => BloodMistCloud.Opacity = v, 57);
            DebugPanelRegistry.AddSlider(TAB, "Облако: скорость, м/с", 0f, 8f, () => BloodMistCloud.Speed, v => BloodMistCloud.Speed = v, 58);
            DebugPanelRegistry.AddSlider(TAB, "Облако: оседает (м/с², меньше 0 — вниз)", -2f, 1f, () => BloodMistCloud.Settle,
                v => BloodMistCloud.Settle = v, 59);
            DebugPanelRegistry.AddSlider(TAB, "Брызги: подъём струи по выстрелу (было 0.47)", 0f, 3f, () => VoxelSpray.ShotElevation,
                v => VoxelSpray.ShotElevation = v, 60);
            DebugPanelRegistry.AddSlider(TAB, "Брызги: доля в стороны (было 0.15)", 0f, 0.4f, () => VoxelSpray.SideShare,
                v => VoxelSpray.SideShare = v, 61);
            DebugPanelRegistry.AddSlider(TAB, "Брызги: подъём боковых (было 0.8)", 0f, 3f, () => VoxelSpray.SideLift,
                v => VoxelSpray.SideLift = v, 62);
            DebugPanelRegistry.AddSlider(TAB, "Кровь от фугаса: подъём веера (было 0.35)", 0f, 3f, () => ShellHitSparksUseCase.FleshUp,
                v => ShellHitSparksUseCase.FleshUp = v, 63);
            DebugPanelRegistry.AddSlider(TAB, "Снаряд: площадь поражения существ (1 — вся)", 0.1f, 1f, () => ExplosionUseCase.CreatureArea,
                v => ExplosionUseCase.CreatureArea = v, 64);
            DebugPanelRegistry.AddToggle(TAB, "Рикошет: и для пулемёта", () => ShellBounceUseCase.MachineGun,
                v => ShellBounceUseCase.MachineGun = v, 65);
            DebugPanelRegistry.AddToggle(TAB, "Рикошет: без врага рядом — в случайную сторону", () => ShellBounceUseCase.RandomWhenAlone,
                v => ShellBounceUseCase.RandomWhenAlone = v, 66);
            DebugPanelRegistry.AddSlider(TAB, "Днём: яркость пуль и снарядов ×", 1f, 8f, () => SandboxDaylight.DayGlow, v =>
            {
                SandboxDaylight.DayGlow = v;
                if (SandboxDaylight.Day)
                    ShellGlowView.Glow = v;
            }, 67);
            DebugPanelRegistry.AddSlider(TAB, "Днём: толщина пуль и снарядов ×", 1f, 5f, () => SandboxDaylight.DayThickness, v =>
            {
                SandboxDaylight.DayThickness = v;
                if (SandboxDaylight.Day)
                    ShellGlowView.Thickness = v;
            }, 68);
        }
    }
}
