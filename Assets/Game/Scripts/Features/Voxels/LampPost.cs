using UnityEngine;

namespace Game
{
    /// <summary>
    /// A street lamp the tank knocks down (the user): a trigger round the post; a tank driving into it tips the post over
    /// the way it came, the lamp dies in a shower of sparks, and the post lies where it fell (SandboxAtmosphere's lamps).
    /// </summary>
    public sealed class LampPost : MonoBehaviour
    {
        private const float MASS = 120f;
        private const float PUSH = 5f;       // m/s at the top the hit gives it
        private const float SPIN = 1.5f;

        private Rigidbody _body;
        private BoxCollider _collider;
        private Light _light;
        private Material _glass;
        private Vector3 _head;
        private VoxelSparks _sparks;

        public bool Broken { get; private set; }

        public void Init(float height, Light light, Material glass, Vector3 headLocal)
        {
            _light = light;
            _glass = glass;
            _head = headLocal;
            _collider = gameObject.AddComponent<BoxCollider>();
            _collider.center = new Vector3(0f, height * 0.5f, 0f);
            _collider.size = new Vector3(0.35f, height, 0.35f);
            _collider.isTrigger = true;
            _body = gameObject.AddComponent<Rigidbody>();
            _body.isKinematic = true;
            _body.mass = MASS;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (Broken)
                return;
            Rigidbody hitter = other.attachedRigidbody;
            if (hitter == null || hitter.GetComponentInParent<TankInstaller>() == null)
                return;
            Fall(hitter);
        }

        private void Fall(Rigidbody tank)
        {
            Broken = true;
            Vector3 way = tank.linearVelocity;
            way.y = 0f;
            if (way.sqrMagnitude < 0.25f)
                way = transform.position - tank.position;
            way.y = 0f;
            way = way.sqrMagnitude > 1e-4f ? way.normalized : Vector3.forward;

            // A real body now: it falls, and lies on the ground.
            _collider.isTrigger = false;
            _collider.center = new Vector3(0f, _collider.center.y, 0f);
            _body.isKinematic = false;
            _body.linearDamping = 0.3f;
            _body.angularDamping = 1.5f;
            Vector3 top = transform.TransformPoint(new Vector3(0f, _collider.size.y, 0f));
            _body.AddForceAtPosition(way * (PUSH * MASS), top, ForceMode.Impulse);
            _body.AddTorque(Random.insideUnitSphere * (SPIN * MASS), ForceMode.Impulse);
            // Past the tank's hull: it does not keep catching on it as it falls.
            foreach (Collider c in tank.GetComponentsInChildren<Collider>())
                Physics.IgnoreCollision(_collider, c);

            Vector3 head = transform.TransformPoint(_head);
            CombatVfxUseCase.Emit(CombatVfxUseCase.Find(ref _sparks), head, Vector3.down, way + Vector3.up * 0.3f, 24, 0.8f);
            if (_light != null)
                _light.enabled = false;
            if (_glass != null)
                _glass.SetColor("_EmissionColor", Color.black);
        }
    }
}
