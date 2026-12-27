using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace EvenMoreRoles;

/// <summary>Images du dossier assets/, embarquées dans la DLL. Le chemin est celui du fichier, par exemple « menu/magnifier.png ».</summary>
internal static class EmbeddedImages
{
    private static readonly Dictionary<string, Texture2D> Cache = new();
    private static readonly Dictionary<string, Sprite> Units = new();

    public static Sprite Load(string path, Vector2 pivot, float pixelsPerUnit)
    {
        var texture = LoadTexture(path);
        var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), pivot, pixelsPerUnit);
        sprite.hideFlags |= HideFlags.HideAndDontSave;
        return sprite;
    }

    public static bool Exists(string path) => Assembly.GetExecutingAssembly().GetManifestResourceInfo(path) != null;

    /// <summary>Une image qui tient dans le cadre donné, centrée, sans être déformée.</summary>
    public static Sprite LoadToFit(string path, Bounds frame)
    {
        var texture = LoadTexture(path);
        var pixelsPerUnit = Mathf.Max(texture.width / frame.size.x, texture.height / frame.size.y);
        var pivot = new Vector2(0.5f - frame.center.x * pixelsPerUnit / texture.width, 0.5f - frame.center.y * pixelsPerUnit / texture.height);
        return Load(path, pivot, pixelsPerUnit);
    }

    /// <summary>Une image qui tient dans un carré de côté 1, gardée en mémoire.</summary>
    public static Sprite LoadUnit(string path)
    {
        if (!Units.TryGetValue(path, out var sprite) || sprite == null) Units[path] = sprite = LoadToFit(path, new Bounds(Vector3.zero, Vector3.one));
        return sprite;
    }

    private static Texture2D LoadTexture(string path)
    {
        if (Cache.TryGetValue(path, out var cached) && cached != null) return cached;

        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(path) ?? throw new FileNotFoundException(path);
        using var memory = new MemoryStream();
        stream.CopyTo(memory);

        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
        if (!ImageConversion.LoadImage(texture, memory.ToArray(), true)) throw new InvalidDataException(path);
        // Sans cela, Unity libère les images à chaque changement de scène.
        texture.hideFlags |= HideFlags.HideAndDontSave;
        return Cache[path] = texture;
    }
}
