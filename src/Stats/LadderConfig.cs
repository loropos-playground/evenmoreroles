using System;
using System.IO;
using BepInEx;
using BepInEx.Configuration;

namespace EvenMoreRoles.Stats;

/// <summary>Réglages du classement, dans le fichier de config du mod. Seul l'hôte s'en sert.</summary>
internal static class LadderConfig
{
    /// <summary>En dessous, la partie est gardée sur le PC de l'hôte mais n'est pas envoyée.</summary>
    public const int MinPlayers = 10;

    // Cette clé est publique : elle permet de lire le classement. Pour envoyer une partie, il faut aussi la clé d'hôte.
    private const string DefaultUrl = "https://lzgtiwvbjbfenmhzatrc.supabase.co";
    private const string DefaultKey = "sb_publishable_dALfh5A7qb5VAdtWd25bfA_Tbs6hSO1";

    private static ConfigEntry<bool>? _enabled;
    private static ConfigEntry<string>? _url;
    private static ConfigEntry<string>? _key;

    public static bool Enabled => _enabled?.Value ?? false;
    public static string Url => _url!.Value.Trim().TrimEnd('/');
    public static string Key => _key!.Value.Trim();
    public static string Folder => Path.Combine(Paths.ConfigPath, "EvenMoreRoles", "parties");

    /// <summary>
    /// Clé d'un hôte autorisé, vide sinon. Elle est hors du dossier du jeu, pour ne pas partir avec une copie du mod.
    /// Relue à chaque partie : pas besoin de relancer le jeu après l'avoir ajoutée.
    /// </summary>
    public static string HostKey
    {
        get
        {
            var file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EvenMoreRoles-cle-hote.txt");
            return File.Exists(file) ? File.ReadAllText(file).Trim() : "";
        }
    }

    public static void Bind(ConfigFile config)
    {
        _enabled = config.Bind("Classement", "Actif", true, "Enregistrer les parties. Seul un hôte autorisé envoie celles qui sont classées.");
        _url = config.Bind("Classement", "SupabaseUrl", DefaultUrl, "Adresse du projet Supabase. Vide : rien n'est envoyé.");
        _key = config.Bind("Classement", "SupabaseKey", DefaultKey, "Clé publique du projet Supabase.");
    }
}
