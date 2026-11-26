using System.Collections.Generic;
using Game.Voxels;
using UnityEngine;

namespace Game
{
    /// <summary>What a flock of sandbox crows (SandboxCrows) is doing.</summary>
    public enum CrowFlockState { Sitting, Wheeling, Moving, Landing }

    /// <summary>What one sandbox crow (SandboxCrows) is doing.</summary>
    public enum CrowState { Perched, Flying, Landing, Solo }

    /// <summary>One crow of a sandbox flock: its cube body and its state.</summary>
    public sealed class Crow
    {
        public Transform Body;
        public Transform Head;
        public Transform WingL;
        public Transform WingR;
        public CrowState State;
        public Vector3 Velocity;
        public Vector3 Perch;
        public float Flap;
        public float Phase;     // its place round the wheel
        public float Radius;
        public float Lift;
        public float Look;
        public float NextAct;      // when a sitting crow does something of its own
        public bool Away;          // sitting off its flock's roof (another roof, the ground)
        public Vector3 SoloMiddle; // the point it wheels round alone
        public float SoloUntil;
        public float LiftAt = float.MaxValue; // when it goes up after its flock
    }

    /// <summary>A flock of sandbox crows with its house.</summary>
    public sealed class CrowFlock
    {
        public readonly List<Crow> Crows = new();
        public VoxelBody Home;
        public CrowFlockState State;
        public float Until;
        public Vector3 Middle;      // the wheel's middle
        public Vector3 MoveFrom;
        public float MoveStart;
        public float MoveTime;
        public float Spin = 1f;     // which way it wheels
        public float SettledUntil;  // no leader takes it off elsewhere before this
        public float CawAt;         // the next caw from one of them
        public AudioSource Voice;
        public float VoiceStop;     // the racket fades out from here
    }

    /// <summary>Everything the sandbox's crows share: the flocks, the houses and tanks they watch, their voices.</summary>
    public sealed class CrowsContext
    {
        public readonly List<CrowFlock> Flocks = new();
        public readonly List<VoxelBody> Houses = new();
        public readonly List<Transform> Tanks = new();
        public readonly List<AudioClip> Caws = new();
        public AudioClip FlockClip;
        public float HousesAt;
        public float TanksAt;
        public float VoiceQuietUntil;

        /// <summary>The tanks enabled in the scene (the GameContext's, TankRegistryUseCase), set by SandboxCrows each step.</summary>
        public IReadOnlyList<Atomic.Entities.IEntity> LiveTanks;

        /// <summary>The player is under attack (SandboxAlarm): the crows keep quiet. Set by SandboxCrows each step.</summary>
        public bool Alarm;
    }
}
