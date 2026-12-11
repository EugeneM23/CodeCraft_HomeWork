using UnityEngine;

namespace Game
{
    /// <summary>A platform's motion: from its start to start + offset and back each period, turning at spinSpeed.</summary>
    public readonly struct PlatformRoute
    {
        public readonly Vector3 origin;
        public readonly Quaternion startRotation;
        public readonly Vector3 offset;
        public readonly float period;
        public readonly float spinSpeed;

        public PlatformRoute(Vector3 origin, Quaternion startRotation, Vector3 offset, float period, float spinSpeed)
        {
            this.origin = origin;
            this.startRotation = startRotation;
            this.offset = offset;
            this.period = period;
            this.spinSpeed = spinSpeed;
        }
    }
}
