using System.Collections.Generic;
using Game.Voxels;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Red windows (the user): the rule - a red light only in a window of a house that whispers (SandboxHouseSounds): it
    /// comes on with the whisper, blinks and flickers while it lasts, then dies away.
    /// </summary>
    public static class AtmosphereRedWindowsUseCase
    {
        public static readonly Color WINDOW_RED = new(1f, 0.05f, 0.02f);
        public const float WINDOW_RANGE = 4f;
        private const float WINDOW_INTENSITY = 7f;
        private const float WINDOW_FADE = 1.2f;     // s it takes to die away after the whisper
        private const float WINDOW_RISE = 0.4f;     // s it takes to come on
        private const float LIGHT_DEPTH = 0.6f;     // m into the room behind the opening the light hangs

        public sealed class RedWindow
        {
            public Light Light;
            public float Phase;
            public float Until;
            public float Level;
            public Vector3 Glass;   // the opening, for the searchlight
        }

        /// <summary>
        /// Opens one of <paramref name="house"/>'s windows, picked at random (the user: no pane in the way): its glass
        /// taken out quietly, no shards. <paramref name="lightAt"/> is in the room behind it, so the red comes out of the
        /// dark opening. False: the house has no window.
        /// </summary>
        public static bool TryOpenWindow(VoxelBody house, out Vector3 glass, out Vector3 lightAt)
        {
            lightAt = default;
            if (house.GlassCount == 0 || !house.TryGetGlassPoint(Random.Range(0, house.GlassCount), out glass))
            {
                glass = default;
                return false;
            }
            Vector3 outward = OutwardOf(glass, house.WorldBounds.center);
            house.ShatterGlass(glass, 1f, 1.1f, 0, true);
            lightAt = glass - outward * LIGHT_DEPTH;
            return true;
        }

        /// <summary>Level, from the house's <paramref name="middle"/> out through the window at <paramref name="glass"/>.</summary>
        public static Vector3 OutwardOf(Vector3 glass, Vector3 middle)
        {
            Vector3 outward = glass - new Vector3(middle.x, glass.y, middle.z);
            return outward.sqrMagnitude > 1e-4f ? outward.normalized : Vector3.forward;
        }

        /// <summary>A red window with its light, its own flicker phase.</summary>
        public static RedWindow NewWindow(Light light, Vector3 glass) => new() { Light = light, Phase = Random.value * 20f, Glass = glass };

        /// <summary>
        /// Keeps the window red <paramref name="seconds"/> from <paramref name="now"/>; every searchlight looks a few
        /// seconds (a 40 s whisper froze it - the user), if a tank of ours hears it. The point is the window's light.
        /// </summary>
        public static Vector3 Hold(RedWindow window, float now, float seconds)
        {
            window.Until = now + seconds;
            SearchlightCues.Notice(window.Glass, Mathf.Min(seconds, Random.Range(3f, 4f)));
            return window.Light.transform.position;
        }

        /// <summary>
        /// The window's light at <paramref name="t"/>: while its house whispers, up, swelling and blinking; after, it dies
        /// away and stays dark. A fight hushes the whisper, its window goes dark with it.
        /// </summary>
        public static float StepWindow(RedWindow window, float t, float deltaTime, bool fight)
        {
            bool on = t < window.Until && !fight;
            window.Level = LightFlickerUseCase.Fade(window.Level, on, deltaTime / (on ? WINDOW_RISE : WINDOW_FADE));
            if (window.Level <= 0f)
                return 0f;
            float swell = LightFlickerUseCase.SwellLevel(window.Phase, t, 1.5f, 0.55f);
            bool blink = on && LightFlickerUseCase.NoiseBlink(window.Phase + 7f, t, 6f, 0.3f);
            return WINDOW_INTENSITY * window.Level * swell * (blink ? 0.08f : 1f);
        }

        /// <summary>Every red window's light a step on.</summary>
        public static void StepWindows(List<RedWindow> windows, float t, float deltaTime, bool fight)
        {
            foreach (RedWindow w in windows)
                if (w.Light != null)
                    w.Light.intensity = StepWindow(w, t, deltaTime, fight);
        }
    }
}
