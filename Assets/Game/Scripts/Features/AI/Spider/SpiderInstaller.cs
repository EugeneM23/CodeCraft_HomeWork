using Atomic.Entities;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Puts a spider together on its entity (<see cref="SpiderBoss.Spawn"/>): its walking state on the surface under it,
    /// its look and legs (<see cref="SpiderLookUseCase.Build"/>), the feet planted, the body and legs behaviours; it is
    /// counted among the live spiders and the searchlight's targets while it is up. Its agent comes after (BossAgent.Attach).
    /// </summary>
    public sealed class SpiderInstaller : MonoEntityInstaller
    {
        // One ray buffer for every spider: they cast one after another.
        private static readonly RaycastHit[] s_hits = new RaycastHit[24];
        private static readonly RaycastHit[] s_sweep = new RaycastHit[16];

        public override void Install(IEntity entity)
        {
            Transform root = transform;
            var body = new SpiderBodyState
            {
                hits = s_hits, sweep = s_sweep, root = root, forward = root.forward, up = Vector3.up,
                groundY = root.position.y - SpiderTuning.BodyHeight
            };
            var look = new SpiderLookParts();
            SpiderLeg[] legs = SpiderLookUseCase.Build(root, look, SpiderTuning.BodyHeight);
            body.goal = root.position;
            var search = new SpiderFootholdSearch();
            LegGaitUseCase.PlantAll(body, search, legs);

            entity.AddSpiderBody(body);
            entity.AddSpiderLegs(legs);
            entity.AddSpiderFootholds(search);
            entity.AddSpiderLook(look);
            entity.AddBehaviour(new SpiderBodyBehaviour());
            entity.AddBehaviour(new SpiderLegsBehaviour());

            SpiderBoss.Track(entity as MonoEntity, true);
            // The tank's searchlight picks a boss out from far off (the user).
            SearchlightTargets.Add(look.body);
        }

        public override void Uninstall(IEntity entity)
        {
            SpiderBoss.Track(entity as MonoEntity, false);
            if (entity.TryGetSpiderLook(out SpiderLookParts look))
            {
                SearchlightTargets.Remove(look.body);
                SpiderLookUseCase.Release(look);
            }
        }
    }
}
