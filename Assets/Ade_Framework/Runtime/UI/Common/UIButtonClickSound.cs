using Ade_Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 给场景里所有 Button 补一个统一的点击音效。
///
/// 实现要点：
/// - 场景加载、界面初始化/打开、对象池生成时注册该层级的按钮。
/// - 不做定时全场扫描；运行期单独创建的按钮也可调用 RegisterHierarchy 注册。
/// - 挂在 <c>UIBase</c> 界面下的按钮原则上跳过：那类界面的音效由 <c>AddClickEvent</c> 负责，
///   补在这里会变成两声。
/// </summary>
public static class UIButtonClickSound
{
    /// <summary>音效名；和 UIBase.AddClickEvent 的默认值保持一致。</summary>
    private const string ClickSoundName = "UI";

    /// <summary>兜底节流（秒）：同一瞬间多处触发（比如按钮和遮罩同时响应）只响一声。</summary>
    private const float DuplicateWindow = 0.05f;

    private static float lastPlayTime = -999f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        lastPlayTime = -999f;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
        for (int i = 0; i < SceneManager.sceneCount; i++)
            RegisterScene(SceneManager.GetSceneAt(i));
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        RegisterScene(scene);
    }

    private static void RegisterScene(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded)
            return;

        foreach (GameObject root in scene.GetRootGameObjects())
            RegisterHierarchy(root.transform);
    }

    /// <summary>只在层级创建或打开时处理按钮；包含尚未激活、稍后才会显示的子节点。</summary>
    public static void RegisterHierarchy(Transform root)
    {
        if (!Application.isPlaying || root == null)
            return;

        Button[] buttons = root.GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            Button button = buttons[i];
            if (button == null)
                continue;

            UIButtonBounce.Attach(button);

            // 已经挂过就不再重复加；界面复用、重新打开时也能自动补回来。
            if (button.GetComponent<UIButtonClickSoundHandler>() != null)
                continue;

            if (!NeedsClickSound(button))
                continue;

            button.gameObject.AddComponent<UIButtonClickSoundHandler>();
        }
    }

    /// <summary>
    /// 判断这个按钮还需要补音效。
    /// UIBase 界面下的按钮通常由 <c>AddClickEvent</c> 把音效和功能绑在一起，补在这里会双击，所以默认跳过。
    /// </summary>
    internal static bool NeedsClickSound(Button button)
    {
        UIBase owner = button.GetComponentInParent<UIBase>(true);
        return owner == null;
    }

    /// <summary>由 <see cref="UIButtonClickSoundHandler"/> 在被点击时调用。</summary>
    internal static void PlayClick()
    {
        if (Time.unscaledTime - lastPlayTime < DuplicateWindow)
            return;

        lastPlayTime = Time.unscaledTime;

        // 用 TryGetInstance，避免在音频还没初始化时凭空造一个空的 AudioManager。
        if (AudioManager.TryGetInstance(out AudioManager manager))
            manager.PlaySFX(ClickSoundName);
    }
}
