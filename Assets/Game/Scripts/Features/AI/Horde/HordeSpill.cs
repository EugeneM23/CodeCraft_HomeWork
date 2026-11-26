namespace Game.AIKit.Adapters
{
    /// <summary>What spills from a dead monster (<see cref="HordeGoreUseCase.PickSpill"/>; <see cref="HordeGoreView"/> throws it).</summary>
    public enum HordeSpill : byte
    {
        /// <summary>Knocked down and left lying: no burst.</summary>
        None = 0,
        /// <summary>Popped under the hull: blood out from under the tracks.</summary>
        UnderHull = 1,
        /// <summary>The horde's own goo (the cockroaches): a puddle with rays ending in drops.</summary>
        Splat = 2,
        /// <summary>Goo thrown up now (within the frame's budget).</summary>
        Goo = 3,
        /// <summary>Goo for a later frame (the frame's budget is spent).</summary>
        Queued = 4
    }
}
