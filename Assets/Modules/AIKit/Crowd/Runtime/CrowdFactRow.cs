namespace AIKit.Crowd
{
    /// <summary>A plain row of up to eight facts by number (a group's or a member's), for bodies with no struct of their own.</summary>
    public struct CrowdFactRow : ICrowdFacts
    {
        public float F0, F1, F2, F3, F4, F5, F6, F7;

        public float Get(int fact) => fact switch
        {
            0 => F0, 1 => F1, 2 => F2, 3 => F3, 4 => F4, 5 => F5, 6 => F6, 7 => F7,
            _ => 0f
        };

        public void Set(int fact, float value)
        {
            switch (fact)
            {
                case 0: F0 = value; break;
                case 1: F1 = value; break;
                case 2: F2 = value; break;
                case 3: F3 = value; break;
                case 4: F4 = value; break;
                case 5: F5 = value; break;
                case 6: F6 = value; break;
                case 7: F7 = value; break;
            }
        }

        public void Set(int fact, bool value) => Set(fact, value ? 1f : 0f);
    }
}
