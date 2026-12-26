namespace EvenMoreRoles;

internal static class GameState
{
    public static bool AmHost => AmongUsClient.Instance != null && AmongUsClient.Instance.AmHost;

    /// <summary>Vrai pendant une partie (pas dans le lobby, ni sur l'écran de fin).</summary>
    public static bool InGame => ShipStatus.Instance != null && AmongUsClient.Instance != null
        && (AmongUsClient.Instance.IsGameStarted || TutorialManager.InstanceExists);

    public static bool LocalPlayerIsDead
    {
        get
        {
            var player = PlayerControl.LocalPlayer;
            return player != null && player.Data != null && player.Data.IsDead;
        }
    }
}
