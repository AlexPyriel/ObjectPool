namespace GDF.ObjectPool
{
    /// <summary>Counters of one pool, for a debug overlay or a performance bench.</summary>
    public readonly struct PoolStats
    {
        /// <summary>Creates the counters.</summary>
        public PoolStats(int active, int capacity, int created, int growths)
        {
            Active = active;
            Capacity = capacity;
            Created = created;
            Growths = growths;
        }

        /// <summary>Objects out now.</summary>
        public int Active { get; }

        /// <summary>Current size, growth included.</summary>
        public int Capacity { get; }

        /// <summary>Objects created so far, destroyed ones included.</summary>
        public int Created { get; }

        /// <summary>Times the pool grew.</summary>
        public int Growths { get; }
    }
}
