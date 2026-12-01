using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 鱼塘网格的唯一真源：列数、格距、空格位置、抖动公式，以及鱼身在池子里的尺寸归一。
/// 以前这套算法写在 UILayoutFactory.BuildGameplayPage 里，物件层改用 SpriteRenderer 后
/// 布局（uGUI）和渲染（世界空间）两处都要用，抽出来避免各自演化后对不上。
/// </summary>
public static class PondGrid
{
    public const int Cols = 7;
    public const int Rows = 6;

    private const string CatfishSpecies = "fish_kind27";

    /// <summary>列距（像素）。</summary>
    public const float CellW = 142f;

    /// <summary>行距（像素）。</summary>
    public const float CellH = 145f;

    /// <summary>
    /// 整池鱼的默认倍率。参考「火锅游戏」那种铺满锅底的观感：
    /// 36 条鱼的可见墨水量加起来占池底六成上下，彼此压着，池底不漏大片空水。
    /// 实际开局会用 <see cref="SetRoundDensity"/> 按本局抽到的八种鱼再校准一次。
    /// </summary>
    private const float DefaultAreaScale = 2.05f;

    /// <summary>
    /// 当前这一局的整体倍率。每局抽到的八种鱼差别很大（八种虾米 vs 虎鲸鲨鱼），
    /// 用固定倍率必然一局空荡荡、一局挤爆，所以开局按「池子面积 × 目标覆盖率 ÷ 本局平均面积」反算。
    /// </summary>
    public static float FishAreaScale { get; private set; } = DefaultAreaScale;

    /// <summary>单条鱼的最长边上限（设计像素，默认倍率下）：最大的鱼横跨半个池子。</summary>
    public const float FishMaxLength = 500f;

    /// <summary>单条鱼的最短边目标（设计像素）：浮萍、田螺再小也要点得到。</summary>
    public const float FishMinLength = 56f;

    /// <summary>开局用本局实际鱼种校准整池倍率。</summary>
    public static void SetRoundDensity(float scale)
    {
        FishAreaScale = Mathf.Clamp(scale, 1.2f, 3f);
    }

    public static void ResetRoundDensity()
    {
        FishAreaScale = DefaultAreaScale;
    }

    /// <summary>
    /// 池子里每条鱼的目标「可见面积」（设计像素²）。这是**唯一**决定鱼大小的东西：
    /// 素材是 300×200 还是别的、留白多少、画布多大，全都不参与，素材只提供长宽比。
    ///
    /// 定表思路：一格约 142×145，「中等鱼」取 3000 上下（乘完倍率后长边约一格）；
    /// 再按「一眼看上去多大」往上 / 往下拉 —— 虎鲸横跨半个池子，海星、扇贝只有小半格。
    /// 面积跨度 1:40（浮萍 420 ~ 虎鲸 17000），长边跨度约 1:9，一眼能看出「鲨鱼比海星大」。
    /// 实际画面尺寸 = 表值 ÷ 该鱼填充率 × FishAreaScale²，所以这里只标相对档位、不写死像素：
    /// 整池大小由每局自动校准，微调某一条只改它自己那一行。
    /// </summary>
    private static readonly Dictionary<string, float> FishAreaTable = new Dictionary<string, float>
    {
        // —— 海产池 21 种：按「一眼看上去多大」排，不按真实体长 ——
        { "fish_kind16", 17000f }, // 虎鲸     独一档，横跨半个池子
        { "fish_kind1",  13300f }, // 小鲨鱼   第二大，细长但够长
        { "fish_kind6",  11500f }, // 海豚
        { "fish_kind12", 11000f }, // 翻车鱼   又圆又大
        { "fish_kind19",  6500f }, // 海龟     圆盘，显分量
        { "fish_kind8",   4800f }, // 鳐鱼     扁宽
        { "fish_kind20",  5200f }, // 章鱼
        { "fish_kind15",  4500f }, // 海带     长条植物
        { "fish_kind11",  2600f }, // 水母
        { "fish_kind10",  3100f }, // 龙虾     细长
        { "fish_kind2",   3000f }, // 刺豚
        { "fish_kind18",  2700f }, // 带鱼     极细长
        { "fish_kind14",  2200f }, // 海星     团块，必须明显小于鲨鱼
        { "fish_kind13",  2000f }, // 鹦鹉螺
        { "fish_kind0",   1700f }, // 小丑鱼
        { "fish_kind3",   1500f }, // 皮皮虾
        { "fish_kind9",   1400f }, // 海马
        { "fish_kind7",   1150f }, // 扇贝
        { "fish_kind17",  1150f }, // 海螺
        { "fish_kind21",   950f }, // 海虹
        { "fish_kind34",   850f }, // 河虾

        // —— 淡水池塘 19 种 ——
        { "fish_kind37", 16500f }, // 鳄鱼     池塘霸主
        { CatfishSpecies, 8000f }, // 鲇鱼
        { "fish_kind22",  7200f }, // 锦鲤
        { "fish_kind5",   2800f }, // 乌龟
        { "fish_kind23",  5800f }, // 草鱼
        { "fish_kind35",  4500f }, // 海草
        { "fish_kind33",  3400f }, // 鳝鱼
        { "fish_kind31",  3500f }, // 莲藕
        { "fish_kind4",   1600f }, // 河蟹
        { "fish_kind29",  1800f }, // 小龙虾
        { "fish_kind24",  1400f }, // 青蛙
        { "fish_kind36",  1900f }, // 茭白
        { "fish_kind26",  1300f }, // 斗鱼
        { "fish_kind32",  1700f }, // 河蚌
        { "fish_kind28",  1050f }, // 田螺
        { "fish_kind38",   850f }, // 荸荠
        { "fish_kind39",   850f }, // 芡实
        { "fish_kind25",   550f }, // 蝌蚪
        { "fish_kind30",   420f }, // 浮萍
    };

