using UnityEngine;

namespace GDF.ObjectPool.Tests.Support
{
    /// <summary>A pooled object with arguments that records what it heard.</summary>
    public sealed class TestProjectile : MonoBehaviour, IPoolable<Shot>
    {
        public float Speed;
        public int Owner;
        public int Spawns;
        public int Despawns;

        public void OnSpawn(in Shot args)
        {
            Speed = args.Speed;
            Owner = args.Owner;
            Spawns++;
        }

        public void OnDespawn() => Despawns++;
    }
}
