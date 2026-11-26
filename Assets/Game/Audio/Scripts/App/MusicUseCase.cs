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
    /// The rules of the game's music behind <see cref="AppAudio"/>: which catalog a screen and a battle get, when a
    /// request is a change, how the fade steps, when a track has finished and in which order tracks come.
    /// </summary>
    public static class MusicUseCase
    {
        /// <summary>Seconds a track must have played before a silent source counts as finished, not still starting.</summary>
        public const float TRACK_START_GRACE = 0.5f;

        /// <summary>The catalog has at least one clip.</summary>
        public static bool HasClips(MusicCatalog catalog) => catalog != null && catalog.Count > 0;

        /// <summary>The catalog itself, or null (silence) when it has no clips.</summary>
        public static MusicCatalog Playable(MusicCatalog catalog) => HasClips(catalog) ? catalog : null;

        /// <summary>The hangar and chapter choice: their own music, or the menu's while theirs is empty.</summary>
        public static MusicCatalog HangarCatalog(MusicCatalog hangar, MusicCatalog menu) => HasClips(hangar) ? hangar : menu;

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
