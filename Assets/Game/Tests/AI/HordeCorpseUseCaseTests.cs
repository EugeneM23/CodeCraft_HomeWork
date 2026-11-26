using Game.Horde;
using NUnit.Framework;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary>What a dead horde monster leaves (HordeCorpseUseCase.LeavesCorpse).</summary>
    public sealed class HordeCorpseUseCaseTests
    {
        [Test]
        public void ShotOrBlown_LeavesACorpse()
        {
            Assert.That(HordeCorpseUseCase.LeavesCorpse(HordeDeathCause.Damaged, false, false), Is.True);
            Assert.That(HordeCorpseUseCase.LeavesCorpse(HordeDeathCause.Explosion, false, true), Is.True);
        }

        [Test]
        public void Crushed_LeavesNone()
        {
            Assert.That(HordeCorpseUseCase.LeavesCorpse(HordeDeathCause.Crushed, false, false), Is.False);
            Assert.That(HordeCorpseUseCase.LeavesCorpse(HordeDeathCause.Crushed, true, false), Is.False);
        }

        [Test]
        public void Torn_LeavesOneOnlyWithoutTheChunks()
        {
            Assert.That(HordeCorpseUseCase.LeavesCorpse(HordeDeathCause.Explosion, true, false), Is.True);
            Assert.That(HordeCorpseUseCase.LeavesCorpse(HordeDeathCause.Explosion, true, true), Is.False);
        }
    }
}
