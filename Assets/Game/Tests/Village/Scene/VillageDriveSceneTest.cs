using System.Collections;
using System.IO;
using Atomic.Entities;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Tests
{
    /// <summary>
    /// The village blockout drives: the player's tank stands on the main road at the west entrance, W (a test keyboard
    /// through the Input System, as the player's keys) rolls it east along the road, the camera follows, nothing logs an
    /// error. Leaves a shot from the game camera in Logs/Village/village_play.png. Every wait is on frames, never
    /// WaitForEndOfFrame (it hangs in -batchmode).
    /// </summary>
    public sealed class VillageDriveSceneTest
    {
        private const string SCENE = "Assets/Game/Scenes/Levels/Village/VillageBlockout.unity";
        private const float REAL_LIMIT = 90f;
        private const float DRIVE_SECONDS = 4f;

        private Keyboard _keyboard;
        private InputSettings.BackgroundBehavior? _background;
        private InputSettings.EditorInputBehaviorInPlayMode _editorBehavior;

        [TearDown]
        public void TearDown()
        {
            if (_keyboard != null)
                InputSystem.RemoveDevice(_keyboard);
            _keyboard = null;
            if (_background.HasValue)
            {
                InputSystem.settings.backgroundBehavior = _background.Value;
                InputSystem.settings.editorInputBehaviorInPlayMode = _editorBehavior;
            }
            _background = null;
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator Tank_DrivesEastAlongTheRoad_CameraFollows()
        {
            AsyncOperation load = EditorSceneManager.LoadSceneAsyncInPlayMode(SCENE, new LoadSceneParameters(LoadSceneMode.Single));
            float deadline = Time.realtimeSinceStartup + REAL_LIMIT;
            while (!load.isDone)
            {
                Within(deadline, "loading the village");
                yield return null;
            }

            for (int i = 0; i < 60; i++)
                yield return new WaitForFixedUpdate();

            Assert.IsTrue(GameContext.TryGetInstance(out GameContext context), "the village has a GameContext");
            Assert.IsTrue(context.TryGetPlayerContext(out PlayerContext player) && player != null, "the player's context");
            IEntity tank = player.GetCharacter().Value;
            Assert.That(tank, Is.Not.Null, "the player's tank");
            Transform body = tank is Component c ? c.transform : null;
            if (body == null && tank.TryGetTransform(out Transform t))
                body = t;
            Assert.That(body, Is.Not.Null, "the tank's transform");
            Camera camera = Camera.main;
            Assert.That(camera, Is.Not.Null, "the game camera");

            Vector3 start = body.position;
            Vector3 forward = Vector3.ProjectOnPlane(body.forward, Vector3.up).normalized;
            Vector3 cameraStart = camera.transform.position;
            float cameraGap = Vector3.Distance(cameraStart, start);
            Assert.That(start.x, Is.InRange(-33f, -26f), $"the tank starts at the west entrance ({start})");
            Assert.That(start.y, Is.InRange(-0.5f, 2f), $"the tank stands on the ground ({start})");
            Assert.That(forward.x, Is.GreaterThan(0.8f), $"the tank faces east along the road ({forward})");

            // The player's keys: a keyboard of the test's own, heard even though the batch editor has no focus.
            InputSettings settings = InputSystem.settings;
            _background = settings.backgroundBehavior;
            _editorBehavior = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _keyboard = InputSystem.AddDevice<Keyboard>("VillageTestKeyboard");
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.W));

            float until = Time.time + DRIVE_SECONDS;
            deadline = Time.realtimeSinceStartup + REAL_LIMIT;
            while (Time.time < until)
            {
                Within(deadline, "driving");
                yield return null;
            }

            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;

            Vector3 end = body.position;
            Vector3 moved = Vector3.ProjectOnPlane(end - start, Vector3.up);
            Vector3 cameraEnd = camera.transform.position;
            Debug.Log($"[Village] Drove {moved.magnitude:F1} m in {DRIVE_SECONDS} s: {start} -> {end}; camera {cameraStart} -> {cameraEnd}, " +
                      $"gap {cameraGap:F1} -> {Vector3.Distance(cameraEnd, end):F1} m");

            Shoot(camera, "village_play.png");

            Assert.That(moved.magnitude, Is.GreaterThan(4f), "the tank rolled forward on W");
            Assert.That(Vector3.Dot(moved.normalized, forward), Is.GreaterThan(0.7f), "it rolled the way it faces, along the road");
            Assert.That(end.y, Is.InRange(-0.5f, 2f), "it stayed on the ground");
            Assert.That(Vector3.Distance(cameraEnd, cameraStart), Is.GreaterThan(moved.magnitude * 0.5f), "the camera went with it");
            Assert.That(Vector3.Distance(cameraEnd, end), Is.LessThan(cameraGap * 1.5f + 2f), "the camera kept close to the tank");
        }

        private static void Shoot(Camera camera, string file)
        {
            string folder = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "Village");
            Directory.CreateDirectory(folder);
            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            RenderTexture previous = camera.targetTexture;
            camera.targetTexture = rt;
            camera.Render();
            camera.targetTexture = previous;
            RenderTexture.active = rt;
            var texture = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            texture.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(folder, file), texture.EncodeToPNG());
            Object.Destroy(texture);
            rt.Release();
            Object.Destroy(rt);
        }

        private static void Within(float deadline, string what)
        {
            if (Time.realtimeSinceStartup > deadline)
                Assert.Fail($"{what}: still waiting after {REAL_LIMIT} s of real time");
        }
    }
}
