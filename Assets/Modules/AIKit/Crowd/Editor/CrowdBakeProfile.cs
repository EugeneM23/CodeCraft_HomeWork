using System.Collections.Generic;
using UnityEngine;

namespace AIKit.Crowd.EditorTools
{
    /// <summary>
    /// What <see cref="CrowdVatBaker"/> bakes for a crowd: a model with a SkinnedMeshRenderer and an Animator, its clips
    /// (each its own rows of a vertex animation texture), the corpse pose, decimation, size, and where the mesh, the
    /// texture and the material go. A game derives from it to write its own config from the result (<see cref="OnBaked"/>).
    /// Baked from Window > AI Kit > Crowd Bake.
    /// </summary>
    [CreateAssetMenu(fileName = "CrowdBakeProfile", menuName = "AI Kit/Crowd Bake Profile")]
    public class CrowdBakeProfile : ScriptableObject
    {
        [Header("Source")]
        [Tooltip("Model or prefab with a SkinnedMeshRenderer and an Animator.")]
        public GameObject model;

        [Tooltip("Name of the skin to bake (a child of the model); empty: the first one.")]
        public string skinName;

        [Tooltip("Clips in VAT row order; the crowd mesh is the first frame of the first one.")]
        public List<CrowdBakeClip> clips = new();

        [Tooltip("The corpse mesh is this clip's last frame (a humanoid one is centred on the spot in XZ).")]
        public AnimationClip corpseClip;

        [Header("Bake")]
        public float frameRate = 30f;

        [Tooltip("The first generated Mesh LOD with at most this many triangles is baked.")]
        public int maxTriangles = 2000;

        [Tooltip("Mesh LODs generated on a copy of the skin (the model's import settings are not touched).")]
        public int maxLods = 8;

        [Tooltip("Height of the baked model, m (measured on the first frame of the height pose); 0: as authored.")]
        public float height;

        [Tooltip("Pose the height is measured in; empty: the first clip.")]
        public AnimationClip heightPoseClip;

        [Header("Output")]
        [Tooltip("Folder of the baked assets.")]
        public string outputFolder = "Assets/CrowdBake";

        [Tooltip("Writes SM_<name>, SM_<name>_Corpse, T_<name>_VAT and MT_<name> into the output folder.")]
        public string assetName = "Crowd";

        [Header("Material")]
        [Tooltip("Shader of a new material; an existing material keeps its own look, only its VAT is written.")]
        public Shader shader;

        [Tooltip("Shader property of the VAT texture.")]
        public string vatTextureProperty = "_VatTex";

        [Tooltip("Shader property of the frame count.")]
        public string vatFramesProperty = "_VatFrames";

        [Tooltip("Shader property of the position scale (set to 1); empty: none.")]
        public string vatScaleProperty = "_VatScale";

        [Tooltip("Albedo (_MainTex); empty: none.")]
        public Texture2D albedo;

        [Tooltip("_Color of a new material with an albedo.")]
        public Color albedoColor = Color.white;

        [Tooltip("Material of the source skin: its colour and emission map are copied; empty: none.")]
        public Material sourceMaterial;

        public string sourceColorProperty = "_Color";
        public string sourceEmissionProperty = "_EmissionMap";

        /// <summary>Bakes this profile; returns a short report.</summary>
        public virtual string Bake() => CrowdVatBaker.Bake(this).report;

        /// <summary>
        /// Called after the mesh, the corpse, the VAT and the material are written, before the assets are saved: a game
        /// writes its config here and may add to <see cref="CrowdBakeResult.report"/>.
        /// </summary>
        public virtual void OnBaked(CrowdBakeResult result)
        {
        }
    }
}
