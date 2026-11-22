using Game.AIKit.Adapters;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>
    /// The right button held on the nearest enemy: the machine gun fires only while the player holds focus
    /// (CombatFocus, since f8a44eefd), and then at the focus point. Runs after the fire controller has cleared the
    /// focus, so the auto gun sees it next Update (as MgGlowSceneTests.TriggerHolder). Destroy it and clear
    /// CombatFocus in the test's tear-down.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public sealed class FocusOnNearestEnemy : MonoBehaviour
    {
        private const float REACH = 40f;

        public Transform Tank;

        public static FocusOnNearestEnemy Create(Transform tank)
        {
            var holder = new GameObject("[Test] Focus").AddComponent<FocusOnNearestEnemy>();
            holder.Tank = tank;
            return holder;
        }

        private void LateUpdate()
        {
            if (Tank != null && GameContext.TryGetInstance(out GameContext context)
                && context.TryGetEnemyTargets(out IEnemyTargets targets) && targets != null
                && targets.TryFindNearest(Tank.position, REACH, out EnemyRef _, out Vector3 point))
                CombatFocus.Set(point + Vector3.up * 0.5f);
            else
                CombatFocus.Clear();
        }

        private void OnDestroy() => CombatFocus.Clear();
    }
}
