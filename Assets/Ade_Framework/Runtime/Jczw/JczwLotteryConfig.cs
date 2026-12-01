using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Ade_Framework.Jczw
{
    /// <summary>当前小游戏项目的抽奖配置；仅包含配置，不代表已抽奖或已发奖。</summary>
    [Serializable]
    public sealed class JczwLotteryConfigData
    {
        public long project_id;
        public int item_count;
        public decimal probability_total;
        public JczwLotteryConfigItem[] items;
    }

    /// <summary>保持 Excel 顺序和字段拼写的抽奖条目。概率使用 decimal，不归一化。</summary>
    [Serializable]
    public sealed class JczwLotteryConfigItem
    {
        public int ID;
        public decimal Probability;
        public int[] RewardID;
        public int[] RewardCount;
        public int CreditsUnm;
    }

    internal sealed class JczwLotteryConfigResponse
    {
        public int code = -1;
        public string message;
        public string error_code;
        public JczwLotteryConfigData data;
    }

    /// <summary>局部精确解析，避免 JsonUtility 忽略 decimal 或 LitJson 先转换成 double。</summary>
    internal static class JczwLotteryConfigParser
    {
        private const string StringPrefix = "s:";
        private const string NumberPrefix = "n:";
        private static readonly Regex JsonNumber = new Regex(
            @"\A-?(?:0|[1-9][0-9]*)(?:\.[0-9]+)?(?:[eE][+-]?[0-9]+)?\z");

        public static JczwLotteryConfigResponse Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            string adapted = PreserveNumberTokens(json);
            if (adapted == null) return null;
            LitJson.JsonData root = LitJson.JsonMapper.ToObject(adapted);
            if (root == null || !root.IsObject) return null;

            int code;
            if (!TryReadInt(Property(root, "code"), out code)) return null;
            var response = new JczwLotteryConfigResponse
            {
                code = code,
                message = ReadString(Property(root, "message")),
                error_code = ReadString(Property(root, "error_code"))
            };
            if (code != 0) return response;

            response.data = ReadData(Property(root, "data"));
            if (response.data == null)
                response.message = "Lottery configuration response is invalid.";
            return response;
        }

        private static JczwLotteryConfigData ReadData(LitJson.JsonData data)
        {
            if (data == null || !data.IsObject) return null;
            long projectId;
            int itemCount;
            decimal total;
            LitJson.JsonData items = Property(data, "items");
            if (!long.TryParse(Number(Property(data, "project_id")), NumberStyles.AllowLeadingSign,
                    CultureInfo.InvariantCulture, out projectId) || projectId <= 0
                || !TryReadInt(Property(data, "item_count"), out itemCount)
                || itemCount <= 0 || itemCount > 10000
                || !TryReadDecimal(Property(data, "probability_total"), out total)
                || items == null || !items.IsArray || items.Count != itemCount)
                return null;

            var result = new JczwLotteryConfigData
            {
                project_id = projectId, item_count = itemCount, probability_total = total,
                items = new JczwLotteryConfigItem[itemCount]
            };
            var ids = new HashSet<int>();
            decimal sum = 0m;
            for (int i = 0; i < itemCount; i++)
            {
                JczwLotteryConfigItem item = ReadItem(items[i]);
                if (item == null || !ids.Add(item.ID)) return null;
                result.items[i] = item;
                sum += item.Probability;
            }
            return sum == total ? result : null;
        }

        private static JczwLotteryConfigItem ReadItem(LitJson.JsonData data)
        {
            if (data == null || !data.IsObject) return null;
            int id, credits;
            decimal probability;
            int[] rewardIds = ReadIntArray(Property(data, "RewardID"), false);
            int[] rewardCounts = ReadIntArray(Property(data, "RewardCount"), true);
            if (!TryReadInt(Property(data, "ID"), out id) || id <= 0
                || !TryReadInt(Property(data, "CreditsUnm"), out credits) || credits < 0
                || !TryReadDecimal(Property(data, "Probability"), out probability)
                || probability > 9999999999.9999999999m
                || rewardIds == null || rewardCounts == null || rewardIds.Length != rewardCounts.Length)
                return null;
            return new JczwLotteryConfigItem
            {
                ID = id, Probability = probability, RewardID = rewardIds,
                RewardCount = rewardCounts, CreditsUnm = credits
            };
        }

        private static int[] ReadIntArray(LitJson.JsonData data, bool nonnegative)
        {
            if (data == null || !data.IsArray) return null;
            var result = new int[data.Count];
            for (int i = 0; i < result.Length; i++)
                if (!TryReadInt(data[i], out result[i]) || (nonnegative && result[i] < 0)) return null;
            return result;
        }

        private static LitJson.JsonData Property(LitJson.JsonData source, string name)
        {
            var dictionary = source as IDictionary;
            string key = StringPrefix + name;
            return dictionary != null && dictionary.Contains(key) ? source[key] : null;
        }

        private static string ReadString(LitJson.JsonData value)
        {
            if (value == null || !value.IsString) return null;
            string text = (string)value;
            return text.StartsWith(StringPrefix, StringComparison.Ordinal) ? text.Substring(StringPrefix.Length) : null;
        }

        private static string Number(LitJson.JsonData value)
        {
            if (value == null || !value.IsString) return null;
            string text = (string)value;
            return text.StartsWith(NumberPrefix, StringComparison.Ordinal) ? text.Substring(NumberPrefix.Length) : null;
        }

        private static bool TryReadInt(LitJson.JsonData value, out int number)
        {
            return int.TryParse(Number(value), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out number);
        }

        private static bool TryReadDecimal(LitJson.JsonData value, out decimal number)
        {
            number = 0m;
            string token = Number(value);
            if (token == null) return false;
            int exponentPosition = token.IndexOfAny(new[] { 'e', 'E' });
            int coefficientEnd = exponentPosition < 0 ? token.Length : exponentPosition;
            int exponent = 0;
            if (exponentPosition >= 0 && !int.TryParse(token.Substring(exponentPosition + 1),
                    NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out exponent)) return false;
            int point = token.IndexOf('.');
            int fractionDigits = point < 0 ? 0 : coefficientEnd - point - 1;
            // The contract has at most ten fractional places. Check the lexeme first so
            // decimal.TryParse cannot round excess precision or underflow a tiny value to zero.
            if ((long)fractionDigits - exponent > 10) return false;
            return decimal.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out number)
                && number >= 0m;
        }

        // LitJson's numeric DOM stores fractions as double. Keep each JSON number's original
        // lexeme in a tagged string before parsing structure. Original strings (including keys)
        // get a different tag, so a JSON string such as "0.1" cannot pass as a numeric field.
        // Escapes and nesting are still validated by LitJson; the number grammar is checked here.
        private static string PreserveNumberTokens(string json)
        {
            var output = new StringBuilder(json.Length);
            for (int i = 0; i < json.Length; i++)
            {
                char character = json[i];
                if (character == '"')
                {
                    output.Append('"').Append(StringPrefix);
                    bool closed = false;
                    while (++i < json.Length)
                    {
                        character = json[i];
                        output.Append(character);
                        if (character == '\\')
                        {
                            if (++i >= json.Length) return null;
                            output.Append(json[i]);
                        }
                        else if (character == '"')
                        {
                            closed = true;
                            break;
                        }
                    }
                    if (!closed) return null;
                }
                else if (character == '-' || (character >= '0' && character <= '9'))
                {
                    int start = i;
                    while (i + 1 < json.Length && !char.IsWhiteSpace(json[i + 1])
                        && json[i + 1] != ',' && json[i + 1] != ']' && json[i + 1] != '}') i++;
                    string token = json.Substring(start, i - start + 1);
                    if (!JsonNumber.IsMatch(token)) return null;
                    output.Append('"').Append(NumberPrefix).Append(token).Append('"');
                }
                else output.Append(character);
            }
            return output.ToString();
        }
    }
}
