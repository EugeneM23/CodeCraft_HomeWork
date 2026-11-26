using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The worm's leap out of its hole (<see cref="WormMoveUseCase.PlanLeap"/>): from deep under the hole up to the top
    /// of the arc, turning over a little, then down onto the ground beside it.
    /// </summary>
    public struct WormLeap
    {
        /// <summary>Where the body starts, under the hole.</summary>
        public Vector3 Below;

        /// <summary>The top of the arc.</summary>
        public Vector3 Top;

        /// <summary>The ground it lands on.</summary>
        public Vector3 LandAt;

        /// <summary>Where its middle stands once landed.</summary>
        public Vector3 Stand;

        /// <summary>Its rotation turned to the player, at the start and once landed.</summary>
        public Quaternion Facing;

        /// <summary>Its rotation at the top, turned over a little.</summary>
        public Quaternion Tumble;
    }
}
