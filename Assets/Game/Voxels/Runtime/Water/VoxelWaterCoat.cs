using System.Collections.Generic;
using UnityEngine;

namespace Game.Voxels
{
    /// <summary>
    /// Prototype: what water does to a voxel body that wades in it (the tank; VoxelWater adds this to it). Under water its
    /// skin parts are rinsed: blood and mud stains go (VoxelBody.Wash), stuck-on clots and clods float off
    /// (VoxelBody.ShakeOff), the track belts come clean (VoxelTrackRuts.Rinse). Out of the water again, it is coated with
    /// the bog's wet muck up to where the water reached (glossy: wet voxel colours), clots of it drip off for a while, and
    /// the coat dries and flakes away over a minute or so. Back in the water, it washes off.
    /// </summary>
    public sealed class VoxelWaterCoat : MonoBehaviour
    {
        private const float RINSE_EVERY = 0.2f;   // s between rinses under water
        private const float RINSE_SHARE = 0.3f;   // of the stains on a part under water, each rinse
        private const float OUT_AFTER = 0.4f;     // s without water before the body counts as out
        private const int COAT_SPOTS = 600;       // spots of muck a coat lays
        private const int COAT_PER_FRAME = 24;
        private const float COAT_RADIUS = 0.28f;
        private const float DRIP_TIME = 8f;       // s the clots drip off
        private const float DRIPS_PER_SECOND = 14f; // drops of muck off the hull at first, fewer as it drains
        private const float DRY_DELAY = 20f;      // s the coat stays whole
        private const float DRY_TIME = 60f;       // s it then takes to flake away

        // The bog's muck, wet (alpha is dryness: low is wet and glossy, Game/Voxel).
        private static readonly Color32[] Muck =
        {
            // Lighter than the dark plate (the user saw no coat at night) and very wet: it shines.
            new(104, 80, 46, 14), new(78, 62, 36, 10), new(86, 98, 38, 22)
        };

        private VoxelizedModel _skin;
        private VoxelTrackRuts _ruts;
        private float _lastWet = -100f;
        private float _rinseTimer;
        private float _waterline = float.MinValue; // m over the body's origin: how high the water reached
        private float _level = float.MinValue;
        private bool _inWater;
        private int _coatLeft;
        private float _outAt = -100f;
        private readonly List<VoxelBody> _parts = new();
        private float _dripDebt;

        private void Awake()
        {
            _skin = GetComponent<VoxelizedModel>();
            _ruts = GetComponent<VoxelTrackRuts>();
        }

        /// <summary>Called by the water every frame the body stands in it, with the water's top there (world).</summary>
        public void InWater(float surfaceY, float deltaTime)
        {
            _lastWet = Time.time;
            if (!_inWater)
            {
                _inWater = true;
                _coatLeft = 0;
                _waterline = float.MinValue;
                _level = float.MinValue;
            }
            // Smoothed: the bow wave heaped round the hull does not count, the level it wades at does.
            float level = surfaceY - transform.position.y;
            _level = _level == float.MinValue ? level : Mathf.Lerp(_level, level, 1f - Mathf.Exp(-2f * deltaTime));
            _waterline = Mathf.Max(_waterline, _level - 0.15f);

            _rinseTimer += deltaTime;
            if (_rinseTimer < RINSE_EVERY)
                return;
            _rinseTimer = 0f;
            if (_ruts != null)
                _ruts.Rinse(RINSE_SHARE);
            if (_skin == null)
                return;
            IReadOnlyList<VoxelBody> bodies = _skin.Bodies;
            for (int i = 0; i < bodies.Count; i++)
            {
                VoxelBody part = bodies[i];
                if (part == null || part.WorldBounds.min.y > surfaceY - 0.05f)
                    continue;
                Vector3 centre = part.WorldBounds.center;
                part.Wash(RINSE_SHARE, centre, 0.3f, 2);
                part.ShakeOff(RINSE_SHARE, centre, 0.3f, 4);
            }
        }

