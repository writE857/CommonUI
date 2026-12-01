using System.Collections;
using System.Collections.Generic;
using UnityEngine;


[CreateAssetMenu(fileName = "New UIDataInfo", menuName = "MyTools/UIDataInfo")]
public class UIDataInfo : ScriptableObject
{
    public List<UIRewardData> uIRewardDatas;

    public Sprite GitSprite(int id)
    {
        foreach (var item in uIRewardDatas) 
        {
            if (item.ID == id)
            {
                return item._Sprite;
            }
        }

        return null;
    }



    public List<TrophData> TrophDatas;

    /// <summary>
    /// 奖杯的图片
    /// </summary>
    /// <param name="value"></param>
    public Sprite GetTrophSprite(int value)
    {
        if (TrophDatas == null)
            return null;

        if (value > TrophDatas[TrophDatas.Count - 1].UnlockValue)
            return TrophDatas[TrophDatas.Count - 1].Sprite;

        TrophData matchedData = null;
        foreach (TrophData item in TrophDatas)
        {
            if (item != null
                && value >= item.UnlockValue
                && (matchedData == null || item.UnlockValue > matchedData.UnlockValue))
            {
                matchedData = item;
            }

        }

        return matchedData == null ? null : matchedData.Sprite;
    }
    /// <summary>
    /// 奖杯的阴影图片
    /// </summary>
    /// <param name="value"></param>
    public Sprite GetTrophShadeSprite(int value)
    {
        if (TrophDatas == null)
            return null;

        if (value > TrophDatas[TrophDatas.Count - 1].UnlockValue)
            return TrophDatas[TrophDatas.Count - 1].Shade;

        TrophData matchedData = null;
        foreach (TrophData item in TrophDatas)
        {
            if (item != null
                && value >= item.UnlockValue
                && (matchedData == null || item.UnlockValue > matchedData.UnlockValue))
            {
                matchedData = item;
            }
        }

        return matchedData == null ? null : matchedData.Shade;
    }


}

[System.Serializable]
public class UIRewardData 
{
    public int ID;
    public Sprite _Sprite;
}

[System.Serializable]
public class TrophData
{
    public int ID;
    public Sprite Sprite;
    public Sprite Shade;
    public int UnlockValue;
}
