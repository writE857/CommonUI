using System;
using System.Collections;
using System.Globalization;
using Ade_Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class LuckyWheelPanel : MonoBehaviour
{
    private const float SpinSeconds = 3.4f;
    [Header("静态转盘预制体")]
    public Button backdropButton;
    public RectTransform card;
    public RectTransform disc;
    public TMP_Text[] amounts = new TMP_Text[LuckyWheel.SectorCount];
    public TMP_Text[] probabilities = new TMP_Text[LuckyWheel.SectorCount];
    public TMP_Text caption;
    public TMP_Text status;
    public TMP_Text spinLabel;
    public Button closeButton;
    public Button spinButton;

    [Header("转盘音效")]
    public AudioSource audioSource;
    public AudioClip rotationClip;
    public AudioClip winClip;
    [Range(0f, 1f)] public float rotationVolume = .65f;
    [Range(0f, 1f)] public float winVolume = .8f;

    private readonly System.Random random = new System.Random();
    private WheelPrize[] prizes = LuckyWheel.DefaultPrizes;
    private PlayerState state;
    private IAdService ads;
    private Action<WheelPrizeKind, int, Vector2> rewardFx;
    private Coroutine spinRoutine;
    private string shownDay;
    private int requestVersion;
    private float angle;
    private bool spinning, watchingAd, loadingPrizes;

    public void Configure(PlayerState playerState, IAdService adService,
        Action<WheelPrizeKind, int, Vector2> showReward)
    {
        state = playerState;
        ads = adService;
        rewardFx = showReward;
    }

    private void Awake()
    {
        backdropButton.onClick.AddListener(Close);
        closeButton.onClick.AddListener(Close);
        spinButton.onClick.AddListener(Spin);
        CurrencyRichText.Bind(caption);
        CurrencyRichText.Bind(status);
        RefreshPrizeLabels();
    }

    public void Open()
    {
        if (gameObject.activeSelf) return;
        transform.SetAsLastSibling();
        status.text = string.Empty;
        loadingPrizes = false;
        prizes = LuckyWheel.DefaultPrizes;
        RefreshPrizeLabels();
        gameObject.SetActive(true);
        FitCard();
        Refresh();
        ReadProjectPrizePool(++requestVersion);
    }

    public void Close() => gameObject.SetActive(false);

    private void OnEnable()
    {
        if (state != null) state.Changed += Refresh;
    }

    private void OnDisable()
    {
        if (state != null) state.Changed -= Refresh;
        requestVersion++;
        watchingAd = false;
        loadingPrizes = false;
        if (audioSource != null) audioSource.Stop();
        if (state == null) return;
        if (!spinning) return;
        if (spinRoutine != null) StopCoroutine(spinRoutine);
        spinRoutine = null;
        spinning = false;
        state.SettleWheelSpin();
    }

    private void Update()
    {
        if (shownDay != LuckyWheel.CurrentDay()) Refresh();
    }

    private void OnRectTransformDimensionsChange() => FitCard();

    private void FitCard()
    {
        if (card == null || !(transform is RectTransform frame)) return;
        var size = frame.rect.size;
        var cardSize = card.rect.size;
        if (size.x <= 0f || size.y <= 0f || cardSize.x <= 0f || cardSize.y <= 0f) return;
        float scale = Mathf.Min(1f, size.x * .94f / cardSize.x, size.y * .94f / cardSize.y);
        card.localScale = new Vector3(scale, scale, 1f);
    }

    private void ReadProjectPrizePool(int version)
    {
#if !UNITY_EDITOR
        if (!AdeSDK.TryGetInstance(out var sdk) || sdk.JczwClientConfig == null) return;
        long projectId = sdk.JczwClientConfig.projectId;
        loadingPrizes = true;
        status.text = "正在读取奖池";
        Refresh();
        try
        {
            sdk.GetJczwLotteryConfig(config =>
            {
                if (this == null || version != requestVersion || !isActiveAndEnabled) return;
                loadingPrizes = false;
                if (LuckyWheel.TryReadConfig(config, projectId, out var loaded))
                {
                    prizes = loaded;
                    RefreshPrizeLabels();
                    status.text = string.Empty;
                }
                else status.text = "奖池未配置，使用默认奖池";
                Refresh();
            }, error =>
            {
                if (this == null || version != requestVersion || !isActiveAndEnabled) return;
                loadingPrizes = false;
                status.text = "奖池读取失败，使用默认奖池";
                Debug.LogWarning("[LuckyWheel] 抽奖配置读取失败，继续使用本地奖池。" + error?.message);
                Refresh();
            });
        }
        catch (Exception exception)
        {
            loadingPrizes = false;
            status.text = "奖池读取失败，使用默认奖池";
            Debug.LogWarning("[LuckyWheel] 抽奖配置读取失败，继续使用本地奖池。" + exception.Message);
            Refresh();
        }
#endif
    }

#if UNITY_EDITOR
    public void RefreshPrizePreview() => RefreshPrizeLabels();
#endif

    private void RefreshPrizeLabels()
    {
        decimal total = LuckyWheel.TotalWeight(prizes);
        for (int i = 0; i < prizes.Length; i++)
        {
            WheelPrize prize = prizes[i];
            string icon = prize.Kind switch
            {
                WheelPrizeKind.Tickets => "ticket",
                WheelPrizeKind.Stamina => "energy",
                _ => "coin"
            };
            TMP_Text amountLabel = amounts[i];
            CurrencyRichText.Bind(amountLabel);
            string amount = prize.Amount.ToString(CultureInfo.InvariantCulture);
            amountLabel.text = $"<size=80%><sprite name={icon}></size> {amount}";
            string percent = (prize.Weight / total * 100m).ToString("0.##", CultureInfo.InvariantCulture);
            probabilities[i].text = $"{percent}%";
        }
    }

    private void Refresh()
    {
        shownDay = LuckyWheel.CurrentDay();
        int used = state.WheelSpinsOn(shownDay);
        bool ad = used >= LuckyWheel.CoinSpinsPerDay;
        bool full = used >= LuckyWheel.DailyLimit;
        string cost = ad ? "看视频免费抽" : $"每次消耗 {CurrencyRichText.Coin(LuckyWheel.CoinCost)}";
        caption.text = loadingPrizes ? "正在同步奖池" : full ? $"今日 {used}/{LuckyWheel.DailyLimit}"
            : $"{cost}   ·   今日 {used}/{LuckyWheel.DailyLimit}";
        spinLabel.text = spinning ? "转动中…" : loadingPrizes ? "同步奖池…" : watchingAd ? "播放视频…" : full ? "今日次数已用完"
            : ad ? "看视频抽奖" : "金币抽奖";
        spinButton.interactable = !spinning && !watchingAd && !loadingPrizes && !full;
        if (!state.Sfx && audioSource.isPlaying) audioSource.Stop();
    }

    private void Spin()
    {
        if (!isActiveAndEnabled || spinning || watchingAd || loadingPrizes) return;
        string day = LuckyWheel.CurrentDay();
        int used = state.WheelSpinsOn(day);
        if (used >= LuckyWheel.DailyLimit) { Refresh(); return; }
        if (used < LuckyWheel.CoinSpinsPerDay)
        {
            if (state.Coins < LuckyWheel.CoinCost)
            {
                status.text = $"还差 {CurrencyRichText.Coin(LuckyWheel.CoinCost - state.Coins)}";
                return;
            }
            BeginSpin(day, false);
            return;
        }

        watchingAd = true;
        status.text = string.Empty;
        int version = ++requestVersion;
        Refresh();
        void CompleteAd(bool success)
        {
            if (this == null || !isActiveAndEnabled || version != requestVersion || !watchingAd) return;
            watchingAd = false;
            if (!success) status.text = "视频未完成，本次未抽奖";
            else if (day != LuckyWheel.CurrentDay()) status.text = "已进入新的一天，请重新抽奖";
            else BeginSpin(day, true);
            Refresh();
        }

        try
        {
#if UNITY_EDITOR
            if (ads == null) CompleteAd(false);
            else ads.Play("wheel_spin", CompleteAd);
#elif Ade_TT || Ade_WX
            ADManager.Instance.ShowReward(() => CompleteAd(true), () => CompleteAd(false));
#else
            CompleteAd(false);
#endif
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            CompleteAd(false);
        }
    }

    private void BeginSpin(string day, bool adCompleted)
    {
        int index = LuckyWheel.Select(prizes, random.NextDouble());
        WheelPrize prize = prizes[index];
        spinning = true;
        if (!state.TryStartWheelSpin(day, adCompleted, prize))
        {
            spinning = false;
            status.text = "抽奖条件已变化，请重试";
            Refresh();
            return;
        }
        status.text = string.Empty;
        Refresh();
        Play(rotationClip, rotationVolume, true);
        spinRoutine = StartCoroutine(AnimateSpin(index, prize));
    }

    private IEnumerator AnimateSpin(int index, WheelPrize prize)
    {
        float start = angle;
        float landing = index * LuckyWheel.SectorAngle;
        float travel = 4f * 360f + Mathf.Repeat(start - landing, 360f);
        for (float elapsed = 0f; elapsed < SpinSeconds; elapsed += Time.unscaledDeltaTime)
        {
            float progress = Mathf.Clamp01(elapsed / SpinSeconds);
            SetAngle(start - travel * (1f - Mathf.Pow(1f - progress, 4f)));
            yield return null;
        }

        SetAngle(landing);
        spinRoutine = null;
        spinning = false;
        audioSource.Stop();
        int granted = state.SettleWheelSpin();
        status.text = granted > 0 ? $"获得 {prize.Name} ×{granted}" : $"{prize.Name}余额已达上限";
        if (granted > 0)
        {
            Play(winClip, winVolume, false);
            rewardFx?.Invoke(prize.Kind, granted, CoinFlyHelper.GetScreenPosition(disc));
        }
        Refresh();
    }

    private void SetAngle(float value)
    {
        angle = Mathf.Repeat(value, 360f);
        disc.localRotation = Quaternion.Euler(0f, 0f, angle);
        Quaternion upright = Quaternion.Euler(0f, 0f, -angle);
        foreach (TMP_Text amount in amounts)
        {
            Transform prizeLabel = amount.transform.parent;
            if (prizeLabel != disc) prizeLabel.localRotation = upright;
        }
    }

    private void Play(AudioClip clip, float volume, bool loop)
    {
        if (!state.Sfx || clip == null) return;
        audioSource.clip = clip;
        audioSource.volume = volume;
        audioSource.loop = loop;
        audioSource.Play();
    }

}
