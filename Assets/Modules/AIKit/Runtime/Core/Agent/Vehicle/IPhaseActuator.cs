namespace AIKit
{
    /// <summary>
    /// A body with set pieces of its own (a boss's phases and attacks: the worm cracks the ground, bursts out, dives): the
    /// graph says which one and when, the body plays it out by itself (handbook §20б: a boss's phases are states of the
    /// graph, what each one looks like is the body's).
    /// </summary>
    public interface IPhaseActuator
    {
        /// <summary>Starts the phase called <paramref name="phase"/>. False — the body has no such phase or cannot now.</summary>
        bool BeginPhase(string phase);

        /// <summary>How the phase begun last stands.</summary>
        PhaseState PhaseState { get; }
    }
}
