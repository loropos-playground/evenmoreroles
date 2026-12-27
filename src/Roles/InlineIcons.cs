using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Icônes au milieu d'un texte centré en bas de l'écran, pour ceux qui ont le mod. Dans le texte, une icône s'écrit « {timer} »
/// et une flèche reste une flèche : le dessin se pose sur un caractère invisible, qui lui garde la place.
/// </summary>
internal static class InlineIcons
{
    public const string Target = "{target} ";
    public const string Contract = "{contract} ";
    public const string Timer = "{timer} ";
    public const string Oil = "{oil} ";
    public const string Sabotage = "{sabotage} ";
    public const string Bell = "{bell} ";

    private const string Placeholder = "M";
    private const string Edge = "|"; // Le jeu ne mesure pas une espace en fin de texte.

    private static readonly Regex Marker = new($"\\{{([a-z]+)\\}}|[{string.Concat(Arrow.Arrows)}]");
    private static readonly Regex Named = new("\\{[a-z]+\\} ?");
    private static readonly List<SpriteRenderer> Drawn = new();

    /// <summary>Le même texte sans les icônes, pour les joueurs sans le mod.</summary>
    public static string Remove(string text) => Named.Replace(text, "");

    /// <summary>Écrit le texte et pose ses icônes. Le texte doit être centré et aligné en bas.</summary>
    public static void Write(TextMeshPro label, string text)
    {
        var lines = text.Split('\n');
        var height = label.GetPreferredValues(Placeholder).y;
        var lineHeight = label.GetPreferredValues($"{Placeholder}\n{Placeholder}").y - height;
        var edge = label.GetPreferredValues(Edge).x;
        var bottom = label.rectTransform.rect.yMin;
        var used = 0;

        for (var i = 0; i < lines.Length; i++)
        {
            var written = new StringBuilder();
            var icons = new List<(string Name, float Angle, float Start, float End)>();
            var last = 0;
            foreach (Match match in Marker.Matches(lines[i]))
            {
                written.Append(lines[i], last, match.Index - last);
                last = match.Index + match.Length;
                var start = Width(written);
                var isArrow = !match.Groups[1].Success;
                written.Append("<alpha=#00>").Append(isArrow ? match.Value : Placeholder).Append("<alpha=#FF>");
                icons.Add((isArrow ? "arrow" : match.Groups[1].Value, isArrow ? Arrow.AngleOf(match.Value) - 90f : 0f, start, Width(written)));
            }

            written.Append(lines[i], last, lines[i].Length - last);
            lines[i] = written.ToString();
            if (icons.Count == 0) continue;

            var left = -Width(written) / 2f;
            var y = bottom + (lines.Length - 1 - i) * lineHeight + height / 2f;
            foreach (var (name, angle, start, end) in icons)
                Place(label, used++, name, angle, new Vector3(left + (start + end) / 2f, y, -0.1f), height * 0.85f);
        }

        for (var i = used; i < Drawn.Count; i++)
            if (Drawn[i] != null) Drawn[i].gameObject.SetActive(false);
        label.SetText(string.Join("\n", lines));

        float Width(StringBuilder start) => label.GetPreferredValues(start + Edge).x - edge;
    }

    private static void Place(TextMeshPro label, int index, string name, float angle, Vector3 position, float size)
    {
        if (index == Drawn.Count) Drawn.Add(null!);
        var icon = Drawn[index];
        if (icon == null)
        {
            var item = new GameObject($"EMR_Icon{index}") { layer = label.gameObject.layer };
            item.transform.SetParent(label.transform, false);
            Drawn[index] = icon = item.AddComponent<SpriteRenderer>();
        }

        icon.gameObject.SetActive(true);
        if (icon.sprite == null || icon.sprite.name != name)
        {
            icon.sprite = EmbeddedImages.LoadToFit($"icons/{name}.png", new Bounds(Vector3.zero, Vector3.one));
            icon.sprite.name = name;
        }

        icon.transform.localScale = Vector3.one * size;
        icon.transform.localPosition = position;
        icon.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
    }
}
