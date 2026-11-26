using Atomic.Entities;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The centipede's body each late tick (from the world: it stands still on pause): the segments down the head's
    /// track with their wave and legs (<see cref="CentipedeBodyUseCase.Follow"/>), the feelers twitching.
    /// </summary>
    public sealed class CentipedeBodyBehaviour : IEntityInit, IEntityLateTick
    {
        private CentipedeBodyState _body;

        public void Init(IEntity entity) => _body = entity.GetCentipedeBody();

        public void LateTick(IEntity entity, float deltaTime)
        {
            float t = Time.time;
            CentipedeBodyUseCase.Follow(_body, t, deltaTime);
            if (_body.segments != null && _body.track.Count >= 2)
                CentipedeLookUseCase.Twitch(_body, t);
        }
    }
}
