using System;
using UnityEngine;

namespace AIKit.Crowd
{
    /// <summary>A condition of a Crowd Rule node: a fact of the crowd's vocabulary by name, compared with a value.</summary>
    [Serializable]
    public sealed class CrowdConditionDef
    {
        [Tooltip("A fact the crowd's body knows (its vocabulary)")]
        public string Fact = "";

        public CrowdCompare Compare = CrowdCompare.Equal;

        [Tooltip("1 / 0 for a yes-or-no fact")]
        public float Value = 1f;

        public CrowdConditionDef()
        {
        }

        public CrowdConditionDef(string fact, CrowdCompare compare, float value)
        {
            Fact = fact;
            Compare = compare;
            Value = value;
        }
    }
}
