namespace AIKit.Crowd.EditorTools
{
    /// <summary>Where a baked clip landed in the vertex animation texture.</summary>
    public sealed class CrowdBakeRow
    {
        public string name;
        public int start;
        public int count;
        public float frameRate;
        public bool loop;

        /// <summary>Horizontal root speed at render scale 1, m/s; 0 when not measured.</summary>
        public float rootSpeed;
    }
}
