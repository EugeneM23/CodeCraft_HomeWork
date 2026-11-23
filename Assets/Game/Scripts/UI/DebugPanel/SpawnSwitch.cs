namespace Game
{
    /// <summary>
    /// The debug panel's «Все спавны выкл.» (the user: a button that switches every spawn off): while on, nothing new
    /// comes - the horde's groups, swarms, waves and house streams (HordeBehaviour's spawns), enemy and ally tanks, the
    /// worm, the spider, the centipede, the panel's test zombies, the house roaches. What is alive stays. Off again:
    /// all as before.
    /// </summary>
    public static class SpawnSwitch
    {
        public static bool Off { get; set; }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Off = false;
    }
}
