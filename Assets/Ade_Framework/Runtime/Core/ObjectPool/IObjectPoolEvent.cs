namespace Ade_Framework
{
    public interface IObjectPoolEvent
    {
        void OnPoolInstantiate(PoolItem poolItem);

        void OnPoolSpawn(PoolItem poolItem);

        void OnPoolDespawn(PoolItem poolItem);
    }
}
