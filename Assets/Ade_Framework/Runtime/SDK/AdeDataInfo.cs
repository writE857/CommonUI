using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "New AdeDataInfo", menuName = "MyTools/AdeDataInfo")]
public class AdeDataInfo : ScriptableObject
{
    [Header("客户端构建版本号")]
    [Tooltip("用于登录接口的 client_version_code。每次发布新客户端时递增，只能填写非负整数。")]
    public int ClientVersionCode = 4;

    [Header("分享ID")]
    public string ShareId;

    [Header("订阅ID")]
    [Tooltip("最多3个")]
    public List<string> SubscribeTmplIds = new List<string>(3);

    [Header("推荐流ID")]
    public List<string> FeedContentIDs = new List<string>();

    [Header("推荐流复访ID")]
    public string FeedRepeatContentID;
}
