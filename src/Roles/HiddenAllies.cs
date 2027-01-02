using HarmonyLib;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Écran de début, avec le mod : un Imposteur se voit seul, sinon il saurait qui est l'Agent double. C'est l'image qui change, jamais les rôles.
/// Sans le mod, il voit ses vrais alliés. Ne pas lui envoyer de faux rôle : en 0.40.0, un allié reçu d'abord comme Coéquipier le restait sans doute.
/// Une fois l'Imposteur éjecté, son jeu ne comptait plus aucun Imposteur en vie, croyait la partie finie et gardait l'écran noir.
/// </summary>
[HarmonyPatch]
internal static class HiddenAllies
{
    [HarmonyPrefix, HarmonyPatch(typeof(IntroCutscene), nameof(IntroCutscene.BeginImpostor))]
    private static void ShowAlone(Il2CppSystem.Collections.Generic.List<PlayerControl> yourTeam)
    {
        for (var i = yourTeam.Count - 1; i >= 0; i--)
            if (yourTeam[i] == null || !yourTeam[i].AmOwner) yourTeam.RemoveAt(i);
    }
}
