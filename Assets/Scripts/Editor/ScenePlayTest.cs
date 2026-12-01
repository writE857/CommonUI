using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
/// <summary>
/// 两个场景的 Play 模式快速验证（配合 OneShotRunner 用）。
/// 工程被编辑器占用时跑不了 -batchmode，只能这样在编辑器里真跑一遍 Play：
/// 1) PlayMainMenu → 日志应出现 scene=MainMenu, page=Main
/// 2) StopPlay
/// 3) PlayGameplay → 日志应出现 scene=Gameplay, page=Gameplay
/// 4) StopPlay
/// </summary>
public static class ScenePlayTest
{
    private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";
    private const string GameplayScenePath = "Assets/Scenes/Gameplay.unity";

    public static void PlayMainMenu()
    {
        Play(MainMenuScenePath);
    }

    /// <summary>只把主界面场景打开（不进 Play），用于把编辑器停在启动场景上。</summary>
    public static void OpenMainMenuScene()
    {
        EditorSceneManager.OpenScene(MainMenuScenePath);
        Debug.Log("[ScenePlayTest] opened " + MainMenuScenePath);
    }

    /// <summary>打印主界面场景的 Hierarchy，确认 UI 是否真的写进了场景。</summary>
    public static void DumpMainMenuHierarchy()
    {
        EditorSceneManager.OpenScene(MainMenuScenePath);
        GameBootstrap bootstrap = UnityEngine.Object.FindObjectOfType<GameBootstrap>();
        if (bootstrap == null)
        {
            Debug.LogError("[ScenePlayTest] GameBootstrap missing");
            return;
        }

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("[ScenePlayTest] hierarchy of MainMenu:");
        DumpNode(bootstrap.transform, 0, sb);
        Debug.Log(sb.ToString());
    }

    private static void DumpNode(Transform node, int depth, System.Text.StringBuilder sb)
    {
        if (depth > 4) return;
        sb.Append(' ', depth * 2).Append("- ").Append(node.name)
          .Append('(').Append(node.childCount).AppendLine(")");
        for (int i = 0; i < node.childCount; i++)
            DumpNode(node.GetChild(i), depth + 1, sb);
    }

    public static void PlayGameplay()
    {
        Play(GameplayScenePath);
    }

    public static void StopPlay()
    {
        if (!EditorApplication.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.Log("[ScenePlayTest] not in play mode, nothing to stop");
            return;
        }
        EditorApplication.isPlaying = false;
        Debug.Log("[ScenePlayTest] leaving play mode");
    }

    /// <summary>Play 模式下调用：主界面 → 游戏界面（真正切场景）。</summary>
    public static void EnterGameplay()
    {
        if (!EditorApplication.isPlaying)
        {
            Debug.LogError("[ScenePlayTest] EnterGameplay needs play mode");
            return;
        }
        LogState("before LoadGameplay");
        SceneFlow.LoadGameplay();
    }

    /// <summary>Play 模式下调用：游戏界面 → 主界面（真正切场景）。</summary>
    public static void BackToMainMenu()
    {
        if (!EditorApplication.isPlaying)
        {
            Debug.LogError("[ScenePlayTest] BackToMainMenu needs play mode");
            return;
        }
        LogState("before LoadMainMenu");
        SceneFlow.LoadMainMenu();
    }

    /// <summary>
    /// Play 模式下调用：验证「任务条」的合并逻辑。
    /// 右侧信息区：任务完成时点一下=直接领取；左边按钮=打开任务面板。
    /// </summary>
    public static void TaskBarFlow()
    {
        if (!EditorApplication.isPlaying)
        {
            Debug.LogError("[ScenePlayTest] TaskBarFlow needs play mode");
            return;
        }

        CommonUIRoot root = UnityEngine.Object.FindObjectOfType<CommonUIRoot>();
        TaskFloatView bar = UnityEngine.Object.FindObjectOfType<TaskFloatView>();
        if (root == null || bar == null)
        {
            Debug.LogError("[ScenePlayTest] CommonUIRoot / TaskFloatView missing");
            return;
        }

        Debug.Log($"[TaskBarFlow] before: bar=\"{bar.title.text}\", coins={root.State.Coins}, tickets={root.State.Tickets}");

        // 找一条还没领的任务，把进度直接拉满，模拟「完成后」的状态。
        TaskDef target = null;
        for (int i = 0; i < root.Tasks.Count; i++)
        {
            TaskDef def = root.Tasks.Get(i);
            if (def != null && !root.Tasks.IsClaimed(def)) { target = def; break; }
        }

        if (target == null)
        {
            Debug.Log("[TaskBarFlow] all tasks claimed, only checking the open-button path");
        }
        else
        {
            root.Tasks.Report(target.trigger, target.target);
            Debug.Log($"[TaskBarFlow] after report({target.id}): bar=\"{bar.title.text}\", " +
                      $"dot={(bar.dot != null && bar.dot.activeSelf)}");

            // 点右侧信息区（任务已完成）→ 应该直接领取。
            bar.bodyButton.onClick.Invoke();
            Debug.Log($"[TaskBarFlow] after claim click: bar=\"{bar.title.text}\", " +
                      $"coins={root.State.Coins}, tickets={root.State.Tickets}");
        }

        // 点左侧「任务」按钮 → 应该打开任务面板并列出任务卡片。
        bar.openButton.onClick.Invoke();
        ListModalView taskModal = null;
        foreach (ListModalView m in UnityEngine.Object.FindObjectsOfType<ListModalView>(true))
            if (m.gameObject.activeSelf && m.title != null && m.title.text == "任务") taskModal = m;
        Debug.Log($"[TaskBarFlow] after open click: taskModal={(taskModal != null)}, " +
                  $"rows={(taskModal != null ? taskModal.content.childCount - 1 : 0)}");

        // 面板里点第一条「可领取」的行 → 走 ClaimTaskAt。
        if (taskModal != null)
        {
            for (int i = 1; i < taskModal.content.childCount; i++)
            {
                Transform row = taskModal.content.GetChild(i);
                ListRowView rowView = row.GetComponent<ListRowView>();
                if (rowView == null || rowView.action == null || !rowView.action.interactable) continue;

                int coinsBefore = root.State.Coins;
                int ticketsBefore = root.State.Tickets;
                rowView.action.onClick.Invoke();
                Debug.Log($"[TaskBarFlow] panel claim: coins {coinsBefore}->{root.State.Coins}, " +
                          $"tickets {ticketsBefore}->{root.State.Tickets}");
                break;
            }
        }
    }

    private static void LogState(string tag)
    {
        PlayerState state = GameContext.State;
        Debug.Log($"[ScenePlayTest] {tag}: scene={EditorSceneManager.GetActiveScene().name}, " +
                  $"stamina={state?.Stamina}, coins={state?.Coins}, tickets={state?.Tickets}");
    }

    private static void Play(string scenePath)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("[ScenePlayTest] already in play mode, call StopPlay first");
            return;
        }

        if (EditorSceneManager.GetActiveScene().path != scenePath)
        {
            // OpenScene 不会弹「是否保存」对话框，适合非交互的一次性任务。
            EditorSceneManager.OpenScene(scenePath);
        }

        EditorApplication.isPlaying = true;
        Debug.Log("[ScenePlayTest] entering play mode: " + scenePath);
    }
}
