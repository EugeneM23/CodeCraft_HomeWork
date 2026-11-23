using UnityEngine;

namespace Game
{
    /// <summary>
    /// Where a map lets its zombie groups (H) and roach swarms (Y) out, instead of SandboxHordeConfig.spawnCenter
    /// (the sandbox's open grass). The village puts one on the main road ahead of the tank.
    /// </summary>
    public sealed class HordeSpawnSite : MonoBehaviour
    {
        private void OnDrawGizmosSelected()
        {
            Gizmos.DrawWireSphere(transform.position, 4.5f);
        }
    }
}
