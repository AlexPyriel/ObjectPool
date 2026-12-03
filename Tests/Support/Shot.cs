namespace GDF.ObjectPool.Tests.Support
{
    /// <summary>Spawn arguments of a test projectile.</summary>
    public readonly struct Shot
    {
        public Shot(float speed, int owner)
        {
            Speed = speed;
            Owner = owner;
        }

        public float Speed { get; }

        public int Owner { get; }
    }
}
