using GDF.ObjectPool.Internal;
using VContainer;
using VContainer.Unity;

namespace GDF.ObjectPool.Installers.VContainer
{
    /// <summary>
    /// Registers <see cref="IPoolService"/> in a VContainer scope, usually the scope of a level: the pools, their objects
    /// and the prefabs they loaded go away when the scope is disposed.
    /// </summary>
    public sealed class ObjectPoolVContainerInstaller : IInstaller
    {
        /// <inheritdoc />
        public void Install(IContainerBuilder builder)
        {
            builder
                .Register<PoolService>(Lifetime.Scoped)
                .As<IPoolService>();
        }
    }
}
