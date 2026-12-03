using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace GDF.ObjectPool.Internal
{
    /// <summary>Where addressable prefabs of pools come from: the AddressableAssetLoader in a game, a fake in tests.</summary>
    internal interface IPoolPrefabSource
    {
        public UniTask<GameObject> LoadAsync(AssetReferenceGameObject reference);

        public void Unload(AssetReferenceGameObject reference);

        public void Dispose();
    }
}
