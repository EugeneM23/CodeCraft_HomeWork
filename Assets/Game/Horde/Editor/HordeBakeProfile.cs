using AIKit.Crowd.EditorTools;
using UnityEditor;
using UnityEngine;

namespace Game.Horde.EditorTools
{
    /// <summary>
    /// A horde monster's bake (AI Kit's <see cref="CrowdBakeProfile"/>): the clips are named run, attack, idle and
    /// optionally crawl and fall, the rows the horde plays; after the bake it writes the <see cref="HordeArtConfig"/>
    /// at <see cref="configPath"/> and, if asked, a plain acid material. Assets in Assets/Game/Horde/Art.
    /// </summary>
    [CreateAssetMenu(fileName = "HordeBakeProfile", menuName = "Game/Horde/Bake Profile")]
    public sealed class HordeBakeProfile : CrowdBakeProfile
    {
        public const string RUN = "run";
        public const string ATTACK = "attack";
        public const string IDLE = "idle";
        public const string CRAWL = "crawl";
        public const string FALL = "fall";

        [Header("Horde")]
        [Tooltip("The HordeArtConfig the bake writes (created if missing).")]
        public string configPath;

        [Tooltip("Height of the Regax at render scale 1, m: the simulation's body constants were set for it (bodyScale = height / this).")]
        public float referenceHeight = 2.6f;

        [Tooltip("Walking speed the run clip is played for at render scale 1 (HordeArtConfig.runClipSpeed); 0 keeps the horde options' own.")]
        public float runClipSpeed;

        [Tooltip("Play the run clip for its own root speed (measured: the run clip's Measure Root Speed), runClipSpeed being the fallback: no foot sliding.")]
        public bool runAtRootSpeed;

        [Tooltip("Body radius and bite reach over the kinds' (HordeArtConfig.reachScale).")]
        public float reachScale = 1f;

        [Tooltip("Make a plain acid material (MT_<name>_Acid) apart from the textured crowd one.")]
        public bool acidMaterial;

        [Tooltip("Kind tints of a new config; empty: the config's defaults.")]
        public Color[] kindTints;

        [Tooltip("Kind emission of a new config; empty: the config's defaults.")]
        public Color[] kindEmission;

        public override void OnBaked(CrowdBakeResult result)
        {
            Material acid = acidMaterial
                ? CrowdVatBaker.SaveMaterial(this, outputFolder + "/MT_" + assetName + "_Acid.mat", result.vat, result.frameCount, false)
                : null;

            var config = AssetDatabase.LoadAssetAtPath<HordeArtConfig>(configPath);
            if (config == null)
            {
                config = CreateInstance<HordeArtConfig>();
                if (kindTints != null && kindTints.Length > 0)
                    config.kindTints = kindTints;
                if (kindEmission != null && kindEmission.Length > 0)
                    config.kindEmission = kindEmission;
                AssetDatabase.CreateAsset(config, configPath);
            }

            CrowdBakeRow run = result.Row(RUN);
            config.mesh = result.mesh;
            config.corpseMesh = result.corpseMesh;
            config.material = result.material;
            config.acidMaterial = acid;
            config.vat = result.vat;
            config.vertexCount = result.vertexCount;
            config.frameCount = result.frameCount;
            config.run = Clip(result, RUN, true);
            config.attack = Clip(result, ATTACK, true);
            config.idle = Clip(result, IDLE, true);
            config.crawl = Clip(result, CRAWL, true);
            config.crawlClipSpeed = result.Row(CRAWL)?.rootSpeed ?? 0f;
            config.fall = Clip(result, FALL, false);
            config.bounds = result.bounds;
            config.triangles = result.triangles;
            config.sourceTriangles = result.sourceTriangles;
            config.meshLod = result.meshLod;
            config.bodyScale = height > 0f ? height / referenceHeight : 1f;
            float rootSpeed = run?.rootSpeed ?? 0f;
            config.runClipSpeed = runAtRootSpeed && rootSpeed > 0.1f ? rootSpeed : runClipSpeed;
            config.reachScale = reachScale;
            EditorUtility.SetDirty(config);
            result.report += "saved to " + configPath;
        }

        /// <summary>The row baked for <paramref name="name"/>; none: an empty one after the last row.</summary>
        private static HordeClip Clip(CrowdBakeResult result, string name, bool loopIfMissing)
        {
            CrowdBakeRow row = result.Row(name);
            return row != null
                ? new HordeClip { start = row.start, count = row.count, frameRate = row.frameRate, loop = row.loop }
                : new HordeClip { start = result.frameCount, count = 0, frameRate = result.rows[0].frameRate, loop = loopIfMissing };
        }
    }
}
