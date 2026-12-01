using System;

using UnityEngine;
using Ade_Framework;

namespace Ade_Framework
{
    // 引用计数接口
    public interface IRefCounter
    {
        // 当前引用计数
        int RefCount { get; }

        // 保留引用，传入可选的引用拥有者
        void Retain(object refOwner = null);

        // 释放引用，传入可选的引用拥有者
        void Release(object refOwner = null);
    }
}

namespace Ade_Framework
{
    // 简单引用计数类，实现 IRefCounter 接口
    public class SimpleRC : IRefCounter
    {
        // 当前引用计数
        public int RefCount { get; private set; }

        // 构造函数，初始化引用计数为 0
        public SimpleRC()
        {
            RefCount = 0;
        }

        // 保留引用，增加引用计数
        public void Retain(object refOwner = null)
        {
            ++RefCount; // 引用计数加 1
        }

        // 释放引用，减少引用计数
        public void Release(object refOwner = null)
        {
            --RefCount; // 引用计数减 1
            if (RefCount == 0) // 如果引用计数为 0
            {
                OnZeroRef(); // 调用处理引用计数为零的逻辑
            }
        }
        /// <summary>
        /// 完全释放
        /// </summary>
        /// <param name="refOwner"></param>
        public void CompletelyRelease(object refOwner = null)
        {
            RefCount = 0; // 引用计数减 1
            if (RefCount == 0) // 如果引用计数为 0
            {
                OnZeroRef(); // 调用处理引用计数为零的逻辑
            }
        }


        // 处理引用计数为零的虚拟方法，可以被子类重写
        protected virtual void OnZeroRef()
        {
            // 默认实现为空，可由子类提供具体逻辑
        }
    }
}

// 资源管理类，继承自 SimpleRC
public class Res : SimpleRC
{
    // 资源对象
    public UnityEngine.Object Asset { get; private set; }

    // 资源名称
    public string Name { get; private set; }

    // 资源路径
    public string mAssetPath;

    public bool IsRes;

    /// <summary>
    /// 构造函数，接受资源路径
    /// </summary>
    /// <param name="assetPath"></param>
    /// <param name="_Name"></param>
    public Res(string assetPath, string _Name,bool isRes)
    {
        mAssetPath = assetPath; // 初始化资源路径
        Name = _Name;       // 资源名称设置为路径

        IsRes = isRes;
    }

    /// <summary>
    /// 同步加载资源
    /// </summary>
    /// <returns></returns>
    public bool LoadSync()
    {
        return Asset = Resources.Load(mAssetPath); // 加载资源并返回结果
    }

    /// <summary>
    /// 异步加载资源
    /// </summary>
    /// <param name="onLoaded"></param>
    public void LoadAsync(Action<Res> onLoaded)
    {
        var resRequest = Resources.LoadAsync(mAssetPath); // 发起异步加载请求
        resRequest.completed += operation =>
        {
            Asset = resRequest.asset; // 获取加载完成的资源
            onLoaded(this);           // 调用回调函数
        };

    }

    // 处理资源引用为零的情况
    protected override void OnZeroRef()
    {
        if (Asset is GameObject) // 如果是 GameObject 类型
        {
            Asset = null; // 清空资源
            Resources.UnloadUnusedAssets(); // 卸载未使用的资源
        }
        else
        {
            Resources.UnloadAsset(Asset); // 卸载指定的资源
        }

        Asset = null; // 清空资源引用
    }

}


