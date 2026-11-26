using System.Collections.Generic;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The spider's look as <see cref="SpiderLookUseCase.Build"/> made it (the entity's SpiderLook): the body's cubes that
    /// bob inside the root, the two fangs that work open and shut, and the materials made for it (destroyed with it).
    /// </summary>
    public sealed class SpiderLookParts
    {
        public Transform body;
        public Transform fangL, fangR;
        public readonly List<Material> materials = new();
    }
}
