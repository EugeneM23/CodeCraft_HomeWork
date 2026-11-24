using System;

namespace AIKit.Crowd
{
    /// <summary>
    /// What a crowd's body knows and can do, by name: its facts (fact number = index) and its intents (intent number =
    /// index). The body's job and the Crowd Rules graph meet here; the compiler turns names into numbers.
    /// </summary>
    public sealed class CrowdVocabulary
    {
        public readonly string[] Facts;
        public readonly string[] Intents;

        public CrowdVocabulary(string[] facts, string[] intents)
        {
            Facts = facts ?? throw new ArgumentNullException(nameof(facts));
            Intents = intents ?? throw new ArgumentNullException(nameof(intents));
        }

        public int FactOf(string name) => Array.IndexOf(Facts, name);

        public int IntentOf(string name) => Array.IndexOf(Intents, name);
    }
}
