namespace Game.AIKit.Adapters
{
    /// <summary>
    /// A cockroach house's outside as a band round it: u along the four walls (it wraps round the corners), v up.
    /// Where on it a point is, its walls' normals and the way along them: <see cref="RoachHouseUseCase"/>.
    /// </summary>
    public sealed class RoachHouseSurface
    {
        public float XMin, XMax, ZMin, ZMax, Ground, Top;
        public float Lx => XMax - XMin;
        public float Lz => ZMax - ZMin;
        public float Length => 2f * (Lx + Lz);
    }
}
