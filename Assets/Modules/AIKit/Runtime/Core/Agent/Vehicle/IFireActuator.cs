using UnityEngine;

namespace AIKit
{
    /// <summary>
    /// The trigger of a body's weapons (a tank's cannon and machine gun), each by its index in the body's own table.
    /// The body answers whether it can now (reloaded, aimed, the line not blocked); the graph decides when it wants to.
    /// </summary>
    public interface IFireActuator
    {
        /// <summary>Fires weapon <paramref name="weapon"/> at <paramref name="target"/> if the body can now. True — fired.</summary>
        bool Fire(int weapon, Vector3 target);
    }
}
