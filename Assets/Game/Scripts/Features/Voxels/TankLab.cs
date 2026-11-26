using Game.Voxels;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game
{
    /// <summary>
    /// The tank destruction lab (prototype): a target tank (TankDummy) on a turntable before a fixed
    /// camera. Right mouse drag turns the table (and tilts the camera), the wheel zooms; left mouse
    /// fires machine-gun bullets from the camera at the point under the cursor, as the game's bullet
    /// does to voxels (bite, bore through up to three walls, chips: BulletCollisionBehaviour's numbers);
    /// Space fires a cannon shell there (ExplosionUseCase's voxel blast); R puts a fresh target up.
    /// No game context: no run, no horde, no AI. The lab's steps are TankLabUseCase's.
    /// </summary>
    public sealed class TankLab : MonoBehaviour
    {
        [SerializeField] private GameObject _target;
        [SerializeField] private Transform _table;
        [SerializeField] private Camera _camera;
        [SerializeField] private Transform _focus;

        [Tooltip("Height of the turntable's top over its pivot, m.")]
        [SerializeField] private float _tableTop = 0.3f;

        [Tooltip("Seconds between machine-gun bullets.")]
        [SerializeField] private float _fireInterval = 0.12f;

        [SerializeField] private float _bulletSpeed = 120f;

        [Tooltip("The cannon shell's blast radius (TankShell_01).")]
        [SerializeField] private float _shellRadius = 5f;

        [Tooltip("The table's yaw at start, degrees: 215 shows the tank three-quarter from the front left.")]
        [SerializeField] private float _startYaw = 215f;

        private GameObject _current;
        private float _nextShot;
        private float _pitch = 18f;
        private float _yaw;
        private float _distance = 8f;

        // The game's bullet and blast numbers (private consts), read once.
        private LabGunNumbers _numbers = LabGunNumbers.Default;

        private readonly LabBullet[] _bullets = new LabBullet[64];
        private int _bulletCount;
        private readonly RaycastHit[] _hits = new RaycastHit[8];

        // The level's sparks when there is a level; the lab scene has none, so it makes its own and destroys them with itself.
        private VoxelSparks _sparks;
        private bool _ownsSparks;

        private TankArmourLab _armourLab;

        private static Material s_tracer;

        private bool IsArmourStandOn() => _armourLab != null && _armourLab.isActiveAndEnabled;

        private VoxelSparks Sparks()
        {
            if (CombatVfxUseCase.Find(ref _sparks) == null)
            {
                _sparks = VoxelSparks.Create();
                _ownsSparks = true;
            }

            return _sparks;
        }

        private void OnDestroy()
        {
            if (_ownsSparks && _sparks != null)
                Destroy(_sparks.gameObject);
        }

        private void Awake()
        {
            _armourLab = GetComponent<TankArmourLab>();
            _numbers = TankLabUseCase.ReadGunNumbers(_numbers);
            _table.rotation = Quaternion.Euler(0f, _startYaw, 0f);
            Respawn();
            Place();
        }

        /// <summary>A fresh target on the table (the old one and what lies about go).</summary>
        private void Respawn()
        {
            if (_current != null)
                Destroy(_current);
            foreach (VoxelBody body in FindObjectsByType<VoxelBody>(FindObjectsSortMode.None))
                if (body.GetComponent<Rigidbody>() != null)
                    Destroy(body.gameObject);
            _current = Instantiate(_target, _table, false);
            // The table is an unscaled pivot; its disc top is at _tableTop.
            _current.transform.localPosition = new Vector3(0f, _tableTop, 0f);
            _current.transform.localRotation = Quaternion.identity;
        }

        private void Update() // perf-ok: the lab's own input and bullets, not the game
        {
            Mouse mouse = Mouse.current;
            Keyboard keyboard = Keyboard.current;
            if (mouse == null)
                return;

            // The camera flies round the tank instead of the table turning it: knocked-off armour, crumbs and
            // debris lie in the world, so turning only the tank left them hanging in front of it.
            if (mouse.rightButton.isPressed)
                TankLabUseCase.TurnOrbit(mouse.delta.ReadValue(), ref _yaw, ref _pitch);
            _distance = TankLabUseCase.ZoomOrbit(_distance, mouse.scroll.ReadValue().y);
            Place();

            Ray ray = _camera.ScreenPointToRay(mouse.position.ReadValue());
            bool gun = TankLabUseCase.IsGunOnLeftButton(IsArmourStandOn(), keyboard != null && keyboard.shiftKey.isPressed);
            if (gun && mouse.leftButton.isPressed && TimerUseCase.TryFire(ref _nextShot, Time.time, _fireInterval))
                Fire(ray);

            if (keyboard != null)
            {
                if (keyboard.spaceKey.wasPressedThisFrame && Physics.Raycast(ray, out RaycastHit hit, 200f, ~0, QueryTriggerInteraction.Ignore))
                    LabRigUseCase.Blast(hit.point, _shellRadius, _numbers.CraterShare, _numbers.BlastSpeed, _numbers.SmokeShare);
                if (keyboard.rKey.wasPressedThisFrame)
                    Respawn();
            }

            Fly(Time.deltaTime);
        }

        /// <summary>The camera on its orbit round the focus: fixed yaw, the pitch and distance the mouse set.</summary>
        private void Place() => TankLabUseCase.PlaceOrbit(_camera.transform, _focus.position, _pitch, _yaw, _distance);

        // ---------- Machine gun ----------

        private void Fire(Ray ray)
        {
            if (_bulletCount >= _bullets.Length)
                return;
            Vector3 from = LabRigUseCase.ComputeMuzzle(_camera.transform, 0.3f);
            Vector3 to = LabRigUseCase.PickAimPoint(ray);
            if (s_tracer == null)
                s_tracer = LabRigUseCase.CreateUnlitMaterial(new Color(1f, 0.8f, 0.3f));
            Transform tracer = LabRigUseCase.CreateTracer(s_tracer, new Vector3(0.03f, 0.03f, 0.6f));
            _bullets[_bulletCount++] = TankLabUseCase.MakeBullet(from, to, tracer);
        }

        /// <summary>Bullets fly on; a voxel wall is bored through (three bites along the tunnel), the last one is chipped.</summary>
        private void Fly(float dt)
        {
            for (int i = 0; i < _bulletCount; i++)
            {
                if (TankLabUseCase.FlyBullet(ref _bullets[i], _bulletSpeed, dt, _hits, _numbers, Sparks()))
                    continue;
                if (_bullets[i].Tracer != null)
                    Destroy(_bullets[i].Tracer.gameObject);
                _bullets[i] = _bullets[--_bulletCount];
                i--;
            }
        }

        private void OnGUI()
        {
            GUI.Label(new Rect(16, 16, IsArmourStandOn() ? 620 : 520, 120), TankLabUseCase.PickHint(IsArmourStandOn()));
        }
    }
}
