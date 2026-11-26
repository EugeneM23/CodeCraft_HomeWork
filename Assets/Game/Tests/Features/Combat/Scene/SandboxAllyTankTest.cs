using System.Collections;
using System.Collections.Generic;
using Atomic.Elements;
using Atomic.Entities;
using Game.AIKit.Adapters;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests
{
    /// <summary>
    /// The ally tank (AllyTankBrain): its machine gun's AutoGunBehaviour has its own Point (not the player's
    /// CombatFocus). With no enemies about, the player's cannon shot makes it back us up at the spot - a cannon shot, the
    /// machine gun on the spot, or both - after a reaction delay: never before 0.35 s, within 2.5 s at most, or (now and
    /// then, ~20 %) not at all. Over several shots it backs up at least once.
    /// </summary>
    public sealed class SandboxAllyTankTest
    {
        private const int SHOTS = 6;
        private const float EARLIEST = 0.35f;
        private const float LATEST = 2.5f;
        private const float WATCH = 3.5f;       // s after our shot a response is looked for
        private const float QUIET = 4.5f;       // s more for its support (THINK_MAX 3.5 s) to end before the next shot

        private GameObject _ally;
        private SandboxHouseRoaches _houseRoaches;
        private AimHolder _aim;
        private readonly List<float> _allyShots = new();

        /// <summary>
        /// Keeps the player's turret straight ahead, over PlayerAimController (which follows the real mouse): with the
        /// cursor wherever it is, our shells hit the ally itself (spot 1.3 m from it) and it has nothing to back up.
        /// </summary>
        [DefaultExecutionOrder(10000)]
        private sealed class AimHolder : MonoBehaviour
        {
            public IEntity Tank;
            public Transform Body;

            private void LateUpdate()
            {
                if (Tank != null && Body != null)
                    Tank.GetRotateDirection().Value = Vector3.ProjectOnPlane(Body.forward, Vector3.up).normalized;
            }
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_aim != null)
                Object.Destroy(_aim.gameObject);
            _aim = null;
            if (_ally != null)
                Object.Destroy(_ally);
            _ally = null;
            if (_houseRoaches != null)
                _houseRoaches.enabled = true;
            _houseRoaches = null;
            SandboxSceneRig.CleanUp();
            yield return null;
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator PlayersShot_AllyBacksUpAfterAReactionDelay_WithItsOwnMachineGunAim()
        {
            yield return SandboxSceneRig.Load();
            // No enemies may turn up: our shells must not open the houses (house zombies, house roaches).
            HouseZombies.Enabled = false;
            _houseRoaches = Object.FindFirstObjectByType<SandboxHouseRoaches>();
            if (_houseRoaches != null)
                _houseRoaches.enabled = false;

            AllyTankBrain brain = SandboxSceneRig.Spawner.SpawnAlly();
            Assert.That(brain, Is.Not.Null, "SpawnAlly put a friendly tank down (SandboxHordeConfig.enemyTank)");
            _ally = brain.gameObject;
            var ally = brain.GetComponent<MonoEntity>();
            Transform player = SandboxSceneRig.TankTransform;
            _aim = new GameObject("[Test] Aim").AddComponent<AimHolder>();
            _aim.Tank = SandboxSceneRig.Tank;
            _aim.Body = player;

            // The engine cranks (3 s) and it drives to its spot behind and aside of us, out of our line of fire.
            float t = 0f;
            float deadline = SandboxSceneRig.Deadline();
            while (t < 15f && (t < 5f || Aside(player, _ally.transform) < 3f))
            {
                SandboxSceneRig.Within(deadline, "the ally taking its spot");
                SandboxSceneRig.TendSkills();
                yield return null;
                t += Time.deltaTime;
            }

            Debug.Log($"[SandboxAllyTankTest] ally after {t:0.0} s: {Vector3.Distance(player.position, _ally.transform.position):0.0} m off, " +
                      $"{Aside(player, _ally.transform):0.0} m aside");

            // Its machine gun: its own aim.
            Assert.IsTrue(ally.TryGetSecondaryWeapon(out IReactiveVariable<IEntity> mg) && mg.Value != null, "the ally's machine gun");
            AutoGunBehaviour own = null;
            foreach (AutoGunBehaviour gun in mg.Value.GetBehaviours<AutoGunBehaviour>())
                if (gun.Point != null)
                    own = gun;
            Assert.That(own, Is.Not.Null, "the ally's AutoGunBehaviour has a Point (its own aim, not CombatFocus)");
            if (SandboxSceneRig.Tank.TryGetSecondaryWeapon(out IReactiveVariable<IEntity> playerMg) && playerMg.Value != null)
                foreach (AutoGunBehaviour gun in playerMg.Value.GetBehaviours<AutoGunBehaviour>())
                    Assert.That(gun.Point, Is.Null, "the player's machine gun still follows CombatFocus");

            // Its shots: the cannon's and the machine gun's fire events.
            Assert.IsTrue(ally.TryGetWeapon(out IReactiveVariable<IEntity> cannon) && cannon.Value != null, "the ally's cannon");
            Assert.IsTrue(cannon.Value.TryGetFireEvent(out IEvent cannonFire), "the ally cannon's FireEvent");
            mg.Value.TryGetFireEvent(out IEvent mgFire);
            System.Action onShot = () => _allyShots.Add(Time.time);
            cannonFire.OnEvent += onShot;
            if (mgFire != null)
                mgFire.OnEvent += onShot;

            var fireCondition = SandboxSceneRig.Tank.GetFireCondition();
            var fire = SandboxSceneRig.Tank.GetFireAction();
            IEnemyTargets targets = SandboxSceneRig.Targets();
            int backedUp = 0, fired = 0;
            var lines = new System.Text.StringBuilder();
            try
            {
                for (int shot = 0; shot < SHOTS; shot++)
                {
                    // Nobody about: no enemy for it to shoot at on its own.
                    SandboxSceneRig.Horde.Horde.KillAll();
                    SandboxRoaches.Active?.Horde?.KillAll();
                    yield return SandboxSceneRig.Wait(QUIET, "the ally going quiet");
                    if (targets.TryFindNearest(_ally.transform.position, 25f, out EnemyRef _, out Vector3 enemy))
                        Assert.Inconclusive($"an enemy at {enemy} near the ally: not the no-enemies case");

                    // Our cannon, when it is loaded.
                    t = 0f;
                    deadline = SandboxSceneRig.Deadline();
                    while (!fireCondition.Invoke() && t < 10f)
                    {
                        SandboxSceneRig.Within(deadline, "the player's cannon loading");
                        yield return null;
                        t += Time.deltaTime;
                    }

                    Assert.IsTrue(fireCondition.Invoke(), "the player's cannon can fire");
                    _allyShots.Clear();
                    PlayerShot last = GameContext.TryGetInstance(out GameContext game) ? PlayerShotsUseCase.Of(game) : null;
                    Assert.That(last, Is.Not.Null, "the player's context keeps the last shot");
                    float before = last.Time;
                    fire.Invoke();
                    float shotAt = Time.time;
                    fired++;

                    // The response: its own shot or its machine gun put on the spot.
                    float response = -1f;
                    t = 0f;
                    deadline = SandboxSceneRig.Deadline();
                    while (t < WATCH)
                    {
                        SandboxSceneRig.Within(deadline, "the ally's response");
                        SandboxSceneRig.TendSkills();
                        yield return null;
                        t += Time.deltaTime;
                        if (response < 0f && _allyShots.Count > 0)
                            response = _allyShots[0] - shotAt;
                        if (response < 0f && own.Point() != null)
                            response = Time.time - shotAt;
                    }

                    Assert.That(last.Time, Is.GreaterThan(before), "PlayerShotsBehaviour heard our cannon");
                    if (last.Time > shotAt + 0.2f)
                        Debug.LogWarning($"[SandboxAllyTankTest] our cannon went {last.Time - shotAt:0.00} s after FireAction");
                    PlayerShotsUseCase.TryRecent(last, Time.time, 10f, out Vector3 spot);
                    string line = $"shot {shot}: spot {Vector3.Distance(spot, _ally.transform.position):0.0} m from the ally, " +
                                  (response < 0f ? "no response" : $"response after {response:0.00} s") + $", ally shots {_allyShots.Count}";
                    lines.AppendLine(line);
                    Debug.Log("[SandboxAllyTankTest] " + line);
                    if (response < 0f)
                        continue;
                    backedUp++;
                    Assert.That(response, Is.GreaterThanOrEqualTo(EARLIEST), $"no response before {EARLIEST} s ({line})");
                    Assert.That(response, Is.LessThanOrEqualTo(LATEST), $"a response within {LATEST} s ({line})");
                }
            }
            finally
            {
                cannonFire.OnEvent -= onShot;
                if (mgFire != null)
                    mgFire.OnEvent -= onShot;
            }

            Debug.Log($"[SandboxAllyTankTest] backed up {backedUp} of {fired}\n{lines}");
            Assert.That(backedUp, Is.GreaterThanOrEqualTo(1), $"the ally backed us up at least once in {fired} shots");
        }

        /// <summary>How far the ally is off the line along the player's forward (m): out of our line of fire.</summary>
        private static float Aside(Transform player, Transform ally)
        {
            Vector3 d = ally.position - player.position;
            d.y = 0f;
            Vector3 f = player.forward;
            f.y = 0f;
            f.Normalize();
            return (d - f * Vector3.Dot(d, f)).magnitude;
        }
    }
}
