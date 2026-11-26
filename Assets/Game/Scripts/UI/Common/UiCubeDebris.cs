using UnityEngine;
using UnityEngine.UI;

namespace Game
{
    /// <summary>
    /// The cubes a UiCubeBar loses: they break off with a small kick, tumble down under gravity and fade, on
    /// unscaled time (pause and slow motion do not freeze them). A fixed pool, no allocation; the mesh is rebuilt
    /// only while cubes are falling (well under a second after a hit).
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class UiCubeDebris : MaskableGraphic
    {
        private const int CAPACITY = 96;
        private const float LIFE = 0.75f;
        private const float GRAVITY = -1100f;

        private readonly Vector2[] _position = new Vector2[CAPACITY];
        private readonly Vector2[] _velocity = new Vector2[CAPACITY];
        private readonly float[] _age = new float[CAPACITY];
        private readonly float[] _shade = new float[CAPACITY];
        private readonly Color[] _colour = new Color[CAPACITY];
        private int _alive;
        private float _size = 6f;

        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
        }

        /// <summary>Breaks the cubes of columns [from, to) off the bar.</summary>
        public void Break(UiCubeBar bar, int from, int to, Color colour)
        {
            _size = bar.CubeSize;
            for (int c = from; c < to; c++)
            for (int r = 0; r < bar.Rows; r++)
            {
                if (_alive >= CAPACITY)
                    return;
                int i = _alive++;
                // The bar and this debris share their rect, so the bar's local space is ours.
                _position[i] = bar.CubeCentre(c, r);
                _velocity[i] = new Vector2(Random.Range(-60f, 140f), Random.Range(40f, 260f));
                _age[i] = Random.Range(0f, 0.08f);
                _shade[i] = UiCubeBar.Shade(c, r);
                _colour[i] = colour;
            }
        }

        private void Update() // perf-ok: ticks during pause (UI cube debris, unscaled time)
        {
            if (_alive == 0)
                return;
            float dt = Time.unscaledDeltaTime;
            for (int i = _alive - 1; i >= 0; i--)
            {
                _age[i] += dt;
                if (_age[i] >= LIFE)
                {
                    int last = --_alive;
                    _position[i] = _position[last];
                    _velocity[i] = _velocity[last];
                    _age[i] = _age[last];
                    _shade[i] = _shade[last];
                    _colour[i] = _colour[last];
                    continue;
                }
                _velocity[i].y += GRAVITY * dt;
                _position[i] += _velocity[i] * dt;
            }
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            float s = _size;
            for (int i = 0; i < _alive; i++)
            {
                Color c = _colour[i] * color;
                c.a *= 1f - Mathf.Clamp01((_age[i] - LIFE * 0.4f) / (LIFE * 0.6f));
                // Snap to whole pixels so the falling cubes stay crisp.
                float x = Mathf.Round(_position[i].x - s * 0.5f);
                float y = Mathf.Round(_position[i].y - s * 0.5f);
                UiCubeBar.AddCube(vh, x, y, s, c, _shade[i]);
            }
        }
    }
}
