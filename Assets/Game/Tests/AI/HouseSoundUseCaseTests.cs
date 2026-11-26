using System.Collections.Generic;
using Game.Voxels;
using NUnit.Framework;
using UnityEngine;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary>Something in the houses (<see cref="HouseSoundUseCase"/>): which voice, which house, whose tanks, the fade, the spot.</summary>
    public sealed class HouseSoundUseCaseTests
    {
        private readonly List<Object> _made = new();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in _made)
                if (o != null)
                    Object.DestroyImmediate(o);
            _made.Clear();
        }

        [Test]
        public void NextClip_EveryVoiceInTurn_NeverTheSameTwiceRunning()
        {
            AudioClip[] clips = { Clip("a"), Clip("b"), Clip("c") };
            var bag = new List<AudioClip>();
            AudioClip last = null;
            var heard = new HashSet<AudioClip>();
            Random.InitState(5);

            for (int round = 0; round < 20; round++)
            {
                heard.Clear();
                for (int k = 0; k < clips.Length; k++)
                {
                    AudioClip next = HouseSoundUseCase.NextClip(bag, clips, last);
                    Assert.AreNotSame(last, next, "never the same twice running");
                    heard.Add(next);
                    last = next;
                }

                Assert.AreEqual(clips.Length, heard.Count, "every voice once a round");
            }
        }

        [Test]
        public void CollectHouses_None_WithNoBodies()
        {
            var houses = new List<VoxelBody> { null };
            HouseSoundUseCase.CollectHouses(new List<VoxelBody>(), houses);
            Assert.AreEqual(0, houses.Count, "cleared first");
        }

        [Test]
        public void CollectOurs_ThePlayerAndTheAlliesOnDuty()
        {
            var ours = new List<Transform> { null };
            Transform player = new GameObject("player").transform;
            _made.Add(player.gameObject);

            HouseSoundUseCase.CollectOurs(player, new List<AllyTankBrain>(), ours);
            Assert.AreEqual(1, ours.Count);
            Assert.AreSame(player, ours[0]);

            HouseSoundUseCase.CollectOurs(null, new List<AllyTankBrain>(), ours);
            Assert.AreEqual(0, ours.Count, "no player, no allies: nobody");
        }

        [Test]
        public void PickHouse_NoneWithoutHouses_OrOutOfReach()
        {
            Transform tank = new GameObject("tank").transform;
            _made.Add(tank.gameObject);
            var ours = new List<Transform> { tank };

            Assert.IsNull(HouseSoundUseCase.PickHouse(new List<VoxelBody>(), ours, new Dictionary<VoxelBody, float>(), 0f));
            Assert.IsNull(HouseSoundUseCase.PickHouse(new List<VoxelBody> { null }, ours, new Dictionary<VoxelBody, float>(), 0f));
        }

        [Test]
        public void FadedVolume_OutFastInAFight_SlowerPastItsTime_ElseBackToFull()
        {
            Assert.AreEqual(0.75f, HouseSoundUseCase.FadedVolume(1f, true, false, 0.1f), 1e-6f, "0.4 s to silence in a fight");
            Assert.AreEqual(1f - 0.1f / 1.2f, HouseSoundUseCase.FadedVolume(1f, false, true, 0.1f), 1e-6f, "1.2 s past its time");
            Assert.AreEqual(0.6f + 0.1f / 1.2f, HouseSoundUseCase.FadedVolume(0.6f, false, false, 0.1f), 1e-6f, "back up to full");
        }

        [Test]
        public void SpotIn_AMetreInsideTheHouse()
        {
            var house = new Bounds(new Vector3(10f, 4f, -6f), new Vector3(8f, 8f, 6f));
            Random.InitState(11);
            for (int k = 0; k < 100; k++)
            {
                Vector3 at = HouseSoundUseCase.SpotIn(house);
                Assert.That(at.x, Is.InRange(house.min.x + 1f, house.max.x - 1f));
                Assert.That(at.y, Is.InRange(house.min.y + 1f, house.max.y - 1f));
                Assert.That(at.z, Is.InRange(house.min.z + 1f, house.max.z - 1f));
            }
        }

        private AudioClip Clip(string name)
        {
            AudioClip clip = AudioClip.Create(name, 64, 1, 44100, false);
            _made.Add(clip);
            return clip;
        }
    }
}
