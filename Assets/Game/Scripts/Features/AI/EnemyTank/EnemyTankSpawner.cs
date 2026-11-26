using Atomic.Entities;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Prototype (the user): J in the sandbox puts an enemy tank — a copy of the player's (SandboxHordeConfig.enemyTank)
    /// driven by <see cref="EnemyTankBrain"/> — on the ground some way off the player, on a random side. «Танки: N» under
    /// the zombie counter. P — the spider boss (<see cref="SpiderBoss"/>).
    /// </summary>
    public sealed class EnemyTankSpawner : MonoBehaviour
    {
        private const float DISTANCE = 40f;
        private const float ALLY_DISTANCE = 10f;
        private const float SPIDER_DISTANCE = 25f;
        private const float WIDTH = 260f;
        private const float HEIGHT = 34f;
        private const float MARGIN = 12f;

        private MonoEntity _prefab;
        private readonly PlayerTank _player = new();
        private GUIStyle _style;
        private int _shown = -1;
        private int _shownAllies = -1;
        private string _text = string.Empty;

        private Vector2 _mapMin = new(-40f, -40f);
        private Vector2 _mapMax = new(40f, 40f);

        /// <summary>The sandbox's spawner while the sandbox is up (the debug panel's button).</summary>
        public static EnemyTankSpawner Active { get; private set; }

        private void OnEnable()
        {
            Active = this;
            // Only GUI.* with rects below: no GUILayout, so the Layout pass (half the OnGUI calls) is skipped.
            useGUILayout = false;
        }

        private void OnDisable()
        {
            if (Active == this)
                Active = null;
        }

        public void Init(MonoEntity prefab, Vector2 mapMin, Vector2 mapMax)
        {
            _prefab = prefab;
            EnemyTankSpawnUseCase.InsetMap(mapMin, mapMax, out _mapMin, out _mapMax);
            AllyTankBrain.MapMin = _mapMin;
            AllyTankBrain.MapMax = _mapMax;
            WormPrototype.MapMin = _mapMin;
            WormPrototype.MapMax = _mapMax;
            SpiderBoss.MapMin = _mapMin;
            SpiderBoss.MapMax = _mapMax;
            CentipedeBoss.MapMin = _mapMin;
            CentipedeBoss.MapMax = _mapMax;
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
                return;
            if (keyboard.jKey.wasPressedThisFrame)
                Spawn();
            if (keyboard.kKey.wasPressedThisFrame)
                SpawnAlly();
            if (keyboard.uKey.wasPressedThisFrame)
                WormPrototype.Spawn();
            if (keyboard.iKey.wasPressedThisFrame)
                SpawnCentipede();
            if (keyboard.pKey.wasPressedThisFrame)
                SpawnSpider();
        }

        /// <summary>An enemy tank some way off the player, on a random side, facing it.</summary>
        public EnemyTankBrain Spawn() => Place<EnemyTankBrain>("[EnemyTank]", DISTANCE, true);

        /// <summary>A friendly tank behind the player (K), following it and shooting at the enemies.</summary>
        public AllyTankBrain SpawnAlly() => Place<AllyTankBrain>("[AllyTank]", ALLY_DISTANCE, false);

        /// <summary>The spider boss (P): on the ground some way off the player, on a random side, facing it.</summary>
        /// <summary>The scolopendra boss (I): on the ground some way off the player, on a random side, facing it.</summary>
        public CentipedeBoss SpawnCentipede()
        {
            if (SpawnSwitch.Off || !TryFindSpot(SPIDER_DISTANCE, true, out Vector3 at, out Vector3 center))
                return null;
            return CentipedeBoss.Spawn(EnemyTankSpawnUseCase.BossSpot(at), center - at);
        }

        public SpiderBoss SpawnSpider()
        {
            if (SpawnSwitch.Off)
                return null; // the debug panel's «Все спавны выкл.»
            if (!TryFindSpot(SPIDER_DISTANCE, true, out Vector3 at, out Vector3 center))
            {
                Debug.LogWarning("EnemyTankSpawner: no ground round the player to put the spider on.");
                return null;
            }
            return SpiderBoss.Spawn(EnemyTankSpawnUseCase.BossSpot(at), center - at);
        }

        private T Place<T>(string name, float distance, bool randomSide) where T : TankAIBrain
        {
            if (SpawnSwitch.Off)
                return null; // the debug panel's «Все спавны выкл.»
            if (_prefab == null)
            {
                Debug.LogWarning("EnemyTankSpawner: no enemyTank in SandboxHordeConfig.");
                return null;
            }

            if (!TryFindSpot(distance, randomSide, out Vector3 at, out Vector3 center))
            {
                Debug.LogWarning("EnemyTankSpawner: no ground round the player to put a tank on.");
                return null;
            }

            Quaternion facing = EnemyTankSpawnUseCase.Facing(randomSide, at, center, _player.Transform);
            return EnemyTankSpawnUseCase.SpawnTank<T>(_prefab, name, at, facing);
        }

        // A spot round the player, inside the map, 0.6 m over the ground.
        private bool TryFindSpot(float distance, bool randomSide, out Vector3 at, out Vector3 center)
        {
            _player.Refresh();
            return EnemyTankSpawnUseCase.TryFindSpot(_player.Transform, distance, randomSide, _mapMin, _mapMax, out at,
                out center);
        }

        private void OnGUI()
        {
            int enemies = EnemyTankBrain.Alive;
            int allies = AllyTankBrain.Alive;
            if (enemies != _shown || allies != _shownAllies)
            {
                _shown = enemies;
                _shownAllies = allies;
                _text = "Танки: враги " + enemies + ", свои " + allies;
            }

            _style ??= new GUIStyle(GUI.skin.box)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white }
            };

            float x = Screen.width - WIDTH - MARGIN;
            float y = MARGIN + 60f + HEIGHT + 6f;
            GUI.Box(new Rect(x, y, WIDTH, HEIGHT), _text, _style);

            // The spawn buttons are in the debug panel's «Враги» tab now (the user, 2026-11-23: off the screen; they cost
            // ~0.2 ms and a kilobyte of garbage a frame). The hotkeys J, K, U, P, Y, I stay.
        }
    }
}
