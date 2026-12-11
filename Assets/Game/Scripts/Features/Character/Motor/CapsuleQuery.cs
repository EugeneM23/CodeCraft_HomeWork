using UnityEngine;

namespace Game
{
    /// <summary>
    /// What the capsule queries need: its size, the gap it keeps, what it collides with, its own collider to skip and
    /// the buffers the queries fill. The buffers belong to the behaviour, so the queries do not allocate.
    /// </summary>
    public readonly struct CapsuleQuery
    {
        public readonly float height;
        public readonly float radius;
        public readonly float skin;
        public readonly LayerMask mask;
        public readonly Collider self;
        public readonly RaycastHit[] hits;
        public readonly Collider[] overlaps;

        public CapsuleQuery(float height, float radius, float skin, LayerMask mask, Collider self, RaycastHit[] hits,
            Collider[] overlaps)
        {
            this.height = height;
            this.radius = radius;
            this.skin = skin;
            this.mask = mask;
            this.self = self;
            this.hits = hits;
            this.overlaps = overlaps;
        }
    }
}
