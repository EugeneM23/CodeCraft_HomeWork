using UnityEngine;

namespace Game
{
    /// <summary>
    /// A camera shake preset: how much bobbing, handheld and landing kick the camera has, and their parts. The
    /// third-person camera config lists the presets; F1–F4 pick one in Play. The algorithms are ports of MayaScripts'
    /// maya_camshake (Bobbing, Handheld, Impact).
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Cameras/Camera Shake Config", fileName = "CameraShakeConfig")]
    public sealed class CameraShakeConfig : ScriptableObject
    {
        [Header("Overall")]
        [Tooltip("Everything at once: bobbing, handheld and the landing.")]
        [Range(0, 3)] public float master = 1f;
        [Tooltip("The bobbing as a share of a real head's (1 is a first-person head).")]
        [Range(0, 3)] public float bobbing = 0.5f;
        [Tooltip("The operator's handheld shake.")]
        [Range(0, 3)] public float handheld = 0.5f;
        [Tooltip("The landing's kick.")]
        [Range(0, 3)] public float landing = 1f;

        [Header("Bobbing by speed")]
        [Tooltip("The bobbing × this at walk speed and slower (crouching too).")]
        [Range(0, 3)] public float walkScale = 0.5f;
        [Tooltip("The bobbing × this at sprint speed; between walk and sprint it changes smoothly.")]
        [Range(0, 3)] public float sprintScale = 1.4f;

        [Header("Bobbing parts (× the gait's own values from the Maya formula)")]
        [Tooltip("Up and down.")]
        [Range(0, 3)] public float bobUp = 1f;
        [Tooltip("Side to side, toward the stance foot.")]
        [Range(0, 3)] public float bobSide = 1f;
        [Tooltip("The nod down as the body rises.")]
        [Range(0, 3)] public float bobNod = 1f;
        [Tooltip("The head's turn toward the striking foot.")]
        [Range(0, 3)] public float bobTurn = 1f;
        [Tooltip("Roll toward the stance foot, degrees peak to peak. Off by the user (2026-12-11): no horizon tilts.")]
        [Min(0)] public float bobRoll = 0f;
        [Tooltip("A short jolt at every footfall, degrees (it drops half as many cm).")]
        [Min(0)] public float bobFootfall = 0.6f;
        [Tooltip("How much the steps differ from each other, %.")]
        [Range(0, 50)] public float bobVariation = 10f;
        [Tooltip("How fast the bobbing comes in and dies as the character starts, stops or leaves the ground, 1/s.")]
        [Min(0)] public float bobFade = 6f;
        [Tooltip("Slower than this the character stands and does not bob, m/s.")]
        [Min(0)] public float bobMinSpeed = 0.3f;

        [Header("Handheld (Maya's presets: Calm sway 2.57, speed 0.49, jitter 0.07 at 2.71 Hz, roll 0.38, drift 6.04; Handheld = the defaults; Nervous sway 1.8, speed 1.8, jitter 0.3 at 9.5 Hz, roll 0.5, drift 3)")]
        [Tooltip("The slow sway of the body and the hands' corrections, degrees peak to peak.")]
        [Min(0)] public float handheldSway = 1f;
        [Tooltip("How fast the sway and the drift wander (1 is 0.25 Hz of sway).")]
        [Min(0.01f)] public float handheldSpeed = 1f;
        [Tooltip("The hands' tremor, degrees peak to peak.")]
        [Min(0)] public float handheldJitter = 0.12f;
        [Tooltip("The tremor's own rate, Hz.")]
        [Range(1, 15)] public float handheldJitterHz = 7f;
        [Tooltip("The roll's share of the sway and the tremor (0..1). Off by the user (2026-12-11): no horizon tilts.")]
        [Range(0, 1)] public float handheldRoll = 0f;
        [Tooltip("The camera's own travel, cm peak to peak.")]
        [Min(0)] public float handheldDrift = 1.5f;

        [Header("Landing")]
        [Tooltip("Landings slower than this do not shake the camera, m/s.")]
        [Min(0)] public float landingMinSpeed = 3f;
        [Tooltip("The camera's drop per m/s of landing speed above the minimum, m.")]
        [Min(0)] public float landingDrop = 0.03f;
        [Tooltip("The nod down per m/s of landing speed above the minimum, degrees.")]
        [Min(0)] public float landingPitch = 0.6f;
        [Min(0)] public float landingMaxDrop = 0.3f;
        [Min(0)] public float landingMaxPitch = 5f;
        [Tooltip("The landing's wave, crest to crest, s.")]
        [Min(0.01f)] public float landingWave = 0.35f;
        [Tooltip("How long the landing rings, s.")]
        [Min(0.01f)] public float landingSpan = 0.6f;
    }
}
