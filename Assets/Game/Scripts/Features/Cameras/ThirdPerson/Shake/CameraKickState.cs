namespace Game
{
    /// <summary>A landing's kick: seconds since the touch-down, how far it drops the camera (m) and nods it down (degrees).</summary>
    public readonly struct CameraKickState
    {
        public readonly float age;
        public readonly float drop;
        public readonly float pitch;

        public CameraKickState(float age, float drop, float pitch)
        {
            this.age = age;
            this.drop = drop;
            this.pitch = pitch;
        }
    }
}
