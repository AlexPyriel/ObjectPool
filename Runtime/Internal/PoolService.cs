using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Scripting;
using Object = UnityEngine.Object;

namespace GDF.ObjectPool.Internal
{
    /// <summary>
    /// Default <see cref="IPoolService"/>. Every created object is mapped to its pool and slot once, so returning needs
    /// no <c>GetComponent</c>. Spawning, returning and recycling allocate nothing once a pool is warm. Disposing destroys
    /// every object and the pools' root and unloads the prefabs the service loaded.
    /// </summary>
    public sealed class PoolService : IPoolService
    {
        private const string LOG_PREFIX = "[GDF.ObjectPool]";
        private const string ROOT_NAME = "[GDF.ObjectPool] Pools";

        private readonly Dictionary<string, ComponentPool> _pools = new(StringComparer.Ordinal);
        private readonly Dictionary<Component, ComponentPool> _owners = new();
        private readonly List<string> _ids = new();
        private readonly List<int> _scratch = new();
        private readonly Action<Component, ComponentPool> _onCreated;
        private IPoolPrefabSource _prefabs;
        private GameObject _root;
        private bool _disposed;

        /// <summary>Creates an empty service.</summary>
        [Preserve]
        public PoolService()
        {
            _onCreated = (item, pool) => _owners[item] = pool;
        }

        /// <inheritdoc />
        public IReadOnlyList<string> PoolIds => _ids;

        /// <inheritdoc />
        public void Register<T>(string id, T prefab, PoolOptions options) where T : Component
        {
            if (prefab == null)
                throw new ArgumentNullException(nameof(prefab));

            Add(id, prefab, options);
        }

        /// <inheritdoc />
        public async UniTask RegisterAsync<T>(string id, AssetReferenceGameObject prefab, PoolOptions options, CancellationToken cancellationToken = default)
            where T : Component
        {
            if (prefab == null)
                throw new ArgumentNullException(nameof(prefab));

            CheckId(id);
            _prefabs ??= new AddressablePoolPrefabSource();
            GameObject loaded = await _prefabs.LoadAsync(prefab);
            if (cancellationToken.IsCancellationRequested || _disposed)
            {
                _prefabs?.Unload(prefab);
                cancellationToken.ThrowIfCancellationRequested();
                return;
            }

            if (loaded == null || !loaded.TryGetComponent(out T component))
            {
                _prefabs.Unload(prefab);
                throw new InvalidOperationException(loaded == null
                    ? $"Prefab of pool '{id}' failed to load."
                    : $"Prefab '{loaded.name}' of pool '{id}' has no {typeof(T).Name} at its root.");
            }

            Add(id, component, options).LoadedFrom = prefab;
        }

        /// <inheritdoc />
        public int Prewarm(string id, int maxCount) =>
            id != null && _pools.TryGetValue(id, out ComponentPool pool) ? pool.Prewarm(maxCount) : 0;

        /// <inheritdoc />
        public async UniTask PrewarmAsync(int perFrame, IProgress<float> progress = null, CancellationToken cancellationToken = default)
        {
            perFrame = Mathf.Max(1, perFrame);
            int total = 0;
            foreach (string id in _ids)
                total += _pools[id].Missing;

            int created = 0;
            int budget = perFrame;
            foreach (string id in _ids)
            {
                ComponentPool pool = _pools[id];
                int made;
                while ((made = pool.Prewarm(budget)) > 0)
                {
                    created += made;
                    budget -= made;
                    progress?.Report(total == 0 ? 1f : (float)created / total);
                    if (budget > 0)
                        continue;

                    await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
                    budget = perFrame;
                }
            }

            progress?.Report(1f);
        }

        /// <inheritdoc />
        public T Spawn<T>(string id, in SpawnPlace place) where T : Component
        {
            ComponentPool pool = Find<T>(id);
            if (pool == null)
                return null;

            if (pool.ArgsType != null)
            {
                Debug.LogError($"{LOG_PREFIX} Pool '{id}' spawns with {pool.ArgsType.Name}; call Spawn<{typeof(T).Name}, {pool.ArgsType.Name}>.");
                return null;
            }

            if (!pool.TryTake(out int slot, out _))
                return null;

            T item = (T)pool.Show(slot, place);
            (pool.HookOf(slot) as IPoolable)?.OnSpawn();
            return item;
        }

