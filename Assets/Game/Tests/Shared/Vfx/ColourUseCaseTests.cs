using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>A colour made lighter or darker.</summary>
    public sealed class ColourUseCaseTests
    {
        [Test]
        public void Shade_ScalesAndClampsAtWhite_Opaque()
        {
            Color32 colour = ColourUseCase.Shade(new Color32(100, 50, 200, 10), 1.5f);

            Assert.That(colour.r, Is.EqualTo(150));
            Assert.That(colour.g, Is.EqualTo(75));
            Assert.That(colour.b, Is.EqualTo(255));
            Assert.That(colour.a, Is.EqualTo(255));
        }

        [Test]
        public void Shade_Darker_TruncatesDown()
        {
            Color32 colour = ColourUseCase.Shade(new Color32(101, 10, 255, 0), 0.7f);

            Assert.That(colour.r, Is.EqualTo(70));
            Assert.That(colour.g, Is.EqualTo(7));
            Assert.That(colour.b, Is.EqualTo(178));
        }
    }
}
