namespace AIKit.Crowd
{
    /// <summary>What one member of a crowd knows this step, by fact number (its body fills a struct of these in a job).</summary>
    public interface ICrowdFacts
    {
        float Get(int fact);
    }
}
