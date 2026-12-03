namespace BerserkIdle.Core
{
    /// <summary>
    /// Interface for pooled objects that need to reset or initialize state on spawn/despawn.
    /// </summary>
    public interface IPoolable
    {
        void OnSpawn();
        void OnDespawn();
    }
}
