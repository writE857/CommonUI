using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;


namespace Ade_Framework
{
    /// <summary>
    /// 配置管理器类，负责加载和管理游戏中的各种配置。
    /// 继承自 SingleMono 类，确保全局唯一实例。
    /// </summary>
    public class ConfigManager : SingleMono<ConfigManager>
    {
        Dictionary<string, IConfigProvider> providers = new();
        public void Init()
        {
            LoadAllConfigs();
        }

        private void LoadAllConfigs()
        {
            // 自动发现所有实现了 IConfigProvider 的类
            var providerTypes = AppDomain.CurrentDomain.GetAssemblies()
                .SelectMany(a => a.GetTypes())
                .Where(t => typeof(IConfigProvider).IsAssignableFrom(t) && !t.IsInterface && !t.IsAbstract);

            foreach (var type in providerTypes)
            {
                IConfigProvider provider = Activator.CreateInstance(type) as IConfigProvider;
                provider.LoadConfig();
                providers[provider.ConfigName] = provider;
            }

            LogManager.Log($"[ConfigManager] 已加载配置：{string.Join(", ", providers.Keys)}");
        }

        public T GetConfig<T>(string configName) where T : class, IConfigProvider
        {
            if (providers.TryGetValue(configName, out var provider))
                return provider as T;

            LogManager.LogError($"[ConfigManager] 未找到配置：{configName}");
            return null;
        }

        /// <summary>只查询已注册配置；缺失时不记录错误，也不创建或加载配置。</summary>
        public bool TryGetConfig<T>(string configName, out T provider) where T : class, IConfigProvider
        {
            provider = null;
            if (!providers.TryGetValue(configName, out IConfigProvider existing))
                return false;
            provider = existing as T;
            return provider != null;
        }
    }
}

public interface IConfigProvider
{
    void LoadConfig(); // 加载配置
    string ConfigName { get; }
}
