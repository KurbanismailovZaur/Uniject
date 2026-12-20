using UnityEngine;

namespace Uniject
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // Пул пересоздаётся в Reset.
    internal static class StaticCollections
    {
        internal static CollectionPool collectionPool = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            collectionPool.Dispose();
            collectionPool = new CollectionPool();
        }
    }
}