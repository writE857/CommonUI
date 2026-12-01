using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Ade_Framework;
using TMPro;
public class CallWordUi : UIBase
{


    [SerializeField]
    private TMP_Text pageNumber;
    /// <summary>
    /// UI 初始化入口。
    /// </summary>
    public override void Init()
    {
        base.Init();
    }
    /// <summary>
    /// 打开订单看板。
    /// </summary>
    public override void Open()
    {
        gameObject.SetActive(true);
        base.Open();

    }

    /// <summary>
    /// 关闭订单看板。
    /// </summary>
    public override void Close()
    {
        // 隐藏交给 UIBase.Close 的收起动画回调，避免打断缩小过程
        base.Close();
    }


    /// <summary>
    /// 设置文本内容
    /// </summary>
    public void SetText(string str)
    {
        if (pageNumber && str != null)
            pageNumber.text = str;
    }

}
