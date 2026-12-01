using System.Collections.Generic;
using UnityEngine;


/// <summary>
/// 用于独立关卡控制 
/// </summary>
public interface ILevelControler
{
    string LevelID { get; set; }
    bool IsRevive { get; set; }
    Dictionary<string,object> ReportData { get; set; }
    /// <summary>
    /// 道具的信息
    /// </summary>
    List<string> AdReborn { get; set; }
    /// <summary>
    /// 0 描述文字 1 局内计数
    /// </summary>
    List<string> EndDesc { get; set; }
    /// <summary>
    /// 结束界面胜利失败的文字显示
    /// </summary>
    string End_Text { get; set; }
    /// <summary>
    /// 初始化
    /// </summary>
    void Init<T>(T data);
    /// <summary>
    /// 展示（玩家没有点击开始）
    /// </summary>
    void Show();
    /// <summary>
    /// 游戏开始
    /// </summary>
    void Play();
    /// <summary>
    /// 暂停
    /// </summary>
    void Pause();
    /// <summary>
    /// 复活
    /// </summary>
    void Revive();
    /// <summary>
    /// 游戏关闭
    /// </summary>
    void SetClose();
}

public interface AffixObj
{
    Transform Affixtrm { get; set; }

    RectTransform _RectTransform { get; set; }
    void OnAffix(Transform tr);
    /// <summary>
    /// 清除吸附
    /// </summary>
    void AffixObjClose();
}