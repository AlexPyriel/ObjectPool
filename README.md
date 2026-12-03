# GDF Object Pool

Prefab pools for Unity. A pool hands out copies of a prefab under a string ID and takes them back; the game passes its
own spawn arguments as a struct, without boxing. Pools warm up behind a loading screen within a per-frame budget, load
their prefabs from Addressables, and spawn and return without allocation once warm.

Package name: `com.gdf.object-pool`
Assembly names: `GDF.ObjectPool`, `GDF.ObjectPool.Installers.VContainer`

## Features

- `IPoolService`: `Register` a prefab's component, or `RegisterAsync` an Addressables prefab through
  `com.gdf.addressable-asset-loader`; the prefab stays a template and is never handed out.
- `Spawn<T>(id, place)` for objects without arguments, `Spawn<T, TArgs>(id, place, args)` for objects that start from
  the game's struct: `IPoolable<TArgs>.OnSpawn(in TArgs)` receives it by reference, also when a full pool restarts its
  oldest object. A `SpawnPlace` sets the position, rotation and an optional parent.
- Three overflow modes: `RecycleOldest` (the oldest object out restarts as the new one), `Grow(factor)` (the pool grows
  and logs a hint) and `Fixed` (nothing is handed out).
- `Prewarm` and `PrewarmAsync` fill the pools with at most a given number of objects a frame, across all pools, and
  report progress.
- `Despawn` returns an object under the pools' root; `DespawnAll` returns every object out at the end of a level.
- A second return, a spawn with the wrong argument type and an object destroyed outside the pool are logged and
  handled without exceptions. `TryGetStats` gives active, size, created and growths per pool.
- Spawning, returning and recycling allocate nothing once a pool is warm.

## Requirements

- Unity `6000.0+`
- `com.gdf.addressable-asset-loader` `3.0.1+`, `com.unity.addressables`, `com.cysharp.unitask`
- `jp.hadashikick.vcontainer` for the bundled installer

## Installation (UPM via Git)

Add the package and its git-hosted dependencies to `Packages/manifest.json`. Package Manager reads only version
numbers from a package's own `dependencies`, so it cannot fetch git-hosted ones by itself; skip lines the project
already has:

```json
"com.gdf.object-pool": "https://github.com/AlexPyriel/ObjectPool.git#v1.0.0",
"com.gdf.addressable-asset-loader": "https://github.com/AlexPyriel/AddressableAssetLoader.git#v3.0.1",
"com.cysharp.unitask": "https://github.com/Cysharp/UniTask.git?path=src/UniTask/Assets/Plugins/UniTask#2.5.11"
```

For development tracking (not recommended for production), use `#main` instead of a tag.

## Usage

### 1. Register and warm up

Register the pools of a level in its scope and fill them behind the loading screen:

```csharp
new ObjectPoolVContainerInstaller().Install(builder);

await _pools.RegisterAsync<Projectile>("shots", _shotPrefab, PoolOptions.Grow(32));
_pools.Register("sparks", _sparkPrefab, PoolOptions.RecycleOldest(16));
await _pools.PrewarmAsync(perFrame: 8, progress, cancellationToken);
```

### 2. Spawn with arguments

```csharp
public readonly struct Shot
{
    public Shot(Vector3 velocity, int owner) { Velocity = velocity; Owner = owner; }
    public Vector3 Velocity { get; }
    public int Owner { get; }
}

public sealed class Projectile : MonoBehaviour, IPoolable<Shot>
{
    public void OnSpawn(in Shot args) { /* start from the arguments only */ }
    public void OnDespawn() { /* stop trails and sounds */ }
}

Projectile shot = _pools.Spawn<Projectile, Shot>("shots", new SpawnPlace(muzzle.position, muzzle.rotation), new Shot(velocity, ownerId));
```

One pool has one argument type: the one its prefab's root component implements.

### 3. Spawn without arguments

```csharp
Spark spark = _pools.Spawn<Spark>("sparks", SpawnPlace.At(hit.point));   // Spark : IPoolable, or any component
```

### 4. Return

```csharp
_pools.Despawn(shot);
_pools.DespawnAll();   // at the end of a level: every object hears OnDespawn
```

## Overflow

| Mode | When every object is out | For |
|---|---|---|
| `RecycleOldest(n)` | the oldest object out restarts as the new one | effects nobody misses when they end early |
| `Grow(n, factor)` | the pool adds `max(1, ceil(factor × size))` objects and logs a hint to raise its size | objects the game cannot lose |
| `Fixed(n)` | nothing is handed out, an error is logged | objects with a hard limit |

## Lifetime

The pools' root is created in the scene that is active at the first registration and goes away with it. Disposing the
service (the end of its scope) destroys every pooled object without `OnDespawn` and unloads the prefabs it loaded;
call `DespawnAll` before when the objects must hear it.

## Using with Zenject / Reflex

The package ships only a VContainer installer. Other containers bind the public type:

```csharp
Container.Bind<IPoolService>().To<GDF.ObjectPool.Internal.PoolService>().AsSingle();
```

```csharp
builder.AddSingleton(typeof(GDF.ObjectPool.Internal.PoolService), typeof(IPoolService));
```

## Assembly Definition Notes

- `GDF.ObjectPool` — the service, options and contracts.
- `GDF.ObjectPool.Installers.VContainer` — the installer; compiles only when `jp.hadashikick.vcontainer` is installed.

## License

MIT. See `LICENSE.md`.
