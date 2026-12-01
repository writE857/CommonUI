using Ade_Framework;
using System;
using UnityEngine;

public class ADManager : Single<ADManager>
{
    /// <summary>
    /// 显示白包广告
    /// </summary>
    /// <exception cref="Exception"></exception>
    /// <exception cref="ArgumentOutOfRangeException"></exception>
    public void ShowWhiteAd()
    {
        LogManager.Log("播放插屏");
#if UNITY_EDITOR || Ade_Debug

#else
        AdsControler.Instance.ShowInterstitiaAd();
#endif
    }

    public void ShowBox()
    {
        
    }

    public void ShowBlackAd()
    {
        
    }

    public void ShowReward(Action action)
    {
        ShowReward(action, null);
    }

    public void ShowReward(Action action, Action cancelAction)
    {
        LogManager.Log("打开激励");
#if UNITY_EDITOR || Ade_Debug
        action?.Invoke();
#else
        bool isCompleted = false;
        Action completeWithoutReward = () =>
        {
            if (isCompleted)
                return;

            isCompleted = true;
            cancelAction?.Invoke();
        };
        AdsControler.Instance.ShowReward(
            "激励",
            isShown =>
            {
                if (!isShown)
                    completeWithoutReward();
            },
            isRewarded =>
            {
                if (isCompleted)
                    return;

                isCompleted = true;
                if (isRewarded)
                    action?.Invoke();
                else
                    cancelAction?.Invoke();
            });
#endif

    }

    public void ShowBanner()
    {
        if (!TryGetAdsControler("ShowBanner", out AdsControler adsControler))
        {
            return;
        }

        LogManager.Log("ADManager.ShowBanner 调用");
        adsControler.ShowBanner();
        LogManager.Log("ADManager.ShowBanner 调用完成");
    }

    public void HideBanner()
    {
        if (!TryGetAdsControler("HideBanner", out AdsControler adsControler))
        {
            return;
        }

        LogManager.Log("ADManager.HideBanner 调用");
        adsControler.HideBanner();
        LogManager.Log("ADManager.HideBanner 调用完成");
    }

    public void ShowGridAd(int index)
    {
        if (!TryGetAdsControler("ShowGridAd(int)", out AdsControler adsControler))
        {
            return;
        }

        LogManager.Log($"ADManager.ShowGridAd(int) 调用, index:{index}");
        adsControler.ShowGridAd(index);
        LogManager.Log($"ADManager.ShowGridAd(int) 调用完成, index:{index}");
    }

    public void ShowGridAd(string nameId)
    {
        if (!TryGetAdsControler("ShowGridAd(string)", out AdsControler adsControler))
        {
            return;
        }

        LogManager.Log($"ADManager.ShowGridAd(string) 调用, nameId:{nameId}");
        adsControler.ShowGridAd(nameId);
        LogManager.Log($"ADManager.ShowGridAd(string) 调用完成, nameId:{nameId}");
    }

    public void HideGridAd(int index)
    {
        if (!TryGetAdsControler("HideGridAd(int)", out AdsControler adsControler))
        {
            return;
        }

        LogManager.Log($"ADManager.HideGridAd(int) 调用, index:{index}");
        adsControler.HideGridAd(index);
        LogManager.Log($"ADManager.HideGridAd(int) 调用完成, index:{index}");
    }

    public void HideGridAd(string nameId)
    {
        if (!TryGetAdsControler("HideGridAd(string)", out AdsControler adsControler))
        {
            return;
        }

        LogManager.Log($"ADManager.HideGridAd(string) 调用, nameId:{nameId}");
        adsControler.HideGridAd(nameId);
        LogManager.Log($"ADManager.HideGridAd(string) 调用完成, nameId:{nameId}");
    }

    public void HideAllGridAds()
    {
        if (!TryGetAdsControler("HideAllGridAds", out AdsControler adsControler))
        {
            return;
        }

        LogManager.Log("ADManager.HideAllGridAds 调用");
        adsControler.HideAllGridAds();
        LogManager.Log("ADManager.HideAllGridAds 调用完成");
    }

    bool TryGetAdsControler(string methodName, out AdsControler adsControler)
    {
        adsControler = AdsControler.Instance;
        if (adsControler != null)
        {
            return true;
        }

        LogManager.LogError($"ADManager.{methodName} 调用失败: AdsControler.Instance 为空");
        return false;
    }
}
