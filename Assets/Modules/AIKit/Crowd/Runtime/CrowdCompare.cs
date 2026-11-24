namespace AIKit.Crowd
{
    /// <summary>How a crowd rule's condition compares a fact with its value.</summary>
    public enum CrowdCompare : byte
    {
        Equal,
        NotEqual,
        Less,
        LessOrEqual,
        Greater,
        GreaterOrEqual
    }
}
