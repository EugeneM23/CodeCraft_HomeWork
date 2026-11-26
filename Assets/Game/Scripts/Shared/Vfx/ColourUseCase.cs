using UnityEngine;

namespace Game
{
    /// <summary>Colour steps shared by every effect: a colour made lighter or darker (debris clods, mud, chunks).</summary>
    public static class ColourUseCase
    {
        /// <summary><paramref name="colour"/> with its red, green and blue times <paramref name="k"/>, clamped at white; opaque.</summary>
        public static Color32 Shade(Color32 colour, float k) =>
            new((byte)Mathf.Min(255, colour.r * k), (byte)Mathf.Min(255, colour.g * k), (byte)Mathf.Min(255, colour.b * k), 255);
    }
}
