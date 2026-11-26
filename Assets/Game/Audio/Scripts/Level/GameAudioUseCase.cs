using AudioEngine;
using UnityEngine;

namespace Game.AudioEngine.Adapters
{
    /// <summary>
    /// The rules of the level's sounds behind <see cref="GameAudio"/>'s static API: when a sound may play, which
    /// repeat limit it gets (<see cref="AudioLayout"/>), how a started sound stops, how the pause freezes the bank and
    /// which clips are loaded ahead. A null system plays nothing (no level, or the level is paused).
    /// </summary>
    public static class GameAudioUseCase
    {
        /// <summary>The level takes sounds: it has a GameAudio that is on and not paused.</summary>
        public static bool CanPlay(bool ready, bool paused) => ready && !paused;

        /// <summary>A one-shot at a point (the origin for a 2D sound).</summary>
        public static bool Play(AudioSystem system, string id, Vector3 position) =>
            system != null && system.PlayEvent(id, position, AudioLayout.MaxFrequency(id));

        /// <summary>A one-shot that follows a transform, which must outlive it.</summary>
        public static bool Play(AudioSystem system, string id, Transform follow) =>
            system != null && follow != null && system.PlayEvent(id, follow, AudioLayout.MaxFrequency(id));

        /// <summary>Starts a sound at a point and hands its handle back; default handle when it did not start.</summary>
        public static bool StartLoop(AudioSystem system, string id, Vector3 position, out AudioEventHandle handle)
        {
            if (system == null)
            {
                handle = default;
                return false;
            }

            return system.PlayEvent(id, position, out handle, AudioLayout.MaxFrequency(id));
        }

        /// <summary>Starts a sound that follows a transform and hands its handle back.</summary>
        public static bool StartLoop(AudioSystem system, string id, Transform follow, out AudioEventHandle handle)
        {
            if (system == null || follow == null)
            {
                handle = default;
                return false;
            }

            return system.PlayEvent(id, follow, out handle, AudioLayout.MaxFrequency(id));
        }

        /// <summary>
        /// Fades a started sound out (or cuts it with no fade) and clears the handle. Leaves the sound alone once the
        /// level is going away (<paramref name="ready"/> false): the AudioSystem takes its sounds with it.
        /// </summary>
        public static void StopLoop(ref AudioEventHandle handle, bool ready, float fadeOut)
        {
            if (ready && handle.IsValid)
            {
                if (fadeOut > 0f)
                    handle.Dispose(fadeOut);
                else
                    handle.Dispose();
            }

            handle = default;
        }

        /// <summary>Freezes or resumes the bank on a change only; returns the pause state now.</summary>
        public static bool SetPaused(AudioSystem system, bool current, bool paused)
        {
            if (paused == current || system == null)
                return current;

            if (paused)
                system.Pause();
            else
                system.Resume();
            return paused;
        }

        /// <summary>A clip that is not in memory yet and has to be loaded ahead.</summary>
        public static bool NeedsLoad(AudioDataLoadState state) =>
            state is AudioDataLoadState.Unloaded or AudioDataLoadState.Failed;

        /// <summary>Loads the clips the level's banks use, so no sound loads from disk mid-fight.</summary>
        public static void Preload(AudioClip[] clips)
        {
            for (int i = 0; i < clips.Length; i++)
            {
                AudioClip clip = clips[i];
                if (clip != null && NeedsLoad(clip.loadState))
                    clip.LoadAudioData();
            }
        }
    }
}
