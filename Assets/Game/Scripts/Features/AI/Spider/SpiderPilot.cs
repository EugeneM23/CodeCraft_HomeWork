using Atomic.Entities;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Prototype (the user: «я буду ходить по локации и говорить, что изменить в передвижениях паука»): the player drives
    /// the spider. F8 or the debug panel's «Паук» tab («Управлять пауком») takes the nearest spider (or puts one in front
    /// of the tank), hands the keys from the tank to it and the camera to a third-person orbit round it; again — back
    /// to the tank. It is the real spider: the same legs, gait, climbing and tilt; only where it goes comes from the
    /// keys (<see cref="SpiderBoss.PilotMove"/>) instead of its agent.
    /// <para>WASD — along the camera's view (it turns to face the way it goes), Shift — run, Ctrl — body low, mouse —
    /// look round, wheel — nearer / further. A readout in the corner shows its speed, feet, height and tilt; the tab
    /// has its walking numbers (<see cref="SpiderTuning"/>) as live sliders.</para>
    /// </summary>
    [DefaultExecutionOrder(20000)] // after the follow camera, the tank's orbit camera and the voxel world: the camera is ours
    public sealed class SpiderPilot : MonoBehaviour
    {
        public const string TAB = "Паук";

        private static SpiderPilot s_instance;
        private static bool s_registered;
        private static readonly RaycastHit[] s_hits = new RaycastHit[16];

        private MonoEntity _spider;          // the spider entity driven (SpiderBoss)
        private SpiderBodyState _body;       // its walking state (SpiderBody): the keys go there
        private Transform _camera;
        private Vector3 _savedLocalPosition;
        private Quaternion _savedLocalRotation;
        private float _yaw, _pitch = 25f, _distance = 16f;
        private Vector3 _pivot;
        private float _rise;     // m the camera is lifted over the spider by walls close behind it, eased
        private GUIStyle _style;

        /// <summary>A spider is being driven.</summary>
        public static bool Active => s_instance != null && s_instance._spider != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_instance = null;
            s_registered = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Register()
        {
            // A keeper for the hotkey in every level (the panel's Ticked runs only where the panel is).
            var keeper = new GameObject("[SpiderPilot]");
            DontDestroyOnLoad(keeper);
            s_instance = keeper.AddComponent<SpiderPilot>();

            if (s_registered)
                return;
            s_registered = true;
            DebugPanelRegistry.AddToggle(TAB, "Управлять пауком (F8)", () => Active, Toggle, 0);
            DebugPanelRegistry.AddInfo(TAB, () => Active ? Readout() : "Паук не под управлением. F8 — взять ближайшего (или поставить перед танком).", 1);
            DebugPanelRegistry.AddButtons(TAB, null, new[] { "Сбросить настройки", "Записать изменения в лог" }, b =>
            {
                if (b == 0)
                    SpiderTuning.Reset();
                else
                    Debug.Log("[Паук] Изменённые настройки:\n" + SpiderTuning.Changes());
            }, 2);
            DebugPanelRegistry.AddInfo(TAB, () => "Изменено: " + SpiderTuning.Changes().Replace("\n", "; "), 3);

            int order = 10;
            Slider("Скорость бега, м/с", 1f, 14f, () => SpiderTuning.Speed, v => SpiderTuning.Speed = v, order++);
            Slider("Шаг (доля бега)", 0.1f, 1f, () => SpiderTuning.WalkPace, v => SpiderTuning.WalkPace = v, order++);
            Slider("Задний ход (доля скорости)", 0.1f, 1f, () => SpiderTuning.ReversePace, v => SpiderTuning.ReversePace = v, order++);
            Slider("Поворот, °/с", 10f, 240f, () => SpiderTuning.TurnSpeed, v => SpiderTuning.TurnSpeed = v, order++);
            Slider("Разгон поворота, °/с²", 30f, 720f, () => SpiderTuning.TurnAccel, v => SpiderTuning.TurnAccel = v, order++);
            Slider("Скорость в резком повороте (доля)", 0.1f, 1f, () => SpiderTuning.TurnPace, v => SpiderTuning.TurnPace = v, order++);
            Slider("Скорость на перекате через ребро (доля)", 0.1f, 1f, () => SpiderTuning.EdgePace, v => SpiderTuning.EdgePace = v, order++);
            Slider("Скорость на стене (доля)", 0.2f, 1f, () => SpiderTuning.WallPace, v => SpiderTuning.WallPace = v, order++);
            Slider("Скорость при наклоне (доля)", 0.2f, 1f, () => SpiderTuning.TiltPace, v => SpiderTuning.TiltPace = v, order++);
            Slider("Высота тела, м", 0.6f, 3f, () => SpiderTuning.BodyHeight, v => SpiderTuning.BodyHeight = v, order++);
            Slider("Поворот тела к поверхности, 1/с", 0.5f, 15f, () => SpiderTuning.UpRate, v => SpiderTuning.UpRate = v, order++);
            Slider("Подстройка высоты, 1/с", 1f, 20f, () => SpiderTuning.HeightRate, v => SpiderTuning.HeightRate = v, order++);
            Slider("Наклон тела по лапам", 0f, 4f, () => SpiderTuning.FeetLean, v => SpiderTuning.FeetLean = v, order++);
            Slider("Высота тела по лапам (доля)", 0f, 1f, () => SpiderTuning.FeetHeight, v => SpiderTuning.FeetHeight = v, order++);
            Slider("Шаг лапы: быстрейший, с", 0.05f, 0.5f, () => SpiderTuning.StepMin, v => SpiderTuning.StepMin = v, order++);
            Slider("Шаг лапы: медленнейший, с", 0.1f, 1f, () => SpiderTuning.StepMax, v => SpiderTuning.StepMax = v, order++);
            Slider("Скорость лапы в шаге, м/с", 2f, 30f, () => SpiderTuning.FootSpeed, v => SpiderTuning.FootSpeed = v, order++);
            Slider("Высота дуги шага, м", 0f, 2f, () => SpiderTuning.StepHeight, v => SpiderTuning.StepHeight = v, order++);
            Slider("Дуга шага вбок, м", 0f, 1.5f, () => SpiderTuning.SideArc, v => SpiderTuning.SideArc = v, order++);
            Slider("Держит лапу до отставания, м", 0.4f, 4f, () => SpiderTuning.Hold, v => SpiderTuning.Hold = v, order++);
            Slider("Ставит лапу вперёд на, м", 0f, 3f, () => SpiderTuning.LandAhead, v => SpiderTuning.LandAhead = v, order++);
            Slider("Уход лапы вбок до шага, °", 5f, 45f, () => SpiderTuning.Astray, v => SpiderTuning.Astray = v, order++);
            Slider("Лап в воздухе разом, не больше", 1f, 6f, () => SpiderTuning.MaxOff, v => SpiderTuning.MaxOff = Mathf.RoundToInt(v), order++);
        }

        private static void Slider(string label, float min, float max, System.Func<float> get, System.Action<float> set, int order) =>
            DebugPanelRegistry.AddSlider(TAB, label, min, max, get, set, order);

        private static void Toggle(bool on)
        {
            if (s_instance == null)
                return;
            if (on && !Active)
                s_instance.Take();
            else if (!on && Active)
                s_instance.Release();
        }

        // ---- Taking and giving back ----

        private void Take()
        {
            MonoEntity spider = Nearest();
            if (spider == null)
                spider = PutOne();
            if (spider == null)
            {
                Debug.LogWarning("[Паук] Некуда поставить паука: нет танка или земли перед ним.");
                return;
            }

            Camera view = Camera.main;
            if (view == null)
                return;
            _spider = spider;
            _body = spider.GetSpiderBody();
            SpiderSteerUseCase.SetPiloted(_body, true);
            InputSystemPlayerInput.TankHandedOff = true;
            _camera = view.transform;
            _savedLocalPosition = _camera.localPosition;
            _savedLocalRotation = _camera.localRotation;
            // Start from where the camera looks now, behind the spider's back.
            _yaw = SpiderPilotUseCase.YawOf(_camera.forward);
            _pivot = spider.transform.position + Vector3.up * SpiderPilotUseCase.PIVOT_UP;
        }

        private void Release()
        {
            if (_spider != null)
                SpiderSteerUseCase.SetPiloted(_body, false);
            _spider = null;
            _body = null;
            InputSystemPlayerInput.TankHandedOff = false;
            if (_camera != null)
            {
                _camera.localPosition = _savedLocalPosition;
                _camera.localRotation = _savedLocalRotation;
                CameraFollowController.RequestSnap();
            }
            _camera = null;
        }

        private static MonoEntity Nearest()
        {
            Vector3 from = TankPosition(out bool hasTank) ? s_tankAt : Vector3.zero;
            return SpiderPilotUseCase.Nearest(SpiderBoss.All, from, hasTank);
        }

        private static Vector3 s_tankAt;

        private static bool TankPosition(out bool has)
        {
            has = false;
            if (!DebugLookup.TryGetTank(out IEntity tank))
                return false;
            Transform root = DebugLookup.RootOf(tank);
            if (root == null)
                return false;
            s_tankAt = root.position;
            has = true;
            return true;
        }

        private static MonoEntity PutOne()
        {
            if (!DebugLookup.TryGetTank(out IEntity tank))
                return null;
            Transform root = DebugLookup.RootOf(tank);
            if (root == null)
                return null;
            Vector3 forward = SpiderPilotUseCase.SpawnFacing(root.forward);
            Vector3 at = DebugLookup.Ground(root.position + forward * SpiderPilotUseCase.SPAWN_AHEAD);
            return SpiderBoss.Spawn(at, forward);
        }

        // ---- Every frame ----

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f8Key.wasPressedThisFrame)
                Toggle(!Active);

            if (_spider == null)
            {
                if (_camera != null)
                    Release(); // the spider is gone (killed, the level left)
                return;
            }

            // The look: the mouse (the cursor held, as in battle) or the right button held with a free cursor.
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                if (Cursor.lockState == CursorLockMode.Locked || mouse.rightButton.isPressed)
                    SpiderPilotUseCase.Look(ref _yaw, ref _pitch, mouse.delta.ReadValue());
                _distance = SpiderPilotUseCase.Zoom(_distance, mouse.scroll.ReadValue().y);
            }

            // The keys, along the camera's view on the flat.
            Vector2 stick = Vector2.zero;
            bool run = false, crouch = false;
            if (keyboard != null)
            {
                if (keyboard.wKey.isPressed) stick.y += 1f;
                if (keyboard.sKey.isPressed) stick.y -= 1f;
                if (keyboard.dKey.isPressed) stick.x += 1f;
                if (keyboard.aKey.isPressed) stick.x -= 1f;
                run = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
                crouch = keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed;
            }
            SpiderSteerUseCase.Pilot(_body, SpiderPilotUseCase.Drive(stick, _yaw, out bool reverse), run, crouch, reverse);
        }

        private void LateUpdate()
        {
            if (_spider == null || _camera == null)
                return;

            float dt = Time.unscaledDeltaTime;
            _pivot = SpiderPilotUseCase.Follow(_pivot, _spider.transform.position, dt);
            Vector3 eye = SpiderPilotUseCase.Orbit(s_hits, _pivot, _pitch, _yaw, _distance, ref _rise, dt);
            _camera.SetPositionAndRotation(eye, Quaternion.LookRotation(_pivot - eye, Vector3.up));
        }

        // ---- The readout ----

        private static string Readout()
        {
            MonoEntity s = s_instance != null ? s_instance._spider : null;
            return s == null ? "" : SpiderPilotUseCase.Readout(s_instance._body, s.GetSpiderLegs());
        }

        private void OnGUI()
        {
            if (_spider == null)
                return;
            _style ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 14, wordWrap = true };
            string text = "ПАУК — F8 назад к танку.  WASD (S — задний ход), Shift бег, Ctrl ниже, мышь обзор, колесо дальше/ближе\n" + Readout();
            GUI.Box(new Rect(12f, 12f, 560f, 92f), text, _style);
        }

        private void OnDestroy()
        {
            if (s_instance == this)
            {
                Release();
                s_instance = null;
            }
        }
    }
}
