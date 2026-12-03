using Cysharp.Threading.Tasks;
using GDF.AddressableAssetLoader;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace GDF.ObjectPool.Internal
{
    /// <summary>Loads pool prefabs through the AddressableAssetLoader, one ownership per pool.</summary>
    internal sealed class AddressablePoolPrefabSource : AddressableAssetLoaderService<GameObject>, IPoolPrefabSource
    {
        public UniTask<GameObject> LoadAsync(AssetReferenceGameObject reference) => LoadAssetAsync(reference);

        public void Unload(AssetReferenceGameObject reference) => base.Unload(reference);
    }
}
