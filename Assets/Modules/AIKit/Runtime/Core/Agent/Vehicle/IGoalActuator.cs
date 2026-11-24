using UnityEngine;

namespace AIKit
{
    /// <summary>
    /// The gamepad of a body that finds its own way to a point (a spider over walls and roofs, a centipede): the graph
    /// says where to and when to stand, the body walks there by its own rules (handbook §26a: the actuator differs, the
    /// brain is the same).
    /// </summary>
    public interface IGoalActuator
    {
        /// <summary>Goes to <paramref name="point"/> (world) by the body's own way.</summary>
        void GoTo(Vector3 point);

        /// <summary>Stands where it is — no walking, no turning — until the next <see cref="GoTo"/>.</summary>
        void Halt();
    }
}
