using UnityEngine;
using UnityEngine.UI;

namespace Game
{
    /// <summary>
    /// A bar built of little cubes, like the voxels of the world: it follows a source Image's fillAmount and colour
    /// (the views keep setting the Image, which itself is switched off), draws the filled cubes in that colour and
    /// the rest dark, each cube with a lit top-left edge, a shaded bottom-right edge and its own slight brightness.
    /// The mesh is rebuilt only when the number of filled cubes or the colour changes, never every frame; cubes
    /// lost at once break off into the optional UiCubeDebris and fall.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class UiCubeBar : MaskableGraphic
    {
        [SerializeField] private Image _source;
        [Tooltip("Cube size in canvas pixels (1080p).")]
        [SerializeField] private float _cube = 6f;
        [SerializeField] private Color _empty = new(0.13f, 0.13f, 0.12f, 1f);
        [SerializeField] private UiCubeDebris _debris;

        private int _filled = -1;
        private Color _fill;
        private int _cols;
        private int _rows;
        private Vector2 _origin;
        private float _size;

        public float CubeSize => _size;
        public int Rows => _rows;

        public void Setup(Image source, float cube, Color empty, UiCubeDebris debris)
        {
            _source = source;
            _cube = cube;
            _empty = empty;
            _debris = debris;
            raycastTarget = false;
        }

        /// <summary>Centre of a cube in this rect's local space.</summary>
        public Vector2 CubeCentre(int col, int row) =>
            _origin + new Vector2((col + 0.5f) * _size, (row + 0.5f) * _size);

        private void LateUpdate() // perf-ok: ticks during pause (UI cube bar follows its fill under the pause screen)
        {
            if (_source == null)
                return;
            float value = _source.fillAmount;
            int filled = value <= 0f ? 0 : Mathf.Clamp(Mathf.CeilToInt(value * _cols - 0.001f), 1, _cols);
            Color colour = _source.color;
            if (filled == _filled && colour == _fill)
                return;
            if (_debris != null && _filled > filled && _filled >= 0 && _cols > 0)
                _debris.Break(this, filled, _filled, colour);
            _filled = filled;
            _fill = colour;
            SetVerticesDirty();
        }

        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            Measure();
            SetVerticesDirty();
        }

        private void Measure()
        {
            Rect r = rectTransform.rect;
            _rows = Mathf.Max(1, Mathf.RoundToInt(r.height / Mathf.Max(2f, _cube)));
            _size = Mathf.Floor(r.height / _rows);
            if (_size < 2f)
                _size = 2f;
            _cols = Mathf.Max(1, Mathf.FloorToInt(r.width / _size));
            float usedW = _cols * _size;
            float usedH = _rows * _size;
            _origin = new Vector2(Mathf.Round(r.xMin + (r.width - usedW) * 0.5f), Mathf.Round(r.yMin + (r.height - usedH) * 0.5f));
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Measure();
            int filled = _filled < 0 ? _cols : _filled;
            Color fill = _filled < 0 && _source != null ? _source.color : _fill;
            for (int c = 0; c < _cols; c++)
            for (int r = 0; r < _rows; r++)
            {
                Color baseColour = (c < filled ? fill : _empty) * color;
                AddCube(vh, _origin.x + c * _size, _origin.y + r * _size, _size, baseColour, Shade(c, r));
            }
        }

        /// <summary>One cube: body, lit top and left edges, shaded bottom and right edges (one pixel each).</summary>
        public static void AddCube(VertexHelper vh, float x, float y, float s, Color c, float shade)
        {
            Color body = Scale(c, shade);
            Color lit = Scale(c, shade * 1.1f + 0.012f);
            Color dark = Scale(c, shade * 0.72f);
            float e = s >= 5f ? 1f : 0f;
            Quad(vh, x, y, s, s, body);
            if (e <= 0f)
                return;
            Quad(vh, x, y + s - e, s - e, e, lit);      // top
            Quad(vh, x, y + e, e, s - 2f * e, lit);     // left
            Quad(vh, x + s - e, y, e, s, dark);         // right
            Quad(vh, x, y, s - e, e, dark);             // bottom
        }

        private static Color Scale(Color c, float k) => new(c.r * k, c.g * k, c.b * k, c.a);

        public static float Shade(int c, int r)
        {
            uint h = (uint)(c * 73856093) ^ (uint)(r * 19349663);
            h ^= h >> 13;
            h *= 0x5bd1e995;
            h ^= h >> 15;
            return 0.86f + (h & 1023) / 1023f * 0.18f;
        }

        private static void Quad(VertexHelper vh, float x, float y, float w, float h, Color32 c)
        {
            int i = vh.currentVertCount;
            vh.AddVert(new Vector3(x, y), c, Vector4.zero);
            vh.AddVert(new Vector3(x, y + h), c, Vector4.zero);
            vh.AddVert(new Vector3(x + w, y + h), c, Vector4.zero);
            vh.AddVert(new Vector3(x + w, y), c, Vector4.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i + 2, i + 3, i);
        }
    }
}
