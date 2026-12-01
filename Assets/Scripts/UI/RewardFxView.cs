using UnityEngine;

// @trace UI-005, MECH-002
public sealed class RewardFxView : MonoBehaviour
{
    public RectTransform layer;

    private CoinFlyEffect effect;

    public void Configure(Sprite coins, Sprite tickets)
    {
        effect = CoinFlyEffect.Instance;
        if (effect == null)
        {
            // 放在独立 Overlay 画布上，运营弹窗或遮罩打开时也能飞到顶栏。
            var overlay = new GameObject("RewardFlyOverlay", typeof(RectTransform), typeof(Canvas));
            DontDestroyOnLoad(overlay);
            Canvas canvas = overlay.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10000;
            effect = overlay.AddComponent<CoinFlyEffect>();
        }

        effect.ConfigureSprites(coins, tickets);
    }

    public void Play(Sprite sprite, Vector2 source, RectTransform target, int count)
    {
        if (effect == null || sprite == null || target == null || count <= 0)
            return;

        effect.PlayFromScreen(source, CoinFlyHelper.GetScreenPosition(target), count, sprite);
    }
}
