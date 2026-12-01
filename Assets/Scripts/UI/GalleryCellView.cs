using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 图鉴二级网格的格子。静态烘焙在 prefab 里，运行时只切换显隐与领取状态，不生成节点。
/// </summary>
public sealed class GalleryCellView : MonoBehaviour
{
    [Header("数据")]
    /// <summary>该格在 GalleryCatalog 中的 atlasIndex。</summary>
    public int atlasIndex;
    /// <summary>该格所属分类（CategoryNames 下标）。</summary>
    public int category;

    [Header("节点")]
    public GameObject cell;
    public Image frame;
    public GameObject iconNode;
    public Image icon;
    public GameObject unknownNode;
    public TMP_Text unknown;
    public TMP_Text label;
    public TMP_Text status;
    public GameObject claimNode;
    public Button claim;
    public TMP_Text claimLabel;
    public GameObject dotNode;

    /// <summary>
    /// 格子在 prefab 里是静态烘焙的，数量随图鉴物种走，逐个在 Inspector 里绑太啰嗦；
    /// 这里由格子自己接管「领取」按钮，把 this 交给图鉴窗口，代码里没有任何集中式注册表。
    /// </summary>
    private void Awake()
    {
        if (claim != null) claim.onClick.AddListener(OnClaimClicked);
    }

    public void OnClaimClicked()
    {
        GalleryController gallery = FindFirstObjectByType<GalleryController>(FindObjectsInactive.Include);
        if (gallery != null) gallery.ClaimGalleryCell(this);
    }

    public void ShowProgress(bool discovered, bool claimed, bool canClaim)
    {
        bool hasReward = discovered && !claimed;
        if (frame != null)
            frame.color = discovered ? new Color(1f, .98f, .92f) : new Color(.89f, .84f, .74f);
        if (label != null) label.text = discovered ? GalleryCatalog.NameOf(atlasIndex) : "未知物种";
        if (iconNode != null) iconNode.SetActive(discovered);
        if (unknownNode != null) unknownNode.SetActive(!discovered);
        if (status != null)
        {
            status.text = discovered ? "已领取" : "未解锁";
            status.gameObject.SetActive(!hasReward);
        }
        if (claimNode != null) claimNode.SetActive(hasReward);
        if (claim != null) claim.interactable = canClaim;
        if (claimLabel != null)
        {
            claimLabel.richText = true;
            CurrencyRichText.Bind(claimLabel);
            claimLabel.text = $"领取 {CurrencyRichText.Coin(GalleryCatalog.CoinReward)}";
        }
        if (dotNode != null) dotNode.SetActive(canClaim);
    }
}
