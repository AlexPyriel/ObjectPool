using System.Collections;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using GDF.ObjectPool.Internal;
using GDF.ObjectPool.Tests.Support;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace GDF.ObjectPool.Tests.EditMode
{
    /// <summary>Spawning with and without arguments, the three overflows, returns, warm-up and the Addressables path.</summary>
    public sealed class PoolServiceTests
    {
        private const string SPARKS = "sparks";
        private const string SHOTS = "shots";

        private PoolService _pools;
        private TestSpark _spark;
        private TestProjectile _projectile;

        [SetUp]
        public void SetUp()
        {
            _pools = new PoolService();
            _spark = new GameObject("spark-template").AddComponent<TestSpark>();
            _projectile = new GameObject("projectile-template").AddComponent<TestProjectile>();
        }

        [TearDown]
        public void TearDown()
        {
            _pools.Dispose();
            Object.DestroyImmediate(_spark.gameObject);
            Object.DestroyImmediate(_projectile.gameObject);
        }

        [Test]
        public void Spawn_PlacesActivatesAndCallsOnSpawn()
        {
            _pools.Register(SPARKS, _spark, PoolOptions.Fixed(2));
            Vector3 position = new(1f, 2f, 3f);

            TestSpark spark = _pools.Spawn<TestSpark>(SPARKS, SpawnPlace.At(position));

            Assert.That(spark, Is.Not.SameAs(_spark), "The template is never handed out.");
            Assert.That(spark.gameObject.activeSelf, Is.True);
            Assert.That(spark.transform.position, Is.EqualTo(position));
            Assert.That(spark.Spawns, Is.EqualTo(1));
        }

        [Test]
        public void SpawnWithArgs_PassesTheGamesStruct()
        {
            _pools.Register(SHOTS, _projectile, PoolOptions.Fixed(1));

            TestProjectile shot = _pools.Spawn<TestProjectile, Shot>(SHOTS, SpawnPlace.At(Vector3.zero), new Shot(12f, 7));

            Assert.That(shot.Speed, Is.EqualTo(12f));
            Assert.That(shot.Owner, Is.EqualTo(7));
        }

        [Test]
        public void WrongArguments_AreRefused()
        {
            _pools.Register(SHOTS, _projectile, PoolOptions.Fixed(1));
            _pools.Register(SPARKS, _spark, PoolOptions.Fixed(1));

            LogAssert.Expect(LogType.Error, "[GDF.ObjectPool] Pool 'shots' spawns with Shot; call Spawn<TestProjectile, Shot>.");
            Assert.That(_pools.Spawn<TestProjectile>(SHOTS, default), Is.Null);
            LogAssert.Expect(LogType.Error, "[GDF.ObjectPool] No pool 'sparks' of TestProjectile.");
            Assert.That(_pools.Spawn<TestProjectile, Shot>(SPARKS, default, new Shot()), Is.Null);
        }

        [Test]
        public void RecycleOldest_RestartsTheOldestWithTheNewArguments()
        {
            _pools.Register(SHOTS, _projectile, PoolOptions.RecycleOldest(2));
            TestProjectile first = _pools.Spawn<TestProjectile, Shot>(SHOTS, default, new Shot(1f, 1));
            TestProjectile second = _pools.Spawn<TestProjectile, Shot>(SHOTS, default, new Shot(2f, 2));

            TestProjectile third = _pools.Spawn<TestProjectile, Shot>(SHOTS, default, new Shot(3f, 3));

            Assert.That(third, Is.SameAs(first));
            Assert.That(first.Despawns, Is.EqualTo(1));
            Assert.That(first.Owner, Is.EqualTo(3));
            Assert.That(_pools.Spawn<TestProjectile, Shot>(SHOTS, default, new Shot(4f, 4)), Is.SameAs(second), "The next oldest goes next.");
        }

        [Test]
        public void Grow_AddsByTheFactorAndCounts()
        {
            _pools.Register(SPARKS, _spark, PoolOptions.Grow(2, 0.5f));
            LogAssert.ignoreFailingMessages = true;

            for (int i = 0; i < 3; i++)
                _pools.Spawn<TestSpark>(SPARKS, default);

            Assert.That(_pools.TryGetStats(SPARKS, out PoolStats stats), Is.True);
            Assert.That(stats.Capacity, Is.EqualTo(3));
            Assert.That(stats.Growths, Is.EqualTo(1));
            Assert.That(stats.Active, Is.EqualTo(3));
        }

        [Test]
        public void Fixed_RefusesWhenExhausted()
        {
            _pools.Register(SPARKS, _spark, PoolOptions.Fixed(1));
            _pools.Spawn<TestSpark>(SPARKS, default);

            LogAssert.Expect(LogType.Error, "[GDF.ObjectPool] Fixed pool 'sparks' is exhausted (1); nothing is spawned.");
            Assert.That(_pools.Spawn<TestSpark>(SPARKS, default), Is.Null);
        }

        [Test]
        public void Despawn_ReturnsUnderTheRoot_AndASecondReturnIsIgnored()
        {
            _pools.Register(SPARKS, _spark, PoolOptions.Fixed(1));
            Transform parent = new GameObject("parent").transform;
            try
            {
                TestSpark spark = _pools.Spawn<TestSpark>(SPARKS, new SpawnPlace(Vector3.zero, Quaternion.identity, parent));
                Assert.That(spark.transform.parent, Is.SameAs(parent));

                _pools.Despawn(spark);

                Assert.That(spark.gameObject.activeSelf, Is.False);
                Assert.That(spark.transform.parent, Is.SameAs(_pools.Root));
                Assert.That(spark.Despawns, Is.EqualTo(1));
                LogAssert.Expect(LogType.Error, $"[GDF.ObjectPool] {spark.name} of pool 'sparks' is already in the pool (returned twice); ignored.");
                _pools.Despawn(spark);
                Assert.That(spark.Despawns, Is.EqualTo(1));
            }
            finally
            {
                Object.DestroyImmediate(parent.gameObject);
            }
        }

        [Test]
        public void ObjectDestroyedOutside_IsReplaced()
        {
            _pools.Register(SPARKS, _spark, PoolOptions.Fixed(1));
            TestSpark spark = _pools.Spawn<TestSpark>(SPARKS, default);
            Object.DestroyImmediate(spark.gameObject);
            LogAssert.ignoreFailingMessages = true;

            _pools.Despawn(spark);
            TestSpark replacement = _pools.Spawn<TestSpark>(SPARKS, default);

            Assert.That(replacement, Is.Not.Null);
            Assert.That(_pools.TryGetStats(SPARKS, out PoolStats stats) && stats.Created == 2, Is.True);
        }

        [Test]
        public void DespawnAll_ReturnsEveryObjectOut()
        {
            _pools.Register(SPARKS, _spark, PoolOptions.Fixed(3));
            List<TestSpark> sparks = new();
            for (int i = 0; i < 3; i++)
                sparks.Add(_pools.Spawn<TestSpark>(SPARKS, default));

            _pools.DespawnAll();

            Assert.That(sparks.TrueForAll(spark => !spark.gameObject.activeSelf && spark.Despawns == 1), Is.True);
            Assert.That(_pools.TryGetStats(SPARKS, out PoolStats stats) && stats.Active == 0, Is.True);
        }

        [UnityTest]
        public IEnumerator PrewarmAsync_KeepsThePerFrameBudget() => UniTask.ToCoroutine(async () =>
        {
            _pools.Register(SPARKS, _spark, PoolOptions.Fixed(5));
            _pools.Register(SHOTS, _projectile, PoolOptions.Fixed(3));
            List<float> reports = new();

            await _pools.PrewarmAsync(3, new SyncProgress(reports));

            Assert.That(_pools.TryGetStats(SPARKS, out PoolStats sparks) && sparks.Created == 5, Is.True);
            Assert.That(_pools.TryGetStats(SHOTS, out PoolStats shots) && shots.Created == 3, Is.True);
            Assert.That(reports, Is.EqualTo(new[] { 3f / 8f, 5f / 8f, 6f / 8f, 1f, 1f }));
        });

        [Test]
        public void WarmPool_SpawnsAndDespawnsWithoutAllocation()
        {
            _pools.Register(SHOTS, _projectile, PoolOptions.RecycleOldest(2));
            _pools.Prewarm(SHOTS, 2);
            TestDelegate cycle = () =>
            {
                TestProjectile shot = _pools.Spawn<TestProjectile, Shot>(SHOTS, SpawnPlace.At(Vector3.one), new Shot(1f, 1));
                _pools.Despawn(shot);
            };
            cycle();

            Assert.That(cycle, Is.Not.AllocatingGCMemory());
        }

        [UnityTest]
        public IEnumerator RegisterAsync_TakesTheRootComponent_AndUnloadsOnDispose() => UniTask.ToCoroutine(async () =>
        {
            FakePrefabSource source = new(_spark.gameObject);
            _pools.UsePrefabSourceForTests(source);
            AssetReferenceGameObject reference = new("0123456789abcdef0123456789abcdef");

            await _pools.RegisterAsync<TestSpark>(SPARKS, reference, PoolOptions.Fixed(1));
            TestSpark spark = _pools.Spawn<TestSpark>(SPARKS, default);
            _pools.Dispose();

            Assert.That(spark == null, Is.True, "Disposing destroys the pooled objects.");
            Assert.That(source.Unloaded, Is.EqualTo(new[] { reference }));
            Assert.That(source.Disposed, Is.True);
        });

        [Test]
        public void Register_RejectsATakenId()
        {
            _pools.Register(SPARKS, _spark, PoolOptions.Fixed(1));

            Assert.Throws<System.ArgumentException>(() => _pools.Register(SPARKS, _spark, PoolOptions.Fixed(1)));
        }

        // Progress<T> reports through the synchronization context; the test needs the values at once.
        private sealed class SyncProgress : System.IProgress<float>
        {
            private readonly List<float> _values;

            public SyncProgress(List<float> values) => _values = values;

            public void Report(float value) => _values.Add(value);
        }
    }
}
