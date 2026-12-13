// N Zone — Localization.cs
// English + Khmer UI strings. Switchable at runtime from HUD / menu.
using System.Collections.Generic;
using UnityEngine;

public enum Language { English, Khmer }

public static class Localization
{
    public static Language Current = Language.Khmer;

    static readonly Dictionary<string, string> en = new Dictionary<string, string>
    {
        { "play", "PLAY" }, { "title", "N ZONE" }, { "alive", "Alive" },
        { "kills", "Kills" }, { "zone", "Zone" }, { "health", "HP" },
        { "ammo", "Ammo" }, { "victory", "VICTORY!" }, { "defeat", "DEFEAT" },
        { "pause", "Paused" }, { "resume", "Resume" }, { "select", "Select Character" },
        { "male", "Male" }, { "female", "Female" }, { "difficulty", "Difficulty" },
        { "reload", "Reloading..." }, { "loot", "Pick up" }, { "wall", "Cover Wall" },
        { "loading", "Loading..." }, { "error", "Error" },
    };

    static readonly Dictionary<string, string> km = new Dictionary<string, string>
    {
        { "play", "លេង" }, { "title", "N ZONE" }, { "alive", "នៅរស់" },
        { "kills", "សម្លាប់" }, { "zone", "តំបន់" }, { "health", "ឈាម" },
        { "ammo", "គ្រាប់" }, { "victory", "ឈ្នះ!" }, { "defeat", "ចាញ់" },
        { "pause", "ផ្អាក" }, { "resume", "បន្ត" }, { "select", "ជ្រើសតួអង្គ" },
        { "male", "ប្រុស" }, { "female", "ស្រី" }, { "difficulty", "កម្រិតលំបាក" },
        { "reload", "កំពុងបញ្ចូលគ្រាប់..." }, { "loot", "រើស" }, { "wall", "ជញ្ជាំងការពារ" },
        { "loading", "កំពុងផ្ទុក..." }, { "error", "កំហុស" },
    };

    public static string Get(string key)
    {
        var table = Current == Language.Khmer ? km : en;
        return table.TryGetValue(key, out var v) ? v : key;
    }

    // English string regardless of current language. Khmer UI text is
    // shown as pre-shaped sprites (see KhmerSprites), so Text objects
    // only ever need the English wording.
    public static string GetEnglish(string key)
        => en.TryGetValue(key, out var v) ? v : key;

    public static void Toggle()
    {
        Current = Current == Language.Khmer ? Language.English : Language.Khmer;
    }
}
