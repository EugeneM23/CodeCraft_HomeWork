using UnityEngine;

namespace Game
{
    /// <summary>
    /// Bobbing — the camera taking a walk's or a run's steps. A live port of the Bobbing mode of MayaScripts'
    /// SkeldarAnim/maya_camshake.py (spec docs/superpowers/specs/2026-10-28-camera-bobbing-design.md there).
    /// - The gait at a speed (from_speed): a walk below 2.1 m/s, a run above. Tempo, bob, sway, nod, turn and
    ///   softness come from the gait guide's measurements; the tables are copied unchanged.
    /// - The step's shape (step_curve). A walk is an inverted pendulum's arc: its low 0.1 of a step after the
    ///   contact, its top at passing, the cusp rounded over the double support. A run is a spring down in the
    ///   stance and a ballistic flight up. Both are 1 peak to peak about a zero mean.
    /// - Sway and roll toward the stance foot, a nod down as the body rises, the head's turn toward the striking
    ///   foot, a jolt at every footfall, and each step a little different.
    /// Maya's camera looks down −Z; the signs here are Unity's (CameraShakePose).
    /// </summary>
    public static class CameraBobUseCase
    {
        private const float WALK_RUN = 2.1f;               // m/s: the walk-run transition (Hansen 2017)
        private const float WALK_NOD = 3.58f / 5.43f;      // deg of head pitch a cm of C7 bob (Peters, NASA)
        private const float WALK_TURN = 2.85f;             // deg of head yaw (Peters)
        private const float RUN_NOD = 0.35f;               // deg a cm of bob — an estimate
        private const float RUN_TURN = 6.1f;               // deg of head yaw (Pontzer 2009)
        private const float PENDULUM = 30f * Mathf.Deg2Rad; // the walk's half sweep
        private const float WALK_LOW = 0.1f;               // the walk's low, a share of a step after the contact
        private const float WALK_SIDE_PEAK = 0.5f;         // the walk's sway over the stance foot
        private const float FIRST_FOOT = -1f;              // the left foot first, as Maya's default
        private const int SAMPLES = 512;
        private const int SOFTNESS_LEVELS = 11;
        private const float FOOT_WAVE = 0.2f;              // s: the footfall's wave, crest to crest
        private const float FOOT_SPAN = 0.5f;              // s: how long it rings (never past the next step)
        private const float FOOT_CM_PER_DEG = 0.5f;        // the footfall drops half as many cm as it nods degrees
        private const float CM = 0.01f;
        private const int SEED = 1;
        private const int VARIATION_STREAM = 31;

        // (speed m/s, value); the ends hold, as numpy's interp.
        private static readonly Vector2[] WalkTempo = { new(0.5f, 72f), new(1.04f, 101f), new(1.32f, 116f), new(1.62f, 128f), new(2.1f, 147f) };
        private static readonly Vector2[] WalkBob = { new(0.5f, 2.28f), new(0.7f, 2.74f), new(1.6f, 4.83f), new(2.1f, 5.99f) };
        private static readonly Vector2[] WalkSide = { new(0.5f, 7.7f), new(0.7f, 6.99f), new(1.6f, 3.85f), new(2.1f, 2.1f) };
        private static readonly Vector2[] WalkSoft = { new(1.04f, 58f), new(1.62f, 47f) };
        private static readonly Vector2[] RunTempo = { new(2.1f, 141f), new(2.5f, 162f), new(2.9f, 172.6f), new(3.5f, 171.4f), new(4.5f, 183.5f), new(12f, 262f) };
        private static readonly Vector2[] RunBob = { new(2.5f, 8.9f), new(2.9f, 8.7f), new(3.5f, 8.8f), new(4.5f, 8f), new(12f, 4.9f) };
        private static readonly Vector2[] RunSoft = { new(2.5f, 78.3f), new(3.5f, 62.7f), new(4.5f, 58.7f), new(12.14f, 12.3f) };
        private static readonly Vector2[] RunSide = { new(2.5f, 3f), new(10f, 1.5f) };

        // The walk's step tabled at softness 0, 0.1 … 1 (the cusp's rounding is a periodic Gaussian blur).
        private static readonly float[][] WalkSteps = BuildWalkSteps();

