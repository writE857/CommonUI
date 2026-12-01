using Ade_Framework;
using UnityEngine.UI;

/// <summary>Daily task screen; achievements and dedicated task families use separate screens.</summary>
public class TaskUI : UIBase
{
    public Button ClickBut;
    public TaskContentUI TaskContentUI;

    public override void Init()
    {
        base.Init();
        if (TaskContentUI == null)
            TaskContentUI = GetComponentInChildren<TaskContentUI>(true);
        if (ClickBut != null)
            AddClickEvent(ClickBut, Close);
        if (TaskContentUI != null)
            TaskContentUI.Init();
    }

    public override void Open()
    {
        base.Open();
        ShowTasks();
    }

    public override void Open(object[] data1)
    {
        base.Open(data1);
        ShowTasks();
    }

    private void ShowTasks()
    {
        gameObject.SetActive(true);
        if (TaskContentUI != null)
        {
            TaskContentUI.Refresh();
            TaskContentUI.RefreshBackendConfig();
        }
    }

    public override void Close()
    {
        // 隐藏交给 UIBase.Close 的收起动画回调，避免打断缩小过程
        base.Close();
    }
}
