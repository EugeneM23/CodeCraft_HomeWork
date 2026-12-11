namespace Game
{
    /// <summary>
    /// A gait's bobbing at a speed (MayaScripts' maya_camshake from_speed): walk or run, steps a minute, the
    /// up-down and the side-to-side (cm, peak to peak), the nod and the head's turn (degrees), the softness (0..1:
    /// a walk's double support, a run's stance share).
    /// </summary>
    public readonly struct GaitBob
    {
        public readonly bool run;
        public readonly float tempo;
        public readonly float bob;
        public readonly float side;
        public readonly float nod;
        public readonly float turn;
        public readonly float softness;

        public GaitBob(bool run, float tempo, float bob, float side, float nod, float turn, float softness)
        {
            this.run = run;
            this.tempo = tempo;
            this.bob = bob;
            this.side = side;
            this.nod = nod;
            this.turn = turn;
            this.softness = softness;
        }
    }
}
