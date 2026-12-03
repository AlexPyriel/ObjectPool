namespace GDF.ObjectPool
{
    /// <summary>
    /// What every pooled object hears when it goes back to its pool, with or without spawn arguments. Implement
    /// <see cref="IPoolable"/> or <see cref="IPoolable{TArgs}"/>, which both extend it.
    /// </summary>
    public interface IPooledObject
    {
        /// <summary>Called before the pool deactivates the object: unsubscribe, stop particles and sounds.</summary>
        public void OnDespawn();
    }
}
