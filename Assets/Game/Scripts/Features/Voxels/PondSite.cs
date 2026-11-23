using UnityEngine;

namespace Game
{
    /// <summary>
    /// Where a map wants its pond (SandboxPond): the pond is dug here, this size, instead of along the map's edge.
    /// The village puts one at the plan's pond.
    /// </summary>
    public sealed class PondSite : MonoBehaviour
    {
        [Tooltip("The pond's size (X, Z), metres.")]
        [SerializeField] private Vector2 _size = new(14f, 10f);

        public Vector2 Size => _size;

        public void Configure(Vector2 size) => _size = size;

        private void OnDrawGizmosSelected()
        {
            Gizmos.DrawWireCube(transform.position, new Vector3(_size.x, 0.5f, _size.y));
        }
    }
}
