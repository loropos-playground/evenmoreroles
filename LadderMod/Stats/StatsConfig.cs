using System.IO;
using BepInEx;
using BepInEx.Configuration;

namespace LadderMod.Stats;

/// <summary>
/// Réglages locaux (fichier BepInEx/config/laddermod.cfg), seulement utiles à l'hôte.
/// </summary>
public static class StatsConfig
{
    public static ConfigEntry<bool> Enabled { get; private set; } = null!;
    public static ConfigEntry<string> SupabaseUrl { get; private set; } = null!;
    public static ConfigEntry<string> SupabaseAnonKey { get; private set; } = null!;

    public static string LocalFolder => Path.Combine(Paths.ConfigPath, "laddermod", "games");

    public static void Bind(ConfigFile config)
    {
        Enabled = config.Bind("Ladder", "Enabled", true, "Enregistrer les stats des parties (uniquement quand tu es l'hôte).");
        SupabaseUrl = config.Bind("Ladder", "SupabaseUrl", "", "URL du projet Supabase, ex. https://xxxx.supabase.co. Vide = stats gardées en local seulement.");
        SupabaseAnonKey = config.Bind("Ladder", "SupabaseAnonKey", "", "Clé publique (anon) du projet Supabase.");
    }
}
