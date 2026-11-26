using System.Collections;
using System.Reflection;
using Atomic.Entities;
using Game.AIKit.Adapters;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Tests
{
    /// <summary>
    /// The VoxelSandbox as the sandbox prototype tests need it: loaded in Play mode (SandboxHorde.Create runs on the
    /// load and makes the horde, the roaches, the house roaches and the EnemyTankSpawner), the random air strikes and the
    /// placed elites off, the player's tank found. Every wait is on frames (<c>yield return null</c>, never
    /// WaitForEndOfFrame: it hangs in -batchmode), tends the level-up skill offers (a level-up pauses the game) and fails
    /// rather than hangs once it has taken too long in real time.
    /// </summary>
    internal static class SandboxSceneRig
    {
        public const string SCENE = "Assets/Game/Voxels/Scenes/VoxelSandbox.unity";

        /// <summary>Real seconds any one wait may take before the test fails instead of hanging (the [Timeout]s stay).</summary>
        private const float REAL_LIMIT = 90f;

        /// <summary>Game seconds after the load before a test starts: the level grid is moved back over the map by then.</summary>
        private const float SETTLE = 2f;

        /// <summary>The scene's GameContext (null: none).</summary>
        public static GameContext Game => GameContext.TryGetInstance(out GameContext game) ? game : null;

        /// <summary>The sandbox horde the scene's GameContext keeps (AIContextAPI.SandboxHorde), null without one.</summary>
        public static SandboxHordeBehaviour Horde =>
            Game is { } game && game.TryGetSandboxHorde(out SandboxHordeBehaviour horde) ? horde : null;

        /// <summary>The tank spawner the scene's GameContext keeps while it is enabled, null without one.</summary>
        public static EnemyTankSpawner Spawner =>
            Game is { } game && game.TryGetEnemyTankSpawner(out EnemyTankSpawner spawner) && spawner != null ? spawner : null;

        /// <summary>The scene's sandbox alarm (SandboxAlarm.Attacked).</summary>
        public static bool Attacked => SandboxAlarm.Attacked(Game);

        public static IEntity Tank { get; private set; }

        public static Transform TankTransform { get; private set; }

        public static IRunService Run { get; private set; }

        public static IEnumerator Load()
        {
            LogAssert.ignoreFailingMessages = true;
            SandboxHorde.Enabled = true;
            SandboxHorde.AutoGroups = false;
            HouseZombies.Enabled = true;
            Tank = null;
            TankTransform = null;
            Run = null;

            AsyncOperation load = EditorSceneManager.LoadSceneAsyncInPlayMode(SCENE, new LoadSceneParameters(LoadSceneMode.Single));
            float deadline = Deadline();
            while (!load.isDone)
            {
                Within(deadline, "loading the sandbox");
                yield return null;
            }

            deadline = Deadline();
            for (int i = 0; i < 60; i++)
            {
                Within(deadline, "physics steps after loading the sandbox");
                yield return new WaitForFixedUpdate();
            }

            // No bombs but ours.
            FieldInfo on = typeof(VoxelAirStrike).GetField("_on", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(on, "VoxelAirStrike._on (renamed?)");
            foreach (VoxelAirStrike strike in Object.FindObjectsByType<VoxelAirStrike>(FindObjectsSortMode.None))
                on.SetValue(strike, false);

            // The sandbox's placed elites are enemies too (IEnemyTargets): they would bite, set the alarm and draw the ally's fire.
            foreach (GameObject placed in Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
                if (placed.name.StartsWith("Regax_Elite_"))
                    placed.SetActive(false);

            GameContext context = GameContext.Instance;
            Assert.That(context, Is.Not.Null, "the sandbox has a GameContext");
            Assert.IsTrue(context.TryGetPlayerContext(out PlayerContext player) && player != null, "the player's context");
            Tank = player.GetCharacter().Value;
            Assert.That(Tank, Is.Not.Null, "the player's tank");
            TankTransform = Tank is Component c ? c.transform : null;
            if (TankTransform == null && Tank.TryGetTransform(out Transform tt))
                TankTransform = tt;
            Assert.That(TankTransform, Is.Not.Null, "the tank's transform");
            context.TryGetRun(out IRunService run);
            Run = run;

            Assert.That(SandboxSceneRig.Horde, Is.Not.Null, "the sandbox made its horde (SandboxHorde.Create)");
            Assert.That(SandboxSceneRig.Spawner, Is.Not.Null, "the sandbox has its EnemyTankSpawner");

            yield return Wait(SETTLE, "the sandbox settling");
        }

        public static IEnemyTargets Targets()
        {
            IEnemyTargets targets = null;
            Assert.IsTrue(GameContext.TryGetInstance(out GameContext context) && context.TryGetEnemyTargets(out targets)
                          && targets != null, "the game's IEnemyTargets");
            return targets;
        }

        /// <summary>Waits <paramref name="seconds"/> of game time, frame by frame.</summary>
        public static IEnumerator Wait(float seconds, string what)
        {
            float until = Time.time + seconds;
            float deadline = Deadline();
            while (Time.time < until)
            {
                Within(deadline, what);
                TendSkills();
                yield return null;
            }
        }

        /// <summary>
        /// A level-up pauses the game until a skill is chosen (kills give experience): the first card is picked.
        /// </summary>
        public static void TendSkills()
        {
            if (Run != null && Run.PendingLevelUps > 0 && Run.SkillOffer.Count > 0)
                Run.ChooseSkill(Run.SkillOffer[0]);
        }

        /// <summary>When a wait that starts now has taken too long in real time.</summary>
        public static float Deadline() => Time.realtimeSinceStartup + REAL_LIMIT;

        /// <summary>Fails the test, rather than letting it hang, once a wait has gone past <paramref name="deadline"/>.</summary>
        public static void Within(float deadline, string what)
        {
            if (Time.realtimeSinceStartup > deadline)
                Assert.Fail($"{what}: still waiting after {REAL_LIMIT} s of real time (frames stopped coming or the game is paused)");
        }

        /// <summary>The ground under <paramref name="at"/> (a ray down from 30 m over it), or the point itself.</summary>
        public static Vector3 Ground(Vector3 at)
        {
            return Physics.Raycast(at + Vector3.up * 30f, Vector3.down, out RaycastHit hit, 60f, ~0, QueryTriggerInteraction.Ignore)
                ? hit.point
                : at;
        }

        /// <summary>Kills both sandbox hordes and every boss; restores the switches. Safe after a failed load.</summary>
        public static void CleanUp()
        {
            SpiderBoss.KillAll();
            CentipedeBoss.KillAll();
            SandboxSceneRig.Horde?.Horde?.KillAll();
            SandboxRoaches.Active?.Horde?.KillAll();
            SandboxHorde.Enabled = true;
            SandboxHorde.AutoGroups = false;
            HouseZombies.Enabled = true;
            LogAssert.ignoreFailingMessages = false;
        }

        /// <summary>A private instance field's value (reflection: the prototypes keep their state private).</summary>
        public static object Field(object owner, string name)
        {
            Assert.IsNotNull(owner, $"owner of {name}");
            FieldInfo field = owner.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, $"{owner.GetType().Name}.{name} (renamed?)");
            return field.GetValue(owner);
        }

        /// <summary>A private const of <paramref name="type"/>, so the test follows the tuning.</summary>
        public static T Const<T>(System.Type type, string name)
        {
            FieldInfo field = type.GetField(name, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(field, $"{type.Name}.{name} (renamed?)");
            return (T)field.GetRawConstantValue();
        }
    }
}
