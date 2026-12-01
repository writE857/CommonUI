using TMPro;
using UnityEngine;

/// <summary>Builds TMP rich-text tags for named fish sprites in FishIconsAtlas.</summary>
public static class FishRichText
{
    private const string AtlasResourcePath = "Sprite Assets/FishIconsAtlas";

    public static readonly string[] SpriteNames =
    {
        "clownfish", "blue_shark", "pufferfish", "sea_shrimp", "river_crab", "tortoise",
        "dolphin", "scallop", "ray", "seahorse", "lobster", "jellyfish", "sunfish", "nautilus",
        "starfish", "kelp", "orca", "conch", "ribbonfish", "sea_turtle", "octopus", "mussel",
        "koi", "grass_carp", "frog", "tadpole", "betta", "catfish", "river_snail", "crayfish",
        "duckweed", "lotus_root", "river_clam", "eel", "river_shrimp", "seaweed", "water_bamboo",
        "crocodile", "water_chestnut", "gorgon_nut"
    };
    private static TMP_SpriteAsset _atlas;

    private static TMP_SpriteAsset Atlas
    {
        get
        {
            if (_atlas == null)
            {
                _atlas = Resources.Load<TMP_SpriteAsset>(AtlasResourcePath);
                if (_atlas != null) _atlas.UpdateLookupTables();
            }

            return _atlas;
        }
    }

    public static void Bind(TMP_Text text)
    {
        TMP_SpriteAsset atlas = Atlas;
        if (text != null && atlas != null && text.spriteAsset != atlas)
            text.spriteAsset = atlas;
    }

    public static string Icon(int kind)
    {
        return kind >= 0 && kind < SpriteNames.Length
            ? $"<sprite name=\"{SpriteNames[kind]}\">"
            : string.Empty;
    }

    public static string Icon(Sprite sprite)
    {
        if (sprite == null || !sprite.name.StartsWith("fish_kind")) return string.Empty;
        string kindText = sprite.name.Substring("fish_kind".Length);
        return int.TryParse(kindText, out int kind) ? Icon(kind) : string.Empty;
    }

    public static string WithText(int kind, string text)
    {
        string icon = Icon(kind);
        return string.IsNullOrEmpty(icon) ? text : icon + " " + text;
    }

    public static string ResourceIcon(int kind)
    {
        return kind >= 0 && kind < SpriteNames.Length
            ? $"<sprite=\"FishIconsAtlas\" name=\"{SpriteNames[kind]}\">"
            : string.Empty;
    }
}