        public static GaitBob FromSpeed(float speed)
        {
            if (speed < WALK_RUN)
            {
                float walkBob = At(WalkBob, speed);
                return new GaitBob(false, At(WalkTempo, speed), walkBob, Mathf.Max(2f, At(WalkSide, speed)),
                    WALK_NOD * walkBob, WALK_TURN, At(WalkSoft, speed) / 100f);
            }

            float runBob = At(RunBob, speed);
            return new GaitBob(true, At(RunTempo, speed), runBob, At(RunSide, speed), RUN_NOD * runBob, RUN_TURN,
                At(RunSoft, speed) / 100f);
        }

        /// <summary>A run's stance as a share of a step, from the softness (0..1).</summary>
        public static float StanceShare(float softness) => 0.3f + 0.6f * softness;

        /// <summary>The step's up-down at u steps after a contact (any real: periodic), 1 peak to peak about a zero mean.</summary>
        public static float StepShape(bool run, float softness, float u)
        {
            u -= Mathf.Floor(u);
            softness = Mathf.Clamp01(softness);
            return run ? RunShape(softness, u) : WalkShape(softness, u);
        }

        /// <summary>
        /// The steps go on at the gait's tempo while the character walks on the ground. The bobbing fades in then
        /// and fades out when it stops or leaves the ground, at bobFade a second.
        /// </summary>
        public static CameraBobState Advance(in CameraBobState state, float speed, bool grounded, CameraShakeConfig config,
            float dt)
        {
            bool stepping = grounded && speed >= config.bobMinSpeed;
            float weight = Mathf.MoveTowards(state.weight, stepping ? 1f : 0f, config.bobFade * dt);
            float phase = state.phase;
            if (stepping)
                phase = Mathf.Repeat(phase + FromSpeed(speed).tempo / 60f * dt, 2f);   // a stride: both feet
            return new CameraBobState(phase, weight);
        }

        /// <summary>The preset's bobbing × walkScale at walk speed and slower, × sprintScale at sprint speed, smooth between.</summary>
        public static float SpeedScale(float speed, CharacterMotorConfig motor, CameraShakeConfig config) =>
            Mathf.Lerp(config.walkScale, config.sprintScale, Mathf.InverseLerp(motor.walkSpeed, motor.sprintSpeed, speed));

        /// <summary>
        /// The bobbing's shake at the state's phase: master × bobbing × the speed's scale × the fade's weight. Each
        /// part has its own multiplier on the gait's formula values.
        /// </summary>
        public static CameraShakePose Pose(in CameraBobState state, float speed, float time, CharacterMotorConfig motor,
            CameraShakeConfig config)
        {
            float strength = config.master * config.bobbing * SpeedScale(speed, motor, config) * state.weight;
            if (strength <= 0f)
                return default;

            GaitBob formula = FromSpeed(Mathf.Max(speed, config.bobMinSpeed));
            GaitBob gait = new(formula.run, formula.tempo, formula.bob * config.bobUp, formula.side * config.bobSide,
                formula.nod * config.bobNod, formula.turn * config.bobTurn, formula.softness);
            float q = state.phase;
            float up = StepShape(gait.run, gait.softness, q);
            float peak = gait.run ? 0.5f * StanceShare(gait.softness) : WALK_SIDE_PEAK;
            float lateral = FIRST_FOOT * Mathf.Cos(Mathf.PI * (q - peak));   // −1 over the left foot, +1 over the right
            float rate = 0.5f * gait.tempo / 60f;
            float vary = Mathf.Max(0f, 1f + config.bobVariation / 100f * SmoothNoiseUseCase.Noise(time, SEED, VARIATION_STREAM, rate));

            float stepSeconds = 60f / gait.tempo;
            float jolt = vary * CameraShakeUseCase.Waves((q - Mathf.Floor(q)) * stepSeconds, FOOT_WAVE, Mathf.Min(FOOT_SPAN, stepSeconds));

            Vector3 move = new(
                0.5f * gait.side * vary * lateral,
                gait.bob * vary * up - FOOT_CM_PER_DEG * config.bobFootfall * jolt,
                0f);
            Vector3 turn = new(
                gait.nod * vary * up + config.bobFootfall * jolt,        // nods down as the body rises, and at a footfall
                0.5f * gait.turn * FIRST_FOOT * Mathf.Cos(Mathf.PI * q), // toward the striking foot at each contact
                -0.5f * config.bobRoll * vary * lateral);                // the top toward the stance foot
            return new CameraShakePose(turn * strength, move * CM * strength, Vector3.zero);
        }

