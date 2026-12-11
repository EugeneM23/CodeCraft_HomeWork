using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>The sandbox's plain-colour materials.</summary>
    public readonly struct SandboxMaterials
    {
        public readonly Material ground;
        public readonly Material block;
        public readonly Material platform;
        public readonly Material prop;
        public readonly Material character;

        public SandboxMaterials(Material ground, Material block, Material platform, Material prop, Material character)
        {
            this.ground = ground;
            this.block = block;
            this.platform = platform;
            this.prop = prop;
            this.character = character;
        }
    }
}
