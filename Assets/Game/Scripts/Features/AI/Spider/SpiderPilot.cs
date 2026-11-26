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

        private const float SPAWN_AHEAD = 12f;    // m in front of the tank a new spider is put
        private const float LOOK_SENSITIVITY = 0.12f; // deg per pixel of mouse
        private const float MIN_PITCH = -10f, MAX_PITCH = 75f;
        private const float MIN_DISTANCE = 6f, MAX_DISTANCE = 40f;
        private const float PIVOT_UP = 1.2f;      // m over the body's middle the camera looks at
        private const float CAMERA_RADIUS = 0.3f;
        private const float FOLLOW = 12f;         // how fast the camera's centre catches up, 1/s

        private static SpiderPilot s_instance;
        private static bool s_registered;
        private static readonly RaycastHit[] s_hits = new RaycastHit[16];

        private SpiderBoss _spider;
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
            SpiderBoss spider = Nearest();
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
            _spider.SetPiloted(true);
            InputSystemPlayerInput.TankHandedOff = true;
            _camera = view.transform;
            _savedLocalPosition = _camera.localPosition;
            _savedLocalRotation = _camera.localRotation;
            // Start from where the camera looks now, behind the spider's back.
            Vector3 back = _camera.forward;
            _yaw = Mathf.Atan2(back.x, back.z) * Mathf.Rad2Deg;
            _pivot = spider.transform.position + Vector3.up * PIVOT_UP;
        }

        private void Release()
        {
            if (_spider != null)
                _spider.SetPiloted(false);
            _spider = null;
            InputSystemPlayerInput.TankHandedOff = false;
            if (_camera != null)
            {
                _camera.localPosition = _savedLocalPosition;
                _camera.localRotation = _savedLocalRotation;
                CameraFollowController.RequestSnap();
            }
            _camera = null;
        }

        private static SpiderBoss Nearest()
        {
            Vector3 from = TankPosition(out bool hasTank) ? s_tankAt : Vector3.zero;
            SpiderBoss best = null;
            float bestDistance = float.MaxValue;
            foreach (SpiderBoss spider in FindObjectsByType<SpiderBoss>(FindObjectsSortMode.None))
            {
                float d = hasTank ? (spider.transform.position - from).sqrMagnitude : 0f;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = spider;
                }
            }
            return best;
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

        private static SpiderBoss PutOne()
        {
            if (!DebugLookup.TryGetTank(out IEntity tank))
                return null;
            Transform root = DebugLookup.RootOf(tank);
            if (root == null)
                return null;
            Vector3 forward = root.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward;
            Vector3 at = DebugLookup.Ground(root.position + forward * SPAWN_AHEAD);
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
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    _yaw += delta.x * LOOK_SENSITIVITY;
                    _pitch = Mathf.Clamp(_pitch - delta.y * LOOK_SENSITIVITY, MIN_PITCH, MAX_PITCH);
                }
                float wheel = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > 0.01f)
                    _distance = Mathf.Clamp(_distance * (wheel > 0f ? 0.88f : 1.12f), MIN_DISTANCE, MAX_DISTANCE);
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
            Quaternion yaw = Quaternion.Euler(0f, _yaw, 0f);
            Vector3 move = yaw * new Vector3(stick.x, 0f, stick.y);
            _spider.PilotMove = Vector3.ClampMagnitude(move, 1f);
            _spider.PilotRun = run;
            _spider.PilotCrouch = crouch;
            // S without W: it backs up, still facing ahead (S+A / S+D: back and to the side).
            _spider.PilotReverse = stick.y < -0.1f;
        }

        private void LateUpdate()
        {
            if (_spider == null || _camera == null)
                return;

            float dt = Time.unscaledDeltaTime;
            Vector3 target = _spider.transform.position + Vector3.up * PIVOT_UP;
            _pivot = Vector3.Lerp(_pivot, target, 1f - Mathf.Exp(-FOLLOW * dt));
            Quaternion look = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 back = look * Vector3.back;
            float distance = _distance;
            // Walls and roofs pull the camera in (the spider's own parts have no colliders).
            int count = Physics.SphereCastNonAlloc(_pivot, CAMERA_RADIUS, back, s_hits, _distance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Rigidbody body = s_hits[i].rigidbody;
                if (body != null && !body.isKinematic)
                    continue;
                if (s_hits[i].distance > 0f)
                    distance = Mathf.Min(distance, s_hits[i].distance);
            }
            // Pulled in close by a wall (a narrow street, the spider up a house): it rises over the spider instead and looks
            // down at it, so it never ends up in the bricks.
            Vector3 eye = _pivot + back * distance;
            float squeeze = Mathf.Clamp01((MIN_DISTANCE - distance) / MIN_DISTANCE);
            if (squeeze > 0f)
            {
                float rise = MIN_DISTANCE * 1.5f * squeeze;
                if (Physics.SphereCast(_pivot, CAMERA_RADIUS, Vector3.up, out RaycastHit roof, rise, ~0, QueryTriggerInteraction.Ignore))
                    rise = Mathf.Max(0f, roof.distance - CAMERA_RADIUS);
                eye += Vector3.up * rise;
                _rise = Mathf.Lerp(_rise, rise, 1f - Mathf.Exp(-6f * dt));
            }
            else
                _rise = Mathf.Lerp(_rise, 0f, 1f - Mathf.Exp(-6f * dt));
            eye = _pivot + back * distance + Vector3.up * _rise;
            _camera.SetPositionAndRotation(eye, Quaternion.LookRotation(_pivot - eye, Vector3.up));
        }

        // ---- The readout ----

        private static string Readout()
        {
            SpiderBoss s = s_instance != null ? s_instance._spider : null;
            if (s == null)
                return "";
            s.CountLegs(out int planted, out int stepping, out int hanging);
            string where = s.OnWall ? "на стене" : s.OnHouse ? "на доме" : "на земле";
            string mode = (s.PilotReverse ? "назад, " : "") + (s.PilotCrouch ? "низко" : s.PilotRun ? "бег" : "шаг");
            string height = s.GapNow >= 0f ? $"{s.GapNow:0.00} м" : "нет опоры под телом";
            return $"Скорость {s.SpeedNow:0.0} м/с ({mode}), поворот {s.TurnRateNow:0}°/с\n"
                   + $"Лапы: на опоре {planted}, в шаге {stepping}, висят {hanging}\n"
                   + $"Высота над поверхностью {height}, наклон {s.TiltNow:0}°, {where}";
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
