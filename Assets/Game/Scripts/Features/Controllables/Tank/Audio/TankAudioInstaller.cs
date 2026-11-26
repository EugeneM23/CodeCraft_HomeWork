using Atomic.Entities;

namespace Game
{
    /// <summary>
    /// What the tank hears with (TankInstaller): the listener rides with the driver. Its sounds are put on by the audio
    /// adapter (EntityAudioDirector).
    /// </summary>
    public static class TankAudioInstaller
    {
        public static void Install(IEntity entity) => entity.AddBehaviour(new DriverAudioListenerBehaviour());
    }
}
