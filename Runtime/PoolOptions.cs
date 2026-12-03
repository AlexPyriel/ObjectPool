using System;

namespace GDF.ObjectPool
{
    /// <summary>Size of a pool and what it does when it runs out.</summary>
    public readonly struct PoolOptions
    {
        /// <summary>Grow factor of <see cref="Grow"/> when none is given.</summary>
        public const float DEFAULT_GROW_FACTOR = 0.5f;

        private PoolOptions(int capacity, EPoolOverflow overflow, float growFactor)
        {
            if (capacity < 1)
                throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "A pool needs at least one object.");

            if (growFactor < 0f)
                throw new ArgumentOutOfRangeException(nameof(growFactor), growFactor, "The grow factor cannot be negative.");

            Capacity = capacity;
            Overflow = overflow;
            GrowFactor = growFactor;
        }

        /// <summary>Objects the pool holds and warms up.</summary>
        public int Capacity { get; }

        /// <summary>What the pool does when every object is out.</summary>
        public EPoolOverflow Overflow { get; }

        /// <summary>Share of the size a growing pool adds, at least one object: <c>max(1, ceil(factor × size))</c>.</summary>
        public float GrowFactor { get; }

        /// <summary>A pool whose oldest object out restarts as the new one.</summary>
        /// <param name="capacity">Objects in the pool.</param>
        /// <returns>The options.</returns>
        public static PoolOptions RecycleOldest(int capacity) => new(capacity, EPoolOverflow.RecycleOldest, 0f);

        /// <summary>A pool that grows when it runs out.</summary>
        /// <param name="capacity">Objects in the pool at first.</param>
        /// <param name="growFactor">Share of the size each growth adds.</param>
        /// <returns>The options.</returns>
        public static PoolOptions Grow(int capacity, float growFactor = DEFAULT_GROW_FACTOR) => new(capacity, EPoolOverflow.Grow, growFactor);

        /// <summary>A pool that refuses when it runs out.</summary>
        /// <param name="capacity">Objects in the pool.</param>
        /// <returns>The options.</returns>
        public static PoolOptions Fixed(int capacity) => new(capacity, EPoolOverflow.Fixed, 0f);
    }
}
