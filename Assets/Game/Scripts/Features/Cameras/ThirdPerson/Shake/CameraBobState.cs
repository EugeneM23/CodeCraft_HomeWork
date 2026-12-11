namespace Game
{
    /// <summary>The bobbing's progress: steps since it began (whole numbers are footfalls) and how much of it shows (0..1).</summary>
    public readonly struct CameraBobState
    {
        public readonly float phase;
        public readonly float weight;

        public CameraBobState(float phase, float weight)
        {
            this.phase = phase;
            this.weight = weight;
        }
    }
}
