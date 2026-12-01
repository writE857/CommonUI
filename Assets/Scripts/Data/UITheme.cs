using TMPro;
using UnityEngine;

[CreateAssetMenu(fileName = "UITheme", menuName = "Common UI/Theme")]
public sealed class UITheme : ScriptableObject
{
    [Header("字体（TMP）")]
    public TMP_FontAsset font;

    [Header("程序化占位精灵（Editor 构建脚本生成）")]
    public Sprite roundedSprite;
    public Sprite circleSprite;

    [Header("卡通海洋主题 — 九宫格（Editor 构建脚本生成）")]
    public Sprite pillSprite;
    public Sprite cardSprite;
    public Sprite yellowButtonSprite;
    public Sprite greenButtonSprite;
    public Sprite gearSprite;

    [Header("玩法页 — 奶油底板 / 深棕条 / 道具卡 / 篓格 / 角标 / 鱼塘")]
    /// <summary>玩法页上半的奶油底板（到鱼塘下缘，下面接白底工具栏）。</summary>
    public Sprite boardSprite;
    /// <summary>天数条 / 剩余鱼篓条：深棕渐变圆角条。</summary>
    public Sprite barSprite;
    /// <summary>道具卡：黄色渐变 + 棕描边。</summary>
    public Sprite toolSprite;
    /// <summary>空鱼篓格子：近白底 + 极浅描边。</summary>
    public Sprite slotSprite;
    /// <summary>道具次数角标：绿色圆角方块。</summary>
    public Sprite badgeSprite;
    /// <summary>鱼塘：奶油外框 + 深棕描边 + 青色水面，一张九宫格搞定。</summary>
    public Sprite pondSprite;

    [Header("卡通海洋主题 — 美术素材（Assets/Art/UI/Fishpond）")]
    public Sprite mainBackground;
    public Sprite iconEnergy;
    public Sprite iconTicket;
    public Sprite iconCoin;
    public Sprite iconShare;
    public Sprite iconShop;
    public Sprite iconBell;
    public Sprite iconGift;
    public Sprite iconRank;
    public Sprite iconTask;
    public Sprite iconGallery;
    public Sprite iconClose;
    public Sprite iconBack;

    public MainMenuArt mainMenu;

    [Header("鱼塘玩法 — 海产 / 河鲜 / 顾客 / 道具（Assets/Art/UI/Fishpond）")]
    /// <summary>海产贴图，仅每日挑战使用。</summary>
    public Sprite[] seaFishSprites;
    /// <summary>河鲜贴图，仅经典模式使用。</summary>
    public Sprite[] riverFishSprites;
    /// <summary>按 fish_kind 文件编号排列的图鉴单图。</summary>
    public Sprite[] galleryFishSprites;
    /// <summary>订单顾客头像（猫咪 4 张）。</summary>
    public Sprite[] customerSprites;
    /// <summary>四个道具图标：移除 / 鱼篓 / 打乱 / 地震。</summary>
    public Sprite[] toolSprites;

    [Header("弹窗美术（Assets/Art/UI/Popups / MainMenu）")]
    /// <summary>剪贴板样式弹窗主体底板。</summary>
    public Sprite popupBoardSprite;
    /// <summary>弹窗标题牌，与主体底板分开叠放。</summary>
    public Sprite popupHeaderSprite;
    /// <summary>弹窗通用红色关闭按钮。</summary>
    public Sprite popupCloseSprite;
    /// <summary>弹窗列表与资源信息使用的长条底板。</summary>
    public Sprite popupRowSprite;
    /// <summary>弹窗按钮底板：木质牌匾 mode_button.png。</summary>
    public Sprite popupButtonSprite;

    [Header("局内场景美术（Assets/Art/UI/CatchPond）")]
    /// <summary>空鱼篓（墩子）单只，横向排一整行。</summary>
    public Sprite sceneBasket;
    /// <summary>顶栏三个数值框（空白木牌）。</summary>
    public Sprite sceneStatFrame;
    /// <summary>体力 / 票 / 金币图标。</summary>
    public Sprite sceneIconStamina;
    public Sprite sceneIconTicket;
    public Sprite sceneIconCoin;
    /// <summary>设置齿轮。</summary>
    public Sprite sceneIconGear;
    /// <summary>底部四个道具整图：移除 / 鱼篓 / 打乱 / 地震。</summary>
    public Sprite[] sceneToolSprites;

    [Header("色彩板（暖色卡通：奶油底 + 棕字 + 绿色/黄色按钮）")]
    public Color pageBackground = new Color(0.96f, 0.93f, 0.84f, 1f);
    public Color cardBackground = new Color(0.99f, 0.95f, 0.85f, 1f);
    public Color barBackground = new Color(0.54f, 0.33f, 0.21f, 1f);
    public Color buttonBackground = new Color(1f, 0.80f, 0.32f, 1f);
    public Color primary = new Color(0.43f, 0.27f, 0.15f, 1f);
    public Color success = new Color(0.50f, 0.78f, 0.25f, 1f);
    public Color warning = new Color(1f, 0.78f, 0.12f, 1f);
    public Color textPrimary = new Color(0.29f, 0.21f, 0.13f, 1f);
    public Color textSecondary = new Color(0.54f, 0.45f, 0.33f, 1f);
    public Color backdrop = new Color(0.16f, 0.10f, 0.04f, 0.62f);
    /// <summary>图标 / 图片占位块的颜色（浅底上要能看出块的位置）。</summary>
    public Color placeholder = new Color(0.86f, 0.80f, 0.66f, 1f);
    /// <summary>任务可领取红点。</summary>
    public Color dotColor = new Color(0.91f, 0.29f, 0.24f, 1f);
    /// <summary>叠在绿色背景上的图标文字（白字 + 棕描边）。</summary>
    public Color captionText = new Color(1f, 0.98f, 0.92f, 1f);

    /// <summary>池塘水面颜色（玩法页）。</summary>
    public Color pondWater = new Color(0.44f, 0.74f, 0.70f, 1f);

    [Header("尺寸（参考分辨率像素）")]
    [Min(20f)] public float buttonHeight = 68f;
    [Min(12f)] public float titleFontSize = 38f;
    [Min(12f)] public float bodyFontSize = 26f;

    public TMP_FontAsset ResolvedFont => font != null ? font : TMP_Settings.defaultFontAsset;
}
