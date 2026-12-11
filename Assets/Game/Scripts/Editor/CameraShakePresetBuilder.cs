using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// The four camera shake presets the sandbox starts with (F1–F4). Each is made only when missing, so tuning
    /// in them survives a rebuild:
    /// - Subtle: a little bobbing and handheld;
    /// - Standard: the user's 2026-12-11 tuning — bobbing 0.5, ×0.5 at walk, ×1.4 at sprint;
    /// - Action: stronger bobbing and footfalls, heavier landings;
    /// - Documentary: Standard with Maya's Calm handheld (a slow, wide operator's sway), everything at half
    ///   (master 0.5) — the user's pick on 2026-12-11, the one the camera starts with.
    /// None of them rolls the horizon: the user turned the tilts off on 2026-12-11.
    /// </summary>
    public static class CameraShakePresetBuilder
    {
        public const string FOLDER = "Assets/Game/Configs/CameraShake";

        public static CameraShakeConfig[] Build()
        {
            Directory.CreateDirectory(FOLDER);
            AssetDatabase.Refresh();
            return new[]
            {
                Preset("Subtle", preset =>
                {
                    preset.bobbing = 0.3f;
                    preset.sprintScale = 1.2f;
                    preset.handheld = 0.3f;
                    preset.landing = 0.6f;
                }),
                Preset("Standard", preset => { }),
                Preset("Action", preset =>
                {
                    preset.bobbing = 0.8f;
                    preset.walkScale = 0.6f;
                    preset.sprintScale = 1.6f;
                    preset.bobFootfall = 1f;
                    preset.handheld = 0.6f;
                    preset.landing = 1.5f;
                }),
                Preset("Documentary", preset =>
                {
                    preset.master = 0.5f;
                    preset.bobbing = 0.35f;          // 0.5 × 0.7: the user wanted the steps 30 % weaker
                    preset.walkScale = 0.425f;       // 0.5 × 0.85: walking a little weaker still
                    preset.sprintScale = 0.98f;      // 1.4 × 0.7: running 30 % weaker still
                    preset.landing = 1.25f;          // a little stronger landing
                    preset.handheld = 1.2f;
                    preset.handheldSway = 2.57f;
                    preset.handheldSpeed = 0.245f;   // Maya's Calm 0.49, twice slower
                    preset.handheldJitter = 0.07f;
                    preset.handheldJitterHz = 2.71f;
                    preset.handheldDrift = 6.04f;
                }),
            };
        }

        private static CameraShakeConfig Preset(string name, Action<CameraShakeConfig> setUp)
        {
            string path = $"{FOLDER}/{name}CameraShakeConfig.asset";
            CameraShakeConfig preset = AssetDatabase.LoadAssetAtPath<CameraShakeConfig>(path);
            if (preset != null)
                return preset;

            preset = ScriptableObject.CreateInstance<CameraShakeConfig>();
            setUp(preset);
            AssetDatabase.CreateAsset(preset, path);
            return preset;
        }
    }
}
