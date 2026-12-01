using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 「这塘我包了」卡通风格素材库：负责把 PNG 按精灵规格导入，并程序化生成
/// 胶囊 / 卡片 / 按钮这类可九宫格拉伸的贴图（原工程没有对应九宫格资源）。
/// 全部是幂等的：重复执行只补缺失项，不覆盖已生成资产。
/// </summary>
public static class UIArtLibrary
{
    /// <summary>PNG 素材目录（文件名即资源名）。</summary>
    public const string ArtFolder = "Assets/Art/UI/Fishpond";

    /// <summary>程序化生成的九宫格贴图目录。</summary>
    public const string GenFolder = "Assets/Art/UI";

    // ---------------- 导入 ----------------

    /// <summary>把素材目录下所有 PNG 统一成「Sprite / 单图 / 全矩形 / 不压缩」。</summary>
    public static void ImportAll(string folder = ArtFolder)
    {
        if (!AssetDatabase.IsValidFolder(folder)) return;
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) continue;

            bool dirty = false;
            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                dirty = true;
            }
            if (importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
                dirty = true;
            }
            if (!Mathf.Approximately(importer.spritePixelsPerUnit, 100f))
            {
                importer.spritePixelsPerUnit = 100f;
                dirty = true;
            }
            if (importer.mipmapEnabled)
            {
                importer.mipmapEnabled = false;
                dirty = true;
            }
            if (!importer.alphaIsTransparency)
            {
                importer.alphaIsTransparency = true;
                dirty = true;
            }
            if (importer.filterMode != FilterMode.Bilinear)
            {
                importer.filterMode = FilterMode.Bilinear;
                dirty = true;
            }
            if (importer.wrapMode != TextureWrapMode.Clamp)
            {
                importer.wrapMode = TextureWrapMode.Clamp;
                dirty = true;
            }
            if (importer.maxTextureSize < 2048)
            {
                importer.maxTextureSize = 2048;
                dirty = true;
            }
            if (importer.textureCompression != TextureImporterCompression.Uncompressed)
            {
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                dirty = true;
            }

            // 卡通素材边缘透明，用 FullRect 避免 Tight 网格把描边裁掉。
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            if (settings.spriteMeshType != SpriteMeshType.FullRect)
            {
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
                dirty = true;
            }

            if (dirty) importer.SaveAndReimport();
        }
    }

    /// <summary>按资源名取精灵（素材文件名不含扩展名）。</summary>
    public static Sprite Load(string name)
    {
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ArtFolder + "/" + name + ".png");
        if (sprite == null) Debug.LogWarning("[UIArtLibrary] missing sprite: " + name);
        return sprite;
    }

    // ---------------- 程序化九宫格 ----------------

    /// <summary>圆角矩形（可九宫格拉伸）：外描边 + 奶白描边 + 渐变填充 + 顶部高光。</summary>
    public static Sprite CreateSliced(string fileName, int size, float radius, float borderWidth,
        Color fillTop, Color fillBottom, Color borderColor, float outlineWidth, Color outlineColor, int slice)
    {
        string path = GenFolder + "/" + fileName + ".asset";
        Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (existing != null) return existing;

        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = fileName,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        var pixels = new Color[size * size];
        float half = size * 0.5f;
        float extent = half - 0.5f;
        float r = Mathf.Clamp(radius, 1f, extent);
        Vector2 center = new Vector2(half, half);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                Vector2 q = new Vector2(Mathf.Abs(p.x - center.x), Mathf.Abs(p.y - center.y)) - new Vector2(extent, extent) + new Vector2(r, r);
                Vector2 outside = new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f));
                float distance = Mathf.Min(Mathf.Max(q.x, q.y), 0f) + outside.magnitude - r;

                float alpha = Mathf.Clamp01(0.5f - distance);
                if (alpha <= 0f)
                {
                    pixels[y * size + x] = Color.clear;
                    continue;
                }

                float depth = -distance;
                Color color;
                if (depth < outlineWidth) color = outlineColor;
                else if (depth < outlineWidth + borderWidth) color = borderColor;
                else
                {
                    float t = Mathf.Clamp01(y / (size - 1f));
                    color = Color.Lerp(fillBottom, fillTop, t * t * (3f - 2f * t));
                    // 顶部高光：卡通按钮的塑料感，越靠上越亮。
                    float gloss = Mathf.SmoothStep(0.58f, 0.96f, t) * 0.16f;
                    color = Color.Lerp(color, Color.white, gloss);
                }
                color.a *= alpha;
                pixels[y * size + x] = color;
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();
        return Save(texture, path, fileName, slice);
    }

    /// <summary>齿轮图标：奶白圆盘 + 棕色八齿，用于顶栏设置按钮。</summary>
    public static Sprite CreateGear(string fileName, int size)
    {
        string path = GenFolder + "/" + fileName + ".asset";
        Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (existing != null) return existing;

        Color plate = new Color32(0xF7, 0xE7, 0xC6, 0xFF);
        Color ink = new Color32(0x6E, 0x45, 0x26, 0xFF);

        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = fileName,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        var pixels = new Color[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - half;
                float dy = y + 0.5f - half;
                float radius = Mathf.Sqrt(dx * dx + dy * dy) / half;
                float alpha = Mathf.Clamp01((0.98f - radius) * half);
                if (alpha <= 0f)
                {
                    pixels[y * size + x] = Color.clear;
                    continue;
                }

                Color color = plate;
                float angle = Mathf.Atan2(dy, dx);
                bool tooth = Mathf.Cos(angle * 8f) > 0f;
                float outer = tooth ? 0.74f : 0.60f;
                if (radius > 0.34f && radius < outer) color = ink;
                color.a = alpha;
                pixels[y * size + x] = color;
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();
        return Save(texture, path, fileName, 0);
    }

    private static Sprite Save(Texture2D texture, string path, string name, int slice)
    {
        AssetDatabase.CreateAsset(texture, path);
        Vector4 border = slice > 0 ? new Vector4(slice, slice, slice, slice) : Vector4.zero;
        Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
            new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        sprite.name = name;
        AssetDatabase.AddObjectToAsset(sprite, texture);
        AssetDatabase.ImportAsset(path);
        return sprite;
    }

    /// <summary>生成本工程用到的全部九宫格贴图（存在则复用）。</summary>
    public static void BuildGenerated()
    {
        EnsureFolder(GenFolder);

        Color cream = new Color32(0xF7, 0xE7, 0xC6, 0xFF);
        Color darkBrown = new Color32(0x6E, 0x45, 0x26, 0xFF);

        // 顶栏数值胶囊：棕色填充 + 奶白描边 + 深棕外描边。
        CreateSliced("ui_pill_brown", 64, 30f, 5f,
            new Color32(0xA0, 0x67, 0x45, 0xFF), new Color32(0x84, 0x4F, 0x31, 0xFF),
            cream, 3f, darkBrown, 22);

        // 通用卡片 / 任务条：奶油底 + 棕描边。
        CreateSliced("ui_card_cream", 128, 22f, 8f,
            new Color32(0xFA, 0xEC, 0xC3, 0xFF), new Color32(0xF5, 0xDE, 0xAB, 0xFF),
            new Color32(0x8A, 0x56, 0x28, 0xFF), 0f, new Color32(0x8A, 0x56, 0x28, 0xFF), 30);

        // 主按钮：黄色 / 绿色两套（奶白内描边 + 深棕外描边）。
        CreateSliced("ui_btn_yellow", 128, 32f, 8f,
            new Color32(0xFF, 0xDC, 0x52, 0xFF), new Color32(0xFF, 0xBE, 0x14, 0xFF),
            new Color32(0xFF, 0xF7, 0xDE, 0xFF), 4f, darkBrown, 36);
        CreateSliced("ui_btn_green", 128, 32f, 8f,
            new Color32(0x9B, 0xDC, 0x5E, 0xFF), new Color32(0x6F, 0xBE, 0x33, 0xFF),
            new Color32(0xFF, 0xF7, 0xDE, 0xFF), 4f, darkBrown, 36);

        // ---------------- 玩法页（按参考图逐块还原） ----------------

        // 上半页奶油底板：无描边、无圆角，纯竖向渐变，铺满宽度后与下方白底形成硬分界。
        CreateSliced("ui_board_cream", 128, 2f, 0f,
            new Color32(0xFB, 0xEE, 0xCB, 0xFF), new Color32(0xF3, 0xDC, 0xA6, 0xFF),
            new Color32(0xF3, 0xDC, 0xA6, 0xFF), 0f, Color.clear, 0);

        // 天数条 / 剩余鱼篓条：深棕渐变 + 略亮的一圈边，无奶油内线。
        CreateSliced("ui_bar_dark", 128, 24f, 5f,
            new Color32(0x7A, 0x43, 0x27, 0xFF), new Color32(0x55, 0x25, 0x13, 0xFF),
            new Color32(0x8A, 0x4E, 0x2B, 0xFF), 0f, Color.clear, 24);

        // 道具卡：黄色渐变 + 棕色描边（比主按钮少一层奶白内线，贴近参考图的扁平感）。
        CreateSliced("ui_tool_card", 128, 30f, 7f,
            new Color32(0xFF, 0xDC, 0x61, 0xFF), new Color32(0xFF, 0xC9, 0x34, 0xFF),
            new Color32(0xB8, 0x7B, 0x2A, 0xFF), 0f, Color.clear, 36);

        // 空鱼篓格子：几乎与白底同色，只留一圈极浅边。
        CreateSliced("ui_slot_light", 128, 26f, 4f,
            new Color32(0xFC, 0xFC, 0xF9, 0xFF), new Color32(0xF7, 0xF7, 0xF2, 0xFF),
            new Color32(0xE7, 0xE4, 0xDB, 0xFF), 0f, Color.clear, 32);

        // 道具次数角标：绿色圆角方块。
        CreateSliced("ui_badge_green", 64, 16f, 4f,
            new Color32(0x8C, 0xCB, 0x4A, 0xFF), new Color32(0x6F, 0xB6, 0x31, 0xFF),
            new Color32(0x5F, 0x9E, 0x28, 0xFF), 0f, Color.clear, 22);

        // 鱼塘：奶油外框（16px）+ 深棕描边（8px）+ 青色水面，九宫格拉伸后边框厚度不变。
        // slice 必须小于纹理的一半：取 64 时中心区宽度为 0，SpriteRenderer 的 Sliced 不会生成中间网格，
        // 只剩四个角（uGUI 的 Image 会把退化中心拉伸成一个采样点，所以以前看不出问题）。
        CreateSliced("ui_pond", 128, 48f, 16f,
            new Color32(0x78, 0xC4, 0xB9, 0xFF), new Color32(0x68, 0xB4, 0xAA, 0xFF),
            new Color32(0xF8, 0xE6, 0xBB, 0xFF), 8f, new Color32(0x7F, 0x4C, 0x27, 0xFF), 48);

        CreateGear("ui_gear", 96);
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int slash = path.LastIndexOf('/');
        string parent = slash > 0 ? path.Substring(0, slash) : "Assets";
        string name = path.Substring(slash + 1);
        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }
}
