using System.Collections.Generic;
using System.Linq;
using EvenMoreRoles.Roles;
using EvenMoreRoles.Settings;
using HarmonyLib;
using UnityEngine;

namespace EvenMoreRoles.Features;

/// <summary>
/// Au début de la partie, l'hôte donne un pet au hasard aux joueurs qui n'en ont pas, visible par tous. Les autres gardent le leur.
/// C'est aussi le cas sans le réglage si un rôle de la partie tue avec son pet : en donner un seulement à lui le trahirait.
/// Chacun retrouve son apparence au lobby.
/// </summary>
[HarmonyPatch(typeof(RoleManager), nameof(RoleManager.SelectRoles))]
internal static class PetForAll
{
    private const float LoadingTime = 1f;
    private const float TimeBetweenPlayers = 0.05f; // Pour ne pas tout envoyer d'un coup dans une partie pleine.

    // Après le tirage : il faut savoir si un rôle de la partie tue avec son pet.
    [HarmonyPostfix, HarmonyPriority(Priority.Last)]
    private static void AfterSelection()
    {
        if (!GameState.AmHost || !GameSettings.PetForAll.Enabled && !PetKill.IsNeeded) return;
        Later.Run(LoadingTime, () =>
        {
            var pets = Pets();
            var delay = 0f;
            var given = 0;
            foreach (var player in PlayerControl.AllPlayerControls)
            {
                if (!NeedsPet(player) || pets.Count == 0) continue;
                var pet = pets[Random.Range(0, pets.Count)];
                var owner = player;
                Later.Run(delay, () => { if (NeedsPet(owner)) owner.RpcSetPet(pet); });
                delay += TimeBetweenPlayers;
                given++;
            }

            Plugin.Logger.LogInfo($"Pet pour tous : {given} pet(s) donné(s), {pets.Count} pet(s) possible(s)");
        });
    }

    private static bool NeedsPet(PlayerControl player) =>
        player != null && player.Data is { Disconnected: false, IsDead: false } && (string.IsNullOrEmpty(player.Data.DefaultOutfit.PetId) || player.Data.DefaultOutfit.PetId == PetData.EmptyId);

    /// <summary>Pets gratuits et pets de l'hôte. À défaut, ceux qui s'obtiennent en jouant : jamais un pet payant que l'hôte n'a pas.</summary>
    private static List<string> Pets()
    {
        var hats = HatManager.Instance;
        var pets = Ids(hats.allPets.Where(pet => pet != null && pet.Free).Concat(hats.GetUnlockedPets()));
        return pets.Count > 0 ? pets : Ids(hats.allPets.Where(pet => pet != null && pet.beanCost > 0 && pet.starCost == 0 && !pet.paidOnMobile));
    }

    private static List<string> Ids(IEnumerable<PetData> pets) =>
        pets.Where(pet => pet != null).Select(pet => pet.ProductId).Where(id => id != PetData.EmptyId).Distinct().ToList();
}
