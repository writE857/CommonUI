using Ade_Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 共用的排行榜条目。兼容 RankItem、Self 和 Rank1～Rank3 的现有层级。
/// </summary>
public sealed class RankItem : MonoBehaviour
{
    [SerializeField] private Image avatarImage;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text valueText;
    [SerializeField] private TMP_Text rankText;
    private Image awardImage;
    private TMP_Text awardText;

    private RankAvatarLoader avatarLoader;
    private bool initialized;
    private static TMP_SpriteAsset nicknameEmojiAsset;

    public void Bind(DouyinRankItem item, string suffix, bool isSelf = false)
    {
        if (item == null)
        {
            BindEmpty();
            return;
        }

        EnsureReferences();
        SetNickname(item.nickname, isSelf ? "我" : "玩家");
        SetText(valueText, FormatValue(item.value, suffix));
        SetText(rankText, item.rank > 0 ? item.rank.ToString() : "--");
        SetAvatar(item.userImg);
        SetAward(null, 0);
    }

    public void BindEmpty(string text = "暂无玩家")
    {
        EnsureReferences();
        SetNickname(text, "暂无玩家");
        SetText(valueText, "--");
        SetText(rankText, "--");
        SetAvatar(null);
        SetAward(null, 0);
    }

    /// <summary>
    /// 本人资料与榜单成绩分开处理；没有平台成绩时不使用本地进度补造成绩。
    /// </summary>
    public void BindSelf(
        DouyinRankItem item,
        DouyinRankUser user,
        int selfRank,
        string suffix,
        string fallbackNickname = null,
        string fallbackAvatar = null)
    {
        EnsureReferences();
        string nickname = FirstNonEmpty(item == null ? null : item.nickname,
            user == null ? null : user.nickname, fallbackNickname, "我");
        string avatar = FirstNonEmpty(item == null ? null : item.userImg,
            user == null ? null : user.userImg, fallbackAvatar);
        int rank = selfRank > 0 ? selfRank : (item == null ? 0 : item.rank);

        SetNickname(nickname, "我");
        SetText(valueText, item == null || string.IsNullOrWhiteSpace(item.value)
            ? "暂无排名"
            : FormatValue(item.value, suffix));
        SetText(rankText, rank > 0 ? rank.ToString() : "--");
        SetAvatar(avatar);
        SetAward(null, 0);
    }

    public void SetAward(Sprite icon, int count)
    {
        EnsureReferences();
        bool hasAward = count > 0;
        if (awardText != null)
        {
            awardText.text = hasAward ? count.ToString() : string.Empty;
            awardText.gameObject.SetActive(hasAward);
        }

        if (awardImage != null)
        {
            awardImage.sprite = icon;
            awardImage.gameObject.SetActive(hasAward && icon != null);
        }
    }

    private void EnsureReferences()
    {
        if (initialized)
            return;

        // 前三名的 IconBase 是名次底框，真实头像是同级 Icon。
        if (avatarImage == null)
            avatarImage = FindComponent<Image>("Icon") ?? FindComponent<Image>("IconBase");
        if (nameText == null)
            nameText = FindComponent<TMP_Text>("NameText") ?? FindComponent<TMP_Text>("Image/NameText");
        if (valueText == null)
            valueText = FindComponent<TMP_Text>("ValueText") ?? FindComponent<TMP_Text>("Image/ValueText");
        if (rankText == null)
            rankText = FindComponent<TMP_Text>("RankText");
        if (awardImage == null)
            awardImage = FindComponent<Image>("Award") ?? FindComponent<Image>("Image/Award");
        if (awardText == null)
            awardText = FindComponent<TMP_Text>("AwardText") ?? FindComponent<TMP_Text>("Image/AwardText");

        PrepareText(nameText);
        if (nameText != null && nameText.spriteAsset == null)
        {
            // 昵称单独使用表情图集；全局默认 Sprite Asset 是棋盘物品图集。
            if (nicknameEmojiAsset == null)
                nicknameEmojiAsset = Resources.Load<TMP_SpriteAsset>("Sprite Assets/EmojiOne");
            nameText.spriteAsset = nicknameEmojiAsset;
            nameText.tintAllSprites = false;
        }
        PrepareText(valueText);
        PrepareText(rankText);
        PrepareText(awardText);
        if (awardText != null)
            awardText.gameObject.SetActive(false);
        if (awardImage != null)
            awardImage.gameObject.SetActive(false);

        if (avatarImage != null)
        {
            avatarLoader = GetComponent<RankAvatarLoader>();
            if (avatarLoader == null)
                avatarLoader = gameObject.AddComponent<RankAvatarLoader>();
        }
        initialized = true;
    }

    private T FindComponent<T>(string path) where T : Component
    {
        Transform child = transform.Find(path);
        return child == null ? null : child.GetComponent<T>();
    }

    private static void PrepareText(TMP_Text text)
    {
        if (text == null)
            return;
        text.richText = false;
        text.parseCtrlCharacters = false;
        text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Ellipsis;
    }

    private static void SetText(TMP_Text target, string text)
    {
        if (target != null)
            target.text = text ?? string.Empty;
    }

    private void SetNickname(string nickname, string fallback)
    {
        if (nameText != null)
            nameText.text = RankNicknameFormatter.Format(nickname, CanRenderNicknameCharacter, fallback);
    }

    private bool CanRenderNicknameCharacter(uint unicode)
    {
        TMP_FontAsset font = nameText.font;
        if (font == null)
            return false;

        // 使用 Unicode 码点查询；char 重载会拆开花体字母、表情的 UTF-16 代理对。
        if (TMP_FontAssetUtilities.GetCharacterFromFontAsset(unicode, font, true,
                nameText.fontStyle, nameText.fontWeight, out _) != null)
            return true;
        if (TMP_FontAssetUtilities.GetCharacterFromFontAssets(unicode, font, TMP_Settings.fallbackFontAssets,
                true, nameText.fontStyle, nameText.fontWeight, out _) != null)
            return true;
        TMP_FontAsset defaultFont = TMP_Settings.defaultFontAsset;
        if (defaultFont != null && defaultFont != font
            && TMP_FontAssetUtilities.GetCharacterFromFontAsset(unicode, defaultFont, true,
                nameText.fontStyle, nameText.fontWeight, out _) != null)
            return true;

        return TMP_FontAssetUtilities.GetSpriteCharacterFromSpriteAsset(unicode, nameText.spriteAsset, true) != null
            || TMP_FontAssetUtilities.GetSpriteCharacterFromSpriteAsset(unicode, TMP_Settings.defaultSpriteAsset, true) != null;
    }

    private void SetAvatar(string url)
    {
        if (avatarLoader != null)
            avatarLoader.SetAvatar(avatarImage, url);
    }

    private static string FormatValue(string value, string suffix)
    {
        return string.IsNullOrWhiteSpace(value) ? "--" : value + (suffix ?? string.Empty);
    }

    private static string FirstNonEmpty(params string[] values)
    {
        foreach (string value in values)
        {
            if (!string.IsNullOrWhiteSpace(value))
                return value;
        }
        return string.Empty;
    }
}
