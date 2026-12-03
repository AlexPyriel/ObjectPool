namespace GDF.ObjectPool
{
    /// <summary>
    /// A pooled object that starts from the game's own arguments: a projectile's velocity and owner, an effect's color.
    /// The root component of the prefab implements it; the arguments arrive by reference, without boxing, on every spawn,
    /// also when a full pool restarts its oldest object.
    /// </summary>
    /// <typeparam name="TArgs">The game's struct of spawn arguments; one pool has one type.</typeparam>
    public interface IPoolable<TArgs> : IPooledObject
        where TArgs : struct
    {
        /// <summary>Called after the pool placed and activated the object: start from the arguments only.</summary>
        /// <param name="args">Arguments of this spawn.</param>
        public void OnSpawn(in TArgs args);
    }
}