    /// <summary>表里没有的素材（新加的鱼）按「中等鱼」处理，不会一上来就变成巨物。</summary>
    private const float FishDefaultArea = 5000f;

    /// <summary>
    /// 每种鱼「不透明像素」占内容包围盒的比例，由 PNG 的 alpha 通道直接量出。
    ///
    /// 为什么必须要有这一列：面积表定的是**看得见的墨水量**，但缩放只能按包围盒做。
    /// 小鲨鱼是细长带透明鱼鳍的（0.30），海星是实心五角星（0.46），河蚌更实（0.77）。
    /// 只按包围盒等面积，海星的外框反而比鲨鱼矮不了多少，画面上就变成「海星比鲨鱼还大」。
    /// 除以这里的填充率之后，每条鱼摊到屏幕上的有色像素才真正按面积表排队。
    /// 换素材时和 FishContent 一起重量一遍。
    /// </summary>
    private static readonly Dictionary<string, float> FishFillTable = new Dictionary<string, float>
    {
        { "fish_kind0", 0.519f }, { "fish_kind1", 0.290f }, { "fish_kind2", 0.517f },
        { "fish_kind3", 0.483f }, { "fish_kind4", 0.568f }, { "fish_kind5", 0.740f },
        { "fish_kind6", 0.444f }, { "fish_kind7", 0.742f }, { "fish_kind8", 0.248f },
        { "fish_kind9", 0.524f }, { "fish_kind10", 0.500f }, { "fish_kind11", 0.445f },
        { "fish_kind12", 0.415f }, { "fish_kind13", 0.667f }, { "fish_kind14", 0.455f },
        { "fish_kind15", 0.509f }, { "fish_kind16", 0.428f }, { "fish_kind17", 0.494f },
        { "fish_kind18", 0.451f }, { "fish_kind19", 0.473f }, { "fish_kind20", 0.299f },
        { "fish_kind21", 0.608f }, { "fish_kind22", 0.338f }, { "fish_kind23", 0.523f },
        { "fish_kind24", 0.616f }, { "fish_kind25", 0.439f }, { "fish_kind26", 0.523f },
        { "fish_kind27", 0.360f }, { "fish_kind28", 0.722f }, { "fish_kind29", 0.372f },
        { "fish_kind30", 0.845f }, { "fish_kind31", 0.330f }, { "fish_kind32", 0.771f },
        { "fish_kind33", 0.553f }, { "fish_kind34", 0.288f }, { "fish_kind35", 0.309f },
        { "fish_kind36", 0.557f }, { "fish_kind37", 0.421f }, { "fish_kind38", 0.644f },
        { "fish_kind39", 0.750f },
    };

    /// <summary>表里没有的素材按「半实心」估，误差不会太离谱。</summary>
    private const float FishDefaultFill = 0.5f;

