# Changelog

## [1.0.0] - 2026-12-03

First release: prefab pools with typed spawn arguments, three overflow modes, warm-up with a per-frame budget and
prefabs from Addressables.

### Added

- `IPoolService`: `Register` and `RegisterAsync` (Addressables through com.gdf.addressable-asset-loader), `Spawn<T>`
  and `Spawn<T, TArgs>` with a `SpawnPlace`, `Despawn`, `DespawnAll`, `Prewarm` and `PrewarmAsync` with a per-frame
  budget, `TryGetStats`.
- `IPoolable` and `IPoolable<TArgs>`: the game's struct of arguments arrives by reference, without boxing, also when
  a full pool restarts its oldest object.
- `PoolOptions`: `RecycleOldest`, `Grow(factor)` and `Fixed`.
- A second return, a wrong argument type and an object destroyed outside the pool are logged and handled; a warm
  pool spawns and returns without allocation. VContainer installer.
