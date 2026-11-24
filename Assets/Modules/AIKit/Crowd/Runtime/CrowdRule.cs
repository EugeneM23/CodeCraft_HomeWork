namespace AIKit.Crowd
{
    /// <summary>
    /// One rule of a crowd's table (a decision of its Crowd Rules graph, in priority order): when all its conditions hold,
    /// the member's intent is <see cref="Intent"/>. Its conditions are <see cref="Count"/> entries of the condition list
    /// from <see cref="First"/>.
    /// </summary>
    public struct CrowdRule
    {
        public ushort First;
        public byte Count;
        public byte Intent;
    }
}
