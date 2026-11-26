using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// On the player's tank: each shot of its cannon or machine gun goes into the level's <see cref="PlayerShot"/>
    /// (<see cref="PlayerShotsUseCase"/>). Added by <see cref="TargetingSetup"/> when the player gets the tank, taken off
    /// when the player leaves it; the shot is forgotten both ways.
    /// </summary>
    public sealed class PlayerShotsBehaviour : IEntityInit, IEntityDispose
    {
        private readonly PlayerShot _shot;
        private readonly RaycastHit[] _hits = new RaycastHit[16];

        private Transform _root;
        private Transform _muzzle;
        private Transform _mgMuzzle;
        private IEvent _cannonFire;
        private IEvent _mgFire;

        public PlayerShotsBehaviour(PlayerShot shot) => _shot = shot;

        public void Init(IEntity tank)
        {
            PlayerShotsUseCase.Forget(_shot);
            tank.TryGetTransform(out _root);
            if (tank.TryGetWeapon(out IReactiveVariable<IEntity> cannon) && cannon.Value != null)
            {
                cannon.Value.TryGetFirePoint(out _muzzle);
                if (cannon.Value.TryGetFireEvent(out _cannonFire))
                    _cannonFire.Subscribe(OnCannon);
            }

            if (tank.TryGetSecondaryWeapon(out IReactiveVariable<IEntity> mg) && mg.Value != null)
            {
                mg.Value.TryGetFirePoint(out _mgMuzzle);
                if (mg.Value.TryGetFireEvent(out _mgFire))
                    _mgFire.Subscribe(OnMg);
            }
        }

        public void Dispose(IEntity tank)
        {
            _cannonFire?.Unsubscribe(OnCannon);
            _mgFire?.Unsubscribe(OnMg);
            _cannonFire = _mgFire = null;
            _muzzle = _mgMuzzle = null;
            PlayerShotsUseCase.Forget(_shot);
        }

        private void OnCannon() => Shot(_muzzle, PlayerShotsUseCase.REACH, false);

        private void OnMg() => Shot(_mgMuzzle, PlayerShotsUseCase.MG_REACH, true);

        private void Shot(Transform muzzle, float reach, bool mg)
        {
            if (muzzle == null)
                return;
            PlayerShotsUseCase.Record(_shot, PlayerShotsUseCase.Land(muzzle, reach, _root, _hits), Time.time, mg);
        }
    }
}
