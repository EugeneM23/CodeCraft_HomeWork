using Game.Voxels;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The light of a town lamp or traffic light at night (SandboxAtmosphere puts it there). Not all alike (the user,
    /// 2026-11-24: «не все фонари пусть горят одинаково, некоторые пусть мигают, некоторые искрят без света, какие-то не
    /// работают; светофоры по той же логике»): each has a character by its place — steady with a faint hum, sick (fits of
    /// stutter, dark and flare, now and then gone out a while), sparking with no light at all, or dead. A traffic light
    /// that works runs red, green, amber; a broken one blinks amber, is sick, sparks or is dead. It goes out for good
    /// when the lamp is broken (its voxel body gone, or lost a good part of itself to a shell or the tank).
    /// The rules live in <see cref="TownLampUseCase"/>.
    /// </summary>
    public sealed class TownLampLight : MonoBehaviour
    {
        public enum Mood
        {
            Steady,
            Sick,
            Sparking,
            Dead,
            Signals,
            BlinkingAmber
        }

        private const float CHECK_EVERY = 0.5f;

        private Light _light;
        private TownProp _lamp;
        private Mood _mood;
        private float _full;
        private Vector3[] _heads;
        private VoxelSparks _sparks;
        private int _whole;
        private float _nextCheck;
        private bool _broken;

        // Its traits and a sick lamp's fits.
        private TownLampUseCase.Fits _fits;

        /// <summary>The light, its lamp, how bright it burns when well, and where its glass is (traffic light: red, amber, green).</summary>
        public void Init(Light light, TownProp lamp, float full, Mood mood, Vector3[] heads)
        {
            _light = light;
            _lamp = lamp;
            _full = full;
            _mood = mood;
            _heads = heads;
            _fits = TownLampUseCase.RollFits(lamp.transform.position, Time.time);
            if (TownLampUseCase.IsDark(mood))
                _light.enabled = false;
        }

        /// <summary>A lamp's character by its place: half burn steady, a quarter are sick, some only spark, some are dead.</summary>
        public static Mood MoodOf(Vector3 position, bool trafficLight) => TownLampUseCase.PickMood(position, trafficLight);

        private void Update() // perf-ok: prototype, a few lights; the broken check twice a second
        {
            float t = Time.time;
            if (TimerUseCase.TryFire(ref _nextCheck, t, CHECK_EVERY))
            {
                VoxelBody body = _lamp != null ? _lamp.Body : null;
                if (TownLampUseCase.CheckBroken(_lamp != null, body != null, body != null ? body.SolidCount : 0, ref _whole))
                {
                    _broken = true;
                    _light.enabled = false;
                    enabled = false;
                    return;
                }
            }

            switch (_mood)
            {
                case Mood.Steady:
                    _light.intensity = _full * TownLampUseCase.HumLevel(_fits, transform.position.x, t);
                    break;
                case Mood.Sick:
                    Sick(t);
                    break;
                case Mood.Sparking:
                    if (TownLampUseCase.TryStartSparks(t, ref _fits, out int count))
                        Spark(count);
                    break;
                case Mood.Signals:
                    TownLampUseCase.PickSignal(t + _fits.Hum * 3f, out int head, out Color colour);
                    Show(head, colour, 1f);
                    break;
                case Mood.BlinkingAmber:
                    Show(1, TownLampUseCase.Amber, TownLampUseCase.BlinkAmber(_fits, t));
                    break;
            }
        }

        /// <summary>A sick lamp: its fits, shown on its one light or on a traffic light's running lamp.</summary>
        private void Sick(float t)
        {
            if (TownLampUseCase.StepSick(t, transform.position.x, ref _fits, out int sparks))
                Spark(sparks);

            if (_heads.Length == 3)
            {
                TownLampUseCase.PickSignal(t, out int head, out Color colour);
                Show(head, colour, _fits.Level);
            }
            else
                _light.intensity = _full * _fits.Level;
        }

        /// <summary>A traffic light's lamp <paramref name="index"/> (0 red, 1 amber, 2 green) lit in its colour.</summary>
        private void Show(int index, Color colour, float level)
        {
            if (_heads.Length == 3 && _lamp != null)
                transform.position = TownLampUseCase.HeadPosition(_lamp.transform, _heads[index]);
            _light.color = colour;
            _light.intensity = _full * level;
        }

        private void Spark(int count) => TownLampUseCase.EmitSparks(_lamp != null ? _lamp.transform : null, _heads, count,
            CombatVfxUseCase.Find(ref _sparks));

        /// <summary>Its character.</summary>
        public Mood Character => _mood;

        /// <summary>Broken by a shell or the tank (no light any more).</summary>
        public bool Broken => _broken;
    }
}
