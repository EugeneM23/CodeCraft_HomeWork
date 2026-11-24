using System.Collections.Generic;
using Game.Voxels;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Zombies in the houses (the user): every room of every voxel building holds a stock of them (just a count, no
    /// zombie exists before), and a shell or a ram that opens a hole through an outer wall into a room with zombies left
    /// sets them pouring out through it: a stream of horde crawlers at the foot of the wall under the hole, a steady
    /// <see cref="RATE"/> a second, until the room is empty; holes into one room share its stock. Breaches come from the
    /// carves themselves (VoxelSignals.Carved): no house is scanned. The sandbox's (SandboxHordeBehaviour ticks it).
    /// </summary>
    /// <remarks>
    /// The horde walks a height grid: it has no inside of a house. A stream is born just outside the wall under the hole,
    /// on the ground, and walks out from there: from the ground floor that reads as pouring out of it; from upper floors
    /// the zombies appear at the foot of the wall.
    /// </remarks>
    public sealed class HouseZombies
    {
        /// <summary>The debug panel's «Зомби в домах».</summary>
        // On (the user, 2026-11-21: back on after a while off); the panel's toggle switches them off.
        private const bool ON_AT_START = true;

        public static bool Enabled { get; set; } = ON_AT_START;

        /// <summary>Zombies a room holds at the start.</summary>
        public static int PerRoom { get; set; } = 50;

        /// <summary>Zombies a second out of one hole.</summary>
        public const float RATE = 20f;

        /// <summary>A carve narrower than this (m) is no way out for a body.</summary>
        private const float MIN_HOLE = 0.8f;

        /// <summary>How far through a wall (m, from the room's inside face) a carve still opens it.</summary>
        private const float WALL_DEPTH = 1.1f;

        /// <summary>Holes nearer than this (m) to one of the room's are the same hole.</summary>
        private const float SAME_HOLE = 1.2f;

        /// <summary>
        /// A zombie is born in the opening this far (m) out from the room's inside face (in the wall's thickness, at the
        /// outer face), on its storey's floor, and spread this much along it.
        /// </summary>
        private const float OUTSIDE = 0.45f;

        /// <summary>Its jump out of the hole: out (m/s) and up (m/s); then it falls (HordeState.Dropping).</summary>
        private const float JUMP_OUT = 2.5f;
        private const float JUMP_UP = 2f;
        private const float SPREAD = 0.5f;
        private const float PAUSE_MIN = 1.2f;    // s from the hole opening to the first zombie out of it
        private const float PAUSE_MAX = 2f;

        /// <summary>
        /// Cockroaches out of one hole at most (the user: most of them leave through the windows and the roof,
        /// SandboxHouseRoaches; only a few come out of the shell's hole), and a second out of it.
        /// </summary>
        private const int ROACH_HOLE = 6;
        private const float ROACH_RATE = 6f;

        private sealed class Room
        {
            public Transform House;
            public Bounds Inside;
            public int Outer;
            public int Stock;
            public bool Roaches;    // cockroaches live in this house, not zombies (the user)
        }

        private sealed class Hole
        {
            public Room Room;
            public Vector3 Out;
            public Vector3 Along;
            public Vector3 Normal;
            public float Carry;
            public float Last;
            public float BreakAt;   // the next bite out of the wall round the hole
            public int Breaks;      // bites taken so far
            public float ScreamAt;
            public int Screams;
            public int Let;         // let out of it so far
        }

        // ---- They break the wall as they come out (the user): bites round the hole, wider and higher, debris out ----
        private const int BREAKS = 16;           // bites per hole at most (the user: they break out harder)
        private const float BREAK_GAP_MIN = 0.2f;
        private const float BREAK_GAP_MAX = 0.45f;
        private const float BREAK_RADIUS_MIN = 0.7f;
        private const float BREAK_RADIUS_MAX = 1.1f;
        private const float BREAK_FORCE = 6.5f;
        private const int BREAK_DEBRIS = 80;
        private bool _breaking;                  // our own bites are not new holes

        private void BreakWall(Hole hole, float now)
        {
            hole.BreakAt = now + Random.Range(BREAK_GAP_MIN, BREAK_GAP_MAX);
            hole.Breaks++;
            // Round the opening, wider as more come through; from inside the room, so the chips fly out.
            float spread = 0.6f + hole.Breaks * 0.18f;
            Vector3 wall = hole.Out - hole.Normal * OUTSIDE;
            Vector3 at = wall + hole.Along * Random.Range(-spread, spread) + Vector3.up * Random.Range(0.2f, 2.3f)
                - hole.Normal * 0.25f;
            _breaking = true;
            VoxelDamage.Blast(at, Random.Range(BREAK_RADIUS_MIN, BREAK_RADIUS_MAX), BREAK_FORCE, null, false, BREAK_DEBRIS);
            _breaking = false;
        }

        // ---- They scream as they burst out (the user; the project's zombie attack cries, Resources/Sounds/ZombieScream):
        // one as the first comes through, a few more while they pour out ----
        private const string SCREAMS = "Sounds/ZombieScream";
        private const int SCREAMS_PER_HOLE = 4;
        private const float SCREAM_GAP_MIN = 0.7f;
        private const float SCREAM_GAP_MAX = 1.8f;
        private const float SCREAM_VOLUME = 1.3f;
        private AudioClip[] _screams;
        private AudioSource[] _voices;
        private GameObject _screamRoot;
        private int _voice;

        // Once, with the horde (the constructor): not on the first scream inside the horde's tick.
        private void LoadScreams()
        {
            _screams = Resources.LoadAll<AudioClip>(SCREAMS);
            _screamRoot = new GameObject("[HouseZombieScreams]");
            UnityEngine.Audio.AudioMixerGroup group = null;
            foreach (UnityEngine.Audio.AudioMixerGroup g in Resources.FindObjectsOfTypeAll<UnityEngine.Audio.AudioMixerGroup>())
                if (g != null && g.name == "Effects")
                    group = g;
            _voices = new AudioSource[3];
            for (int i = 0; i < _voices.Length; i++)
            {
                var child = new GameObject("Voice");
                child.transform.SetParent(_screamRoot.transform, false);
                AudioSource s = child.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0.6f;
                s.rolloffMode = AudioRolloffMode.Linear;
                s.minDistance = 8f;
                s.maxDistance = 50f;
                s.dopplerLevel = 0f;
                s.outputAudioMixerGroup = group;
                _voices[i] = s;
            }
        }

        private void Scream(Hole hole, float now)
        {
            hole.ScreamAt = now + Random.Range(SCREAM_GAP_MIN, SCREAM_GAP_MAX);
            hole.Screams++;
            if (_screams == null || _screams.Length == 0 || _voices == null)
                return;
            AudioSource voice = _voices[_voice++ % _voices.Length];
            if (voice == null)
                return;
            voice.transform.position = hole.Out + Vector3.up;
            voice.pitch = Random.Range(0.85f, 1.15f);
            voice.PlayOneShot(_screams[Random.Range(0, _screams.Length)], SCREAM_VOLUME);
        }

        private readonly HordeBehaviour _horde;
        private HordeBehaviour _roaches;
        private const float ROACH_HOUSES = 0.35f;  // share of the houses that hold cockroaches
        private const int ROACH_STOCK = 2;         // a roach room holds twice as many

        /// <summary>The houses full of cockroaches (SandboxHouseRoaches runs a few about inside them).</summary>
        public readonly List<VoxelStructure> RoachHouses = new();

        /// <summary>The house still has some left in it.</summary>
        public bool HasStock(Transform house)
        {
            foreach (Room room in _rooms)
                if (room.House == house && room.Stock > 0)
                    return true;
            return false;
        }

        /// <summary>
        /// Up to <paramref name="want"/> cockroaches out of the house's stock (SandboxHouseRoaches: hit, they pour out of
        /// every window and crack). How many there were.
        /// </summary>
        public int TakeRoaches(Transform house, int want)
        {
            int taken = 0;
            foreach (Room room in _rooms)
            {
                if (room.House != house || !room.Roaches || room.Stock <= 0)
                    continue;
                int n = Mathf.Min(room.Stock, want - taken);
                room.Stock -= n;
                taken += n;
                if (taken >= want)
                    break;
            }
            if (taken > 0)
                Count();
            return taken;
        }
        private readonly List<Room> _rooms = new(64);
        private readonly List<Hole> _holes = new(32);
        private readonly List<VoxelStructure.Room> _scratch = new(8);
        private readonly System.Action<Vector3, float, int> _onCarved;
        private readonly System.Action<Vector3, Vector3, int> _onDetached;
        private bool _built;

        public HouseZombies(HordeBehaviour horde)
        {
            _horde = horde;
            _onCarved = OnCarved;
            _onDetached = OnDetached;
            VoxelSignals.Carved += _onCarved;
            VoxelSignals.Detached += _onDetached;
            LoadScreams();
        }

        public void Dispose()
        {
            VoxelSignals.Carved -= _onCarved;
            VoxelSignals.Detached -= _onDetached;
            if (_screamRoot != null)
            {
                if (Application.isPlaying)
                    Object.Destroy(_screamRoot);
                else
                    Object.DestroyImmediate(_screamRoot);
            }
            _screamRoot = null;
        }

        /// <summary>
        /// A piece broke off a body (a collapse, a split): if it was a piece of a house's outer wall, the gap it leaves is a
        /// hole into its room, at its height, when it is big enough for a body (wide and high).
        /// </summary>
        private void OnDetached(Vector3 middle, Vector3 half, int voxels)
        {
            float wide = Mathf.Max(half.x, half.z);
            if (wide * 2f < MIN_HOLE || half.y * 2f < MIN_HOLE)
                return;
            OnCarved(middle, wide, voxels);
        }

        /// <summary>Rooms with zombies left, and zombies left in all of them.</summary>
        public int RoomsLeft { get; private set; }
        public int ZombiesLeft { get; private set; }

        /// <summary>Holes pouring now.</summary>
        public int Streams { get; private set; }

        /// <summary>The houses' rooms and their stocks, once: the buildings stand by then.</summary>
        private void Build()
        {
            _built = true;
            _roaches ??= SandboxRoaches.Active?.Horde;
            foreach (VoxelStructure house in Object.FindObjectsByType<VoxelStructure>(FindObjectsSortMode.None))
            {
                house.GetRooms(_scratch);
                // Some houses are full of cockroaches instead (the user): more of them, they pour out as the zombies do.
                bool roaches = _roaches != null && _scratch.Count > 0 && Random.value < ROACH_HOUSES;
                if (roaches)
                    RoachHouses.Add(house);
                foreach (VoxelStructure.Room r in _scratch)
                    _rooms.Add(new Room
                    {
                        House = house.transform, Inside = r.Inside, Outer = r.Outer, Roaches = roaches,
                        Stock = roaches ? PerRoom * ROACH_STOCK : PerRoom
                    });
            }

            Count();
        }

        private void OnCarved(Vector3 point, float radius, int voxels)
        {
            if (_breaking || !Enabled || radius * 2f < MIN_HOLE || voxels <= 0)
                return;
            if (!_built)
                Build();

            for (int i = 0; i < _rooms.Count; i++)
            {
                Room room = _rooms[i];
                if (room.House == null)
                    continue;
                if (room.Stock <= 0 && !HordeCrowdRules.Enabled)
                    continue;
                Vector3 local = room.House.InverseTransformPoint(point);
                // The wall is read only for a stocked room, as before (a costly test for an empty one).
                Vector3 normal = default, onWall = default;
                bool through = room.Stock > 0 && TryWall(room, local, radius, out normal, out onWall);
                if (!through && !HordeCrowdRules.Enabled)
                    continue;

                // Born in the opening on its storey's floor: it steps out of the hole and drops.
                onWall.y = room.Inside.min.y;
                Vector3 outWorld = through ? room.House.TransformPoint(onWall + normal * OUTSIDE) : Vector3.zero;
                bool known = false;
                for (int h = 0; through && h < _holes.Count; h++)
                    if (_holes[h].Room == room && (_holes[h].Out - outWorld).sqrMagnitude < SAME_HOLE * SAME_HOLE)
                        known = true;
                // AI Kit: whether a stream opens is the house's group rules' (HordeHouseRules.Stream); off — the old checks.
                bool open = HordeCrowdRules.Enabled
                    ? HordeHouseRules.Stream(room.Stock, through, known) == HordeHouseRules.OPEN_STREAM
                    : !known;
                if (open)
                    _holes.Add(new Hole
                    {
                        Room = room,
                        Out = outWorld,
                        Along = room.House.TransformDirection(Vector3.Cross(Vector3.up, normal)).normalized,
                        Normal = room.House.TransformDirection(normal).normalized,
                        // A beat between the hit and the first one out (the user): the stream starts a moment later.
                        Last = Time.time + Random.Range(PAUSE_MIN, PAUSE_MAX)
                    });
            }
        }

        /// <summary>
        /// The carve (a sphere at <paramref name="local"/>, house space) went through one of the room's outer walls:
        /// within the wall's depth outside its inside face, over the face, reaching its inside. Its outward normal and the
        /// point on the inside face.
        /// </summary>
        private static bool TryWall(Room room, Vector3 local, float radius, out Vector3 normal, out Vector3 onWall)
        {
            normal = Vector3.zero;
            onWall = Vector3.zero;
            Bounds b = room.Inside;
            Vector3 min = b.min, max = b.max;
            // Over the room's height and its wall's run (the carve's reach counts).
            if (local.y + radius < min.y || local.y - radius > max.y)
                return false;

            float best = float.MaxValue;
            for (int face = 0; face < 4; face++)
            {
                if ((room.Outer & (1 << face)) == 0)
                    continue;
                bool alongX = face >= 2; // -Z / +Z faces run along X
                float plane = face switch { 0 => min.x, 1 => max.x, 2 => min.z, _ => max.z };
                float sign = face % 2 == 0 ? -1f : 1f;
                float across = alongX ? local.z : local.x;
                float run = alongX ? local.x : local.z;
                float runMin = alongX ? min.x : min.z, runMax = alongX ? max.x : max.z;
                // Outside the inside face by up to the wall's depth, and the sphere reaches in past it.
                float outward = (across - plane) * sign;
                if (outward < -radius || outward > WALL_DEPTH || outward - radius > 0f)
                    continue;
                if (run < runMin - radius * 0.5f || run > runMax + radius * 0.5f)
                    continue;
                if (Mathf.Abs(outward) >= best)
                    continue;
                best = Mathf.Abs(outward);
                normal = alongX ? new Vector3(0f, 0f, sign) : new Vector3(sign, 0f, 0f);
                float y = Mathf.Clamp(local.y, min.y, max.y);
                float r = Mathf.Clamp(run, runMin, runMax);
                onWall = alongX ? new Vector3(r, y, plane) : new Vector3(plane, y, r);
            }

            return best < float.MaxValue;
        }

        /// <summary>The streams: <see cref="RATE"/> a second out of every hole into a room with zombies left.</summary>
        public void Tick(float deltaTime)
        {
            if (!_built)
                Build();
            if (!Enabled || SpawnSwitch.Off)
                return; // off: the holes wait, the stock is kept
            int streams = 0;
            for (int h = _holes.Count - 1; h >= 0; h--)
            {
                Hole hole = _holes[h];
                if (hole.Room.Stock <= 0)
                {
                    _holes.RemoveAt(h);
                    continue;
                }

                streams++;
                // On the game's clock, not the frame's: the same stream at any frame rate.
                float now = Time.time;
                if (now < hole.Last)
                    continue; // still the pause after the hit
                if (hole.Breaks < BREAKS && now >= hole.BreakAt)
                    BreakWall(hole, now);
                if (!hole.Room.Roaches && hole.Screams < SCREAMS_PER_HOLE && now >= hole.ScreamAt)
                    Scream(hole, now);
                bool roaches = hole.Room.Roaches && _roaches != null;
                if (roaches && hole.Let >= ROACH_HOLE)
                {
                    // A few came out of it; the rest leave by the windows and the roof (SandboxHouseRoaches).
                    _holes.RemoveAt(h);
                    continue;
                }
                hole.Carry += (roaches ? ROACH_RATE : RATE) * Mathf.Max(0f, now - hole.Last);
                hole.Last = now;
                while (hole.Carry >= 1f && hole.Room.Stock > 0 && !(roaches && hole.Let >= ROACH_HOLE))
                {
                    Vector3 at = hole.Out + hole.Along * Random.Range(-SPREAD, SPREAD);
                    Vector3 jump = hole.Normal * (JUMP_OUT * Random.Range(0.8f, 1.2f)) + Vector3.up * (JUMP_UP * Random.Range(0.8f, 1.2f));
                    HordeBehaviour into = hole.Room.Roaches && _roaches != null ? _roaches : _horde;
                    if (!into.SpawnDropping(at, jump))
                        break; // the horde is full or its queue is: next tick
                    hole.Carry -= 1f;
                    hole.Room.Stock--;
                    hole.Let++;
                }

                hole.Carry = Mathf.Min(hole.Carry, 2f);
            }

            Streams = streams;
            if (streams > 0)
                Count();
        }

        private void Count()
        {
            int rooms = 0, zombies = 0;
            for (int i = 0; i < _rooms.Count; i++)
            {
                if (_rooms[i].Stock <= 0)
                    continue;
                rooms++;
                zombies += _rooms[i].Stock;
            }

            RoomsLeft = rooms;
            ZombiesLeft = zombies;
        }
    }
}
