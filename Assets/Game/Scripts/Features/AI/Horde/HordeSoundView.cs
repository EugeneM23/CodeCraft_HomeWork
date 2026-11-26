using Atomic.Entities;
using Game.Horde;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The horde's sound through the entity's <see cref="IHordeAudio"/> (HordeAudio): the crowd's density and the count of
    /// the living, the bites, the spits and acid hits, waves and burrows; the loops, bites and hits at most every
    /// <see cref="HordeSoundUseCase.INTERVAL"/> (<see cref="TimerUseCase"/>). A view of the horde entity:
    /// <see cref="HordeBehaviour"/> calls it in its frame's order. Allocates nothing.
    /// </summary>
    public sealed class HordeSoundView : IEntityInit
    {
        private IHordeAudio _audio;
        private float _densityTimer;
        private float _aliveTimer;
        private int _aliveHeard = -1;
        private float _biteTimer;
        private float _acidHitTimer;
        /// <summary>The frame's first acid hit is heard (its throttle ran out when the frame's shots began).</summary>
        private bool _acidHitDue;

        public void Init(IEntity entity) => _audio = entity.GetHordeAudio() ?? HordeAudioNull.Instance;

        /// <summary>A wave of monsters was released.</summary>
        public void WaveStarted() => _audio.WaveStarted();

        /// <summary>A burrow opened at <paramref name="at"/>.</summary>
        public void BurrowOpened(Vector3 at) => _audio.BurrowOpened(at);

        /// <summary>The step's shots are handed out: the acid hits' throttle runs on by the frame's time.</summary>
        public void BeginShots(float deltaTime) =>
            _acidHitDue = TimerUseCase.Elapse(ref _acidHitTimer, deltaTime, HordeSoundUseCase.INTERVAL);

        /// <summary>A shot fired (a spit) or ended (an acid hit, throttled).</summary>
        public void Shot(in HordeShotEvent e)
        {
            if (e.Type == HordeShotEventType.Fired)
            {
                _audio.Spit(e.Position);
                return;
            }

            if (_acidHitDue)
            {
                _acidHitDue = false;
                _acidHitTimer = 0f;
                _audio.AcidHit(e.Position);
            }
        }

        /// <summary>The crowd's loops (its density near the tank, <paramref name="alive"/>) and the bites, throttled.</summary>
        public void Hear(HordeSimulation simulation, int alive, float deltaTime)
        {
            if (TimerUseCase.Elapse(ref _densityTimer, deltaTime, HordeSoundUseCase.INTERVAL))
            {
                _densityTimer = 0f;
                _audio.SetDensity(HordeSoundUseCase.DensityOf(alive, simulation.NearCount));
            }

            if (TimerUseCase.Elapse(ref _aliveTimer, deltaTime, HordeSoundUseCase.INTERVAL)
                && HordeSoundUseCase.IsAliveNews(alive, _aliveHeard))
            {
                _aliveTimer = 0f;
                _aliveHeard = alive;
                _audio.SetAlive(alive);
            }

            if (TimerUseCase.Elapse(ref _biteTimer, deltaTime, HordeSoundUseCase.INTERVAL) && simulation.BiterCount > 0)
            {
                _biteTimer = 0f;
                _audio.CrawlerBite(simulation.BiterPosition);
            }
        }
    }
}
