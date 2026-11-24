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
        private const float BROKEN_SHARE = 0.85f;

        private static readonly Color Red = new(1f, 0.12f, 0.08f);
        private static readonly Color Amber = new(1f, 0.6f, 0.1f);
        private static readonly Color Green = new(0.2f, 1f, 0.45f);

        private Light _light;
        private TownProp _lamp;
        private Mood _mood;
        private float _full;
        private Vector3[] _heads;
        private int _whole;
        private float _nextCheck;
        private bool _broken;

        // A sick lamp's fits.
        private float _nextFit, _fitUntil, _deadUntil, _level = 1f;
        private float _snap, _flare, _hum, _humDepth, _die;

        /// <summary>The light, its lamp, how bright it burns when well, and where its glass is (traffic light: red, amber, green).</summary>
        public void Init(Light light, TownProp lamp, float full, Mood mood, Vector3[] heads)
        {
            _light = light;
            _lamp = lamp;
            _full = full;
            _mood = mood;
            _heads = heads;
            var rng = new System.Random(Mathf.RoundToInt(lamp.transform.position.x * 37f + lamp.transform.position.z * 101f));
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            _nextFit = Time.time + R(0.5f, 6f);
            _snap = R(0.15f, 0.5f);
            _flare = R(1.1f, 1.8f);
            _hum = R(1.5f, 6f);
            _humDepth = R(0.05f, 0.2f);
            _die = R(0f, 0.5f);
            if (mood is Mood.Dead or Mood.Sparking)
                _light.enabled = false;
        }

        /// <summary>A lamp's character by its place: half burn steady, a quarter are sick, some only spark, some are dead.</summary>
        public static Mood MoodOf(Vector3 position, bool trafficLight)
        {
            uint h = (uint)(Mathf.RoundToInt(position.x * 10f) * 73856093) ^ (uint)(Mathf.RoundToInt(position.z * 10f) * 19349663);
            h ^= h >> 13;
            h *= 0x5bd1e995;
            h ^= h >> 15;
            float roll = (h & 0xFFFF) / 65536f;
            if (trafficLight)
                return roll < 0.4f ? Mood.Signals : roll < 0.65f ? Mood.BlinkingAmber : roll < 0.8f ? Mood.Sick : roll < 0.9f ? Mood.Sparking : Mood.Dead;
            return roll < 0.5f ? Mood.Steady : roll < 0.75f ? Mood.Sick : roll < 0.87f ? Mood.Sparking : Mood.Dead;
        }

        private void Update() // perf-ok: prototype, a few lights; the broken check twice a second
        {
            float t = Time.time;
            if (t >= _nextCheck)
            {
                _nextCheck = t + CHECK_EVERY;
                VoxelBody body = _lamp != null ? _lamp.Body : null;
                if (body != null && _whole == 0)
                    _whole = body.SolidCount;
                if (_lamp == null || (_whole > 0 && (body == null || body.SolidCount < _whole * BROKEN_SHARE)))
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
                    _light.intensity = _full * (1f - _humDepth * Mathf.PerlinNoise(transform.position.x * 3.1f, t * _hum));
                    break;
                case Mood.Sick:
                    Sick(t);
                    break;
                case Mood.Sparking:
                    // No light, only now and then a shower of sparks off the glass.
                    if (t >= _nextFit)
                    {
                        _nextFit = t + Random.Range(0.6f, 4f);
                        Spark(Random.Range(6, 16));
                    }

                    break;
                case Mood.Signals:
                    Signals(t);
                    break;
                case Mood.BlinkingAmber:
                    Show(1, Amber, Mathf.Repeat(t + _hum, 1.2f) < 0.6f ? 1f : 0f);
                    break;
            }
        }

        /// <summary>Steady with a hum, then a fit: it snaps between dark, a brownout and a flare, sparks fly; some fits end in the dark a while.</summary>
        private void Sick(float t)
        {
            if (t < _deadUntil)
                _level = 0f;
            else
            {
                if (t >= _nextFit && t >= _fitUntil)
                {
                    _fitUntil = t + Random.Range(0.3f, 2.2f);
                    _nextFit = _fitUntil + Random.Range(1.5f, 12f);
                    if (Random.value < _die)
                    {
                        _deadUntil = _fitUntil + Random.Range(6f, 20f);
                        _nextFit = _deadUntil + Random.Range(0.5f, 3f);
                    }
                }

                if (t < _fitUntil)
                {
                    if (Random.value < _snap)
                    {
                        float roll = Random.value;
                        _level = roll < 0.45f ? 0f : roll < 0.75f ? Random.Range(0.15f, 0.4f) : Random.Range(1.05f, _flare);
                        if (_level > 1f || Random.value < 0.25f)
                            Spark(Random.Range(5, 12));
                    }
                }
                else
                    _level = 1f - _humDepth * Mathf.PerlinNoise(transform.position.x * 3.1f, t * _hum);
            }

            if (_heads.Length == 3)
                Show(Mathf.Repeat(t, 14f) < 6f ? 0 : Mathf.Repeat(t, 14f) < 12f ? 2 : 1, Mathf.Repeat(t, 14f) < 6f ? Red : Mathf.Repeat(t, 14f) < 12f ? Green : Amber, _level);
            else
                _light.intensity = _full * _level;
        }

        /// <summary>A working traffic light: red 6 s, green 6 s, amber 2 s (each lamp its own phase).</summary>
        private void Signals(float t)
        {
            float c = Mathf.Repeat(t + _hum * 3f, 14f);
            if (c < 6f)
                Show(0, Red, 1f);
            else if (c < 12f)
                Show(2, Green, 1f);
            else
                Show(1, Amber, 1f);
        }

        /// <summary>A traffic light's lamp <paramref name="index"/> (0 red, 1 amber, 2 green) lit in its colour.</summary>
        private void Show(int index, Color colour, float level)
        {
            if (_heads.Length == 3 && _lamp != null)
                transform.position = _lamp.transform.TransformPoint(_heads[index] + new Vector3(0f, 0f, -0.35f));
            _light.color = colour;
            _light.intensity = _full * level;
        }

        private void Spark(int count)
        {
            if (_lamp == null || _heads.Length == 0)
                return;
            Vector3 at = _lamp.transform.TransformPoint(_heads[Random.Range(0, _heads.Length)]);
            VoxelSparks.Emit(at, Vector3.down, Vector3.down + Random.insideUnitSphere * 0.6f, count, 0.5f);
        }

        /// <summary>Its character.</summary>
        public Mood Character => _mood;

        /// <summary>Broken by a shell or the tank (no light any more).</summary>
        public bool Broken => _broken;
    }
}
