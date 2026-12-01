using System.Collections.Generic;
using UnityEngine;
namespace Ade_Framework
{
    /// <summary>
    /// 对象池
    /// </summary>
    public class ObjectPool : MonoBehaviour
    {
        public string poolID;

        //这个对象池存储的游戏对象的预制体
        public GameObject prefab;

        //对象池最多能容纳多少个游戏对象。负数表示可以容纳无数个。
        public int capacity = -1;

        //从这个对象池中取出并正在使用的游戏对象
        public List<GameObject> usedGameObjectsList = new List<GameObject>();

        //存在这个对象池中并没有被使用的游戏对象
        public List<GameObject> unUsedGameObjectsList = new List<GameObject>();

        //这个对象池中正在使用和没有被使用的游戏对象的总数
        public int TotalGameObjectsCount { get => usedGameObjectsList.Count + unUsedGameObjectsList.Count; }

        /// <summary>
        /// <para>从对象池获取一个对象</para>
        /// <para>如果对象池中有，则从对象池中取出来用。</para>
        /// <para>如果对象池中没有，则实例化该对象。</para>
        /// </summary>
        /// <param name="position">生成游戏对象的位置</param>
        /// <param name="rotation">生成游戏对象的旋转</param>
        /// <param name="parent">生成的游戏对象的父物体</param>
        /// <returns>返回这个对象</returns>
        public GameObject Spawn(Vector3 position, Quaternion rotation, Transform parent = null)
        {
            GameObject go;
            PoolItem poolItem;

            if (unUsedGameObjectsList.Count > 0)
            {
                go = unUsedGameObjectsList[0];

                unUsedGameObjectsList.RemoveAt(0);

                usedGameObjectsList.Add(go);

                go.transform.localPosition = position;

                go.transform.localRotation = rotation;

                go.transform.SetParent(parent);//, false

                go.SetActive(true);

                poolItem = go.GetComponent<PoolItem>();
            }
            else
            {
                go = Instantiate(prefab, position, rotation, parent);

                usedGameObjectsList.Add(go);

                poolItem = InitPoolItem(go);
                poolItem.InvokePoolInstantiate();
            }

            if (poolItem == null)
            {
                poolItem = InitPoolItem(go);
                poolItem.InvokePoolInstantiate();
            }
            poolItem.InvokePoolSpawn();
            UIButtonClickSound.RegisterHierarchy(go.transform);

            return go;
        }

        /// <summary>
        /// <para>隐藏指定的游戏对象，并把它回收进对象池中。</para>
        /// </summary>
        /// <param name="go">要放入对象池的游戏对象</param>
        public void Despawn(GameObject go)
        {
            if (go == null) return;

            PoolItem poolItem = go.GetComponent<PoolItem>();

            if (usedGameObjectsList.Contains(go) && !unUsedGameObjectsList.Contains(go))
            {
                //把游戏对象放入到对象池中
                if (poolItem != null)
                {
                    poolItem.InvokePoolDespawn();
                }

                unUsedGameObjectsList.Add(go);
                usedGameObjectsList.Remove(go);

                go.SetActive(false);

                go.transform.SetParent(transform);//, false
            }
            else
            {
                go.SetActive(false);
            }

        }


        /// <summary>
        /// 把通过这个对象池生成的所有游戏对象，全部隐藏并放入对象池中
        /// </summary>
        public void DespawnAll()
        {
            int count = usedGameObjectsList.Count;

            for (int i = 1; i <= count; i++)
            {
                Despawn(usedGameObjectsList[0]);
            }

            //清空列表
            usedGameObjectsList.Clear();
        }

        /// <summary>
        /// <para>在这个对象池中预加载指定数量的游戏对象。</para>
        /// </summary>
        /// <param name="amount">要预加载的数量</param>
        public void Preload(int amount = 1)
        {
            if (prefab == null) return;

            if (amount <= 0) return;

            for (int i = 1; i <= amount; i++)
            {
                GameObject go = Instantiate(prefab, Vector3.zero, Quaternion.identity);
                go.SetActive(false);
                go.transform.SetParent(transform, false);
                unUsedGameObjectsList.Add(go);
                go.name = prefab.name;

                PoolItem poolItem = InitPoolItem(go);
                poolItem.InvokePoolInstantiate();
            }
        }

        private PoolItem InitPoolItem(GameObject go)
        {
            PoolItem poolItem = go.GetComponent<PoolItem>();
            if (poolItem == null)
            {
                poolItem = go.AddComponent<PoolItem>();
            }

            poolItem.poolID = poolID; // 用池ID而不是Prefab name
            poolItem.belongPool = this;
            // 给 indexInPool 赋值：总生成数量
            poolItem.indexInPool = TotalGameObjectsCount;
            poolItem.RefreshPoolEvents();

            return poolItem;
        }

        public void Release()
        {
            Destroy(gameObject);
        }
    }
}
