using System.IO;
using BepInEx;
using BepInEx.Configuration;

namespace EHR.Modules.Ladder;

/// <summary>
/// Réglages du ladder, dans le fichier de config BepInEx du mod (section "Ladder").
/// Seul l'hôte s'en sert : c'est lui qui envoie les résultats.
/// </summary>
public static class LadderConfig
{
    public static ConfigEntry<bool> Enabled { get; private set; }
    public static ConfigEntry<string> SupabaseUrl { get; private set; }
    public static ConfigEntry<string> SupabaseAnonKey { get; private set; }
    public static ConfigEntry<int> MinPlayers { get; private set; }

    // Projet Supabase du ladder. La clé "publishable" est publique : elle permet seulement d'envoyer une partie et de lire le classement.
    private const string DefaultUrl = "https://lzgtiwvbjbfenmhzatrc.supabase.co";
    private const string DefaultKey = "sb_publishable_dALfh5A7qb5VAdtWd25bfA_Tbs6hSO1";

    public static string Folder => Path.Combine(Paths.ConfigPath, "ladder");

    public static void Bind(ConfigFile config)
    {
        Enabled = config.Bind("Ladder", "Enabled", true, "Enregistrer les parties classées (mode Standard) quand tu es l'hôte.");
        SupabaseUrl = config.Bind("Ladder", "SupabaseUrl", DefaultUrl, "URL du projet Supabase. Vide = parties gardées en local.");
        SupabaseAnonKey = config.Bind("Ladder", "SupabaseAnonKey", DefaultKey, "Clé publique (publishable) du projet Supabase.");
        MinPlayers = config.Bind("Ladder", "MinPlayers", 4, "Nombre minimum de joueurs pour qu'une partie soit classée.");
    }
}
