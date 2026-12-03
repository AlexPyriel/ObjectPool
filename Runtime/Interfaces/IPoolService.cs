using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace GDF.ObjectPool
{
    /// <summary>
    /// Pools of prefabs, each under a string ID. The prefab stays a template and is never handed out. Once a pool is warm,
    /// spawning and despawning allocate nothing. The pools' root lives in the scene that was active at the first
    /// registration and goes away with it.
    /// </summary>
    public interface IPoolService : IDisposable
    {
        /// <summary>IDs of the registered pools, in registration order.</summary>
        public IReadOnlyList<string> PoolIds { get; }

        /// <summary>Registers a pool of a prefab's component; no object is created yet.</summary>
        /// <typeparam name="T">Root component the pool hands out; it may implement <see cref="IPoolable"/> or <see cref="IPoolable{TArgs}"/>.</typeparam>
        /// <param name="id">Pool ID.</param>
        /// <param name="prefab">Template the pool clones.</param>
        /// <param name="options">Size and overflow.</param>
        /// <exception cref="ArgumentException">The ID is empty or taken.</exception>
        public void Register<T>(string id, T prefab, PoolOptions options) where T : Component;

        /// <summary>Loads a prefab from Addressables and registers a pool of its root component; the prefab unloads with the pool.</summary>
        /// <typeparam name="T">Root component the pool hands out.</typeparam>
        /// <param name="id">Pool ID.</param>
        /// <param name="prefab">Addressable prefab.</param>
        /// <param name="options">Size and overflow.</param>
        /// <param name="cancellationToken">Cancels the load.</param>
        /// <returns>Task that completes when the pool is registered.</returns>
        /// <exception cref="InvalidOperationException">The prefab failed to load or has no <typeparamref name="T"/> at its root.</exception>
        public UniTask RegisterAsync<T>(string id, AssetReferenceGameObject prefab, PoolOptions options, CancellationToken cancellationToken = default) where T : Component;

        /// <summary>Creates up to <paramref name="maxCount"/> objects of a pool while it is below its size.</summary>
        /// <param name="id">Pool ID.</param>
        /// <param name="maxCount">Most objects to create now.</param>
        /// <returns>Objects created; zero when the pool is full or unknown.</returns>
        public int Prewarm(string id, int maxCount);

        /// <summary>Fills every pool to its size behind a loading screen, creating at most <paramref name="perFrame"/> objects a frame in all.</summary>
        /// <param name="perFrame">Objects created per frame across all pools; at least one.</param>
        /// <param name="progress">Receives the share of objects created, 0–1.</param>
        /// <param name="cancellationToken">Cancels between frames.</param>
        /// <returns>Task that completes when every pool is full.</returns>
        public UniTask PrewarmAsync(int perFrame, IProgress<float> progress = null, CancellationToken cancellationToken = default);

        /// <summary>Hands out an object without arguments: placed, activated, then <see cref="IPoolable.OnSpawn"/>.</summary>
        /// <typeparam name="T">Component type the pool was registered with, or a base of it.</typeparam>
        /// <param name="id">Pool ID.</param>
        /// <param name="place">Where the object appears.</param>
        /// <returns>The object; <see langword="null"/> with an error when the pool is unknown, of another type, or fixed and exhausted.</returns>
        public T Spawn<T>(string id, in SpawnPlace place) where T : Component;

        /// <summary>Hands out an object with the game's arguments: placed, activated, then <see cref="IPoolable{TArgs}.OnSpawn"/>.</summary>
        /// <typeparam name="T">Component type the pool was registered with; it implements <see cref="IPoolable{TArgs}"/>.</typeparam>
        /// <typeparam name="TArgs">Spawn arguments of the pool.</typeparam>
        /// <param name="id">Pool ID.</param>
        /// <param name="place">Where the object appears.</param>
        /// <param name="args">Arguments of this spawn.</param>
        /// <returns>The object; <see langword="null"/> with an error when the pool is unknown, of another type, or fixed and exhausted.</returns>
        public T Spawn<T, TArgs>(string id, in SpawnPlace place, in TArgs args) where T : Component, IPoolable<TArgs> where TArgs : struct;

        /// <summary>Returns an object: <c>OnDespawn</c>, then deactivated under the pools' root. A second return is logged and ignored.</summary>
        /// <param name="instance">Object handed out by <c>Spawn</c>.</param>
        public void Despawn(Component instance);

        /// <summary>Returns every object out, each with <c>OnDespawn</c>; at the end of a level.</summary>
        public void DespawnAll();

        /// <summary>Counters of a pool.</summary>
        /// <param name="id">Pool ID.</param>
        /// <param name="stats">The counters; default when the pool is unknown.</param>
        /// <returns><see langword="true"/> when the pool exists.</returns>
        public bool TryGetStats(string id, out PoolStats stats);
    }
}
