using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Ade_Framework
{
    /// <summary>
    /// 对象池管理器
    /// </summary>
    public class ObjectPoolsManager : SingleMono<ObjectPoolsManager>
    {
        /// <summary>
        /// 初始化（留空，可自定义）
        /// </summary>
        public void Init()
        {
            // 可在此处执行自定义初始化逻辑
        }

        /// <summary>
        /// 所有对象池的父物体
        /// </summary>
        public GameObject poolsParent;

        /// <summary>
        /// 所有对象池共同父物体的名字
        /// </summary>
        readonly string poolsParentName = "ObjectPools";

        /// <summary>
        /// 当前所有对象池的列表
        /// </summary>
        public List<ObjectPool> objectPoolsList = new List<ObjectPool>();

        /// <summary>
        /// 键：对象池ID  值：对象池
        /// </summary>
        public Dictionary<string, ObjectPool> poolIDDictionary = new Dictionary<string, ObjectPool>();

        /// <summary>
        /// 从对象池获取一个对象（自动使用Prefab name 作为ID）
        /// </summary>
        public GameObject Spawn(GameObject prefab, Transform parent = null)
        {
            return Spawn(prefab, parent, Vector3.zero, Quaternion.identity);
        }

        /// <summary>
        /// 从对象池获取一个对象（自动使用Prefab name 作为ID）
        /// </summary>
        public GameObject Spawn(GameObject prefab, Transform parent, Vector3 position, Quaternion rotation)
        {
            if (prefab == null) return null;

            string poolID = prefab.name;

            CreatePoolsParentIfNull();

            ObjectPool objectPool = FindPoolByIDOrCreatePool(poolID, prefab);

            GameObject go = objectPool.Spawn(position, rotation, parent);

            return go;
        }

        /// <summary>
        /// 隐藏指定的游戏对象，并把它回收进对象池中
        /// </summary>
        public void Despawn(GameObject go, float delayTime = 0)
        {
            if (go == null) return;

            PoolItem poolItem = go.GetComponent<PoolItem>();

            if (poolItem != null && poolIDDictionary.TryGetValue(poolItem.poolID, out ObjectPool pool))
            {
                pool.Despawn(go);
            }
            else
            {
                Debug.LogWarning(go.name + "：找不到对应对象池，无法放回");
            }
        }

        /// <summary>
        /// 把所有通过对象池生成的对象全部隐藏，并回收进对象池中
        /// </summary>
        public void DespawnAll()
        {
            for (int i = 0; i < objectPoolsList.Count; i++)
            {
                objectPoolsList[i].DespawnAll();
            }
        }

        /// <summary>
        /// 把指定ID的对象池中所有对象全部回收
        /// </summary>
        public void DespawnSpecifiedAll(string poolID)
        {
            if (poolIDDictionary.TryGetValue(poolID, out ObjectPool pool))
            {
                pool.DespawnAll();
            }
        }

        /// <summary>
        /// 生成对象池的父物体
        /// </summary>
        void CreatePoolsParentIfNull()
        {
            if (poolsParent == null)
            {
                objectPoolsList.Clear();
                poolIDDictionary.Clear();

                poolsParent = new GameObject(poolsParentName);
            }
        }

        /// <summary>
        /// 通过ID来查找或创建对象池
        /// </summary>
        private ObjectPool FindPoolByIDOrCreatePool(string poolID, GameObject prefab)
        {
            CreatePoolsParentIfNull();

            if (poolIDDictionary.TryGetValue(poolID, out ObjectPool pool))
            {
                return pool;
            }

            pool = new GameObject($"ObjectPool-{poolID}").AddComponent<ObjectPool>();
            pool.prefab = prefab;
            pool.poolID = poolID;

            pool.transform.SetParent(poolsParent.transform);

            objectPoolsList.Add(pool);
            poolIDDictionary.Add(poolID, pool);

            return pool;
        }

        /// <summary>
        /// 通过ID卸载资源
        /// </summary>
        public void ReleasePoolByID(string poolID)
        {
            if (poolIDDictionary.TryGetValue(poolID, out ObjectPool pool))
            {
                objectPoolsList.Remove(pool);
                poolIDDictionary.Remove(poolID);
                pool.Release();
            }
        }
    
        public void Empty()
        {
            for (int i = 0; i < objectPoolsList.Count; i++)
            {
                ObjectPool pool = objectPoolsList[i];
                if (pool == null)
                {
                    continue;
                }

                pool.DespawnAll();
                pool.prefab = null;
                pool.Release();
            }

            objectPoolsList.Clear();
            poolIDDictionary.Clear();

            if (poolsParent != null)
            {
                Destroy(poolsParent);
            }
            poolsParent = null;
            Resources.UnloadUnusedAssets();
        }
    }
}
