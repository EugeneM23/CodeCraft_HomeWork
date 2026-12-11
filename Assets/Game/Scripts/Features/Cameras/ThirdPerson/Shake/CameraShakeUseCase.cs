using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The camera's shake over its base pose, ported from MayaScripts' maya_camshake:
    /// - waves: a sine that dies under a Sharp envelope, the shape of Maya's Impact (the footfall's jolt, the landing);
    /// - Handheld: an operator holding the camera — a slow sway (3 octaves of smooth noise), the hands' tremor
    ///   (a sine whose strength and phase wander) and a little drift (2 octaves), along the camera's own axes;
    /// - the landing's kick: the camera drops and nods down by how hard the character came down.
    /// </summary>
    public static class CameraShakeUseCase
    {
        private const float SHARP_POWER = 6f;     // Sharp: (1 − u)^6, gone within the first waves
        private const int CREST_PROBES = 32;
        private const float SWAY_HZ = 0.25f;      // the body's drift and the hands' corrections, × Speed
        private const float DRIFT_HZ = 0.2f;      // the camera's own travel, × Speed
        private const float CM = 0.01f;
        private const int SEED = 1;

        private static readonly Vector3 SwayAxes = new(0.75f, 1f, 1f);    // tilt, pan, roll: an operator aims better up-down
        private static readonly Vector3 DriftAxes = new(0.7f, 1f, 0.4f);   // side, up, push

        public static readonly CameraKickState NoKick = new(float.PositiveInfinity, 0f, 0f);

        /// <summary>
        /// A sine from t = 0 with `wave` seconds crest to crest, dying by (1 − t/span)^6. It is 1 at its first
        /// crest and 0 before 0 and after span.
        /// </summary>
        public static float Waves(float t, float wave, float span)
        {
            if (t <= 0f || t >= span || wave <= 0f)
                return 0f;
            return Raw(t, wave, span) / Crest(wave, span);
        }

        /// <summary>The preset the camera starts with: startPreset in the list, or none.</summary>
        public static CameraShakeConfig StartPreset(ThirdPersonCameraConfig config)
        {
            CameraShakeConfig[] presets = config.shakePresets;
            if (presets == null || presets.Length == 0)
                return null;
            return presets[Mathf.Clamp(config.startPreset, 0, presets.Length - 1)];
        }

        /// <summary>Picks the camera's shake preset by its index in the config's list; an index past the list is ignored.</summary>
        public static void SelectPreset(IEntity camera, int index)
        {
            CameraShakeConfig[] presets = camera.GetCameraConfig().shakePresets;
            if (presets != null && index >= 0 && index < presets.Length && presets[index] != null)
                camera.GetShakePreset().Value = presets[index];
        }

        public static CameraShakePose Handheld(float time, CameraShakeConfig config)
        {
            float strength = config.master * config.handheld;
            if (strength <= 0f)
                return default;

            float swayHz = SWAY_HZ * config.handheldSpeed;
            float driftHz = DRIFT_HZ * config.handheldSpeed;
            Vector3 turn = Vector3.zero;
            Vector3 move = Vector3.zero;
            for (int axis = 0; axis < 3; axis++)
            {
                float sway = SwayAxes[axis] * 0.5f * config.handheldSway * SmoothNoiseUseCase.Fractal(time, SEED, axis + 1, swayHz, 3);
                float jitter = 0.5f * config.handheldJitter * SmoothNoiseUseCase.Tremor(time, SEED, axis + 4, config.handheldJitterHz);
                turn[axis] = (axis == 2 ? config.handheldRoll : 1f) * (sway + jitter);
                move[axis] = DriftAxes[axis] * 0.5f * config.handheldDrift * SmoothNoiseUseCase.Fractal(time, SEED, axis + 7, driftHz, 2);
            }

            return new CameraShakePose(turn * strength, Vector3.zero, move * CM * strength);
        }

        /// <summary>A landing: a kick by its speed above landingMinSpeed; a softer landing leaves the current kick ringing.</summary>
        public static CameraKickState Kick(in CameraKickState current, float landingSpeed, CameraShakeConfig config)
        {
            float over = landingSpeed - config.landingMinSpeed;
            if (over <= 0f)
                return current;
            return new CameraKickState(0f, Mathf.Min(config.landingMaxDrop, over * config.landingDrop),
                Mathf.Min(config.landingMaxPitch, over * config.landingPitch));
        }

        public static CameraKickState Age(in CameraKickState kick, float dt) => new(kick.age + dt, kick.drop, kick.pitch);

        public static CameraShakePose KickPose(in CameraKickState kick, CameraShakeConfig config)
        {
            float wave = config.master * config.landing * Waves(kick.age, config.landingWave, config.landingSpan);
            return new CameraShakePose(new Vector3(kick.pitch * wave, 0f, 0f), new Vector3(0f, -kick.drop * wave, 0f), Vector3.zero);
        }

        /// <summary>
        /// Lays the shake over the camera's base pose. The heading offset goes sideways and forward along the
        /// flattened yaw and up the world; the local offset goes along the camera's own axes; the turn is about
        /// the camera's own axes.
        /// </summary>
        public static void Apply(Transform camera, in CameraShakePose pose, float yaw)
        {
            Quaternion heading = Quaternion.Euler(0f, yaw, 0f);
            Quaternion rotation = camera.rotation;
            Vector3 position = camera.position
                               + heading * new Vector3(pose.headingOffset.x, 0f, pose.headingOffset.z)
                               + Vector3.up * pose.headingOffset.y
                               + rotation * pose.localOffset;
            camera.SetPositionAndRotation(position, rotation * Quaternion.Euler(pose.euler));
        }

        private static float Raw(float t, float wave, float span) =>
            Mathf.Sin(2f * Mathf.PI * t / wave) * Mathf.Pow(1f - t / span, SHARP_POWER);

        // The first lobe's top, found by probing its first half-wave.
        private static float Crest(float wave, float span)
        {
            float best = 0f;
            float half = Mathf.Min(0.5f * wave, span);
            for (int i = 1; i <= CREST_PROBES; i++)
                best = Mathf.Max(best, Raw(half * i / CREST_PROBES, wave, span));
            return best > 0f ? best : 1f;
        }
    }
}
