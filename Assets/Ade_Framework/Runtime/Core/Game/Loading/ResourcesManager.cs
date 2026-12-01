using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ade_Framework
{
    // 资源管理器类，继承自单例模式
    public class ResourcesManager : Single<ResourcesManager>
    {
        // 当前加载资源的记录
        private readonly Dictionary<string, Res> mResRecord = new Dictionary<string, Res>(StringComparer.Ordinal);
        private readonly Dictionary<string, Sprite> spritesByName = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        public event Action CacheCleared;
        public PathData ResPathData;
        public PathData ABPathData;
        public void Init() 
        {
            ResPathData = Resources.Load<PathData>("ScriptableObject/ResourcesPathData");
            ResPathData.Init();
            ABPathData = Resources.Load<PathData>("ScriptableObject/ABPathData");
            ABPathData.Init();
        }

        /// <summary>
        /// 同步加载资源的方法，返回指定类型的资源
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="assetName"></param>
        /// <param name="IsSave"></param>
        /// <returns></returns>
        public T LoadSync<T>(string assetName,bool IsSave = true) where T : UnityEngine.Object
        {
            if (string.IsNullOrEmpty(assetName))
                return null;
            // 获取或创建资源
            var res = GetOrCreateRes(assetName);
            if (res != null)
            {
                return ObjectAsT<T>(res, IsSave);
            }
            // 真正加载资源
            if (ResPathData.resourceKeyValue.TryGetValue(assetName, out string resourcePath))
            {
                res = CreateRes(assetName, resourcePath, IsSave);
                res.LoadSync(); // 同步加载

                return ObjectAsT<T>(res, IsSave);
            }
            else if (ABPathData.resourceKeyValue.TryGetValue(assetName, out string bundlePath))
            {
                res = CreateRes(assetName, bundlePath, IsSave, false);
                res.LoadSync(); // 同步加载

                return ObjectAsT<T>(res, IsSave);
            }

            return null;
        }

        /// <summary>
        /// 异步加载资源的方法，加载完成后调用回调
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="assetName"></param>
        /// <param name="onLoaded"></param>
        /// <param name="IsSave"></param>
        public void LoadAsync<T>(string assetName, Action<T> onLoaded, bool IsSave = true) where T : UnityEngine.Object
        {
            // 查询当前的资源记录
            var res = GetOrCreateRes(assetName);
            if (res != null)
            {
                onLoaded(ObjectAsT<T>(res, IsSave)); // 直接调用回调返回已加载资源
                return;
            }

            // 真正加载资源
            if (ResPathData.resourceKeyValue.TryGetValue(assetName, out string resourcePath))
            {
                res = CreateRes(assetName, resourcePath, IsSave);
                res.LoadAsync(loadedRes =>
                {
                    onLoaded(ObjectAsT<T>(loadedRes, IsSave)); // 加载完成后调用回调
                });
            }
            else if (ABPathData.resourceKeyValue.TryGetValue(assetName, out string bundlePath))
            {
                res = CreateRes(assetName, bundlePath, IsSave, false);
                res.LoadAsync(loadedRes =>
                {
                    onLoaded(ObjectAsT<T>(loadedRes, IsSave)); // 加载完成后调用回调
                });
            }

        }

        /// <summary>
        /// 释放所有加载的资源
        /// </summary>
        public void ReleaseAll()
        {
            spritesByName.Clear();
            CacheCleared?.Invoke();
            foreach (Res loadedAsset in mResRecord.Values)
                loadedAsset.Release();
            mResRecord.Clear(); // 清空记录
        }

        #region 内部方法
        /// <summary>
        /// 从记录中获取资源
        /// </summary>
        /// <param name="assetName"></param>
        /// <returns></returns>
        private Res GetResFromRecord(string assetName)
        {
            return !string.IsNullOrEmpty(assetName) && mResRecord.TryGetValue(assetName, out Res res)
                ? res : null;
        }

        /// <summary>
        /// 将资源添加到记录中
        /// </summary>
        /// <param name="resFromResMgr"></param>
        private void AddRes2Record(Res resFromResMgr)
        {
            mResRecord.Add(resFromResMgr.Name, resFromResMgr);
            resFromResMgr.Retain(); // 增加引用计数
        }

        /// <summary>
        /// 创建资源并添加到共享资源列表
        /// </summary>
        /// <param name="assetName"></param>
        /// <returns></returns>
        private Res CreateRes(string assetName,string path,bool IsSave,bool IsRes = true)
        {
            var res = new Res(path,assetName, IsRes); // 创建新的资源实例

            if(IsSave) AddRes2Record(res); // 添加到记录中

            return res; // 返回新创建的资源
        }

        // 获取或创建资源
        private Res GetOrCreateRes(string assetName)
        {
            // 查询当前的资源记录
            var res = GetResFromRecord(assetName);
            if (res != null)
            {
                return res; // 返回已记录的资源
            }
            else
            {
                return null;
            }
        }
        #endregion

        private T ObjectAsT<T>(Res obj, bool cacheResult) where T : UnityEngine.Object
        {
            if (typeof(T) == typeof(Sprite))
            {
                if (spritesByName.TryGetValue(obj.Name, out Sprite cached) && cached != null)
                    return cached as T;

                Sprite sprite = ExtractSpriteFromObject(obj);
                if (cacheResult && sprite != null)
                    spritesByName[obj.Name] = sprite;
                return sprite as T;
            }
            return obj.Asset as T;
        }

        private Sprite ExtractSpriteFromObject(Res obj)
        {
            if (obj.Asset is Sprite s) return s;

            Sprite directSprite = Resources.Load<Sprite>(obj.mAssetPath);
            if (directSprite != null)
                return directSprite;

            return null;
        }
    }


}
