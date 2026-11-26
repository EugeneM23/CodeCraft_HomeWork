using System.Collections.Generic;
using AudioEngine;
using UnityEngine;
using UnityEngine.Audio;

namespace Game.AudioEngine.Adapters
{
    /// <summary>Where the music player's fade stands: none, the current track going out, the next coming in.</summary>
    public enum MusicFade { None, Out, In }

    /// <summary>Which battle music plays.</summary>
    public enum BattleMusic { Catalog, Layers, Elite }

    /// <summary>
    /// Choosing and playing sound, for every sound of the game: when a sound may play and where it is heard, its
    /// repeat limit (<see cref="AudioLayout"/>), starting and stopping loops, the pause and the preload of the level's
    /// bank (<see cref="GameAudio"/>); which music catalog plays, the fades between tracks, when a track is over and the
    /// track order (<see cref="AppAudio"/>). A null system plays nothing (no level, or the level is paused).
    /// </summary>
    public static class AudioPlaybackUseCase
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

        /// <summary>Where a sound is heard: its own point (a muzzle), else the fallback's (the hull).</summary>
        public static Vector3 SoundPoint(Transform point, Transform fallback) => point != null ? point.position : fallback.position;

        // ---------- Music ----------

        /// <summary>Seconds a track must have played before a silent source counts as finished, not still starting.</summary>
        public const float TRACK_START_GRACE = 0.5f;

        /// <summary>The catalog has at least one clip.</summary>
        public static bool HasClips(MusicCatalog catalog) => catalog != null && catalog.Count > 0;

        /// <summary>The catalog itself, or null (silence) when it has no clips.</summary>
        public static MusicCatalog Playable(MusicCatalog catalog) => HasClips(catalog) ? catalog : null;

        /// <summary>The catalog when it has clips, else the fallback (the hangar falls back to the menu music).</summary>
        public static MusicCatalog Fallback(MusicCatalog catalog, MusicCatalog fallback) => HasClips(catalog) ? catalog : fallback;

        /// <summary>
        /// The requested catalog is what already plays, or what is already on its way in: nothing to change.
        /// </summary>
        public static bool IsSameRequest(MusicCatalog requested, bool hasNext, MusicCatalog next, MusicCatalog current) =>
            hasNext ? requested == next : requested == current;

        /// <summary>
        /// The battle's music: the elite catalog while an elite is alive and it has clips, else the layers when they
        /// have clips, else the plain battle catalog.
        /// </summary>
        public static BattleMusic PickBattleMusic(bool elite, bool eliteHasClips, bool layersHaveClips)
        {
            if (elite && eliteHasClips)
                return BattleMusic.Elite;
            return layersHaveClips ? BattleMusic.Layers : BattleMusic.Catalog;
        }

        /// <summary>An elite without its own music pushes the battle layers to their peak.</summary>
        public static bool ForcesPeak(bool elite, bool eliteHasClips) => elite && !eliteHasClips;

        /// <summary>Share of the fade one frame covers; a zero fade time switches at once.</summary>
        public static float FadeStep(float deltaTime, float fadeTime) => fadeTime > 0f ? deltaTime / fadeTime : 1f;

        /// <summary>
        /// One frame of the fade: out lowers the level, in raises it and ends at full. Returns true when the current
        /// track is out (or there is none) and the next must take over.
        /// </summary>
        public static bool StepFade(ref MusicFade fade, ref float level, float step, bool hasCurrent)
        {
            switch (fade)
            {
                case MusicFade.Out:
                    level = Mathf.Max(0f, level - step);
                    return level <= 0f || !hasCurrent;
                case MusicFade.In:
                    level = Mathf.Min(1f, level + step);
                    if (level >= 1f)
                        fade = MusicFade.None;
                    return false;
                default:
                    return false;
            }
        }

        /// <summary>
        /// The track is over: the player says so, or it says it plays while its source has gone silent after the
        /// start grace (a stopped source never reaches the clip's end).
        /// </summary>
        public static bool IsTrackFinished(MusicPlayer.State state, float trackTime, bool hasSource, bool sourcePlaying) =>
            state == MusicPlayer.State.FINISHED ||
            state == MusicPlayer.State.PLAYING && trackTime > TRACK_START_GRACE && hasSource && !sourcePlaying;

        /// <summary>The catalog's tracks: random order for the battle, a loop in order otherwise. One per switch.</summary>
        public static IEnumerator<AudioClip> Tracks(MusicCatalog catalog, bool shuffled) =>
            shuffled ? new RandomTrackEnumerator(catalog) : new SequenceTrackEnumerator(catalog, true, false);

        /// <summary>Sends the source to its mixer group and keeps it playing through AudioListener.pause.</summary>
        public static void Route(AudioSource source, AudioMixerGroup group)
        {
            if (source == null)
                return;

            if (group != null)
                source.outputAudioMixerGroup = group;
            source.ignoreListenerPause = true;
        }
    }
}
