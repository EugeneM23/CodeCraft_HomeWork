using Game.Horde;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary>The map a horde's level grid must cover (<see cref="HordeMapUseCase"/>).</summary>
    public sealed class HordeMapUseCaseTests
    {
        [Test]
        public void CoversMap_OnlyAGridOverTheWholeMap()
        {
            var mapMin = new Vector2(-40f, -40f);
            var mapMax = new Vector2(40f, 40f);
            HordeNavGridSettings whole = HordeNavGridSettings.Cover(new float2(-40f, -40f), new float2(40f, 40f), 0.5f);
            HordeNavGridSettings arena = HordeNavGridSettings.Cover(new float2(-20f, -20f), new float2(20f, 20f), 0.5f);

            Assert.IsTrue(HordeMapUseCase.CoversMap(whole, mapMin, mapMax));
            Assert.IsFalse(HordeMapUseCase.CoversMap(arena, mapMin, mapMax));
        }

        [Test]
        public void MapBounds_TheMapFromTheGroundsBottomToItsTop()
        {
            Bounds b = HordeMapUseCase.MapBounds(new Vector2(-40f, -30f), new Vector2(40f, 50f), -12f, 16f);

            Assert.AreEqual(new Vector3(-40f, -12f, -30f), b.min);
            Assert.AreEqual(new Vector3(40f, 16f, 50f), b.max);
        }
    }
}
