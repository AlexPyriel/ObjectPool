namespace GDF.ObjectPool
{
    /// <summary>What a pool does when every object is out and one more is asked for.</summary>
    public enum EPoolOverflow
    {
        /// <summary>The oldest object out restarts as the new one; for effects nobody misses when they end early.</summary>
        RecycleOldest = 0,

        /// <summary>The pool grows by its grow factor and logs a hint to raise its size; for objects the game cannot lose.</summary>
        Grow = 1,

        /// <summary>Nothing is handed out and an error is logged; for objects with a hard limit.</summary>
        Fixed = 2,
    }
}
