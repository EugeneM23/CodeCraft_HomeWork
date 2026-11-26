using UnityEngine;

namespace Game
{
    /// <summary>
    /// Where the player last fired at, with the cannon or the machine gun (the user): the ally makes up its mind to back
    /// that up, and the searchlights swing to it when there is no monster to light. A Value of the player's context
    /// (PlayerContextAPI.LastShot); <see cref="PlayerShotsBehaviour"/> on the player's tank writes it,
    /// <see cref="PlayerShotsUseCase"/> reads it.
    /// </summary>
    public sealed class PlayerShot
    {
        /// <summary>Long ago: no shot yet.</summary>
        public const float NEVER = -100f;

        /// <summary>The spot it hit, or the end of its reach.</summary>
        public Vector3 Point;

        /// <summary>When it was fired (Time.time); <see cref="NEVER"/> — never.</summary>
        public float Time = NEVER;

        /// <summary>It was the machine gun's.</summary>
        public bool WasMg;
    }
}
