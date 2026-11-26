using UnityEngine;

namespace Game
{
    /// <summary>
    /// How much diesel smoke the exhaust pipes pour (TankExhaustBehaviour): the cranking jets, the engine's load by
    /// gear and acceleration, the shift-up surge, the boost, the smoothing and the colours. Stateless: the behaviour keeps
    /// the smoothed values and passes them in.
    /// </summary>
    public static class TankExhaustUseCase
    {
        public const int GEARS = 4;

        // Idle → full load while running.
        public const float IDLE_RATE = 14f;
        public const float FULL_RATE = 300f;
        public const float IDLE_SPEED = 0.6f;
        public const float FULL_SPEED = 5f;
        public const float IDLE_SIZE = 0.1f;
        public const float FULL_SIZE = 0.2f;
        public const float IDLE_ALPHA = 0.22f;
        public const float FULL_ALPHA = 0.45f;

        /// <summary>Shift held on the gas: this many times the smoke, reached within <see cref="RISE_TIME"/>.</summary>
        public const float BOOST_SMOKE = 4f;

        /// <summary>Puffs a metre the hull travels, on top of the rate.</summary>
        public const float RATE_PER_METRE = 16f;

        // Cranking: from the first cough to the moment it catches.
        public const float CRANK_RATE_FROM = 25f;
        public const float CRANK_RATE_TO = 220f;
        public const float CRANK_SPEED_FROM = 1.2f;
        public const float CRANK_SPEED_TO = 6f;
        public const float CRANK_SIZE_FROM = 0.12f;
        public const float CRANK_SIZE_TO = 0.26f;
        public const float CRANK_ALPHA_FROM = 0.3f;
        public const float CRANK_ALPHA_TO = 0.55f;

        /// <summary>Load rolling at a steady speed: thin stream, a touch more the faster.</summary>
        public const float CRUISE_LOAD = 0.3f;
        public const float CRUISE_LOAD_FAST = 0.3f;

        /// <summary>How much the smoke eases off from the bottom to the top of a gear.</summary>
        public const float GEAR_EASE = 0.45f;

        /// <summary>How much less the top gear smokes than the first.</summary>
        public const float HIGH_GEAR_EASE = 0.5f;

        /// <summary>Load a shift up adds for a moment, fading over <see cref="SURGE_TIME"/> seconds.</summary>
        public const float SHIFT_SURGE = 0.5f;
        public const float SURGE_TIME = 0.35f;

        /// <summary>Time constants (s): acceleration smoothing, smoke rising, smoke falling.</summary>
        public const float ACCEL_TIME = 0.2f;
        public const float RISE_TIME = 0.12f;
        public const float FALL_TIME = 0.5f;

        public static readonly Color SmokeDark = new(0.07f, 0.07f, 0.07f);
        public static readonly Color SmokeLight = new(0.14f, 0.135f, 0.13f);

        /// <summary>What the pipes pour this frame: puffs a second, jet speed, puff size and alpha.</summary>
        public struct Plume
        {
            public float Rate;
            public float Jet;
            public float Size;
            public float Alpha;
        }

        /// <summary>The measured acceleration (m/s²), smoothed over <see cref="ACCEL_TIME"/>.</summary>
        public static float SmoothAccel(float accel, float measured, float deltaTime) =>
            Mathf.Lerp(accel, measured, SpringUseCase.SmoothFactor(deltaTime, ACCEL_TIME));

        /// <summary>The shift-up surge fading to nothing over <see cref="SURGE_TIME"/>.</summary>
        public static float FadeSurge(float surge, float deltaTime) =>
            Mathf.MoveTowards(surge, 0f, SHIFT_SURGE / SURGE_TIME * deltaTime);

        /// <summary>
        /// Cranking at <paramref name="progress"/> (0..1): it grows faster towards the end and flickers as the cylinders
        /// catch one by one (Perlin noise of <paramref name="time"/>).
        /// </summary>
        public static Plume Crank(float progress, float time)
        {
            float grow = progress * progress * (3f - 2f * progress);
            float flicker = 0.7f + 0.3f * Mathf.PerlinNoise(time * 9f, 0.37f);
            return new Plume
            {
                Rate = Mathf.Lerp(CRANK_RATE_FROM, CRANK_RATE_TO, grow) * flicker,
                Jet = Mathf.Lerp(CRANK_SPEED_FROM, CRANK_SPEED_TO, grow) * flicker,
                Size = Mathf.Lerp(CRANK_SIZE_FROM, CRANK_SIZE_TO, grow),
                Alpha = Mathf.Lerp(CRANK_ALPHA_FROM, CRANK_ALPHA_TO, grow)
            };
        }

