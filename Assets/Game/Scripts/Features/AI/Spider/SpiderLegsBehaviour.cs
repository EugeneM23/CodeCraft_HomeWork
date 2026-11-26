using Atomic.Entities;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The spider's legs and look each late tick (from the world: they stand still on pause): the gait
    /// (<see cref="LegGaitUseCase.Walk"/>), each stepping foot carried on (a footfall on a house sheds crumbs), the body's
    /// bob and the fangs, the legs posed from the bobbing body.
    /// </summary>
    public sealed class SpiderLegsBehaviour : IEntityInit, IEntityLateTick
    {
        private SpiderBodyState _body;
        private SpiderFootholdSearch _search;
        private SpiderLeg[] _legs;
        private SpiderLookParts _look;

        public void Init(IEntity entity)
        {
            _body = entity.GetSpiderBody();
            _search = entity.GetSpiderFootholds();
            _legs = entity.GetSpiderLegs();
            _look = entity.GetSpiderLook();
        }

        public void LateTick(IEntity entity, float deltaTime)
        {
            float dt = deltaTime;
            if (dt <= 0f || _legs == null)
                return;

            LegGaitUseCase.Walk(_body, _search, _legs, dt, Time.frameCount, Time.time);
            for (int i = 0; i < _legs.Length; i++)
                if (_legs[i].Advance(dt, SpiderTuning.StepHeight, SpiderTuning.SideArc, _body.up))
                    SpiderCrumbsUseCase.Shed(_legs[i].Foot, _legs[i].Normal);

            SpiderBodyUseCase.Bob(_body, _legs, dt, Time.time, out Vector3 bobAt, out Quaternion bobTurn);
            _look.body.localPosition = bobAt;
            _look.body.localRotation = bobTurn;
            SpiderLookUseCase.FangTurns(Time.time, out Quaternion left, out Quaternion right);
            _look.fangL.localRotation = left;
            _look.fangR.localRotation = right;
            for (int i = 0; i < _legs.Length; i++)
                _legs[i].Pose(_look.body, _body.up, dt);
        }
    }
}
