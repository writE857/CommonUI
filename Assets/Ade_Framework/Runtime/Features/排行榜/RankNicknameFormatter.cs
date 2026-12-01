using System;
using System.Globalization;
using System.Text;

/// <summary>只处理昵称的显示副本，不修改平台资料或上传数据。</summary>
internal static class RankNicknameFormatter
{
    private static readonly string[] LatinLigatures = { "ff", "fi", "fl", "ffi", "ffl", "st", "st" };

    public static string Format(string nickname, Func<uint, bool> canRender, string fallback = "玩家")
    {
        if (canRender == null)
            throw new ArgumentNullException(nameof(canRender));

        var result = new StringBuilder();
        AppendReadable(result, nickname, canRender, true);
        string displayName = result.ToString().Trim();
        if (!string.IsNullOrWhiteSpace(displayName))
            return displayName;

        // 有真实昵称时，即使当前字体整段缺字也保留原名，不替换成“玩家”或“我”。
        // fallback 只用于平台确实没有提供昵称的情况。
        if (!string.IsNullOrWhiteSpace(nickname))
            return nickname;

        result.Clear();
        AppendReadable(result, fallback, canRender, true);
        return result.ToString().Trim();
    }

    private static void AppendReadable(StringBuilder result, string value, Func<uint, bool> canRender,
        bool normalizeUnsupported)
    {
        if (string.IsNullOrEmpty(value))
            return;

        for (int index = 0; index < value.Length;)
        {
            int start = index;
            uint unicode = value[index++];
            if (char.IsHighSurrogate((char)unicode))
            {
                if (index >= value.Length || !char.IsLowSurrogate(value[index]))
                    continue;
                unicode = (uint)char.ConvertToUtf32(value[start], value[index++]);
            }
            else if (char.IsLowSurrogate((char)unicode))
                continue;

            if (char.IsWhiteSpace(value, start))
            {
                if (result.Length > 0 && result[result.Length - 1] != ' ' && canRender(' '))
                    result.Append(' ');
                continue;
            }

            // Emoji 和组合成分保留原样；不能因图集暂未收录而删掉玩家昵称的一部分。
            if (IsEmojiCodePoint(unicode))
            {
                result.Append(value, start, index - start);
                continue;
            }

            UnicodeCategory category = CharUnicodeInfo.GetUnicodeCategory(value, start);
            // 过滤控制符、方向控制符与无效字符；Emoji 的连接符已在上方保留。
            if (category == UnicodeCategory.Control || category == UnicodeCategory.Format
                || unicode == 0xFFFD || (unicode >= 0xFE00 && unicode <= 0xFE0F)
                || (unicode >= 0xE0100 && unicode <= 0xE01EF))
                continue;

            if (canRender(unicode))
            {
                result.Append(value, start, index - start);
                continue;
            }

            if (normalizeUnsupported)
            {
                // Unity Mono 的 Normalize 不会分解辅助平面的数学花体字母。
                // 该区块按 52 个大小写字母、10 个数字重复编码，显式处理保证各平台一致。
                if (unicode >= 0x1D400 && unicode <= 0x1D6A3
                    && category != UnicodeCategory.OtherNotAssigned)
                {
                    int letter = (int)(unicode - 0x1D400) % 52;
                    char plain = (char)(letter < 26 ? 'A' + letter : 'a' + letter - 26);
                    if (canRender(plain))
                        result.Append(plain);
                    continue;
                }
                if (unicode >= 0x1D7CE && unicode <= 0x1D7FF)
                {
                    char plain = (char)('0' + (unicode - 0x1D7CE) % 10);
                    if (canRender(plain))
                        result.Append(plain);
                    continue;
                }

                // 缺字时再尝试兼容分解：① -> 1、é -> e + 重音。
                // 原本可显示的字保持原样；分解后仍缺字的表情/符号不生成方块。
                string normalized = unicode >= 0xFB00 && unicode <= 0xFB06
                    ? LatinLigatures[(int)(unicode - 0xFB00)]
                    : value.Substring(start, index - start).Normalize(NormalizationForm.FormKD);
                AppendReadable(result, normalized, canRender, false);
            }
        }
    }

    private static bool IsEmojiCodePoint(uint unicode)
    {
        // 包含表情主体、肤色、区域旗帜，以及 ZWJ、显示选择符、键帽和旗帜标签。
        return (unicode >= 0x1F000 && unicode <= 0x1FAFF)
            || (unicode >= 0x2300 && unicode <= 0x23FF)
            || (unicode >= 0x25AA && unicode <= 0x27BF)
            || (unicode >= 0x2B00 && unicode <= 0x2BFF)
            || (unicode >= 0x2194 && unicode <= 0x2199)
            || (unicode >= 0x21A9 && unicode <= 0x21AA)
            || (unicode >= 0xE0020 && unicode <= 0xE007F)
            || unicode == 0x00A9 || unicode == 0x00AE || unicode == 0x200D
            || unicode == 0x203C || unicode == 0x2049 || unicode == 0x20E3
            || unicode == 0x2122 || unicode == 0x2139 || unicode == 0x24C2
            || unicode == 0x2934 || unicode == 0x2935 || unicode == 0x3030
            || unicode == 0x303D || unicode == 0x3297 || unicode == 0x3299
            || unicode == 0xFE0E || unicode == 0xFE0F;
    }
}
