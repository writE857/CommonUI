using UnityEngine;
using UnityEngine.UI;

public sealed class ToolRewardPreview : MonoBehaviour
{
    [SerializeField] private GameObject _basketRow;
    [SerializeField] private Image[] _baskets;
    [SerializeField] private RectTransform _pond;
    [SerializeField] private RectTransform _fishLayer;
    [SerializeField] private Image[] _fish;

    private PondTool _tool;
    private float _startedAt;
    private Vector2 _pondRestPosition;
    private Vector2 _fishRestPosition;

    private void Awake()
    {
        _pondRestPosition = _pond.anchoredPosition;
        _fishRestPosition = _fishLayer.anchoredPosition;
    }

    public void Show(PondTool tool)
    {
        _tool = tool;
        _startedAt = Time.unscaledTime;

        bool showBaskets = tool == PondTool.Remove || tool == PondTool.Basket;
        _basketRow.SetActive(showBaskets);
        _pond.gameObject.SetActive(!showBaskets);
        _fishLayer.gameObject.SetActive(tool != PondTool.Basket);
        _pond.anchoredPosition = _pondRestPosition;
        _fishLayer.anchoredPosition = _fishRestPosition;

        Image lockedBasket = _baskets[_baskets.Length - 1];
        lockedBasket.color = Color.white;
        lockedBasket.rectTransform.localScale = Vector3.one;
        if (tool == PondTool.Quake)
            _fish[0].transform.SetAsFirstSibling();
        Render(0f);
    }

    private void Update() => Render(Time.unscaledTime - _startedAt);

    private void Render(float elapsed)
    {
        switch (_tool)
        {
            case PondTool.Remove:
                AnimateRemove(Mathf.Repeat(elapsed, 2.7f));
                break;
            case PondTool.Basket:
                AnimateBasket(Mathf.Repeat(elapsed, 2.5f));
                break;
            case PondTool.Shuffle:
                AnimateShuffle(elapsed);
                break;
            case PondTool.Quake:
                AnimateQuake(Mathf.Repeat(elapsed, 2.6f));
                break;
        }
    }

    private void AnimateRemove(float time)
    {
        float reappear = SmoothProgress(time, 2.35f, 0.35f);
        for (int i = 0; i < _fish.Length; i++)
        {
            Vector2 mouth = _baskets[i].rectTransform.anchoredPosition + new Vector2(0f, 34f);
            float jump = Progress(time, 0.52f + i * 0.18f, 0.72f);
            float arc = Mathf.Sin(jump * Mathf.PI);
            Vector2 offset = new Vector2((i - 1) * 45f * jump, 92f * arc + jump * 27f);
            float alpha = 1f - SmoothProgress(jump, 0.55f, 0.45f);
            Vector2 position = time < 2.35f ? mouth + offset : mouth;
            SetFishPose(i, position, 0.62f + arc * 0.3f, arc * (i - 1) * 24f, Mathf.Max(alpha, reappear));
        }
    }

    private void AnimateBasket(float time)
    {
        Image basket = _baskets[_baskets.Length - 1];
        float unlock = SmoothProgress(time, 0.62f, 0.48f);
        float relock = SmoothProgress(time, 2.15f, 0.35f);
        basket.color = Color.Lerp(new Color(0.22f, 0.22f, 0.22f), Color.white, unlock - relock);
        float bounce = Mathf.Sin(Progress(time, 0.62f, 0.58f) * Mathf.PI);
        basket.rectTransform.localScale = Vector3.one * (1f + bounce * 0.12f);
    }

    private void AnimateShuffle(float elapsed)
    {
        const float duration = 2.2f;
        float cycle = Mathf.Repeat(elapsed, duration * _fish.Length) / duration;
        float swap = Mathf.Floor(cycle) + SmoothProgress((cycle % 1f) * duration, 0.5f, 0.95f);
        for (int i = 0; i < _fish.Length; i++)
        {
            float angle = Mathf.PI + (i + swap) * 2f * Mathf.PI / _fish.Length;
            Vector2 position = new Vector2(Mathf.Cos(angle) * 94f, Mathf.Sin(angle) * 53f);
            SetFishPose(i, position, 0.88f, Mathf.Cos(angle) * 16f, 1f);
        }
    }

    private void AnimateQuake(float time)
    {
        float shakeTime = Progress(time, 0.55f, 0.65f);
        float shake = Mathf.Sin(shakeTime * 8f * Mathf.PI) * (1f - shakeTime);
        Vector2 vibration = new Vector2(14f, 3f) * shake;
        _pond.anchoredPosition = _pondRestPosition + vibration;
        _fishLayer.anchoredPosition = _fishRestPosition + vibration;

        float rise = SmoothProgress(time, 0.68f, 0.56f);
        float settle = SmoothProgress(time, 2f, 0.6f);
        float height = rise - settle;
        Transform target = _fish[0].transform;
        int layer = height > 0.35f ? _fishLayer.childCount - 1 : 0;
        if (target.GetSiblingIndex() != layer)
            target.SetSiblingIndex(layer);

        SetFishPose(0, new Vector2(0f, Mathf.Lerp(-23f, 60f, height)), 0.83f + height * 0.26f, -12f * height, 1f);
        SetFishPose(1, new Vector2(-58f, -24f), 0.88f, 8f, 1f);
        SetFishPose(2, new Vector2(62f, -12f), 0.88f, -14f, 1f);
    }

    private void SetFishPose(int index, Vector2 position, float scale, float angle, float alpha)
    {
        Image image = _fish[index];
        RectTransform rect = image.rectTransform;
        rect.anchoredPosition = position;
        rect.localScale = Vector3.one * scale;
        rect.localRotation = Quaternion.Euler(0f, 0f, angle);
        image.canvasRenderer.SetAlpha(alpha);
    }

    private static float Progress(float time, float start, float duration) =>
        Mathf.Clamp01((time - start) / duration);

    private static float SmoothProgress(float time, float start, float duration) =>
        Mathf.SmoothStep(0f, 1f, Progress(time, start, duration));
}
