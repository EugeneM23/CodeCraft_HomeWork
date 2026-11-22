using System.Collections.Generic;
using Game.Voxels;
using Ticking;
using UnityEngine;
using UnityEngine.Audio;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Something in the houses (the user): now and then, as the tank drives by a house, a sound from inside it — one of
    /// Resources/Sounds/House — quiet, from a spot within its walls, through the Ambient mixer group. Not often: a while
    /// between any two, longer between two from the same house.
    /// </summary>
    public sealed class SandboxHouseSounds : MonoBehaviour, IUpdateListener
    {
        private const string FOLDER = "Sounds/House";
        private const float NEAR = 15f;             // m from the house the tank sets it off
        private const float GAP_MIN = 8f;           // s between any two
        private const float GAP_MAX = 16f;
        private const float HOUSE_GAP_MIN = 40f;    // s before the same house sounds again
        private const float HOUSE_GAP_MAX = 90f;
        private const float CHANCE = 0.8f;          // a house in reach sounds only so often when the time comes
        private const float VOLUME = 2.5f;   // the user: louder (1 was still lost under the music); PlayOneShot amplifies past 1

        private AudioClip[] _clips;
        private AudioSource _source;
        private float _nextAt;
        private float _cutAt = float.MaxValue;
        private const float MAX_MIN = 6f;     // s a whisper lasts at most (the user heard only the 41 s one)
        private const float MAX_MAX = 8f;
        private readonly System.Collections.Generic.List<AudioClip> _bag = new();
        private AudioClip _lastClip;

        // Every voice in turn, shuffled, never the same twice running.
        private AudioClip NextClip()
        {
            if (_bag.Count == 0)
            {
                _bag.AddRange(_clips);
                for (int i = _bag.Count - 1; i > 0; i--)
                {
                    int j = Random.Range(0, i + 1);
                    (_bag[i], _bag[j]) = (_bag[j], _bag[i]);
                }
                if (_bag.Count > 1 && _bag[_bag.Count - 1] == _lastClip)
                    (_bag[0], _bag[_bag.Count - 1]) = (_bag[_bag.Count - 1], _bag[0]);
            }
            _lastClip = _bag[_bag.Count - 1];
            _bag.RemoveAt(_bag.Count - 1);
            return _lastClip;
        }

        /// <summary>A house is sounding now: the music (SandboxMusic) ducks under it.</summary>
        public static bool Sounding { get; private set; }
        private float _housesAt;
        private readonly List<VoxelBody> _houses = new();
        private readonly Dictionary<VoxelBody, float> _quietUntil = new();
        private readonly PlayerTank _player = new();
        private readonly List<Transform> _ours = new();
        private bool _looped;

        private void Start()
        {
            _clips = Resources.LoadAll<AudioClip>(FOLDER);
            if (_clips == null || _clips.Length == 0)
            {
                Debug.LogWarning("SandboxHouseSounds: no clips in Resources/" + FOLDER);
                enabled = false;
                return;
            }
            GameObject go = new("HouseSound");
            go.transform.SetParent(transform, false);
            _source = go.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0.3f;         // from the house, but heard well from the road
            _source.rolloffMode = AudioRolloffMode.Linear;
            _source.minDistance = 10f;
            _source.maxDistance = 45f;
            _source.dopplerLevel = 0f;
            _source.outputAudioMixerGroup = Group("Ambient") ?? Group("Effects");
            _nextAt = Time.time + Random.Range(GAP_MIN, GAP_MAX);
        }

        private void OnEnable() => _looped = GameTicks.TryAdd(this);

        private void OnDisable()
        {
            if (_looped)
                GameTicks.Remove(this);
            _looped = false;
        }

        private void Update() // perf-ok: ticks itself only without the game loop
        {
            if (!_looped)
                OnUpdate(Time.deltaTime);
        }

        // On the game loop with the app: a whisper is a game event, nothing to do while paused
        public void OnUpdate(float deltaTime)
        {
            if (_source == null)
                return; // Start has not run yet
            // Monsters on the player (the user): the houses hush - what plays fades out, nothing new starts.
            bool fight = SandboxAlarm.Attacked;
            if (_source.isPlaying)
            {
                bool hush = fight || Time.time >= _cutAt;
                _source.volume = Mathf.MoveTowards(_source.volume, hush ? 0f : 1f, deltaTime / (fight ? 0.4f : 1.2f));
                if (_source.volume <= 0f)
                    _source.Stop();
            }
            Sounding = _source != null && _source.isPlaying;
            float t = Time.time;
            if (t >= _housesAt)
            {
                _housesAt = t + 3f;
                _houses.Clear();
                var bodies = VoxelWorld.Bodies;
                for (int i = 0; i < bodies.Count; i++)
                {
                    VoxelBody body = bodies[i];
                    if (body != null && body.IsCreated && !body.IsTerrain && body.IsStatic && body.SolidCount >= 2000)
                        _houses.Add(body);
                }
            }
            if (t < _nextAt || _source.isPlaying || fight)
                return;

            // Our tanks: the player's and the allies (the user: a house near an ally whispers too, and every searchlight
            // looks - SearchlightCues).
            _player.Refresh();
            _ours.Clear();
            if (_player.Transform != null)
                _ours.Add(_player.Transform);
            IReadOnlyList<AllyTankBrain> allies = AllyTankBrain.All;
            for (int i = 0; i < allies.Count; i++)
                if (allies[i] != null && allies[i].enabled)
                    _ours.Add(allies[i].transform);
            if (_ours.Count == 0)
                return;

            // The nearest house in reach of one of them that has kept quiet long enough.
            VoxelBody pick = null;
            float best = NEAR * NEAR;
            foreach (VoxelBody house in _houses)
            {
                if (house == null || (_quietUntil.TryGetValue(house, out float quiet) && t < quiet))
                    continue;
                foreach (Transform tank in _ours)
                {
                    Vector3 d = house.WorldBounds.ClosestPoint(tank.position) - tank.position;
                    d.y = 0f;
                    if (d.sqrMagnitude < best)
                    {
                        best = d.sqrMagnitude;
                        pick = house;
                    }
                }
            }
            if (pick == null)
                return;

            _nextAt = t + Random.Range(GAP_MIN, GAP_MAX);
            if (Random.value > CHANCE)
                return;

            AudioClip clip = NextClip();
            _cutAt = t + Random.Range(MAX_MIN, MAX_MAX); // a long one (41 s) does not hold the stage
            _source.pitch = Random.Range(0.9f, 1.05f);
            // The rule (the user): a whispering house has a red window - it lights up for as long, the sound comes from it.
            if (SandboxAtmosphere.Whisper(pick, Mathf.Min(clip.length / _source.pitch, _cutAt - t), out Vector3 window))
                _source.transform.position = window;
            else
            {
                Bounds b = pick.WorldBounds;
                _source.transform.position = new Vector3(Random.Range(b.min.x + 1f, b.max.x - 1f),
                    Mathf.Lerp(b.min.y + 1f, b.max.y - 1f, Random.value), Random.Range(b.min.z + 1f, b.max.z - 1f));
            }
            _source.volume = 1f;
            _source.PlayOneShot(clip, VOLUME);
            _quietUntil[pick] = t + Random.Range(HOUSE_GAP_MIN, HOUSE_GAP_MAX);
        }

        private static AudioMixerGroup Group(string name)
        {
            foreach (AudioMixerGroup g in Resources.FindObjectsOfTypeAll<AudioMixerGroup>())
                if (g != null && g.name == name)
                    return g;
            return null;
        }
    }
}
