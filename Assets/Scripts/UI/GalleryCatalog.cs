/// <summary>
/// 图鉴静态数据：按生物学门类把 40 种海产分成 10 类。
/// atlasIndex 对应 fish_kind 文件编号与 FishRichText.SpriteNames（0~39）。
/// 「软体动物」6 种 + 「头足类」1 种（章鱼）= 7 种软体动物，避免与用户口径的「软体 7」重复计数。
/// </summary>
public static class GalleryCatalog
{
    public const int CategoryCount = 10;
    public const int SpeciesCount = 40;
    public const int CoinReward = 50;

    public static readonly string[] CategoryNames =
    {
        "鱼类", "软体动物", "甲壳动物", "爬行类", "两栖类",
        "水生植物", "刺胞动物", "棘皮动物", "头足类", "哺乳类"
    };

    public static readonly string[] CategoryNotes =
    {
        "硬骨鱼与软骨鱼", "贝类与螺类", "虾蟹", "龟与鳄", "蛙与蝌蚪",
        "水草与挺水作物", "水母", "海星", "章鱼", "鲸豚"
    };

    /// <summary>按 atlasIndex 索引的中文名。</summary>
    private static readonly string[] SpeciesNames = new string[SpeciesCount];

    /// <summary>按 atlasIndex 索引所属分类（CategoryNames 的下标）。</summary>
    private static readonly int[] SpeciesCategory = new int[SpeciesCount];

    /// <summary>每个分类包含的 atlasIndex，按展示顺序。</summary>
    public static readonly int[][] CategorySpecies = new int[CategoryCount][];

    static GalleryCatalog()
    {
        // 参数：atlasIndex, 中文名, 分类下标
        Add(0, "小丑鱼", 0); Add(2, "刺豚", 0); Add(8, "鳐鱼", 0); Add(9, "海马", 0);
        Add(12, "翻车鱼", 0); Add(1, "小鲨鱼", 0); Add(18, "带鱼", 0); Add(22, "锦鲤", 0);
        Add(23, "草鱼", 0); Add(26, "斗鱼", 0); Add(27, "鲇鱼", 0); Add(33, "鳝鱼", 0);

        Add(7, "扇贝", 1); Add(13, "鹦鹉螺", 1); Add(17, "海螺", 1);
        Add(21, "海虹", 1); Add(28, "田螺", 1); Add(32, "河蚌", 1);

        Add(10, "龙虾", 2); Add(3, "海洋大虾", 2); Add(4, "河蟹", 2);
        Add(29, "小龙虾", 2); Add(34, "河虾", 2);

        Add(19, "海龟", 3); Add(5, "乌龟", 3); Add(37, "鳄鱼", 3);

        Add(24, "青蛙", 4); Add(25, "蝌蚪", 4);

        Add(15, "海带", 5); Add(30, "浮萍", 5); Add(31, "莲藕", 5); Add(35, "海草", 5);
        Add(36, "茭白", 5); Add(38, "荸荠", 5); Add(39, "芡实", 5);

        Add(11, "水母", 6);
        Add(14, "海星", 7);
        Add(20, "章鱼", 8);
        Add(6, "海豚", 9); Add(16, "虎鲸", 9);

        var groups = new System.Collections.Generic.List<int>[CategoryCount];
        for (int i = 0; i < CategoryCount; i++) groups[i] = new System.Collections.Generic.List<int>();
        for (int i = 0; i < SpeciesCount; i++) groups[SpeciesCategory[i]].Add(i);
        for (int i = 0; i < CategoryCount; i++) CategorySpecies[i] = groups[i].ToArray();
    }

    private static void Add(int atlasIndex, string name, int category)
    {
        SpeciesNames[atlasIndex] = name;
        SpeciesCategory[atlasIndex] = category;
    }

    public static string NameOf(int atlasIndex)
    {
        return atlasIndex >= 0 && atlasIndex < SpeciesCount ? SpeciesNames[atlasIndex] : string.Empty;
    }

    public static int CategoryOf(int atlasIndex)
    {
        return atlasIndex >= 0 && atlasIndex < SpeciesCount ? SpeciesCategory[atlasIndex] : -1;
    }

    /// <summary>局内的 fish_kindN 贴图使用与图鉴相同的编号。</summary>
    public static int IndexOfFishSprite(string spriteName)
    {
        const string prefix = "fish_kind";
        if (string.IsNullOrEmpty(spriteName) || !spriteName.StartsWith(prefix, System.StringComparison.Ordinal))
            return -1;

        return int.TryParse(spriteName.Substring(prefix.Length), out int index) && index >= 0 && index < SpeciesCount
            ? index : -1;
    }

    public static int CountOf(int category)
    {
        return category >= 0 && category < CategoryCount ? CategorySpecies[category].Length : 0;
    }

    /// <summary>某素材在其分类里的展示序号（0 起），用于静态网格定位。</summary>
    public static int IndexInCategory(int atlasIndex)
    {
        int category = CategoryOf(atlasIndex);
        if (category < 0) return 0;
        int[] list = CategorySpecies[category];
        for (int i = 0; i < list.Length; i++)
            if (list[i] == atlasIndex) return i;
        return 0;
    }

    /// <summary>单个分类的最大格子数，决定二级网格内容区高度。</summary>
    public static int MaxCategoryCount
    {
        get
        {
            int max = 0;
            for (int i = 0; i < CategoryCount; i++)
                if (CategorySpecies[i].Length > max) max = CategorySpecies[i].Length;
            return max;
        }
    }
}
