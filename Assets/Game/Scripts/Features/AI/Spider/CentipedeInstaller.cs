using Atomic.Entities;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Puts a centipede together on its entity (<see cref="CentipedeBoss.Spawn"/>): its cubes
    /// (<see cref="CentipedeLookUseCase.Build"/>), the body laid out straight behind the head, the head and body
    /// behaviours; it is counted among the live centipedes and the searchlight's targets while it is up. Its agent comes
    /// after (BossAgent.Attach).
    /// </summary>
    public sealed class CentipedeInstaller : MonoEntityInstaller
    {
        // One ray buffer for every centipede: they cast one after another.
        private static readonly RaycastHit[] s_hits = new RaycastHit[24];

        // The greasy shine's map, made with the first centipede and shared.
        private static Texture2D s_grease;

        public override void Install(IEntity entity)
        {
            Transform root = transform;
            var body = new CentipedeBodyState { hits = s_hits, root = root, forward = root.forward };
            if (s_grease == null)
                s_grease = CentipedeLookUseCase.GreaseMap();
            CentipedeLookUseCase.Build(body, s_grease);
            CentipedeBodyUseCase.LayOut(body.track, root.position, body.forward);
            body.goal = body.head.position;

            entity.AddCentipedeBody(body);
            entity.AddBehaviour(new CentipedeHeadBehaviour());
            entity.AddBehaviour(new CentipedeBodyBehaviour());

            CentipedeBoss.Track(entity as MonoEntity, true);
            SearchlightTargets.Add(body.head);
        }

        public override void Uninstall(IEntity entity)
        {
            CentipedeBoss.Track(entity as MonoEntity, false);
            if (entity.TryGetCentipedeBody(out CentipedeBodyState body))
            {
                SearchlightTargets.Remove(body.head);
                CentipedeLookUseCase.Release(body);
            }
        }
    }
}
