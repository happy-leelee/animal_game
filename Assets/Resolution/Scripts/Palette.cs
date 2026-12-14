using UnityEngine;

/// <summary>Shared color palette for the soft storybook nature scene.</summary>
public static class Palette
{
    public static readonly Color Forest = Hex("527A58");
    public static readonly Color Moss = Hex("8DAA6A");
    public static readonly Color DeepLeaf = Hex("234A40");
    public static readonly Color Bark = Hex("806347");
    public static readonly Color Water = Hex("5B9E9A");
    public static readonly Color Shadow = Hex("2D3730");
    public static readonly Color Discovery = Hex("F3CE74");
    public static readonly Color Flower = Hex("E99A79");

    public static Color Hex(string value)
    {
        ColorUtility.TryParseHtmlString(value, out var color);
        return color;
    }
}
