using System.Globalization;
using BepInEx.Configuration;
using UnityEngine;

namespace EvenMoreRoles.Settings;

/// <summary>
/// Un réglage de partie. L'hôte utilise sa valeur enregistrée, les autres celle que l'hôte leur envoie.
/// Un interrupteur est un nombre qui vaut 0 ou 1.
/// </summary>
internal sealed class Setting
{
    private readonly float _default;
    private ConfigEntry<float>? _saved;
    private float _received;
    private float? _ranked;

    private Setting(string key, string title, float defaultValue)
    {
        Key = key;
        Title = title;
        _default = _received = defaultValue;
    }

    public static Setting Toggle(string key, string title, bool on = false) => new(key, title, on ? 1f : 0f) { IsToggle = true, Max = 1f, Step = 1f };

    public static Setting Seconds(string key, string title, float defaultValue, float min, float max, float step) =>
        new(key, title, defaultValue) { Min = min, Max = max, Step = step };

    public static Setting Count(string key, string title, float defaultValue, float min, float max) =>
        Number(key, title, defaultValue, min, max, 1f, "");

    public static Setting Number(string key, string title, float defaultValue, float min, float max, float step, string suffix) =>
        new(key, title, defaultValue) { Min = min, Max = max, Step = step, Suffix = suffix };

    /// <summary>Un nombre dont le zéro veut dire « illimité » et s'affiche ∞.</summary>
    public static Setting OrInfinite(string key, string title, float defaultValue, float max, float step, string suffix) =>
        new(key, title, defaultValue) { Max = max, Step = step, Suffix = suffix, ZeroIsInfinity = true };

    public string Key { get; private set; }
    public string Title { get; }
    public bool IsToggle { get; private init; }
    public float Min { get; private init; }
    public float Max { get; private init; }
    public float Step { get; private init; }
    public bool ZeroIsInfinity { get; private init; }
    public string Suffix { get; private init; } = " s";

    /// <summary>En Ranked, la valeur imposée remplace celle de l'hôte, qui reste enregistrée.</summary>
    public float Value => !GameState.AmHost ? _received
        : _ranked is { } ranked && RankedMode.Current != null ? ranked
        : _saved?.Value ?? _default;

    /// <summary>Vrai si le mode Ranked a sa propre valeur pour ce réglage.</summary>
    public bool IsImposed => _ranked != null;

    public bool Enabled => Value > 0f;

    /// <summary>Format du nombre pour le jeu, unité comprise.</summary>
    public string Format => (Step < 1f ? "0.0" : "0") + (Suffix == "" ? "" : $"'{Suffix}'");
    public string ValueText => ZeroIsInfinity && Value <= 0f ? "∞" : Value.ToString(Format);

    /// <summary>Le nombre seul, pour une phrase : « 2,5 ».</summary>
    public string NumberText => Value.ToString("0.#", CultureInfo.InvariantCulture).Replace('.', ',');

    /// <summary>La durée, pour une phrase : « 2,5 secondes ».</summary>
    public string InSeconds => $"{NumberText} seconde{(Value >= 2f ? "s" : "")}";

    /// <summary>Range la clé sous l'identifiant du rôle, pour que deux rôles puissent avoir un réglage du même nom.</summary>
    public void SetOwner(string roleId) => Key = $"{roleId}.{Key}";

    public void Bind(ConfigFile config)
    {
        _saved = config.Bind("Partie", Key, _default, Title);
        _saved.Value = Clamp(_saved.Value);
    }

    public void Save(float value)
    {
        if (_saved != null) _saved.Value = Clamp(value);
    }

    public void Impose(float ranked) => _ranked = Clamp(ranked);
    public void Receive(float value) => _received = Clamp(value);
    public void ForgetReceived() => _received = _default;

    private float Clamp(float value) => Mathf.Clamp(value, Min, Max);
}