    /// <summary>
    /// 各鱼种不透明内容在单图中的实际尺寸（像素），由 PNG 的 alpha 包围盒量出。
    /// 导入设置里 physicsShape 是空的，运行时读不到纹理像素，所以静态记录一份；
    /// 换素材时重新量一遍这张表即可。
    /// </summary>
    private static readonly Dictionary<string, Vector2> FishContent = new Dictionary<string, Vector2>
    {
        { "fish_kind0", new Vector2(360f, 106f) },
        { "fish_kind1", new Vector2(564f, 193f) },
        { "fish_kind2", new Vector2(238f, 344f) },
        { "fish_kind3", new Vector2(296f, 77f) },
        { "fish_kind4", new Vector2(260f, 190f) },
        { "fish_kind5", new Vector2(213f, 130f) },
        { "fish_kind6", new Vector2(564f, 181f) },
        { "fish_kind7", new Vector2(159f, 160f) },
        { "fish_kind8", new Vector2(314f, 348f) },
        { "fish_kind9", new Vector2(105f, 250f) },
        { "fish_kind10", new Vector2(130f, 348f) },
        { "fish_kind11", new Vector2(301f, 310f) },
        { "fish_kind12", new Vector2(492f, 246f) },
        { "fish_kind13", new Vector2(307f, 120f) },
        { "fish_kind14", new Vector2(143f, 144f) },
        { "fish_kind15", new Vector2(240f, 187f) },
        { "fish_kind16", new Vector2(564f, 255f) },
        { "fish_kind17", new Vector2(109f, 225f) },
        { "fish_kind18", new Vector2(551f, 65f) },
        { "fish_kind19", new Vector2(363f, 348f) },
        { "fish_kind20", new Vector2(402f, 348f) },
        { "fish_kind21", new Vector2(88f, 95f) },
        { "fish_kind22", new Vector2(394f, 172f) },
        { "fish_kind23", new Vector2(384f, 70f) },
        { "fish_kind24", new Vector2(192f, 208f) },
        { "fish_kind25", new Vector2(110f, 27f) },
        { "fish_kind26", new Vector2(184f, 287f) },
        { "fish_kind27", new Vector2(244f, 76f) },
        { "fish_kind28", new Vector2(65f, 77f) },
        { "fish_kind29", new Vector2(169f, 197f) },
        { "fish_kind30", new Vector2(64f, 66f) },
        { "fish_kind31", new Vector2(300f, 190f) },
        { "fish_kind32", new Vector2(170f, 98f) },
        { "fish_kind33", new Vector2(434f, 59f) },
        { "fish_kind34", new Vector2(136f, 190f) },
        { "fish_kind35", new Vector2(339f, 290f) },
        { "fish_kind36", new Vector2(81f, 250f) },
        { "fish_kind37", new Vector2(544f, 241f) },
        { "fish_kind38", new Vector2(86f, 86f) },
        { "fish_kind39", new Vector2(91f, 92f) },
    };

    /// <summary>
    /// 取素材对应的鱼种 key。优先用 sprite 名；运行时克隆出来的精灵偶尔带后缀，
    /// 就退回贴图名（两者在 Single 导入模式下都是文件名 fish_kindN）。
    /// </summary>
    private static string SpeciesKey(Sprite sprite)
    {
        if (sprite == null) return string.Empty;
        if (FishAreaTable.ContainsKey(sprite.name)) return sprite.name;
        Texture texture = sprite.texture;
        if (texture != null && FishAreaTable.ContainsKey(texture.name)) return texture.name;
        return sprite.name;
    }

    internal static bool IsCatfish(Sprite sprite) => SpeciesKey(sprite) == CatfishSpecies;

    /// <summary>鱼身内容的实际尺寸（世界单位）。表里没有的素材退回整张画布。</summary>
    public static Vector2 FishContentSize(Sprite sprite)
    {
        if (sprite == null) return Vector2.zero;
        Vector2 pixels = FishContent.TryGetValue(SpeciesKey(sprite), out Vector2 content)
            ? content
            : sprite.rect.size;
        return pixels / Mathf.Max(1f, sprite.pixelsPerUnit);
    }

    /// <summary>表里的原始面积（未乘全局倍率），用于算相对档位。</summary>
    private static float RawArea(Sprite sprite)
    {
        return FishAreaTable.TryGetValue(SpeciesKey(sprite), out float value) ? value : FishDefaultArea;
    }

    /// <summary>同 <see cref="RawArea"/>，供外部按本局鱼种反算整池密度。</summary>
    public static float RawAreaOf(Sprite sprite) => RawArea(sprite);

    /// <summary>该鱼种内容包围盒里「实心」占多少（0~1）。</summary>
    public static float FishFill(Sprite sprite)
    {
        return FishFillTable.TryGetValue(SpeciesKey(sprite), out float value)
            ? Mathf.Clamp(value, 0.18f, 0.9f)
            : FishDefaultFill;
    }

    /// <summary>该鱼种的目标可见面积（设计像素²），直接查表 × 全局倍率。</summary>
    public static float FishArea(Sprite sprite)
    {
        float area = RawArea(sprite);
        return area * FishAreaScale * FishAreaScale;
    }

