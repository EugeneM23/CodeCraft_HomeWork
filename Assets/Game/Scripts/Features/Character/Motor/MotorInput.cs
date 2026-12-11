using UnityEngine;

namespace Game
{
    /// <summary>What the player wants this step: a world direction (length up to 1), sprint, and whether it crouches.</summary>
    public readonly struct MotorInput
    {
        public readonly Vector3 move;
        public readonly bool sprint;
        public readonly bool crouching;

        public MotorInput(Vector3 move, bool sprint, bool crouching)
        {
            this.move = move;
            this.sprint = sprint;
            this.crouching = crouching;
        }
    }
}
