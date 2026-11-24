using System;
using UnityEngine;

namespace AIKit
{
    /// <summary>
    /// Distance: the target is seen and its distance lies in the band — farther than Farther Than and nearer than Nearer
    /// Than (0 — no such edge). With the chain it leads it is "close in" (Farther Than), "back off" (Nearer Than) or
    /// "keep the range" (both). A further requirement (no clear shot) goes into its Condition pin.
    /// </summary>
    [Serializable]
    [AIKitNode("AI/Decisions/Movement/Distance", "Task", "aikit.reasoner.distance", Simple = true, Endless = true)]
    public sealed class DistanceReasoner : ReasonerTask
    {
        [Tooltip("Holds only while the target is farther than this, metres (0 — no near edge)")]
        [Min(0f)] public float FartherThan;

        [Tooltip("Holds only while the target is nearer than this, metres (0 — no far edge)")]
        [Min(0f)] public float NearerThan;

        public override bool Holds(in ReasonerQuery query, out string whyNot)
        {
            if (!Reasons.Sees(query.Facts, out whyNot))
                return false;

            float distance = query.Facts.Distance;
            if (FartherThan > 0f && distance <= FartherThan)
            {
                whyNot = query.Explains ? $"target {distance:0.0} m, needs farther than {FartherThan:0.#}" : "too near";
                return false;
            }
            if (NearerThan > 0f && distance >= NearerThan)
            {
                whyNot = query.Explains ? $"target {distance:0.0} m, needs nearer than {NearerThan:0.#}" : "too far";
                return false;
            }
            return true;
        }
    }
}
