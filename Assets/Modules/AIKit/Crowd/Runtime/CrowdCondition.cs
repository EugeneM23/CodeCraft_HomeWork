namespace AIKit.Crowd
{
    /// <summary>One condition of a crowd rule: fact number <see cref="Fact"/> compared with <see cref="Value"/>.</summary>
    public struct CrowdCondition
    {
        public byte Fact;
        public CrowdCompare Compare;
        public float Value;

        public CrowdCondition(byte fact, CrowdCompare compare, float value)
        {
            Fact = fact;
            Compare = compare;
            Value = value;
        }

        public readonly bool Test(float fact) => Compare switch
        {
            CrowdCompare.Equal => fact == Value,
            CrowdCompare.NotEqual => fact != Value,
            CrowdCompare.Less => fact < Value,
            CrowdCompare.LessOrEqual => fact <= Value,
            CrowdCompare.Greater => fact > Value,
            _ => fact >= Value
        };
    }
}
