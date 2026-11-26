using Atomic.Entities;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The worm each tick (from the world: it stands still on pause): the phase its agent began and the rift's dying
    /// light each take a step (<see cref="WormPhaseUseCase.Step"/>).
    /// </summary>
    public sealed class WormBehaviour : IEntityInit, IEntityTick
    {
        private WormState _worm;

        public void Init(IEntity entity) => _worm = entity.GetWorm();

        public void Tick(IEntity entity, float deltaTime) => WormPhaseUseCase.Step(_worm, deltaTime);
    }
}
