using UnityEngine;

namespace AIKit
{
    /// <summary>
    /// The gamepad of a vehicle (a tank, a car): it drives by throttle and steering, not by walking (handbook §26a.1 —
    /// the graph says where to and how hard, the body's own regulators steer).
    /// </summary>
    public interface IVehicleActuator
    {
        /// <summary>
        /// Drives along <paramref name="flat"/> (an offset on the ground; its length does not matter) with
        /// <paramref name="throttle"/>: −1 full back … 1 full ahead. Boost — the vehicle's sprint, when it has one.
        /// </summary>
        void Drive(Vector3 flat, float throttle, bool boost = false);

        /// <summary>Stands, the hull turned to <paramref name="face"/> (flat); zero — just stands.</summary>
        void Hold(Vector3 face);
    }
}
