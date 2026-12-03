namespace GDF.ObjectPool
{
    /// <summary>
    /// A pooled object without spawn arguments. The root component of the prefab implements it; the object keeps no
    /// state between spawns, so every spawn starts clean and effects and sounds restart from the beginning.
    /// </summary>
    public interface IPoolable : IPooledObject
    {
        /// <summary>Called after the pool placed and activated the object: reset timers, state and subscriptions.</summary>
        public void OnSpawn();
    }
}
