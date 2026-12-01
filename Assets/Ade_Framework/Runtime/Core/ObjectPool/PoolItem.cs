using System.Collections.Generic;
using UnityEngine;

namespace Ade_Framework
{
    /// <summary>
    /// 挂在池对象上的信息脚本
    /// </summary>
    public class PoolItem : MonoBehaviour
    {
        /// <summary>
        /// 对象的唯一ID（可用 name）
        /// </summary>
        public string poolID;

        /// <summary>
        /// 所属对象池（可选）
        /// </summary>
        public ObjectPool belongPool;

        /// <summary>
        /// 在所属对象池中的索引（第几个）
        /// </summary>
        public int indexInPool;

        private readonly List<IObjectPoolEvent> poolEvents = new List<IObjectPoolEvent>();

        public void RefreshPoolEvents()
        {
            poolEvents.Clear();

            MonoBehaviour[] behaviours = GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < behaviours.Length; i++)
            {
                IObjectPoolEvent poolEvent = behaviours[i] as IObjectPoolEvent;
                if (poolEvent != null)
                {
                    poolEvents.Add(poolEvent);
                }
            }
        }

        public void InvokePoolInstantiate()
        {
            for (int i = 0; i < poolEvents.Count; i++)
            {
                try
                {
                    poolEvents[i].OnPoolInstantiate(this);
                }
                catch (System.Exception exception)
                {
                    Debug.LogException(exception, this);
                }
            }
        }

        public void InvokePoolSpawn()
        {
            for (int i = 0; i < poolEvents.Count; i++)
            {
                try
                {
                    poolEvents[i].OnPoolSpawn(this);
                }
                catch (System.Exception exception)
                {
                    Debug.LogException(exception, this);
                }
            }
        }

        public void InvokePoolDespawn()
        {
            for (int i = 0; i < poolEvents.Count; i++)
            {
                try
                {
                    poolEvents[i].OnPoolDespawn(this);
                }
                catch (System.Exception exception)
                {
                    Debug.LogException(exception, this);
                }
            }
        }
    }
}
