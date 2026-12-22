using System.Reflection;
using MiraAPI.Utilities.Assets;

namespace LadderMod;

public static class LadderAssets
{
    private static readonly Assembly Assembly = typeof(LadderAssets).Assembly;

    public static LoadableResourceAsset SheriffButton { get; } = new("LadderMod.Resources.SheriffButton.png", Assembly);
}
