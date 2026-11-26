using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game
{
    /// <summary>
    /// The night's sky over the sandbox (SandboxAtmosphere): milky fog closing in at the edges of the view, the camera's
    /// background in its colour, a dim cold moon for the sun, a grey ambient and wet roofs and puddles. What it finds on
    /// the scene it keeps in a <see cref="SkySnapshot"/> and puts back.
    /// </summary>
    public static class AtmosphereSkyUseCase
    {
        private static readonly Color FOG = new(0.52f, 0.53f, 0.51f);
        private const float FOG_CLEAR = 6.4f;   // m past the tank the fog starts: the camera's circle stays clear (the user)
        private const float FOG_DEPTH = 9.6f;  // m from where it starts to where it hides everything
        private const float FOG_NOISE = 5f;          // m the fog's edge strays in and out
        private const float FOG_NOISE_SCALE = 0.09f; // 1/m: tongues about 10 m across
        private const float FOG_NEAR = 14f;          // m from the camera to the tank when there is no tank or camera
        private static readonly int FogNoiseId = Shader.PropertyToID("_FogNoise");
        private static readonly int FogNoiseScaleId = Shader.PropertyToID("_FogNoiseScale");
        // A foggy dusk has no sharp shadows (the user): the sun casts none, the light is mostly the sky's, and the
        // screen-space AO (PC_Renderer) darkens the ground round houses and tanks instead.
        private const float SUN = 0.26f;                       // share of the sun's intensity: the moon's light
        private static readonly Color SUN_TINT = new(0.62f, 0.74f, 1f); // moonlight, cold (the user)
        // The moon stands ahead of the camera, as high as the camera looks down (a little lower): its light glances off
        // the wet roofs towards the eye (the user: glints on the roofs). It turns with the camera, slowly.
        private const float MOON_DROP = 8f;                    // deg below the camera's own pitch
        private const float MOON_FOLLOW = 1.5f;                // 1/s it swings after the camera
        private static readonly int RoofSheenId = Shader.PropertyToID("_RoofSheen");
        private static readonly Vector4 ROOF_SHEEN = new(2.6f, 0.78f, 0.2f, 1f); // over 2.6 m, smoothness, darker, on
        private static readonly int RoofGlintId = Shader.PropertyToID("_RoofGlint");
        private static readonly Vector4 ROOF_GLINT = new(220f, 5f, 0.3f, 0f); // the moon's glint: sharpness, strength, the ground puddles' share
        // Puddles on the grass (the user): up to 0.25 m over the ground, noise 0.33/m (patches of 2-3 m), 22 % of the grass.
        private static readonly int GroundPuddlesId = Shader.PropertyToID("_GroundPuddles");
        private static readonly Vector4 GROUND_PUDDLES = new(0.25f, 0.33f, 0.22f, 1f);
        private static readonly Color AMBIENT = new(0.23f, 0.24f, 0.24f); // the sky's light, up from the old 0.176 for the sun's share; not the exposure: flashes keep their brightness

        /// <summary>What the night found on the scene, to put back; and the sun and camera it took over.</summary>
        public struct SkySnapshot
        {
            public bool Fog;
            public FogMode FogMode;
            public Color FogColor;
            public float FogStart, FogEnd;
            public AmbientMode AmbientMode;
            public Color AmbientLight;
            public Light Sun;
            public float SunIntensity;
            public Color SunColor;
            public LightShadows SunShadows;
            public Quaternion SunRotation;
            public Camera Camera;
            public CameraClearFlags Clear;
            public Color Background;
        }

        /// <summary>
        /// Takes the scene's fog, ambient, sun and <paramref name="camera"/> over for the night, keeping what they were in
        /// <paramref name="sky"/>. The fog's reach is set from the camera the night had before (none the first time):
        /// the next tick puts it right.
        /// </summary>
        public static void ApplyNight(ref SkySnapshot sky, Camera camera, Transform player)
        {
            sky.Fog = RenderSettings.fog;
            sky.FogMode = RenderSettings.fogMode;
            sky.FogColor = RenderSettings.fogColor;
            sky.FogStart = RenderSettings.fogStartDistance;
            sky.FogEnd = RenderSettings.fogEndDistance;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = FOG;
            KeepFog(sky.Camera, player);

            sky.AmbientMode = RenderSettings.ambientMode;
            sky.AmbientLight = RenderSettings.ambientLight;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = AMBIENT;

            sky.Sun = RenderSettings.sun != null ? RenderSettings.sun : FindSun();
            if (sky.Sun != null)
            {
                sky.SunIntensity = sky.Sun.intensity;
                sky.SunColor = sky.Sun.color;
                sky.SunShadows = sky.Sun.shadows;
                sky.SunRotation = sky.Sun.transform.rotation;
                sky.Sun.intensity *= SUN;
                sky.Sun.color = SUN_TINT;
                sky.Sun.shadows = LightShadows.None;
            }

            sky.Camera = camera;
            if (camera != null)
            {
                sky.Clear = camera.clearFlags;
                sky.Background = camera.backgroundColor;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = FOG;
            }

            // A ragged edge to the fog (Game/Voxel): its depth strays up to this many metres in tongues this big.
            Shader.SetGlobalFloat(FogNoiseId, FOG_NOISE);
            Shader.SetGlobalFloat(FogNoiseScaleId, FOG_NOISE_SCALE);
            Shader.SetGlobalVector(RoofSheenId, ROOF_SHEEN);
            Shader.SetGlobalVector(RoofGlintId, ROOF_GLINT);
            Shader.SetGlobalVector(GroundPuddlesId, GROUND_PUDDLES);
        }

        /// <summary>Puts the scene's fog, ambient, sun and camera back as <paramref name="sky"/> found them.</summary>
        public static void RestoreScene(in SkySnapshot sky)
        {
            RenderSettings.fog = sky.Fog;
            Shader.SetGlobalFloat(FogNoiseId, 0f);
            RenderSettings.fogMode = sky.FogMode;
            RenderSettings.fogColor = sky.FogColor;
            RenderSettings.fogStartDistance = sky.FogStart;
            RenderSettings.fogEndDistance = sky.FogEnd;
            RenderSettings.ambientMode = sky.AmbientMode;
            RenderSettings.ambientLight = sky.AmbientLight;
            if (sky.Sun != null)
            {
                sky.Sun.intensity = sky.SunIntensity;
                sky.Sun.color = sky.SunColor;
                sky.Sun.shadows = sky.SunShadows;
                sky.Sun.transform.rotation = sky.SunRotation;
            }
            Shader.SetGlobalVector(RoofSheenId, Vector4.zero);
            Shader.SetGlobalVector(RoofGlintId, Vector4.zero);
            Shader.SetGlobalVector(GroundPuddlesId, Vector4.zero);
            if (sky.Camera != null)
            {
                sky.Camera.clearFlags = sky.Clear;
                sky.Camera.backgroundColor = sky.Background;
            }
        }

        /// <summary>Where the fog starts (x) and where it hides everything (y), <paramref name="near"/> m from the camera to the tank.</summary>
        public static Vector2 ComputeFogRange(float near) => new(near + FOG_CLEAR, near + FOG_CLEAR + FOG_DEPTH);

        // The fog from the camera's distance to the tank on (the user): zoomed out or in, round the tank it is clear and
        // only the edges of the view drown.
        public static void KeepFog(Camera camera, Transform player)
        {
            float near = player != null && camera != null ? Vector3.Distance(camera.transform.position, player.position) : FOG_NEAR;
            Vector2 range = ComputeFogRange(near);
            RenderSettings.fogStartDistance = range.x;
            RenderSettings.fogEndDistance = range.y;
        }

        /// <summary>
        /// The moon ahead of the camera looking along <paramref name="look"/>, its light falling back towards it off level
        /// faces: the camera's yaw, and the camera's pitch less MOON_DROP for its height. Follows the camera with a lag
        /// from <paramref name="current"/> (no light jumping with every turn) once <paramref name="aimed"/>. False: the
        /// camera looks straight up or down, the moon stays.
        /// </summary>
        public static bool AimMoon(Vector3 look, Quaternion current, bool aimed, float deltaTime, out Quaternion rotation)
        {
            rotation = current;
            Vector3 flat = new(look.x, 0f, look.z);
            if (flat.sqrMagnitude < 1e-4f)
                return false;
            flat.Normalize();
            float pitch = Mathf.Asin(Mathf.Clamp(-look.y, -1f, 1f)) * Mathf.Rad2Deg;
            float elevation = Mathf.Clamp(pitch - MOON_DROP, 15f, 80f);
            // The light comes from the moon (ahead and up) towards the camera's side.
            Vector3 toMoon = flat * Mathf.Cos(elevation * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(elevation * Mathf.Deg2Rad);
            Quaternion want = Quaternion.LookRotation(-toMoon, Vector3.up);
            rotation = aimed ? Quaternion.Slerp(current, want, AtmosphereLampsUseCase.Follow(MOON_FOLLOW, deltaTime)) : want;
            return true;
        }

        /// <summary>The scene's first directional light, or null.</summary>
        public static Light FindSun()
        {
            foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) // perf-ok: once on toggle
                if (l.type == LightType.Directional)
                    return l;
            return null;
        }

        /// <summary>The game and the player's tank the night is lit round; false while there is none.</summary>
        public static bool TryGetPlayer(out GameContext game, out IEntity tank)
        {
            tank = null;
            if (!GameContext.TryGetInstance(out game) || !game.TryGetPlayerContext(out PlayerContext player)
                || !player.TryGetCharacter(out IReactiveVariable<IEntity> character) || character.Value == null)
                return false;
            tank = character.Value;
            return true;
        }

        /// <summary>The player's tank's transform, or null.</summary>
        public static Transform FindPlayerBody()
        {
            if (!TryGetPlayer(out _, out IEntity tank))
                return null;
            return tank.TryGetTransform(out Transform t) ? t : null;
        }
    }
}
