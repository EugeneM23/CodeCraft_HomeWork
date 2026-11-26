using System;
using Atomic.Elements;
using AudioEngine;
using Game.Voxels;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Game.AudioEngine.Adapters
{
    /// <summary>
    /// Sounds of the moments without an entity event: blasts, carved and broken voxels, mud hits, crushes, the
    /// air strike, the tank's nose ploughing in. Listens to the GameContext's GameSignalsUseCase and CombatSignalsUseCase.XpPicked, <see cref="VoxelSignals"/>,
    /// the GameContext's blasts (ExplosionEventsUseCase) and <see cref="TankPloughEvents"/> while its GameAudio is
    /// enabled. Debris landing after a big carve and the bombs whistling are kept in fixed buffers: no
    /// allocation per signal or per frame.
    /// </summary>
    public sealed class GameSignalAudio
    {
        /// <summary>A carve smaller than this (m) is a bullet hole: an impact, not a break. The MG's wall hole is
        /// 0.6 m (BulletCollisionBehaviour.WALL_HOLE_RADIUS); shells and rams carve far more.</summary>
        private const float SMALL_CARVE_RADIUS = 0.8f;

        /// <summary>A carve taking more voxels than this rains debris down a moment later.</summary>
        private const int DEBRIS_VOXELS = 30;

        private const float DEBRIS_DELAY_MIN = 0.5f;
        private const float DEBRIS_DELAY_MAX = 0.9f;
        private const int DEBRIS_CAPACITY = 16;

        private const int BOMB_CAPACITY = 8;
        private const float WHISTLE_FADE = 0.1f;

        private readonly Action<Vector3, float> _onExploded;
        private readonly Action<Vector3> _onShellExploded;
        private readonly Action<Vector3, float> _onMudHit;
        private readonly Action<Vector3, float> _onCrushed;
        private readonly Action _onAirStrikeCalled;
        private readonly Action<Transform> _onAirBombDropped;
        private readonly Action<Vector3, float, int> _onCarved;
        private readonly Action<Vector3, float, int> _onAirBlasted;
        private readonly Action<Vector3, float> _onFractured;
        private readonly Action<Vector3, float> _onPloughed;
        private readonly Action<Vector3, int> _onXpPicked;
        private readonly Action _onEliteAppeared;
        private readonly Action _onEliteGone;

        private readonly Vector3[] _debrisPoints = new Vector3[DEBRIS_CAPACITY];
        private readonly float[] _debrisTimers = new float[DEBRIS_CAPACITY];
        private int _debrisCount;

        private readonly Transform[] _bombs = new Transform[BOMB_CAPACITY];
        private readonly AudioEventHandle[] _whistles = new AudioEventHandle[BOMB_CAPACITY];
        private int _bombCount;

        private bool _subscribed;
        private readonly System.Collections.Generic.List<IDisposable> _subscriptions = new(); // to the GameContext's events

        /// <summary>An ExplosionEventsUseCase blast this close (m²) to the frame's air blast is that same bomb.</summary>
        private const float AIR_BLAST_MATCH_SQR = 1f;

        private int _airBlastFrame = -1;
        private Vector3 _airBlastPoint;

        private int _shellFrame = -1;
        private Vector3 _shellPoint;

        public GameSignalAudio()
        {
            _onExploded = OnExploded;
            _onShellExploded = OnShellExploded;
            _onMudHit = OnMudHit;
            _onCrushed = OnCrushed;
            _onAirStrikeCalled = OnAirStrikeCalled;
            _onAirBombDropped = OnAirBombDropped;
            _onCarved = OnCarved;
            _onAirBlasted = OnAirBlasted;
            _onFractured = OnFractured;
            _onPloughed = OnPloughed;
            _onXpPicked = OnXpPicked;
            _onEliteAppeared = GameAudio.Elite.Appeared;
            _onEliteGone = GameAudio.Elite.Gone;
        }

        public void Subscribe(IGameContext context)
        {
            if (_subscribed)
                return;

            _subscribed = true;
            if (context != null)
            {
                _subscriptions.Add(ExplosionEventsUseCase.Exploded(context).Subscribe(_onExploded));
                _subscriptions.Add(GameSignalsUseCase.ShellExploded(context).Subscribe(_onShellExploded));
                _subscriptions.Add(GameSignalsUseCase.MudHit(context).Subscribe(_onMudHit));
                _subscriptions.Add(GameSignalsUseCase.Crushed(context).Subscribe(_onCrushed));
                _subscriptions.Add(GameSignalsUseCase.AirStrikeCalled(context).Subscribe(_onAirStrikeCalled));
                _subscriptions.Add(GameSignalsUseCase.AirBombDropped(context).Subscribe(_onAirBombDropped));
                _subscriptions.Add(CombatSignalsUseCase.XpPicked(context).Subscribe(_onXpPicked));
            }
            VoxelSignals.Carved += _onCarved;
            VoxelSignals.AirBlasted += _onAirBlasted;
            VoxelSignals.Fractured += _onFractured;
            TankPloughEvents.Ploughed += _onPloughed;
            EliteStatus.Appeared += _onEliteAppeared;
            EliteStatus.Died += _onEliteGone;
        }

        public void Unsubscribe()
        {
            if (!_subscribed)
                return;

            _subscribed = false;
            foreach (IDisposable subscription in _subscriptions)
                subscription.Dispose();
            _subscriptions.Clear();
            VoxelSignals.Carved -= _onCarved;
            VoxelSignals.AirBlasted -= _onAirBlasted;
            VoxelSignals.Fractured -= _onFractured;
            TankPloughEvents.Ploughed -= _onPloughed;
            EliteStatus.Appeared -= _onEliteAppeared;
            EliteStatus.Died -= _onEliteGone;

            _debrisCount = 0;
            for (int i = 0; i < _bombCount; i++)
            {
                GameAudio.StopLoop(ref _whistles[i], 0f);
                _bombs[i] = null;
            }
            _bombCount = 0;
        }

        /// <summary>Plays the debris that is due and lets the whistle of an exploded bomb go.</summary>
        public void Tick(float deltaTime)
        {
            for (int i = _debrisCount - 1; i >= 0; i--)
            {
                _debrisTimers[i] -= deltaTime;
                if (_debrisTimers[i] > 0f)
                    continue;

                GameAudio.Play(AudioKeys.Destruction.DEBRIS_LAND, _debrisPoints[i]);
                _debrisCount--;
                _debrisPoints[i] = _debrisPoints[_debrisCount];
                _debrisTimers[i] = _debrisTimers[_debrisCount];
            }

            for (int i = _bombCount - 1; i >= 0; i--)
            {
                Transform bomb = _bombs[i];
                if (bomb != null && bomb.gameObject.activeInHierarchy && _whistles[i].IsValid)
                {
                    _whistles[i].SetPosition(bomb.position);
                    continue;
                }

                GameAudio.StopLoop(ref _whistles[i], WHISTLE_FADE);
                _bombCount--;
                _bombs[i] = _bombs[_bombCount];
                _whistles[i] = _whistles[_bombCount];
                _bombs[_bombCount] = null;
                _whistles[_bombCount] = default;
            }
        }

        // Every blast comes through the ExplosionEventsUseCase, the air bomb and the shell too: the bomb already
        // sounded as the large explosion from its AirBlasted, the shell as weapons.shell_hit from ShellExploded
        // (both raised first, in the same frame and at the same point), so skip those.
        private void OnExploded(Vector3 point, float radius)
        {
            int frame = Time.frameCount;
            if (_airBlastFrame == frame && (point - _airBlastPoint).sqrMagnitude < AIR_BLAST_MATCH_SQR)
                return;
            if (_shellFrame == frame && (point - _shellPoint).sqrMagnitude < AIR_BLAST_MATCH_SQR)
                return;

            GameAudio.Play(AudioKeys.Destruction.EXPLOSION_SMALL, point);
        }

        // The cannon shell went off where it hit: ground, a wall, a building, an enemy. Machine-gun bullets are not
        // explosive and never get here.
        private void OnShellExploded(Vector3 point)
        {
            _shellFrame = Time.frameCount;
            _shellPoint = point;
            GameAudio.Play(AudioKeys.Weapons.SHELL_HIT, point);
        }

        private static void OnMudHit(Vector3 point, float size) =>
            GameAudio.Play(AudioKeys.Destruction.MUD_SPLASH, point);

        // The crunch, and the streak sound over it from the second crush in quick succession.
        // Where the level reports deaths, the crush is heard from the report (RunEventAudio); this is the sandbox's.
        private static void OnCrushed(Vector3 point, float speed)
        {
            if (!GameAudio.DeathsReported)
                GameAudio.Run.Crushed(point);
        }

        private static void OnAirStrikeCalled() => GameAudio.Play(AudioKeys.Weapons.AIRSTRIKE_CALL);

        // The module has no per-play volume, so a fracture sounds the same at any impact speed.
        private static void OnFractured(Vector3 point, float speed) =>
            GameAudio.Play(AudioKeys.Destruction.VOXEL_FRACTURE, point);

        // The module has no per-play volume: the strength goes into a bank parameter first, and the event's
        // ParameterCurve reads it when the sound starts (louder and lower the harder the nose dug in).
        private static void OnPloughed(Vector3 point, float strength01)
        {
            GameAudio.SetParameter(AudioKeys.Tank.PLOUGH_STRENGTH, Mathf.Clamp01(strength01));
            GameAudio.Play(AudioKeys.Tank.PLOUGH, point);
        }

        private static void OnXpPicked(Vector3 point, int value) => GameAudio.Run.XpPicked();

        private void OnAirBlasted(Vector3 point, float radius, int voxels)
        {
            _airBlastFrame = Time.frameCount;
            _airBlastPoint = point;
            GameAudio.Play(AudioKeys.Destruction.EXPLOSION_LARGE, point);
            GameAudio.Play(AudioKeys.Destruction.VOXEL_BREAK, point);
            QueueDebris(point, voxels);
        }

        private void OnCarved(Vector3 point, float radius, int voxels)
        {
            if (voxels <= 0)
                return;

            GameAudio.Play(radius < SMALL_CARVE_RADIUS ? AudioKeys.Weapons.IMPACT_VOXEL : AudioKeys.Destruction.VOXEL_BREAK,
                point);
            QueueDebris(point, voxels);
        }

        private void QueueDebris(Vector3 point, int voxels)
        {
            if (voxels <= DEBRIS_VOXELS || _debrisCount >= DEBRIS_CAPACITY)
                return;

            _debrisPoints[_debrisCount] = point;
            _debrisTimers[_debrisCount] = Random.Range(DEBRIS_DELAY_MIN, DEBRIS_DELAY_MAX);
            _debrisCount++;
        }

        private void OnAirBombDropped(Transform bomb)
        {
            if (bomb == null || _bombCount >= BOMB_CAPACITY)
                return;

            // Moved along each frame rather than made to follow the bomb: the AudioSystem would read the bomb's
            // transform after it is destroyed.
            if (!GameAudio.StartLoop(AudioKeys.Weapons.AIRSTRIKE_WHISTLE, bomb.position, out AudioEventHandle whistle))
                return;

            _bombs[_bombCount] = bomb;
            _whistles[_bombCount] = whistle;
            _bombCount++;
        }
    }
}
