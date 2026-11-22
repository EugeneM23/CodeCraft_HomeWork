using System;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Game
{
    [Serializable]
    public sealed class Health
    {
        public event Action OnStateChanged;
        public event Action<int> OnHealthChanged;
        public event Action<int> OnMaxHealthChanged;
        public event Action OnHealthEmpty;

        [SerializeField, Min(0), MaxValue(nameof(max))]
        private int current;

        [SerializeField, Min(0)] private int max;

        public Health(int health, int max)
        {
            this.max = max;
            this.current = Math.Clamp(health, 0, this.max);
        }

        public int GetCurrent()
        {
            return this.current;
        }

        public int GetMax()
        {
            return this.max;
        }

        public bool IsEmpty()
        {
            return this.current == 0;
        }

        public bool IsFull()
        {
            return this.current == this.max;
        }

        public bool Exists()
        {
            return this.current > 0;
        }

        public float GetPercent()
        {
            return (float)this.current / this.max;
        }

        [Button, HideInEditorMode]
        public bool Add(int range)
        {
            if (range <= 0)
            {
                return false;
            }

            if (this.current == this.max)
            {
                return false;
            }

            this.current = Math.Min(this.current + range, this.max);
            this.OnStateChanged?.Invoke();
            this.OnHealthChanged?.Invoke(this.current);

            return true;
        }

        [Button, HideInEditorMode]
        public bool Reduce(int range) => this.Reduce(range, null);

        /// <summary>
        /// Reduces health and runs <paramref name="onReduced"/> once the new value is in place:
        /// after OnHealthChanged, before OnHealthEmpty. Not run when nothing changed.
        /// </summary>
        /// <remarks>
        /// OnHealthEmpty is where death starts, and DeathBehaviour disposes the entity from inside
        /// it, which empties every event the entity holds. Whatever has to hear about the blow
        /// itself — DamageUseCase's DamageTakenEvent — has to hear it here, or the killing blow
        /// reaches no one.
        /// </remarks>
        public bool Reduce(int range, Action onReduced) => Reduce(range, static done => done?.Invoke(), onReduced);

        /// <summary>
        /// <see cref="Reduce(int, Action)"/> with the callback's state passed in: a static lambda and a struct state
        /// make no closure, so a hit allocates nothing.
        /// </summary>
        public bool Reduce<TState>(int range, Action<TState> onReduced, TState state)
        {
            if (range < 0)
                throw new Exception($"Range can't be less than zero! Actual range {range}");

            if (this.current == 0)
                return false;

            if (range == 0)
                return false;

            this.current = Math.Max(0, this.current - range);
            this.OnStateChanged?.Invoke();
            this.OnHealthChanged?.Invoke(this.current);
            onReduced?.Invoke(state);

            if (this.current == 0)
                this.OnHealthEmpty?.Invoke();

            return true;
        }

        [Button, HideInEditorMode]
        public void SetCurrent(int health)
        {
            if (this.current == health)
            {
                return;
            }

            this.current = Math.Clamp(health, 0, this.max);
            this.OnStateChanged?.Invoke();
            this.OnHealthChanged?.Invoke(this.current);

            if (this.current == 0)
            {
                this.OnHealthEmpty?.Invoke();
            }
        }

        [Button, HideInEditorMode]
        public void SetMax(int maxHealth)
        {
            if (this.max == maxHealth)
            {
                return;
            }

            this.max = Math.Max(1, maxHealth);
            this.OnMaxHealthChanged?.Invoke(this.max);

            int newHealth = Math.Min(this.current, this.max);
            if (newHealth != this.current)
            {
                this.current = newHealth;
                this.OnHealthChanged?.Invoke(newHealth);
            }

            this.OnStateChanged?.Invoke();
        }
    }
}