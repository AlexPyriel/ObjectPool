using UnityEngine;

namespace GDF.ObjectPool
{
    /// <summary>Where a spawned object appears: a world position and rotation, and an optional parent.</summary>
    public readonly struct SpawnPlace
    {
        private readonly Quaternion _rotation;

        /// <summary>Creates a place.</summary>
        /// <param name="position">World position.</param>
        /// <param name="rotation">World rotation; the default (all zero) value means no rotation.</param>
        /// <param name="parent">Parent while the object is out; <see langword="null"/> keeps it under the pools' root.</param>
        public SpawnPlace(Vector3 position, Quaternion rotation = default, Transform parent = null)
        {
            Position = position;
            _rotation = rotation;
            Parent = parent;
        }

        /// <summary>World position.</summary>
        public Vector3 Position { get; }

        /// <summary>World rotation; <see cref="Quaternion.identity"/> when none was given.</summary>
        public Quaternion Rotation => _rotation.x == 0f && _rotation.y == 0f && _rotation.z == 0f && _rotation.w == 0f ? Quaternion.identity : _rotation;

        /// <summary>Parent while the object is out, or <see langword="null"/>.</summary>
        public Transform Parent { get; }

        /// <summary>A place at a position, without rotation or parent.</summary>
        /// <param name="position">World position.</param>
        /// <returns>The place.</returns>
        public static SpawnPlace At(Vector3 position) => new(position);
    }
}
