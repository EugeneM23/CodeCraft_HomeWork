using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

// The spider's and the centipede's UseCases have internal steps (LegGaitUseCase.Walk, CentipedeBodyUseCase.TrackPoint):
// their EditMode tests call them directly.
[assembly: InternalsVisibleTo("Game.AIKit.Adapters.Tests")]

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The walking state of one spider (the entity's SpiderBody, <see cref="SpiderInstaller"/>): its body's frame and motion, what it sensed round it this
    /// frame, its agent's goal, the keys of the player driving it and the eased sway of its look. Handed to the
    /// spider's UseCases (<see cref="SpiderBodyUseCase"/>, <see cref="SpiderSurfaceUseCase"/>, <see cref="LegGaitUseCase"/>,
    /// <see cref="FootholdUseCase"/>, <see cref="SpiderSteerUseCase"/>), which hold no state of their own.
    /// </summary>
    public sealed class SpiderBodyState
    {
        /// <summary>The spider's root.</summary>
        public Transform root;

        /// <summary>The ray buffer every probe uses (shared by all spiders: they cast one after another).</summary>
        public RaycastHit[] hits;

        /// <summary>The body's capsule sweep buffer.</summary>
        public RaycastHit[] sweep;

        // ---- The body ----
        public Vector3 up = Vector3.up;
        public Vector3 forward = Vector3.forward;
        public Vector3 velocity;
        public Vector3 spin;          // rad/s about its axis: the body's turning
        public float pace = 1f;       // share of SpiderTuning.Speed (it slows down turning hard)
        public float turnRate;        // deg/s about its up, now
        public float tilting;         // deg/s its up turned last frame (onto a wall, over an edge)
        public Vector3 fall;
        public float gap;             // m between its middle and the surface under it (-1: none)
        public float groundY;         // the ground it started on

        // ---- What it sensed ----
        public float bridge;          // s it still holds level over a gap between two roofs
        public float lift;            // m it is held up over a low thing now, eased
        public Vector3 stepUp;        // the low thing's top
        public float stepUpFor;       // s it still keeps over that top
        public Vector3 sidePush;      // off a wall beside it
        public float sideFor;
        public Vector3 wallNormal, wallPoint;   // the wall ahead
        public float wallDistance = float.MaxValue;

        // ---- What its agent wants (AI Kit) ----
        public Vector3 goal;          // where it is going now (the agent's AgentGoal, read each frame)
        public readonly Atomic.Elements.ReactiveVariable<Vector3> agentUp = new(Vector3.up);   // its up for the agent (AgentUp)

        // ---- Driven by the player (SpiderPilot) ----
        public bool piloted;
        public Vector3 pilotMove;
        public bool pilotRun, pilotCrouch, pilotReverse;
        public float crouch;          // 0..1, eased
        public float edge = 1f;       // share of its pace left rolling over an edge now, eased (SpiderBodyUseCase.EdgePace)

        // ---- Standing about ----
        public bool halted;
        public float fidget;          // s to the next idle shift of a foot
        public float stillFor;        // s the body has stood still

        // ---- The look's sway ----
        public float bob, roll, pitch, sway;
    }

    /// <summary>
    /// What a foot's hold search (<see cref="FootholdUseCase.Target"/>) works with: the spots it found and how
    /// loosely it judges them. Owned by the spider, filled and read within one search.
    /// </summary>
    public sealed class SpiderFootholdSearch
    {
        public struct Found
        {
            public Vector3 Point, Normal;
            public float Score;
        }

        public readonly List<Found> found = new();
        public bool loose;              // Consider: the wide search's looser bounds
        public bool lastLoose;          // the last Target found its spot only by the wide search
        public bool wallPrefer;         // Consider: a front foot with a wall ahead prefers spots on that wall
        public Vector3 wallPreferNormal;
    }
}
