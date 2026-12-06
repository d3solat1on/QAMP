namespace QAMP.Models;

public static class EqualizerPresets
{
    public static readonly IReadOnlyDictionary<string, float[]> Presets =
        new Dictionary<string, float[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["Default"] = [0, 0, 0, 0, 0, 0, 0, 0, 0, 0],
            ["Bass Boost"] = [8, 10, 7, 3, 0, 0, 2, 4, 6, 5],
            ["Rock"] = [5, 4, 3, 1, -1, -1, 2, 4, 5, 3],
            ["Classical"] = [4, 3, 2, 1, 1, 1, 2, 3, 4, 4],
            ["Pop"] = [-2, -1, 1, 2, 4, 4, 3, 1, -1, -2],
            ["Lo-Fi"] = [4, 3, 2, 2, 3, 4, 3, 1, -3, -5],
            ["Electronic"] = [7, 6, 3, -1, -3, -3, 0, 4, 7, 8],
            ["Vocal"] = [-5, -4, -2, 2, 5, 6, 4, 2, 0, -2],
            ["Metal"] = [6, 5, 2, -2, -3, -1, 3, 5, 4, 2],
            ["808"] = [12, 11, 8, 2, -2, -1, 1, 4, 8, 10],
            ["Jazz"] = [4, 3, 1, 2, -1, -1, 0, 1, 3, 4],
            ["Hip-Hop"] = [9, 8, 5, 2, -1, 1, 2, 1, 3, 4],
            ["Ambient"] = [3, 2, 1, 0, 1, 1, 2, 3, 4, 3],
            ["Podcast"] = [-6, -4, -1, 3, 5, 5, 3, 0, -2, -4],
            ["Night"] = [5, 4, 2, 0, -1, 0, 1, 2, 4, 5]
        };
}