using Game.Voxels;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// A piece of the test town's street furniture (a fence run, a lamp, a wreck, a dead tree): a PolygonApocalypse
    /// prop redrawn in our voxels from a blueprint (TownPropCatalog), built on start into a breakable VoxelBody standing
    /// on the ground — what a shell or a tank cuts off falls. The object's position is the prop's footprint centre on
    /// the ground; a run goes along its local X. Turn it only by quarter turns, so its voxels stay on the world grid.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TownProp : MonoBehaviour
    {
        [SerializeField] private TownPropKind _kind;
        [SerializeField] private int _seed = 1;

        [Tooltip("Runs only (fences, sandbags, power lines): length along local X in metres; 0 takes the kind's own length.")]
        [SerializeField] private float _length;

        private VoxelBody _body;

        public TownPropKind Kind => _kind;

        /// <summary>The prop's body once built (null before).</summary>
        public VoxelBody Body => _body;

        /// <summary>A street or park lamp: SandboxAtmosphere lights its glass at night (LampHeads).</summary>
        public bool IsLamp => TownPropCatalog.LampHeads(_kind).Length > 0;

        public void Configure(TownPropKind kind, int seed, float length = 0f)
        {
            if (_body != null)
                return;
            _kind = kind;
            _seed = seed;
            _length = length;
        }

        private void Start() => Build();

        public void Build()
        {
            if (_body != null)
                return;

            TownPropBlueprint blueprint = TownPropCatalog.Make(_kind, (uint)math.max(1, _seed), _length);
            // A lamp that is dead or only sparks (TownLampLight.MoodOf: by its place) has dark glass.
            if (IsLamp && TownLampLight.MoodOf(transform.position, false) is TownLampLight.Mood.Dead or TownLampLight.Mood.Sparking)
                blueprint.DarkGlass = true;
            int3 size = blueprint.Size;

            // Small things go on the Flimsy layer: the tank's hull passes through them, TownPropCrusher breaks them.
            bool flimsy = TownPropCatalog.Flimsy(_kind) && FlimsyLayer >= 0;
            if (flimsy)
                gameObject.layer = FlimsyLayer;
            var go = new GameObject("Voxels") { layer = gameObject.layer };
            go.transform.SetParent(transform, false);

            VoxelBodySettings settings = VoxelBodySettings.Default(TownPropBlueprint.VOXEL_SIZE);
            settings.Origin = new float3(-size.x * 0.5f, 0f, -size.z * 0.5f) * TownPropBlueprint.VOXEL_SIZE;
            settings.Anchor = VoxelAnchor.Ground;
            settings.Colliders = true;
            settings.Layer = gameObject.layer;
            settings.Density = blueprint.Density;
            settings.ColliderCell = blueprint.ColliderCell;
            settings.Split = true;
            // Long runs and wrecks span more than one 16-voxel chunk either way; 32 keeps them to a few meshes.
            settings.ChunkSize = math.cmax(size) > 24 ? 32 : 0;

            _body = go.AddComponent<VoxelBody>();
            _body.Init(size, blueprint.ToVoxels(Allocator.Persistent), blueprint.ToPalette(Allocator.Persistent), settings);
            if (flimsy)
                TownPropCrusher.Add(this);
        }

        private static int s_flimsyLayer = -2;

        /// <summary>The Flimsy layer (ProjectSettings: it does not collide with the tank's layers), or -1 if the project has none.</summary>
        private static int FlimsyLayer => s_flimsyLayer != -2 ? s_flimsyLayer : s_flimsyLayer = LayerMask.NameToLayer("Flimsy");

        private void OnDestroy() => TownPropCrusher.Remove(this);

        private void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Vector3 extent = TownPropCatalog.Footprint(_kind, _length);
            Gizmos.DrawWireCube(new Vector3(0f, extent.y * 0.5f, 0f), extent);
        }
    }
}