        /// <inheritdoc />
        public T Spawn<T, TArgs>(string id, in SpawnPlace place, in TArgs args) where T : Component, IPoolable<TArgs> where TArgs : struct
        {
            ComponentPool pool = Find<T>(id);
            if (pool == null)
                return null;

            if (pool.ArgsType != typeof(TArgs))
            {
                string expected = pool.ArgsType == null ? "no arguments" : pool.ArgsType.Name;
                Debug.LogError($"{LOG_PREFIX} Pool '{id}' spawns with {expected}, not {typeof(TArgs).Name}.");
                return null;
            }

            if (!pool.TryTake(out int slot, out _))
                return null;

            T item = (T)pool.Show(slot, place);
            item.OnSpawn(args);
            return item;
        }

        /// <inheritdoc />
        public void Despawn(Component instance)
        {
            if (ReferenceEquals(instance, null))
            {
                Debug.LogError($"{LOG_PREFIX} Despawn of a null object is ignored.");
                return;
            }

            if (!_owners.TryGetValue(instance, out ComponentPool pool) || !pool.TrySlotOf(instance, out int slot))
            {
                Debug.LogError($"{LOG_PREFIX} {Describe(instance)} did not come from a pool; ignored.");
                return;
            }

            if (instance == null)
            {
                // Destroyed while out: forget it, the pool creates a new one later.
                pool.Drop(slot);
                _owners.Remove(instance);
                Debug.LogError($"{LOG_PREFIX} An object of pool '{pool.Id}' was destroyed outside the pool; it is dropped.");
                return;
            }

            if (!pool.IsOut(slot))
            {
                Debug.LogError($"{LOG_PREFIX} {instance.name} of pool '{pool.Id}' is already in the pool (returned twice); ignored.");
                return;
            }

            pool.Return(slot);
        }

        /// <inheritdoc />
        public void DespawnAll()
        {
            foreach (string id in _ids)
                _pools[id].ReturnAll(_scratch);

            _scratch.Clear();
        }

        /// <inheritdoc />
        public bool TryGetStats(string id, out PoolStats stats)
        {
            if (id == null || !_pools.TryGetValue(id, out ComponentPool pool))
            {
                stats = default;
                return false;
            }

            stats = new PoolStats(pool.Active, pool.Capacity, pool.Created, pool.Growths);
            return true;
        }

        /// <summary>
        /// Destroys every pooled object and the pools' root, without <c>OnDespawn</c>: the scene may already be going.
        /// Call <see cref="DespawnAll"/> before when the objects must hear it.
        /// </summary>
        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            foreach (string id in _ids)
            {
                if (_pools[id].LoadedFrom is AssetReferenceGameObject reference)
                    _prefabs?.Unload(reference);
            }

            _prefabs?.Dispose();
            _pools.Clear();
            _ids.Clear();
            _owners.Clear();
            if (_root != null)
            {
                if (Application.isPlaying)
                    Object.Destroy(_root);
                else
                    Object.DestroyImmediate(_root);
            }

            _root = null;
        }

        /// <summary>Replaces the Addressables source of prefabs, for tests.</summary>
        internal void UsePrefabSourceForTests(IPoolPrefabSource source) => _prefabs = source;

        /// <summary>The pools' root, for tests.</summary>
        internal Transform Root => _root != null ? _root.transform : null;

        private ComponentPool Add(string id, Component prefab, PoolOptions options)
        {
            CheckId(id);
            if (_disposed)
                throw new ObjectDisposedException(nameof(PoolService));

            if (_root == null)
                _root = new GameObject(ROOT_NAME);

            ComponentPool pool = new(id, prefab, _root.transform, options, _onCreated);
            _pools.Add(id, pool);
            _ids.Add(id);
            return pool;
        }

        private void CheckId(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("A pool needs an ID.", nameof(id));

            if (_pools.ContainsKey(id))
                throw new ArgumentException($"Pool '{id}' is already registered.", nameof(id));
        }

        private ComponentPool Find<T>(string id) where T : Component
        {
            if (id != null && _pools.TryGetValue(id, out ComponentPool pool) && typeof(T).IsAssignableFrom(pool.ComponentType))
                return pool;

            Debug.LogError($"{LOG_PREFIX} No pool '{id}' of {typeof(T).Name}.");
            return null;
        }

        private static string Describe(Component instance) => instance == null ? "A destroyed object" : instance.name;
    }
}
