using System.Collections.Generic;
using Game.Horde;
using Game.Voxels;
using Ticking;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Life in the cockroach houses (the user): a few roaches crawl about the outside of each house that holds them
    /// (HouseZombies.RoachHouses) - anywhere over its four walls and round the corners, at random, belly to the wall as the
    /// spider climbs; they stop, turn about, crawl on, and now and then go in at a window and come out at another. A
    /// searchlight or headlight beam on one makes it bolt across the wall until it is out of the light. Only a look: the
    /// real ones pour out when the house is broken open. Drawn with the roach's mesh (its run pose), a lit copy of its palette.
    /// </summary>
    /// <remarks>
    /// Thin: it holds the houses, the crawlers and the pour and ticks them. The rules are HouseRoachCrawlUseCase (the
    /// crawl), HouseRoachPourUseCase (the pour after a hit) and RoachHouseUseCase (the houses' walls, windows and roofs);
    /// HouseRoachesView draws them.
    /// </remarks>
    public sealed class SandboxHouseRoaches : MonoBehaviour, IUpdateListener
    {
        private readonly List<HouseRoachRunner> _runners = new();
        private readonly List<RoachHouse> _houses = new();
        private readonly List<HouseRoachPourer> _pouring = new();
        private readonly List<RoachHouseRoofBreak> _roofBreaks = new();
        private readonly Dictionary<RoachHouse, float> _pouredAt = new();
        private readonly List<RoachHouseWindow> _brokenWindows = new();
        private readonly RaycastHit[] _wallHits = new RaycastHit[128]; // rays at a house's walls and roof
        private readonly RaycastHit[] _hits = new RaycastHit[8];       // a crawler's ray in to the real wall
        private readonly HouseRoachesView _view = new();
        private System.Action<Vector3, float, int> _onCarved;
        private int _ids;
        private bool _built;
        private bool _looped;
        private bool _breaking;                      // our own bites out of the roof are not a new hit
        private float _tryAt;
        private SandboxHordeBehaviour _sandbox;      // the sandbox horde whose houses they run in (SandboxHorde.Create)

        /// <summary>The sandbox horde whose houses (HouseZombies) the crawlers run in.</summary>
        public void Init(SandboxHordeBehaviour sandbox) => _sandbox = sandbox;

        private void OnEnable()
        {
            _onCarved = OnCarved;
            VoxelSignals.Carved += _onCarved;
            _looped = GameTicks.TryAdd(this);
        }

        private void OnDisable()
        {
            VoxelSignals.Carved -= _onCarved;
            if (_looped)
                GameTicks.Remove(this);
            _looped = false;
        }

        private void Update() // perf-ok: ticks itself only without the game loop
        {
            if (!_looped)
                OnUpdate(Time.deltaTime);
        }

        // Graphics.DrawMesh lasts one frame: they are drawn every frame, under the pause too, from the last tick's
        // matrices - after every Update, so they are this frame's.
        private void LateUpdate() // perf-ok: draws only (DrawMesh each frame, also under the pause); the crawl ticks from the game loop
        {
            if (_built && _view.Ready)
                _view.Draw(_runners, _pouring);
        }

        public void OnUpdate(float deltaTime)
        {
            if (!_built)
            {
                if (SpawnSwitch.Off || !TimerUseCase.TryFire(ref _tryAt, Time.time, 1f))
                    return;
                TryBuild();
                return;
            }

            if (!_view.Ready)
                return;
            float t = Time.time;
            HouseRoachCrawlUseCase.StepAll(_runners, _sandbox?.Houses, SearchlightBeams.All, _hits, t, deltaTime, HouseCrawlers.Visible);
            HouseRoachPourUseCase.StepAll(_pouring, _roofBreaks, SandboxRoaches.Active?.Horde, SpawnSwitch.Off, t, deltaTime, ref _breaking);
        }

        // A hit on a cockroach house: they pour out of it (HouseRoachPourUseCase).
        private void OnCarved(Vector3 point, float radius, int voxels)
        {
            if (voxels <= 0 || !_built || _breaking)
                return;
            HouseRoachPourUseCase.StartPour(_houses, _sandbox?.Houses, point, radius, Time.time, _pouredAt, _roofBreaks,
                _brokenWindows, _pouring, _wallHits);
        }

        // ------------------------------------------------------------------ the houses

        private void TryBuild()
        {
            HouseZombies houses = _sandbox?.Houses;
            HordeArtConfig art = _sandbox?.Config?.roachArt;
            if (houses == null || art == null || houses.RoachHouses.Count == 0)
                return;
            _built = true;
            _view.Build(art);

            float t = Time.time;
            foreach (VoxelStructure structure in houses.RoachHouses)
            {
                RoachHouse house = RoachHouseUseCase.MeasureHouse(structure, _wallHits);
                if (house == null)
                    continue;
                _houses.Add(house);
                HouseRoachCrawlUseCase.Spawn(house, t, ref _ids, _runners);
            }
        }

        private void OnDestroy()
        {
            HouseCrawlers.Visible.Clear();
            _view.Release();
        }
    }
}