        private static float RunShape(float softness, float u)
        {
            float c = StanceShare(softness);
            float f = 1f - c;
            float v0 = Mathf.PI / c;
            float g = 2f * v0 / f;
            float tau = u - c;
            float y = u < c ? -Mathf.Sin(Mathf.PI * u / c) : v0 * tau - 0.5f * g * tau * tau;
            float top = Mathf.PI * f / (4f * c);                                // the flight's height
            float mean = -2f * c / Mathf.PI + Mathf.PI * f * f / (6f * c);      // over the whole step
            return (y - mean) / (1f + top);
        }

        private static float WalkShape(float softness, float u)
        {
            float level = softness * (SOFTNESS_LEVELS - 1);
            int low = Mathf.Min(Mathf.FloorToInt(level), SOFTNESS_LEVELS - 1);
            int high = Mathf.Min(low + 1, SOFTNESS_LEVELS - 1);
            float x = u * SAMPLES;
            return Mathf.Lerp(Sample(WalkSteps[low], x), Sample(WalkSteps[high], x), level - low);
        }

        private static float Sample(float[] table, float x)
        {
            int i = Mathf.FloorToInt(x);
            float t = x - i;
            return Mathf.Lerp(table[((i % SAMPLES) + SAMPLES) % SAMPLES], table[(((i + 1) % SAMPLES) + SAMPLES) % SAMPLES], t);
        }

        private static float[][] BuildWalkSteps()
        {
            float[][] steps = new float[SOFTNESS_LEVELS][];
            float[] raw = new float[SAMPLES];
            for (int n = 0; n < SAMPLES; n++)
            {
                float swung = Mathf.Repeat(n / (float)SAMPLES - WALK_LOW, 1f);
                raw[n] = Mathf.Cos(PENDULUM * (2f * swung - 1f));
            }

            for (int level = 0; level < SOFTNESS_LEVELS; level++)
            {
                float softness = level / (float)(SOFTNESS_LEVELS - 1);
                steps[level] = Normalised(Blurred(raw, 0.5f * softness * SAMPLES / 4f));
            }

            return steps;
        }

        // A periodic Gaussian blur, sigma in samples (Maya does it by FFT; a direct sum is the same).
        private static float[] Blurred(float[] y, float sigma)
        {
            if (sigma < 0.5f)
                return (float[])y.Clone();

            int reach = Mathf.CeilToInt(3f * sigma);
            float[] result = new float[y.Length];
            for (int n = 0; n < y.Length; n++)
            {
                float sum = 0f;
                float weights = 0f;
                for (int d = -reach; d <= reach; d++)
                {
                    float w = Mathf.Exp(-0.5f * d * d / (sigma * sigma));
                    sum += w * y[((n + d) % y.Length + y.Length) % y.Length];
                    weights += w;
                }

                result[n] = sum / weights;
            }

            return result;
        }

        private static float[] Normalised(float[] y)
        {
            float mean = 0f;
            float min = float.MaxValue;
            float max = float.MinValue;
            foreach (float v in y)
            {
                mean += v;
                min = Mathf.Min(min, v);
                max = Mathf.Max(max, v);
            }

            mean /= y.Length;
            float span = max - min;
            float[] result = new float[y.Length];
            for (int n = 0; n < y.Length; n++)
                result[n] = span > 1e-6f ? (y[n] - mean) / span : 0f;
            return result;
        }

        private static float At(Vector2[] table, float x)
        {
            if (x <= table[0].x)
                return table[0].y;
            for (int i = 1; i < table.Length; i++)
                if (x <= table[i].x)
                    return Mathf.Lerp(table[i - 1].y, table[i].y, Mathf.InverseLerp(table[i - 1].x, table[i].x, x));
            return table[table.Length - 1].y;
        }
    }
}