        private void Update() // perf-ok: prototype; the coat is laid over a few frames, drips and dries
        {
            if (_skin == null)
                return;
            if (_inWater && Time.time - _lastWet > OUT_AFTER)
            {
                // Out: the muck goes on up to the waterline, a few spots a frame.
                _inWater = false;
                _outAt = Time.time;
                _coatLeft = COAT_SPOTS;
                // The tracks carry the muck on: wet prints until it wears off (VoxelTrackRuts.Soak).
                if (_ruts != null)
                    _ruts.Soak(1f);
            }
            if (_inWater)
                return;

            if (_coatLeft > 0)
                Coat();

            float since = Time.time - _outAt;
            float dt = Time.deltaTime;
            IReadOnlyList<VoxelBody> bodies = _skin.Bodies;
            if (since < DRIP_TIME)
            {
                // Clots drip off, fewer as it drains.
                float share = dt * 0.4f * (1f - since / DRIP_TIME);
                for (int i = 0; i < bodies.Count; i++)
                    if (bodies[i] != null)
                        bodies[i].ShakeOff(share, bodies[i].WorldBounds.center, 0.05f, 2);
                Drip(dt * DRIPS_PER_SECOND * (1f - since / DRIP_TIME));
            }
            else if (since > DRY_DELAY && since < DRY_DELAY + DRY_TIME)
            {
                // Dried, it flakes away bit by bit.
                float share = dt * 3f / DRY_TIME;
                for (int i = 0; i < bodies.Count; i++)
                    if (bodies[i] != null)
                        bodies[i].Wash(share, bodies[i].WorldBounds.center, 0.2f, 1);
            }
        }

        /// <summary>Muck drips off the hull's lower edges onto the ground (VoxelDebris drops: they stain where they land).</summary>
        private void Drip(float count)
        {
            VoxelDebris debris = VoxelWorld.Instance != null ? VoxelWorld.Instance.Debris : null;
            if (debris == null || _parts.Count == 0)
                return;
            _dripDebt += count;
            while (_dripDebt >= 1f)
            {
                _dripDebt -= 1f;
                VoxelBody part = _parts[Random.Range(0, _parts.Count)];
                if (part == null || !part.TryGetSurfacePoint(3f, out Vector3 at))
                    continue;
                Vector3 v = Vector3.down * Random.Range(0.2f, 0.8f) + Random.insideUnitSphere * 0.2f;
                debris.Drop(at, v, Muck[Random.Range(0, Muck.Length)], Random.Range(0.04f, 0.07f));
            }
        }

        private void Coat()
        {
            if (_waterline == float.MinValue)
            {
                _coatLeft = 0;
                return;
            }
            IReadOnlyList<VoxelBody> bodies = _skin.Bodies;
            _parts.Clear();
            for (int i = 0; i < bodies.Count; i++)
                if (bodies[i] != null && bodies[i].WorldBounds.min.y - transform.position.y < _waterline)
                    _parts.Add(bodies[i]);
            if (_parts.Count == 0)
            {
                _coatLeft = 0;
                return;
            }

            for (int n = 0; n < COAT_PER_FRAME && _coatLeft > 0; n++, _coatLeft--)
            {
                VoxelBody part = _parts[Random.Range(0, _parts.Count)];
                if (!part.TryGetSurfacePoint(1.3f, out Vector3 at))
                    continue;
                float y = at.y - transform.position.y;
                // Up to the waterline, with a ragged edge a hand's breadth round it.
                if (y > _waterline + Random.Range(-0.12f, 0.05f))
                    continue;
                Color32 muck = Muck[Random.Range(0, Muck.Length)];
                part.Paint(at, COAT_RADIUS * Random.Range(0.7f, 1.3f), muck, 0.85f);
                if (Random.value < 0.25f)
                    part.Deposit(at, COAT_RADIUS * 0.6f, muck, 0.35f);
            }
        }
    }
}
