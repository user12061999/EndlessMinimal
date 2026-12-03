using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BerserkIdle.Core
{
    /// <summary>
    /// High-performance centralized Object Pooler.
    /// Manages pooled GameObjects using Queues and Dictionaries.
    /// Caches IPoolable components to guarantee zero GC allocations during combat spawn/despawn.
    /// </summary>
    public class PoolManager : MonoBehaviour
    {
        private static PoolManager _instance;
        public static PoolManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindObjectOfType<PoolManager>();
                    if (_instance == null)
                    {
                        var go = new GameObject("[PoolManager]");
                        _instance = go.AddComponent<PoolManager>();
                    }
                }
                return _instance;
            }
        }

        private class ObjectPool
        {
            public GameObject Prefab;
            public Transform Root;
            public bool OwnsRoot;
            public Queue<GameObject> InactiveQueue = new Queue<GameObject>();
        }

        // Prefab ID -> ObjectPool
        private readonly Dictionary<int, ObjectPool> _pools = new Dictionary<int, ObjectPool>();

        // Instance ID -> Prefab ID (allows O(1) Despawn without passing original prefab)
        private readonly Dictionary<int, int> _instanceToPrefabId = new Dictionary<int, int>();

        // Instance ID -> Cached IPoolable components (zero GC alloc on spawn/despawn)
        private readonly Dictionary<int, IPoolable[]> _cachedPoolables = new Dictionary<int, IPoolable[]>();
        private readonly Dictionary<int, GameObject> _instances = new Dictionary<int, GameObject>();
        private readonly HashSet<int> _activeInstances = new HashSet<int>();
        private readonly Dictionary<int, uint> _spawnVersions = new Dictionary<int, uint>();

        [Header("Settings")]
        [SerializeField] private bool _dontDestroyOnLoad = false;

        private void Awake()
        {
            if (_instance == null)
            {
                _instance = this;
                if (_dontDestroyOnLoad)
                {
                    DontDestroyOnLoad(gameObject);
                }
            }
            else if (_instance != this)
            {
                Destroy(gameObject);
            }
        }

        /// <summary>
        /// Pre-instantiates a specified number of objects for a prefab.
        /// </summary>
        public void Prewarm(GameObject prefab, int count, Transform parent = null)
        {
            if (prefab == null || count <= 0) return;

            int prefabId = prefab.GetInstanceID();
            ObjectPool pool = GetOrCreatePool(prefab, prefabId, parent);

            for (int i = 0; i < count; i++)
            {
                GameObject obj = CreateNewInstance(pool, prefabId);
                obj.SetActive(false);
                pool.InactiveQueue.Enqueue(obj);
            }
        }

        public void Prewarm<T>(T prefab, int count, Transform parent = null) where T : Component
        {
            if (prefab != null)
            {
                Prewarm(prefab.gameObject, count, parent);
            }
        }

        /// <summary>
        /// Spawns an object from pool.
        /// </summary>
        public GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent = null)
        {
            if (prefab == null)
            {
                Debug.LogError("[PoolManager] Spawn called with null prefab!");
                return null;
            }

            int prefabId = prefab.GetInstanceID();
            ObjectPool pool = GetOrCreatePool(prefab, prefabId, parent);

            GameObject instance = null;
            while (pool.InactiveQueue.Count > 0)
            {
                instance = pool.InactiveQueue.Dequeue();
                if (instance != null) break;
            }

            if (instance == null)
            {
                instance = CreateNewInstance(pool, prefabId);
            }

            Transform t = instance.transform;
            if (parent != null)
            {
                t.SetParent(parent, false);
            }
            else
            {
                t.SetParent(null);
            }

            t.position = position;
            t.rotation = rotation;
            int instanceId = instance.GetInstanceID();
            _spawnVersions[instanceId]++;
            _activeInstances.Add(instanceId);
            instance.SetActive(true);

            // Notify IPoolable
            if (_cachedPoolables.TryGetValue(instanceId, out IPoolable[] poolables))
            {
                for (int i = 0; i < poolables.Length; i++)
                {
                    poolables[i].OnSpawn();
                }
            }

            return instance;
        }

        /// <summary>
        /// Spawns an object and returns component of type T.
        /// </summary>
        public T Spawn<T>(T prefab, Vector3 position, Quaternion rotation, Transform parent = null) where T : Component
        {
            if (prefab == null) return null;
            GameObject obj = Spawn(prefab.gameObject, position, rotation, parent);
            return obj != null ? obj.GetComponent<T>() : null;
        }

        /// <summary>
        /// Despawns an instance and returns it to its pool.
        /// </summary>
        public void Despawn(GameObject instance)
        {
            if (instance == null) return;

            int instanceId = instance.GetInstanceID();
            if (!_instanceToPrefabId.TryGetValue(instanceId, out int prefabId))
            {
                Debug.LogWarning($"[PoolManager] Object '{instance.name}' was not created via PoolManager. Destroying it instead.");
                SafeDestroy(instance);
                return;
            }
            if (!_activeInstances.Remove(instanceId)) return;

            if (!_pools.TryGetValue(prefabId, out ObjectPool pool))
            {
                SafeDestroy(instance);
                return;
            }

            // Notify IPoolable before disabling
            if (_cachedPoolables.TryGetValue(instanceId, out IPoolable[] poolables))
            {
                for (int i = 0; i < poolables.Length; i++)
                {
                    poolables[i].OnDespawn();
                }
            }

            instance.SetActive(false);
            if (pool.Root != null)
            {
                instance.transform.SetParent(pool.Root, false);
            }
            pool.InactiveQueue.Enqueue(instance);
        }

        public void Despawn<T>(T instance) where T : Component
        {
            if (instance != null)
            {
                Despawn(instance.gameObject);
            }
        }

        /// <summary>
        /// Despawns an instance after a delay in seconds.
        /// </summary>
        public void Despawn(GameObject instance, float delay)
        {
            if (instance == null) return;
            if (delay <= 0f)
            {
                Despawn(instance);
            }
            else
            {
                StartCoroutine(DespawnRoutine(instance, delay));
            }
        }

        public void Despawn<T>(T instance, float delay) where T : Component
        {
            if (instance != null)
            {
                Despawn(instance.gameObject, delay);
            }
        }

        private IEnumerator DespawnRoutine(GameObject instance, float delay)
        {
            if (instance == null) yield break;
            int instanceId = instance.GetInstanceID();
            bool tracked = _spawnVersions.TryGetValue(instanceId, out uint version);
            yield return new WaitForSeconds(delay);
            if (instance == null) yield break;
            if (tracked && (!_spawnVersions.TryGetValue(instanceId, out uint currentVersion) || currentVersion != version))
                yield break;
            Despawn(instance);
        }

        private ObjectPool GetOrCreatePool(GameObject prefab, int prefabId, Transform customParent)
        {
            if (!_pools.TryGetValue(prefabId, out ObjectPool pool))
            {
                pool = new ObjectPool
                {
                    Prefab = prefab
                };

                Transform rootTransform = customParent;
                if (rootTransform == null)
                {
                    var rootGo = new GameObject($"[Pool] {prefab.name}");
                    rootGo.transform.SetParent(this.transform);
                    rootTransform = rootGo.transform;
                    pool.OwnsRoot = true;
                }
                pool.Root = rootTransform;

                _pools.Add(prefabId, pool);
            }
            return pool;
        }

        private GameObject CreateNewInstance(ObjectPool pool, int prefabId)
        {
            GameObject obj = Instantiate(pool.Prefab, pool.Root);
            int instanceId = obj.GetInstanceID();

            _instanceToPrefabId[instanceId] = prefabId;
            _instances[instanceId] = obj;
            _spawnVersions[instanceId] = 0;

            // Cache IPoolable components
            IPoolable[] poolables = obj.GetComponentsInChildren<IPoolable>(true);
            _cachedPoolables[instanceId] = poolables;

            return obj;
        }

        private static void SafeDestroy(GameObject obj)
        {
            if (obj == null) return;
            if (Application.isPlaying)
            {
                Destroy(obj);
            }
            else
            {
                DestroyImmediate(obj);
            }
        }

        /// <summary>
        /// Clears all pools and destroys managed objects.
        /// </summary>
        public void ClearAll()
        {
            StopAllCoroutines();
            foreach (var instance in _instances.Values)
            {
                SafeDestroy(instance);
            }
            foreach (var kvp in _pools)
            {
                if (kvp.Value.OwnsRoot && kvp.Value.Root != null)
                {
                    SafeDestroy(kvp.Value.Root.gameObject);
                }
            }
            _pools.Clear();
            _instanceToPrefabId.Clear();
            _cachedPoolables.Clear();
            _instances.Clear();
            _activeInstances.Clear();
            _spawnVersions.Clear();
        }
    }
}
