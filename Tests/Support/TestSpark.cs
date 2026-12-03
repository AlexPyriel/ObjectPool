using UnityEngine;

namespace GDF.ObjectPool.Tests.Support
{
    /// <summary>A pooled object without arguments that counts its spawns.</summary>
    public sealed class TestSpark : MonoBehaviour, IPoolable
    {
        public int Spawns;
        public int Despawns;

        public void OnSpawn() => Spawns++;

        public void OnDespawn() => Despawns++;
    }
}
