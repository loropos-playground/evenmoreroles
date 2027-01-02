using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace EvenMoreRoles.Features;

/// <summary>Un rôle montré sur l'écran d'accueil. Key est son identifiant ; son nom français est dessiné dans name-*.png.</summary>
internal sealed record HomeRole(string Key, string Description, Color Accent);

/// <summary>Images de l'écran d'accueil, embarquées dans la DLL. Elles sont dessinées par tools/ecran-accueil.</summary>
internal static class HomeScreenArt
{
    /// <summary>Les tailles sont données pour un écran de 1920 x 1080, haut de 6 unités.</summary>
    public const float PixelsPerUnit = 180f;

    /// <summary>Marge transparente autour de chaque texte, en pixels du dessin.</summary>
    public const float Margin = 12f;

    private const float TextScale = 2f;
    private const float SceneScale = 4f / 3f;

    private static readonly Color Impostor = new Color32(255, 106, 94, 255);
    private static readonly Color Crewmate = new Color32(125, 184, 255, 255);

    /// <summary>Chaque rôle a son propre décor. L'ordre est tiré au hasard une fois par lancement du jeu, et les chevrons le suivent.</summary>
    public static readonly HomeRole[] Roles = new HomeRole[]
    {
        new("vampire", "Sa morsure tue quatre secondes plus tard.", new Color32(255, 90, 80, 255)),
        new("witch", "Ses victimes marquées meurent après le meeting.", Impostor),
        new("jester", "Il gagne seul si tu votes contre lui.", new Color32(255, 210, 87, 255)),
        new("deathtask", "Il donne une tâche à finir à temps, sinon tu meurs.", Impostor),
        new("arsonist", "Il huile tout le monde, et gagne seul.", new Color32(255, 179, 71, 255)),
        new("journalist", "Il révèle un duo croisé pendant la manche.", Crewmate),
        new("doctor", "Il sait depuis quand un corps est mort.", Crewmate),
    }.OrderBy(_ => System.Random.Shared.Next()).ToArray();

    private static readonly Dictionary<string, Sprite> Cache = new();

    public static Sprite Text(string name, Vector2 pivot) => Get($"{name}.png", pivot, PixelsPerUnit * TextScale);

    public static Sprite Scene(HomeRole role) => Get($"scene-{role.Key}.jpg", new Vector2(0.5f, 0.5f), PixelsPerUnit * SceneScale);

    private static Sprite Get(string file, Vector2 pivot, float pixelsPerUnit)
    {
        if (Cache.TryGetValue(file, out var cached) && cached != null) return cached;
        var sprite = EmbeddedImages.Load($"home/{file}", pivot, pixelsPerUnit);
        return Cache[file] = sprite;
    }
}
