using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game
{
    /// <summary>
    /// Draws a track's tread links (<see cref="TankTrackRig.Treads"/>) as one instanced draw instead of a renderer
    /// each: four tanks' 512 link renderers cost ~0.4 ms of the main thread and ~700 batches (perf-150, 2026-11-23).
    /// The links' renderers are switched off; <see cref="TankTrackView"/> writes their poses into
    /// <see cref="Set.Local"/> (the loop's space, as the transforms had them) and a hidden host draws them from its
    /// LateUpdate every frame, under the pause too, with the links' own mesh, material,
    /// layer, shadows and property block (a wreck's darkening).
    /// </summary>
    // usecase-ok: a renderer (instanced draw of the tread links whose poses TankTrackView writes): no game rules, nothing decides what to draw
    public static class TankTreadDrawer
    {
        /// <summary>One track's links: their poses in the loop's space and how they are drawn.</summary>
        public sealed class Set
        {
            public readonly Matrix4x4[] Local;
            public readonly Vector3[] Scale;
            internal readonly Transform Space;
            internal readonly MeshRenderer Source;
            internal readonly Mesh Mesh;
            internal readonly Matrix4x4[] World;
            internal RenderParams Params;
            internal readonly float Reach;
            internal readonly Transform[] Treads;
            internal readonly MeshRenderer[] Renderers;

            /// <summary>Drawn instanced (the renderers off); false while <see cref="Enabled"/> is off.</summary>
            public bool Drawn { get; internal set; } = true;

            internal Set(Transform[] treads, MeshRenderer[] renderers, Mesh mesh)
            {
                MeshRenderer source = renderers[0];
                Treads = treads;
                Renderers = renderers;
                int n = treads.Length;
                Local = new Matrix4x4[n];
                Scale = new Vector3[n];
                World = new Matrix4x4[n];
                Space = treads[0].parent;
                Source = source;
                Mesh = mesh;
                float reach = 0f;
                for (int i = 0; i < n; i++)
                {
                    Transform t = treads[i];
                    Scale[i] = t.localScale;
                    Local[i] = Matrix4x4.TRS(t.localPosition, t.localRotation, t.localScale);
                    reach = Mathf.Max(reach, t.localPosition.magnitude);
                }

                Reach = reach + mesh.bounds.extents.magnitude * Mathf.Max(1f, Scale[0].x, Scale[0].y, Scale[0].z);
                Params = new RenderParams(source.sharedMaterial)
                {
                    layer = source.gameObject.layer,
                    renderingLayerMask = source.renderingLayerMask,
                    shadowCastingMode = source.shadowCastingMode,
                    receiveShadows = source.receiveShadows,
                    lightProbeUsage = source.lightProbeUsage,
                    reflectionProbeUsage = source.reflectionProbeUsage,
                    motionVectorMode = MotionVectorGenerationMode.Camera,
                    matProps = new MaterialPropertyBlock()
                };
            }
        }

        private static readonly List<Set> s_sets = new();

        /// <summary>A/B switch for the perf bench: off, the links are renderers again, as before.</summary>
        public static bool Enabled { get; set; } = true;

        /// <summary>
        /// Takes over the drawing of <paramref name="treads"/>: null (they stay renderers, as before) when they are
        /// not all one mesh and one material with instancing.
        /// </summary>
        public static Set Take(Transform[] treads)
        {
            if (treads == null || treads.Length == 0 || treads[0] == null || treads[0].parent == null)
                return null;
            if (!treads[0].TryGetComponent(out MeshRenderer first) || !treads[0].TryGetComponent(out MeshFilter firstFilter))
                return null;
            Mesh mesh = firstFilter.sharedMesh;
            Material material = first.sharedMaterial;
            if (mesh == null || material == null || !material.enableInstancing || !SystemInfo.supportsInstancing)
                return null;

            var renderers = new MeshRenderer[treads.Length];
            for (int i = 0; i < treads.Length; i++)
            {
                Transform t = treads[i];
                if (t == null || t.parent != treads[0].parent || !t.TryGetComponent(out MeshRenderer r)
                    || !t.TryGetComponent(out MeshFilter f) || f.sharedMesh != mesh || r.sharedMaterial != material)
                    return null;
                renderers[i] = r;
            }

            var set = new Set(treads, renderers, mesh);
            foreach (MeshRenderer r in renderers)
                r.enabled = false;
            s_sets.Add(set);
            Hook();
            return set;
        }

        private static void Hook()
        {
            if (s_host != null)
                return;
            // Draws submitted from Application.onBeforeRender never reach the cameras (tried 2026-11-23): a hidden
            // host draws them from its LateUpdate, as SandboxHouseRoaches does, every frame and under the pause too.
            var go = new GameObject("[TankTreads]") { hideFlags = HideFlags.HideAndDontSave };
            Object.DontDestroyOnLoad(go);
            s_host = go.AddComponent<Host>();
        }

        private static Host s_host;

        private sealed class Host : MonoBehaviour
        {
            private void LateUpdate() => Draw(); // perf-ok: draws only (one instanced draw per track), also under the pause
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_host = null;
            s_sets.Clear();
        }

        private static void Draw()
        {
            for (int s = s_sets.Count - 1; s >= 0; s--)
            {
                Set set = s_sets[s];
                // The tank is gone (destroyed, the scene unloaded): its links go with it.
                if (set.Space == null || set.Source == null)
                {
                    s_sets.RemoveAt(s);
                    continue;
                }

                if (set.Drawn != Enabled)
                    Switch(set, Enabled);
                if (!set.Drawn || !set.Space.gameObject.activeInHierarchy)
                    continue;

                Matrix4x4 toWorld = set.Space.localToWorldMatrix;
                Matrix4x4[] local = set.Local;
                Matrix4x4[] world = set.World;
                for (int i = 0; i < local.Length; i++)
                    world[i] = toWorld * local[i];

                // A wreck darkens its parts through property blocks (TankDestroyBehaviour): the links keep theirs.
                RenderParams rp = set.Params;
                if (set.Source.HasPropertyBlock())
                    set.Source.GetPropertyBlock(rp.matProps);
                Vector3 centre = set.Space.position;
                float reach = set.Reach * Mathf.Max(1f, set.Space.lossyScale.x);
                rp.worldBounds = new Bounds(centre, new Vector3(reach, reach, reach) * 2f);
                Graphics.RenderMeshInstanced(rp, set.Mesh, 0, world, world.Length);
            }
        }

        // The A/B switch: back to renderers (posed where the links are drawn now) or over to the instanced draw.
        private static void Switch(Set set, bool drawn)
        {
            set.Drawn = drawn;
            for (int i = 0; i < set.Renderers.Length; i++)
            {
                if (set.Renderers[i] == null)
                    continue;
                if (!drawn)
                {
                    Matrix4x4 m = set.Local[i];
                    set.Treads[i].SetLocalPositionAndRotation(m.GetPosition(), m.rotation);
                }
                set.Renderers[i].enabled = !drawn;
            }
        }
    }
}
