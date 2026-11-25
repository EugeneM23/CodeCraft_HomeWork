using UnityEngine;

namespace Game
{
    /// <summary>
    /// Experiment: the tank shell as a glowing box, like a voxel slug. The box is an unlit HDR
    /// colour (brighter than 1, so Bloom picks it up); its trail takes the same colour. Every field
    /// applies live in the inspector, in Play too. The machine gun's bullet (Bullet_02) wears it too:
    /// a thin long yellow bar. Its size is in the box's parent's space (Bullet_02's root is scaled 0.61).
    /// </summary>
    [ExecuteAlways]
    public sealed class ShellGlowView : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] private Transform _box;
        [SerializeField] private Renderer _boxRenderer;
        [SerializeField] private TrailRenderer _trail;

        [Tooltip("Width, height and length (m) of the box.")]
        [SerializeField] private Vector3 _size = new(0.1f, 0.1f, 0.36f);
        [ColorUsage(false, false)]
        [SerializeField] private Color _glowColor = new(1f, 0.55f, 0.18f, 1f);
        [Tooltip("Brightness of the box: above 1 it blooms.")]
        [SerializeField] private float _glowIntensity = 8f;

        [Header("Trail")]
        [SerializeField] private bool _trailOn = true;
        [Tooltip("Seconds the trail stays behind the shell.")]
        [SerializeField] private float _trailTime = 0.12f;
        [Tooltip("Width (m) of the trail at the shell.")]
        [SerializeField] private float _trailWidth = 0.09f;

        private MaterialPropertyBlock _block;

        /// <summary>
        /// Every shell's and bullet's glow and thickness (width and height, not length), times its own: set by the day
        /// (SandboxDaylight), 1 at night. Read when a shell is fired (OnEnable): the ones in flight keep theirs.
        /// </summary>
        public static float Glow = 1f;
        public static float Thickness = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Glow = 1f;
            Thickness = 1f;
        }

        private void OnEnable()
        {
            Apply();

            // Rented again from the pool: the trail must not streak from where the last flight ended.
            if (_trail != null && Application.isPlaying)
                _trail.Clear();
        }

        private void OnValidate() => Apply();

        /// <summary>Glows in another colour from now on (the cannon's shell types: AmmoUseCase).</summary>
        public void SetColor(Color color)
        {
            _glowColor = color;
            Apply();
        }

        private void Apply()
        {
            // The day's boost only in play: the prefab in the editor keeps its own numbers.
            bool boosted = Application.isPlaying;
            float thick = boosted ? Thickness : 1f;
            float glow = boosted ? Glow : 1f;
            if (_box != null)
                _box.localScale = new Vector3(_size.x * thick, _size.y * thick, _size.z);

            if (_boxRenderer != null)
            {
                _block ??= new MaterialPropertyBlock();
                _boxRenderer.GetPropertyBlock(_block);
                _block.SetColor(BaseColorId, _glowColor * (_glowIntensity * glow));
                _boxRenderer.SetPropertyBlock(_block);
            }

            if (_trail != null)
            {
                _trail.enabled = _trailOn;
                _trail.time = _trailTime;
                _trail.widthMultiplier = _trailWidth / 0.12f; // The width curve starts at 0.12.
                Color head = _glowColor;
                Color tail = _glowColor * 0.6f;
                tail.a = 0f;
                _trail.startColor = head;
                _trail.endColor = tail;
            }
        }
    }
}