    /// <summary>
    /// 把鱼身内容缩到「该鱼种的目标面积」所需的 localScale。
    ///
    /// 先把目标面积除以填充率还原成**包围盒**面积，再用素材自身长宽比解外框：
    /// 细长又透明的鱼（小鲨鱼 0.30）外框要放大才能凑够同样的墨水，
    /// 实心团块（海星 0.46、河蚌 0.77）外框自然就小一圈——「鲨鱼比海星大」由此成立。
    /// 最后夹在 FishMinLength ~ FishMaxLength 之间：带鱼不会被为了凑面积拉成半个池子，
    /// 浮萍也不会小到点不到。
    /// </summary>
    public static float FishScaleToSize(Sprite sprite, float worldScale = 1f)
    {
        Vector2 content = FishContentSize(sprite);
        if (content.x <= 0f || content.y <= 0f) return worldScale;

        float unit = Mathf.Approximately(worldScale, 0f) ? 1f : worldScale;
        float area = FishArea(sprite) / FishFill(sprite) * unit * unit;
        float aspect = content.x / content.y;
        float width = Mathf.Sqrt(area * aspect);
        float height = width / aspect;

        float longest = Mathf.Max(width, height);
        // 上限跟着整池倍率走：把一池虾米放大到铺满时，不能让大鱼全被同一个硬上限削平。
        float maxLength = FishMaxLength * Mathf.Sqrt(FishAreaScale / DefaultAreaScale) * unit;
        float minLength = FishMinLength * unit;
        if (longest > maxLength)
        {
            float k = maxLength / longest;
            width *= k;
            height *= k;
        }
        else if (longest < minLength)
        {
            float k = minLength / longest;
            width *= k;
            height *= k;
        }

        float fit = Mathf.Min(width / content.x, height / content.y);
        // 鲇鱼在整池密度和尺寸上限确定后，再把长宽等比缩小一半。
        return IsCatfish(sprite) ? fit * 0.5f : fit;
    }

    /// <summary>
    /// 把鱼身内容等比塞进 box（世界单位）。UI 格子（鱼篓 / 订单卡）以「塞得下」优先，
    /// 但按体型留 70%~100% 的差别，免得虎鲸和浮萍在格子里一样大。
    /// </summary>
    public static float FishScaleToFit(Sprite sprite, Vector2 box, float minSizeRatio = 0.7f)
    {
        Vector2 content = FishContentSize(sprite);
        if (content.x <= 0f || content.y <= 0f) return 1f;
        float fit = Mathf.Min(box.x / content.x, box.y / content.y);
        return fit * Mathf.Lerp(minSizeRatio, 1f, FishBuildRatio(sprite));
    }

    /// <summary>体型在整张表里的归一位置（0 = 浮萍，1 = 虎鲸），给 UI 格子做轻微区分用。</summary>
    public static float FishBuildRatio(Sprite sprite)
    {
        return Mathf.InverseLerp(Mathf.Sqrt(420f), Mathf.Sqrt(17000f), Mathf.Sqrt(RawArea(sprite)));
    }

    /// <summary>参考图不是满格：留 6 个空格，鱼才呈现「成行但透气」的观感。</summary>
    private static readonly int[] Holes = { 8, 22, 31, 33, 38, 40 };

    /// <summary>
    /// 第 index 条鱼落在第几格（0 在左上、行优先）。前几条按行紧凑排放。
    /// </summary>
    public static int Cell(int index)
    {
        if (index < 3) return index;
        int cell = 2;
        for (int i = 3; i <= index; i++)
        {
            do { cell++; }
            while (cell < Cols * Rows && (cell < 3 || System.Array.IndexOf(Holes, cell) >= 0));
        }
        return cell;
    }

    /// <summary>第 index 条鱼相对鱼塘中心的像素偏移（x 向右为正、y 向上为正）。</summary>
    public static Vector2 Offset(int index) => Offset(index, CellH);

    /// <summary>
    /// 同上，但行距可以按鱼塘实际高度传入：屏幕拉长时鱼塘变高，行距跟着撑开，
    /// 池子不会被压在中间留一大片空白水面。
    /// </summary>
    public static Vector2 Offset(int index, float cellH)
    {
        int cell = Cell(index);
        int col = cell % Cols;
        int row = cell / Cols;

        // 行内左右交替错位 + 少量抖动：像参考图那样「成行但不呆板」。
        float jitterX = ((index * 37) % 13) - 6f + (row % 2 == 0 ? -6f : 6f);
        float jitterY = ((index * 53) % 11) - 5f;
        float x = (col - (Cols - 1) * 0.5f) * CellW + jitterX;
        float y = ((Rows - 1) * 0.5f - row) * cellH + jitterY;
        return new Vector2(x, y);
    }

    /// <summary>轻微随机旋转（-6°~6°），避免鱼像印刷品一样整齐。</summary>
    public static float Rotation(int index)
    {
        return ((index * 29) % 13) - 6f;
    }
}
