using System.Collections.Generic;
using UnityEngine;

namespace EvenMoreRoles.Roles;

/// <summary>Dessin du pouvoir sur le Kill Button ou le bouton d'un rôle du jeu. Les fichiers portent l'identifiant du rôle.</summary>
internal static class ButtonArt
{
    private sealed record Drawing(string RoleId, Sprite Original, Sprite Sprite);

    private static readonly Dictionary<int, Drawing> Current = new(); // Par bouton.

    /// <summary>À appeler à chaque image : le jeu remet parfois son propre dessin.</summary>
    /// <param name="roleId">Vide pour rendre au bouton le dessin du jeu.</param>
    public static void Draw(ActionButton button, string roleId)
    {
        var graphic = button.graphic;
        if (graphic == null || graphic.sprite == null) return;

        var id = button.GetInstanceID();
        Current.TryGetValue(id, out var drawing);
        var isDrawn = drawing != null && graphic.sprite == drawing.Sprite;
        if (isDrawn && drawing!.RoleId == roleId) return;

        var original = isDrawn ? drawing!.Original : graphic.sprite;
        var path = $"buttons/{roleId}.png";
        if (roleId == "" || !EmbeddedImages.Exists(path))
        {
            if (isDrawn) Show(graphic, original);
            return;
        }

        if (drawing == null || drawing.RoleId != roleId || drawing.Original != original || drawing.Sprite == null)
            Current[id] = drawing = new Drawing(roleId, original, EmbeddedImages.LoadToFit(path, original.bounds));
        Show(graphic, drawing.Sprite);
    }

    private static void Show(SpriteRenderer graphic, Sprite sprite)
    {
        graphic.sprite = sprite;
        CooldownHelpers.SetCooldownNormalizedUvs(graphic); // Sinon le cooldown assombrit une mauvaise partie du dessin.
    }
}
