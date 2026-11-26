using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Game
{
    /// <summary>
    /// Daytime in the sandbox (the user): a warm high sun with soft shadows, a sky-blue ambient and background, a light
    /// haze far off - and none of the night: no searchlight, no lamps, no rain, no wet roofs. L (or the debug panel's
    /// «Мир» tab) switches between the night (SandboxAtmosphere) and the day. Going to day turns the night off first and
    /// lays the day over the scene's own lighting once the night has put it back; going back puts the scene's lighting
    /// back and turns the night on, which then sets itself up afresh. O in the day goes to the night as well.
    /// The day's look and its switching rules live in <see cref="SandboxDaylightUseCase"/>.
    /// </summary>
    public sealed class SandboxDaylight : MonoBehaviour
    {
        /// <summary>Day on. Off at the start; L, the debug panel or <see cref="SetDay"/> switch it.</summary>
        public static bool Day { get; private set; }

        private static SandboxDaylight s_live;
        private static bool s_registered;

        private SandboxAtmosphere _night;
        private bool _applied;

        // What it found, to put back.
        private SandboxDaylightUseCase.Snapshot _saved;
        private Volume _volume;
        private VolumeProfile _profile;
        private UniversalRenderPipelineAsset _pipeline;
        private float _shadowDistance;
        private int _shadowCascades;
        private readonly List<SandboxDaylightUseCase.OcclusionSave> _occlusion = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Day = false;
            s_live = null;
            s_registered = false;
        }

        /// <summary>Day or night: the night's own switch (SandboxAtmosphere.On) goes off for the day and on after it.</summary>
        public static void SetDay(bool day)
        {
            if (day == Day)
                return;
            Day = day;
            SandboxAtmosphere.On = !day;
        }

        /// <summary>The day's look is on the scene now (the night has gone and the day is laid over).</summary>
        public bool Applied => _applied;

        /// <summary>A day is on the scene now: the night waits for it to put the scene's lighting back.</summary>
        public static bool Lit => s_live != null && s_live._applied;

        private void Awake() => _night = GetComponent<SandboxAtmosphere>();

        private void OnEnable()
        {
            s_live = this;
            Register();
        }

        // The L key under the pause too; the day sets itself once and has no work of its own per frame.
        private void Update() // perf-ok: the L key and the switch; no per-frame work by day
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.lKey.wasPressedThisFrame)
                SetDay(!Day);
            if (SandboxDaylightUseCase.EndsDay(Day, SandboxAtmosphere.On))
                Day = false;

            SandboxDaylightUseCase.Step step = SandboxDaylightUseCase.PickStep(Day, _applied, _night == null || !_night.Applied);
            if (step == SandboxDaylightUseCase.Step.Apply)
                Apply();
            else if (step == SandboxDaylightUseCase.Step.Restore)
                Restore();
        }

        private void OnDisable()
        {
            if (_applied)
                Restore();
            if (s_live == this)
                s_live = null;
        }

        private void Apply()
        {
            _applied = true;
            SandboxDaylightUseCase.LayHaze(ref _saved);
            SandboxDaylightUseCase.LayAmbient(ref _saved);
            SandboxDaylightUseCase.LaySun(SandboxDaylightUseCase.FindSun(), ref _saved);

            _pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (_pipeline != null)
            {
                _shadowDistance = _pipeline.shadowDistance;
                _shadowCascades = _pipeline.shadowCascadeCount;
                _pipeline.shadowDistance = SandboxDaylightUseCase.SHADOW_DISTANCE;
                _pipeline.shadowCascadeCount = SandboxDaylightUseCase.SHADOW_CASCADES;
            }

            SandboxDaylightUseCase.LayBackground(Camera.main, ref _saved); // perf-ok: once on switching
            MakeVolume();
            SoftenOcclusion();
        }

        private void Restore()
        {
            _applied = false;
            SandboxDaylightUseCase.PutBack(_saved);
            if (_pipeline != null)
            {
                _pipeline.shadowDistance = _shadowDistance;
                _pipeline.shadowCascadeCount = _shadowCascades;
            }
            _pipeline = null;
            if (_volume != null)
                Destroy(_volume.gameObject);
            if (_profile != null)
                Destroy(_profile);
            _volume = null;
            SandboxDaylightUseCase.RestoreOcclusion(_occlusion);
            _profile = null;
        }

        // A light grade over the camera's own volume (layer 9, the one its mask takes): a touch more colour and contrast.
        private void MakeVolume()
        {
            GameObject go = new("[DaylightVolume]") { layer = 9 };
            go.transform.SetParent(transform, false);
            _volume = go.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = 10f;
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _volume.sharedProfile = _profile;

            ColorAdjustments grade = _profile.Add<ColorAdjustments>(true);
            grade.saturation.Override(4f);
            grade.contrast.Override(-4f); // the sun brings its own contrast: a flatter grade reads cleaner (the user: dirty)
            grade.postExposure.Override(0f);

            // The camera profile's colour fringes and its bloom from 1.0 smeared the sunlit ground (the user: dirty):
            // no fringes by day, and only what outshines the sun (flashes, fire) blooms.
            ChromaticAberration fringes = _profile.Add<ChromaticAberration>(true);
            fringes.intensity.Override(0f);
            Bloom bloom = _profile.Add<Bloom>(true);
            bloom.threshold.Override(1.05f); // at 1.4 the tracers and shells lost their glow and looked thin (the user)
        }

        // The screen-space AO of every renderer of the pipeline gets the day's settings (SandboxDaylightUseCase).
        private void SoftenOcclusion()
        {
            _occlusion.Clear();
            if (_pipeline == null)
                return;
            foreach (ScriptableRendererData data in _pipeline.rendererDataList)
            {
                if (data == null)
                    continue;
                foreach (ScriptableRendererFeature feature in data.rendererFeatures)
                    SandboxDaylightUseCase.SoftenOcclusion(feature, _occlusion);
            }
        }

        private static void Register()
        {
            if (s_registered)
                return;
            s_registered = true;
            DebugEntry toggle = DebugPanelRegistry.AddToggle(WorldDebugCommands.CATEGORY, "День (L), иначе ночь", () => Day, SetDay);
            toggle.Visible = () => s_live != null;
        }
    }
}