        /// <summary>Running at <paramref name="load"/> (0 idling, 1 labouring).</summary>
        public static Plume Running(float load) => new()
        {
            Rate = Mathf.Lerp(IDLE_RATE, FULL_RATE, load),
            Jet = Mathf.Lerp(IDLE_SPEED, FULL_SPEED, load),
            Size = Mathf.Lerp(IDLE_SIZE, FULL_SIZE, load),
            Alpha = Mathf.Lerp(IDLE_ALPHA, FULL_ALPHA, load)
        };

        /// <summary>
        /// 0 idling, 1 the engine labouring in first gear. Gaining speed is what loads it; a steady roll only a little.
        /// A shift up (a higher gear while gaining) sets the surge.
        /// </summary>
        public static float Load(float speed, float topSpeed, float boostMultiplier, float throttleInput, float accel,
            float acceleration, ref int lastGear, ref float surge)
        {
            float top = Mathf.Max(0.1f, topSpeed * boostMultiplier);
            float speed01 = Mathf.Clamp01(speed / top);
            float throttle = Mathf.Clamp01(throttleInput);

            float gearPosition = speed01 * GEARS;
            int gear = Mathf.Min(GEARS - 1, Mathf.FloorToInt(gearPosition));
            float rev = gearPosition - gear;

            // Gaining speed against what full throttle (boosted) gains: 1 flat out.
            float gaining = Mathf.Clamp01(accel / (acceleration * boostMultiplier * 0.6f)) * throttle;

            if (gear > lastGear && gaining > 0.2f)
                surge = SHIFT_SURGE;
            lastGear = gear;

            float lowGear = 1f - HIGH_GEAR_EASE * gear / (GEARS - 1f);
            float inGear = 1f - GEAR_EASE * rev;
            float pull = gaining * lowGear * inGear;

            float cruise = throttle * (CRUISE_LOAD + CRUISE_LOAD_FAST * speed01);
            return Mathf.Clamp01(Mathf.Max(pull, cruise) + surge);
        }

        /// <summary>Shift on the gas with the engine running: the engine at full chat.</summary>
        public static bool Boosting(bool running, bool boost, Vector2 input) => running && boost && input.sqrMagnitude > 0.01f;

        /// <summary>The boost's smoke multiplier going to <see cref="BOOST_SMOKE"/> or back to 1.</summary>
        public static float BoostSmoke(float current, bool boosting, float deltaTime) =>
            Smooth(current, boosting ? BOOST_SMOKE : 1f, deltaTime);

        /// <summary>Eases toward a target: up over <see cref="RISE_TIME"/>, down over <see cref="FALL_TIME"/>.</summary>
        public static float Smooth(float current, float target, float deltaTime)
        {
            float time = target > current ? RISE_TIME : FALL_TIME;
            return Mathf.Lerp(current, target, SpringUseCase.SmoothFactor(deltaTime, time));
        }

        /// <summary>The smoothed rate: a stopped engine cuts it at once.</summary>
        public static float SmoothRate(float current, float target, float deltaTime) =>
            target == 0f ? 0f : Smooth(current, target, deltaTime);

        /// <summary>Puffs a metre travelled: none with the engine off.</summary>
        public static float PerMetre(bool running, float boostSmoke) => running ? RATE_PER_METRE * boostSmoke : 0f;

        /// <summary>
        /// Voxel cubes a pipe owes this frame, the fraction carried to the next: the rate and the per-metre rate, scaled.
        /// </summary>
        public static int CubesToEmit(ref float carry, float rate, float deltaTime, float perMetre, float metres, float rateScale)
        {
            return TimerUseCase.TakeWhole(ref carry, (rate * deltaTime + perMetre * metres) * rateScale);
        }

        /// <summary>The particle smoke's two colours at an alpha: dark, and the lighter one a touch fainter.</summary>
        public static void SmokeColours(float alpha, out Color dark, out Color light)
        {
            dark = SmokeDark;
            dark.a = alpha;
            light = SmokeLight;
            light.a = alpha * 0.7f;
        }

        /// <summary>The cube particles' two colours at an alpha times the opacity scale.</summary>
        public static void CubeColours(Color darkColour, Color lightColour, float alpha, float opacityScale, out Color dark, out Color light)
        {
            dark = darkColour;
            dark.a = Mathf.Clamp01(alpha * opacityScale);
            light = lightColour;
            light.a = dark.a;
        }
    }
}
