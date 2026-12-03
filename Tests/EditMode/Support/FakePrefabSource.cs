using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using GDF.ObjectPool.Internal;
using GDF.ObjectPool.Tests.Support;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace GDF.ObjectPool.Tests.EditMode
{
    /// <summary>Hands out one prefab for any reference and counts loads and unloads.</summary>
    internal sealed class FakePrefabSource : IPoolPrefabSource
    {
        private readonly GameObject _prefab;

        public FakePrefabSource(GameObject prefab) => _prefab = prefab;

        public List<AssetReferenceGameObject> Unloaded { get; } = new();

        public bool Disposed { get; private set; }

        public UniTask<GameObject> LoadAsync(AssetReferenceGameObject reference) => UniTask.FromResult(_prefab);

        public void Unload(AssetReferenceGameObject reference) => Unloaded.Add(reference);

        public void Dispose() => Disposed = true;
    }
}
