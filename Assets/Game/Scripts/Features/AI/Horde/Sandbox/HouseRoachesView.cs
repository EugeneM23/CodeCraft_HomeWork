using System.Collections.Generic;
using Game.Horde;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The house cockroaches drawn (SandboxHouseRoaches): the crawlers in sight one by one, the pouring ones in one
    /// instanced call, with the roach's mesh (its run pose) and a lit copy of its palette. What is in sight and where is
    /// worked out by HouseRoachCrawlUseCase and HouseRoachPourUseCase (Hidden, Shown, Matrix).
    /// </summary>
    public sealed class HouseRoachesView
    {
        private Mesh _mesh;
        private Material _material;
        private Matrix4x4[] _pourMatrices = new Matrix4x4[128];

        /// <summary>It has a mesh and a material to draw with.</summary>
        public bool Ready => _mesh != null && _material != null;

        /// <summary>The roach's mesh and a lit copy of its palette (its own material: <see cref="Release"/> destroys it).</summary>
        public void Build(HordeArtConfig art)
        {
            _mesh = art.mesh;
            Texture palette = art.material != null ? art.material.GetTexture("_MainTex") : null;
            _material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            _material.SetTexture("_BaseMap", palette);
            _material.SetFloat("_Smoothness", 0.5f); // greasy (the user: repulsive)
            _material.enableInstancing = true;
        }

        // Graphics.DrawMesh lasts one frame: they are drawn every frame, under the pause too, from the last tick's
        // matrices - after every Update, so they are this frame's.
        public void Draw(List<HouseRoachRunner> runners, List<HouseRoachPourer> pouring)
        {
            for (int i = 0; i < runners.Count; i++)
                if (!runners[i].Hidden)
                    Graphics.DrawMesh(_mesh, runners[i].Matrix, _material, 0);
            // The pouring ones (up to POUR a hit) in one instanced call, not one each.
            int drawn = 0;
            for (int i = 0; i < pouring.Count; i++)
            {
                if (!pouring[i].Shown)
                    continue;
                if (drawn == _pourMatrices.Length)
                    System.Array.Resize(ref _pourMatrices, drawn * 2);
                _pourMatrices[drawn++] = pouring[i].Matrix;
            }
            if (drawn > 0)
                Graphics.RenderMeshInstanced(new RenderParams(_material)
                {
                    shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On, receiveShadows = true
                }, _mesh, 0, _pourMatrices, drawn);
        }

        public void Release()
        {
            if (_material != null)
                Object.Destroy(_material);
        }
    }
}
