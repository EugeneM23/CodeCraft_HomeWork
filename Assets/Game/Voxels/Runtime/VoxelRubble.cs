using System.Collections.Generic;
using Unity.Collections;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Game.Voxels
{
    /// <summary>
    /// Bodies for a building's rubble, made before they are needed: a piece knocked off a house (VoxelBody.Detach)
    /// takes a free one with as many chunks (VoxelBody.RubbleFactory) instead of making a GameObject, chunk objects,
    /// meshes and box colliders in the frame of the hit — the bulk of a ram's worst frame (AddComponent, 45 KB).
    /// </summary>
    /// <remarks>
    /// <para>Made when the level's first standing building gets its strength (<see cref="PrepareFor"/>), then
    /// <see cref="PRIME_PER_FRAME"/> a frame (<see cref="Prime"/>, from the voxel world's late update): each is filled
    /// once with a grid of dots, one box collider a dot, so the world builds its chunks and boxes; then it is put away
    /// (VoxelBody.Recycle) switched off.</para>
    /// <para>Rubble stays where it falls, so the bodies taken do not come back: the pool is topped up again one body
    /// every <see cref="TOP_UP_FRAMES"/> frames, a small cost spread over the fight instead of a big one in one frame.</para>
    /// <para>The bodies are objects of the level's scene: they go with it.</para>
    /// </remarks>
    public static class VoxelRubble
    {
        public const string POOLED_NAME = "Rubble (pooled)";

        /// <summary>What VoxelBody.Detach names a piece it makes itself: the same for one it takes from here.</summary>
        private const string PIECE_NAME = "VoxelPiece";

        /// <summary>
        /// Free bodies kept, by chunk count (index 1 = one chunk). Measured in the sandbox (a ram and a crush): of 18
        /// pieces 12 had one chunk, 3 two, 1 three, 2 five.
        /// </summary>
        private static readonly int[] Target = { 0, 16, 4, 2, 2, 2 };

        /// <summary>Box colliders a chunk is filled with: a piece's chunk had 4 (median) to 24 (p90).</summary>
        private const int BOXES = 12;

        /// <summary>Chunk edge (voxels) the bodies are filled with: only the chunk count matters to a piece.</summary>
        private const int CHUNK_EDGE = 32;

        /// <summary>Bodies filled a frame while the level loads.</summary>
        private const int PRIME_PER_FRAME = 2;

        /// <summary>Frames between two bodies made in the fight, once the first fill is done.</summary>
        private const int TOP_UP_FRAMES = 30;

        /// <summary>Where a body is filled: out of the way of anything.</summary>
        private static readonly Vector3 PrimePlace = new(0f, -1100f, 0f);

        private static readonly ProfilerMarker PrimeMarker = new("Rubble.Prime");

        private static readonly List<VoxelBody>[] Free = MakeLists();
        private static readonly List<VoxelBody> Filling = new();
        private static int s_scene;
        private static bool s_prepared; // a scene handle may be any int, negative too
        private static Scene s_sceneRef;
        private static bool s_loaded;
        private static int s_nextTopUp;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            foreach (List<VoxelBody> list in Free)
                list.Clear();
            Filling.Clear();
            s_scene = 0;
            s_prepared = false;
            s_sceneRef = default;
            s_loaded = false;
            s_nextTopUp = 0;
            VoxelBody.RubbleFactory = null;
        }

        private static List<VoxelBody>[] MakeLists()
        {
            var lists = new List<VoxelBody>[Target.Length];
            for (int i = 0; i < lists.Length; i++)
                lists[i] = new List<VoxelBody>(Target[i]);
            return lists;
        }

        /// <summary>Whether this scene's bodies are made (or on their way).</summary>
        public static bool IsPreparedFor(Scene scene) => scene.IsValid() && s_prepared && s_scene == scene.handle;

        /// <summary>Free bodies of this many chunks now.</summary>
        public static int FreeCount(int chunks) => chunks > 0 && chunks < Free.Length ? Free[chunks].Count : 0;

        /// <summary>Free bodies the pool keeps, of every chunk count.</summary>
        public static int TargetCount
        {
            get
            {
                int sum = 0;
                foreach (int n in Target)
                    sum += n;
                return sum;
            }
        }

        /// <summary>The pool's state in a line (tests, the debug panel).</summary>
        public static string Describe() =>
            $"prepared {s_prepared}, scene {s_sceneRef.name} (loaded {s_sceneRef.isLoaded}), filled {s_loaded}, filling {Filling.Count}, next top-up {s_nextTopUp}";

        /// <summary>Bodies filled and not yet built and put away.</summary>
        public static int FillingCount => Filling.Count;

        /// <summary>Whether the first fill is done (every count at its target once).</summary>
        public static bool Loaded => s_loaded;

        /// <summary>
        /// Makes ready for a level: the bodies are made over the next frames. Another scene's are let go first.
        /// Pieces of buildings come from here from now on (VoxelBody.RubbleFactory).
        /// </summary>
        public static void PrepareFor(Scene scene)
        {
            if (!scene.IsValid() || (s_prepared && s_scene == scene.handle))
                return;
            Clear();
            s_scene = scene.handle;
            s_prepared = true;
            s_sceneRef = scene;
            VoxelBody.RubbleFactory = Take;
        }

        /// <summary>Every body let go (destroyed if it still exists) and the pool forgotten: a level that goes, or tests.</summary>
        public static void Clear()
        {
            foreach (List<VoxelBody> list in Free)
            {
                DestroyAll(list);
                list.Clear();
            }

            DestroyAll(Filling);
            Filling.Clear();
            s_scene = 0;
            s_prepared = false;
            s_sceneRef = default;
            s_loaded = false;
            s_nextTopUp = 0;
            if (VoxelBody.RubbleFactory == (System.Func<int, VoxelBody>)Take)
                VoxelBody.RubbleFactory = null;
        }

        private static void DestroyAll(List<VoxelBody> bodies)
        {
            for (int i = 0; i < bodies.Count; i++)
                if (bodies[i] != null)
                    Object.Destroy(bodies[i].gameObject);
        }

        /// <summary>Chunks a grid of this size is cut into with this chunk edge (0: the default), as VoxelBody.Init does.</summary>
        public static int ChunksOf(int3 size, int chunkSize)
        {
            int edge = chunkSize > 0 ? chunkSize : VoxelBody.CHUNK;
            int3 count = (size + edge - 1) / edge;
            return count.x * count.y * count.z;
        }

        /// <summary>
        /// A free body of <paramref name="chunks"/> chunks (its chunks, meshes and boxes are reused), switched off and
        /// named as a piece; null if there is none (the caller makes a new one). The caller places and fills it.
        /// </summary>
        public static VoxelBody Take(int chunks)
        {
            if (chunks <= 0 || chunks >= Free.Length)
                return null;
            List<VoxelBody> list = Free[chunks];
            while (list.Count > 0)
            {
                VoxelBody body = list[list.Count - 1];
                list.RemoveAt(list.Count - 1);
                if (body == null)
                    continue; // gone with its scene
                body.gameObject.name = PIECE_NAME;
                return body;
            }

            return null;
        }

        /// <summary>
        /// One step: last frame's bodies (built by the world since) are put away, and while the pool is short more are
        /// made — <see cref="PRIME_PER_FRAME"/> a frame at the level's load, one every <see cref="TOP_UP_FRAMES"/> after.
        /// </summary>
        public static void Prime()
        {
            if (!s_prepared || (Filling.Count == 0 && s_loaded && Time.frameCount < s_nextTopUp))
                return;
            if (!s_sceneRef.isLoaded || VoxelWorld.Instance == null)
                return;

            using (PrimeMarker.Auto())
            {
                for (int i = Filling.Count - 1; i >= 0; i--)
                {
                    VoxelBody body = Filling[i];
                    if (body != null && body.HasDirtyChunks)
                        continue; // not built yet
                    Filling.RemoveAt(i);
                    Put(body);
                }

                // Loaded: a frame that only put a body away makes none.
                if (s_loaded && Time.frameCount < s_nextTopUp)
                    return;

                int make = s_loaded ? 1 : PRIME_PER_FRAME;
                for (int chunks = 1; chunks < Target.Length && make > 0; chunks++)
                {
                    int have = Free[chunks].Count + FillingOf(chunks);
                    for (; have < Target[chunks] && make > 0; have++, make--)
                        Fill(NewBody(), chunks);
                }

                if (make > 0 && Filling.Count == 0 && !s_loaded)
                {
                    s_loaded = true; // nothing was short
                    WakeAll();
                }

                if (s_loaded)
                    s_nextTopUp = Time.frameCount + TOP_UP_FRAMES;
            }
        }

        /// <summary>
        /// Every free body switched on and off again at once, as VoxelCorpses does: their components wake (Awake) now,
        /// and the voxel tick lists grow to hold them all, not at a hit.
        /// </summary>
        private static void WakeAll()
        {
            foreach (List<VoxelBody> list in Free)
                for (int i = 0; i < list.Count; i++)
                    if (list[i] != null)
                        list[i].gameObject.SetActive(true);
            foreach (List<VoxelBody> list in Free)
                for (int i = 0; i < list.Count; i++)
                    if (list[i] != null)
                        list[i].gameObject.SetActive(false);
        }

        private static int FillingOf(int chunks)
        {
            int n = 0;
            for (int i = 0; i < Filling.Count; i++)
                if (Filling[i] != null && ChunksOf(Filling[i].Size, CHUNK_EDGE) == chunks)
                    n++;
            return n;
        }

        /// <summary>A body filled with a row of <paramref name="chunks"/> chunks of dots: the world builds it this frame.</summary>
        private static void Fill(VoxelBody body, int chunks)
        {
            // Dots 4 voxels apart, two voxels each: one whole collision cell of 2³, one box, a dot.
            int side = 4 * (int)math.ceil(math.pow(BOXES, 1f / 3f) - 1e-4f);
            var size = new int3((chunks - 1) * CHUNK_EDGE + math.min(side, CHUNK_EDGE), side, side);

            NativeArray<byte> voxels = body.TakeVoxels(size.x * size.y * size.z);
            NativeArray<Color32> palette = body.TakePalette(256);
            palette[1] = new Color32(90, 90, 90, 255);
            for (int c = 0; c < chunks; c++)
            {
                int dots = 0;
                for (int z = 0; z < side && dots < BOXES; z += 4)
                for (int y = 0; y < side && dots < BOXES; y += 4)
                for (int x = 0; x < side && dots < BOXES; x += 4)
                {
                    int3 at = new int3(c * CHUNK_EDGE + x, y, z);
                    if (at.x + 1 >= size.x)
                        continue;
                    voxels[VoxelMath.Index(at, size)] = 1;
                    voxels[VoxelMath.Index(at + new int3(1, 0, 0), size)] = 1;
                    dots++;
                }
            }

            body.transform.SetPositionAndRotation(PrimePlace, Quaternion.identity);
            VoxelBodySettings settings = VoxelBodySettings.Default(0.05f);
            settings.Layer = VoxelWorld.PieceLayer;
            settings.Colliders = true;
            settings.ColliderCell = 2;
            settings.ChunkSize = CHUNK_EDGE;
            settings.Anchor = VoxelAnchor.Largest;
            body.Init(size, voxels, palette, settings);
            // Its Rigidbody and what a loose piece carries now, not at a hit.
            body.Launch(Vector3.zero, Vector3.zero);
            Filling.Add(body);
        }

        private static void Put(VoxelBody body)
        {
            if (body == null)
                return;
            int chunks = ChunksOf(body.Size, CHUNK_EDGE);
            body.Recycle();
            GameObject go = body.gameObject;
            if (go.activeSelf)
                go.SetActive(false);
            go.name = POOLED_NAME;
            if (chunks > 0 && chunks < Free.Length)
                Free[chunks].Add(body);
            else
                Object.Destroy(go);
        }

        /// <summary>A switched-off body in the pool's scene, on the piece layer (live, a body this far down is let go as fallen out).</summary>
        private static VoxelBody NewBody()
        {
            var go = new GameObject(POOLED_NAME) { layer = VoxelWorld.PieceLayer };
            go.SetActive(false);
            if (s_sceneRef.isLoaded && go.scene != s_sceneRef)
                SceneManager.MoveGameObjectToScene(go, s_sceneRef);
            VoxelBody body = go.AddComponent<VoxelBody>();
            go.AddComponent<VoxelImpactFracture>();
            return body;
        }
    }
}
