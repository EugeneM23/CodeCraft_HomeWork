using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The character's animated look: a humanoid model with an Animator, driven by the motor's velocity and crouch.
    /// The model plays in place (root motion is off and baked into the clips); the motor moves the character.
    /// Optional: a character without it keeps the capsule look.
    /// </summary>
    public sealed class CharacterAnimationInstaller : MonoEntityInstaller
    {
        [SerializeField] private Animator _animator;
        [Tooltip("The run clip's own speed, m/s: faster runs play it faster.")]
        [SerializeField, Min(0.1f)] private float _runClipSpeed = 3.77f;

        public override void Install(IEntity entity)
        {
            entity.AddCharacterAnimator(_animator);
            entity.AddRunClipSpeed(_runClipSpeed);
            entity.AddBehaviour<CharacterAnimationBehaviour>();
        }
    }
}
