using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game
{
    /// <summary>
    /// The sandbox's two lightings in the village (the user: «перенести два типа освещения»): the night
    /// (SandboxAtmosphere: fog, moonlight, street lamps, the searchlight; O) with its rain (SandboxRain; N) and the day
    /// (SandboxDaylight; L switches). In the sandbox the horde object carries them (SandboxHorde.Create); the village has
    /// no horde, so they get an object of their own when the village scene loads.
    /// </summary>
    public static class VillageMood
    {
        private static readonly string[] Scenes = { "VillageBlockout" };

        /// <summary>The village map's bounds: the lamps go over it.</summary>
        private static readonly Vector2 MapMin = new(-36f, -36f);
        private static readonly Vector2 MapMax = new(36f, 36f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (System.Array.IndexOf(Scenes, scene.name) < 0 || Object.FindFirstObjectByType<SandboxAtmosphere>() != null)
                return;

            var go = new GameObject("[VillageMood]");
            SceneManager.MoveGameObjectToScene(go, scene);
            // The night first: the day finds it on the same object (SandboxDaylight.Awake).
            go.AddComponent<SandboxAtmosphere>().Init(MapMin, MapMax);
            go.AddComponent<SandboxDaylight>();
            go.AddComponent<SandboxRain>();
        }
    }
}
