using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GDF.ObjectPool.Internal
{
    /// <summary>
    /// One pool of a prefab's component. Objects live in slot arrays: free slots on a stack, objects out in a list linked
    /// through the slots in spawn order, so taking, returning and finding the oldest are O(1) and allocate nothing. An
    /// object destroyed outside the pool loses its slot and is replaced by a new one.
    /// </summary>
    internal sealed class ComponentPool
    {
        private const string LOG_PREFIX = "[GDF.ObjectPool]";
        private const int NONE = -1;

        private readonly Component _prefab;
        private readonly Transform _root;
        private readonly Action<Component, ComponentPool> _onCreated;
        private readonly Dictionary<Component, int> _slotOf = new();
        private readonly EPoolOverflow _overflow;
        private readonly float _growFactor;

        private Component[] _items = new Component[0];
        private IPooledObject[] _hooks = new IPooledObject[0];
        private bool[] _out = new bool[0];
        private int[] _prev = new int[0];
        private int[] _next = new int[0];
        private int[] _free = new int[0];
        private int _freeCount;
        private int _slots;
        private int _alive;
        private int _oldest = NONE;
        private int _newest = NONE;

        public ComponentPool(string id, Component prefab, Transform root, PoolOptions options, Action<Component, ComponentPool> onCreated)
        {
            Id = id;
            _prefab = prefab;
            _root = root;
            _onCreated = onCreated;
            _overflow = options.Overflow;
            _growFactor = options.GrowFactor;
            Capacity = options.Capacity;
            ComponentType = prefab.GetType();
            ArgsType = ArgsTypeOf(ComponentType);
            EnsureSlots(Capacity);
        }

        public string Id { get; }

        /// <summary>Type of the pooled component; a spawn asks for this type or a base of it.</summary>
        public Type ComponentType { get; }

        /// <summary>Spawn arguments of <see cref="IPoolable{TArgs}"/>, or <see langword="null"/> for a pool without arguments.</summary>
        public Type ArgsType { get; }

        public int Capacity { get; private set; }

        public int Active { get; private set; }

        public int Created => _slots;

        public int Growths { get; private set; }

        /// <summary>The prefab asset this pool loaded itself, unloaded with the pool; <see langword="null"/> for a given prefab.</summary>
        public object LoadedFrom { get; set; }

        public int Prewarm(int maxCount)
        {
            int count = Mathf.Min(maxCount, Capacity - _alive);
            for (int i = 0; i < count; i++)
                PushFree(Create());

            return Mathf.Max(0, count);
        }

        public int Missing => Mathf.Max(0, Capacity - _alive);

        /// <summary>Takes a slot for a spawn: a free one, the oldest out (restarted), a new one after growth, or none.</summary>
        /// <param name="slot">The slot.</param>
        /// <param name="recycled">Whether the slot was already out and only restarts.</param>
        /// <returns><see langword="false"/> when a fixed pool is exhausted.</returns>
        public bool TryTake(out int slot, out bool recycled)
        {
            recycled = false;
            if (Active >= Capacity)
            {
                switch (_overflow)
                {
                    case EPoolOverflow.RecycleOldest:
                        slot = _oldest;
                        if (_items[slot] != null)
                        {
                            recycled = true;
                            _hooks[slot]?.OnDespawn();
                            Unlink(slot);
                            Link(slot);
                            return true;
                        }

                        Debug.LogError($"{LOG_PREFIX} The oldest object of pool '{Id}' was destroyed outside the pool; it is dropped.");
                        Drop(slot);
                        break;
                    case EPoolOverflow.Grow:
                        Grow();
                        break;
                    default:
                        Debug.LogError($"{LOG_PREFIX} Fixed pool '{Id}' is exhausted ({Capacity}); nothing is spawned.");
                        slot = NONE;
                        return false;
                }
            }

            slot = TakeFree();
            Link(slot);
            _out[slot] = true;
            Active++;
            return true;
        }

        /// <summary>Places and activates the object of a taken slot.</summary>
        public Component Show(int slot, in SpawnPlace place)
        {
            Component item = _items[slot];
            Transform transform = item.transform;
            if (place.Parent != null && transform.parent != place.Parent)
                transform.SetParent(place.Parent, false);

            transform.SetPositionAndRotation(place.Position, place.Rotation);
            if (!item.gameObject.activeSelf)
                item.gameObject.SetActive(true);

            return item;
        }

        public IPooledObject HookOf(int slot) => _hooks[slot];

        public bool TrySlotOf(Component item, out int slot) => _slotOf.TryGetValue(item, out slot);

        public bool IsOut(int slot) => _out[slot];

        /// <summary>Returns an object that is out.</summary>
        public void Return(int slot)
        {
            Component item = _items[slot];
            Unlink(slot);
            _out[slot] = false;
            Active--;
            _hooks[slot]?.OnDespawn();
            item.gameObject.SetActive(false);
            if (item.transform.parent != _root)
                item.transform.SetParent(_root, false);

            PushFree(slot);
        }

        /// <summary>Forgets an object destroyed outside the pool.</summary>
        public void Drop(int slot)
        {
            if (_out[slot])
            {
                Unlink(slot);
                _out[slot] = false;
                Active--;
            }

            _slotOf.Remove(_items[slot]);
            _items[slot] = null;
            _hooks[slot] = null;
            _alive--;
        }

        /// <summary>Returns every object out, oldest first.</summary>
        public void ReturnAll(List<int> scratch)
        {
            scratch.Clear();
            for (int slot = _oldest; slot != NONE; slot = _next[slot])
                scratch.Add(slot);

            foreach (int slot in scratch)
            {
                if (_items[slot] == null)
                    Drop(slot);
                else
                    Return(slot);
            }
        }

        private void Grow()
        {
            int added = Mathf.Max(1, Mathf.CeilToInt(_growFactor * Capacity));
            int before = Capacity;
            Capacity += added;
            Growths++;
            EnsureSlots(Capacity);
            Prewarm(added);
            Debug.LogWarning($"{LOG_PREFIX} Pool '{Id}' grew {before} → {Capacity}; raise its size so it does not grow during play.");
        }

        private int TakeFree()
        {
            while (_freeCount > 0)
            {
                int slot = _free[--_freeCount];
                if (_items[slot] != null)
                    return slot;

                Debug.LogError($"{LOG_PREFIX} An object of pool '{Id}' was destroyed outside the pool; a new one is created.");
                Drop(slot);
            }

            return Create();
        }

        private int Create()
        {
            Component item = Object.Instantiate(_prefab, _root);
            item.gameObject.SetActive(false);
            EnsureSlots(_slots + 1);
            int slot = _slots++;
            _items[slot] = item;
            _hooks[slot] = item as IPooledObject;
            _prev[slot] = NONE;
            _next[slot] = NONE;
            _slotOf[item] = slot;
            _alive++;
            _onCreated(item, this);
            return slot;
        }

        private void PushFree(int slot)
        {
            EnsureSlots(_freeCount + 1);
            _free[_freeCount++] = slot;
        }

        private void EnsureSlots(int count)
        {
            if (count <= _items.Length)
                return;

            int size = Mathf.Max(count, _items.Length * 2);
            Array.Resize(ref _items, size);
            Array.Resize(ref _hooks, size);
            Array.Resize(ref _out, size);
            Array.Resize(ref _prev, size);
            Array.Resize(ref _next, size);
            Array.Resize(ref _free, size);
        }

        private void Link(int slot)
        {
            _prev[slot] = _newest;
            _next[slot] = NONE;
            if (_newest != NONE)
                _next[_newest] = slot;
            else
                _oldest = slot;

            _newest = slot;
        }

        private void Unlink(int slot)
        {
            int prev = _prev[slot];
            int next = _next[slot];
            if (prev != NONE)
                _next[prev] = next;
            else
                _oldest = next;

            if (next != NONE)
                _prev[next] = prev;
            else
                _newest = prev;

            _prev[slot] = NONE;
            _next[slot] = NONE;
        }

        private static Type ArgsTypeOf(Type componentType)
        {
            foreach (Type contract in componentType.GetInterfaces())
            {
                if (contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IPoolable<>))
                    return contract.GetGenericArguments()[0];
            }

            return null;
        }
    }
}
