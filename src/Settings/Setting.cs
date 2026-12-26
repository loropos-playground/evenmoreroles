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

    private Setting(string key, string title, float defaultValue)
    {
        Key = key;
        Title = title;
        _default = _received = defaultValue;
    }

    public static Setting Toggle(string key, string title) => new(key, title, 0f) { IsToggle = true, Max = 1f, Step = 1f };

    public static Setting Seconds(string key, string title, float defaultValue, float min, float max, float step) =>
        new(key, title, defaultValue) { Min = min, Max = max, Step = step };

    public string Key { get; }
    public string Title { get; }
    public bool IsToggle { get; private init; }
    public float Min { get; private init; }
    public float Max { get; private init; }
    public float Step { get; private init; }

    public float Value => GameState.AmHost ? _saved?.Value ?? _default : _received;
    public bool Enabled => Value > 0f;

    public string ValueText => Step < 1f ? $"{Value:0.0} s" : $"{Value:0} s";

    public void Bind(ConfigFile config)
    {
        _saved = config.Bind("Partie", Key, _default, Title);
        _saved.Value = Clamp(_saved.Value);
    }

    public void Save(float value)
    {
        if (_saved != null) _saved.Value = Clamp(value);
    }

    public void Receive(float value) => _received = Clamp(value);
    public void ForgetReceived() => _received = _default;

    private float Clamp(float value) => Mathf.Clamp(value, Min, Max);
}
