// N Zone — GunSkins.cs
// Gun-skin catalogue (wave-3 GUN team; Lyly: "រូបភាព កាំភ្លើង" +
// many/different). Eight original skins in the shop's Guns tab,
// slot "gun": equipping one recolours the player's held gun (all
// 10 weapons) and every loot gun on the ground, and persists in
// PlayerProfile like the other cosmetic slots. Unequipping (or
// equipping Default) restores the factory look — except Kosal,
// whose signature neon-cyan gun is his factory look until the
// player explicitly equips a different skin.
//
// Tints multiply the dark gunMetal/gunPolymer textures (~0.2
// albedo), so values above 1 are intentional: final colour is
// roughly texture x tint. Accent = magazine / pump / cheek rest /
// energy lines; emission is only for the neon (and a whisper of
// gold) so normal skins never glow like toys.
using UnityEngine;

public sealed class GunSkinDef
{
    public string Id;
    public string Key;          // Localization key (EN + Khmer)
    public Color MetalTint;     // receiver / barrel
    public Color PolymerTint;   // handguard / stock / grip
    public Color AccentTint;    // magazine / pump / trim
    public string PolymerTex = "gunPolymer";
    public Color Emission = Color.black;
    public float EmissionStrength;
    public Color CardTint;      // shop card colour
    public bool IsDefault => Id == "gun_default";
    public bool IsNeon => Id == "gun_neon";
}

public static class GunSkins
{
    public const string Slot = "gun";

    public static readonly GunSkinDef[] All =
    {
        new GunSkinDef
        {
            Id = "gun_default", Key = "item_gun_default",
            MetalTint = new Color(2.10f, 2.20f, 2.45f),
            PolymerTint = new Color(1.90f, 1.85f, 1.78f),
            AccentTint = new Color(1.35f, 1.40f, 1.15f),
            CardTint = new Color(0.45f, 0.50f, 0.58f),
        },
        new GunSkinDef
        {
            Id = "gun_desert", Key = "item_gun_desert",
            MetalTint = new Color(3.20f, 2.70f, 1.90f),
            PolymerTint = new Color(3.60f, 2.80f, 1.70f),
            AccentTint = new Color(2.70f, 1.95f, 1.05f),
            CardTint = new Color(0.82f, 0.66f, 0.42f),
        },
        new GunSkinDef
        {
            Id = "gun_jungle", Key = "item_gun_jungle",
            MetalTint = new Color(0.95f, 1.30f, 0.90f),
            PolymerTint = new Color(0.95f, 1.18f, 0.82f),
            AccentTint = new Color(0.72f, 1.05f, 0.58f),
            PolymerTex = "camo",
            CardTint = new Color(0.34f, 0.52f, 0.30f),
        },
        new GunSkinDef
        {
            Id = "gun_crimson", Key = "item_gun_crimson",
            MetalTint = new Color(2.60f, 0.85f, 0.95f),
            PolymerTint = new Color(3.10f, 0.70f, 0.85f),
            AccentTint = new Color(1.15f, 1.05f, 1.10f),
            CardTint = new Color(0.78f, 0.20f, 0.24f),
        },
        new GunSkinDef
        {
            Id = "gun_gold", Key = "item_gun_gold",
            MetalTint = new Color(4.30f, 3.00f, 0.85f),
            PolymerTint = new Color(3.80f, 2.70f, 0.95f),
            AccentTint = new Color(4.60f, 3.40f, 1.20f),
            Emission = new Color(0.55f, 0.38f, 0.08f),
            EmissionStrength = 0.35f,
            CardTint = new Color(0.95f, 0.72f, 0.25f),
        },
        new GunSkinDef
        {
            Id = "gun_violet", Key = "item_gun_violet",
            MetalTint = new Color(1.90f, 1.05f, 3.10f),
            PolymerTint = new Color(2.30f, 1.10f, 3.60f),
            AccentTint = new Color(0.65f, 2.60f, 2.70f),
            CardTint = new Color(0.52f, 0.30f, 0.85f),
        },
        new GunSkinDef
        {
            Id = "gun_teal", Key = "item_gun_teal",
            MetalTint = new Color(0.75f, 2.30f, 2.40f),
            PolymerTint = new Color(0.55f, 2.90f, 2.80f),
            AccentTint = new Color(3.40f, 1.90f, 0.70f),
            CardTint = new Color(0.10f, 0.68f, 0.68f),
        },
        new GunSkinDef
        {
            // Kosal's signature: black gun, cyan energy lines.
            Id = "gun_neon", Key = "item_gun_neon",
            MetalTint = new Color(0.55f, 0.62f, 0.72f),
            PolymerTint = new Color(0.42f, 0.48f, 0.58f),
            AccentTint = new Color(0f, 0.86f, 1f),
            Emission = new Color(0f, 0.86f, 1f),
            EmissionStrength = 1.65f,
            CardTint = new Color(0f, 0.75f, 0.95f),
        },

        // Neang 2026-12-16: 7 new picture guns (only guns in shop).
        new GunSkinDef { Id = "gun_red_shotgun", Key = "item_gun_red_shotgun",
            MetalTint = new Color(2.8f,0.7f,0.7f), PolymerTint = new Color(3.2f,0.8f,0.8f),
            AccentTint = new Color(1.2f,1.2f,1.2f), CardTint = new Color(0.80f,0.22f,0.22f) },
        new GunSkinDef { Id = "gun_blue_sniper", Key = "item_gun_blue_sniper",
            MetalTint = new Color(0.8f,1.4f,3.0f), PolymerTint = new Color(0.7f,1.2f,3.2f),
            AccentTint = new Color(0.6f,2.2f,2.8f), CardTint = new Color(0.20f,0.45f,0.90f) },
        new GunSkinDef { Id = "gun_orange_rifle", Key = "item_gun_orange_rifle",
            MetalTint = new Color(3.2f,1.5f,0.6f), PolymerTint = new Color(3.4f,1.6f,0.7f),
            AccentTint = new Color(1.2f,1.2f,1.2f), CardTint = new Color(0.95f,0.50f,0.15f) },
        new GunSkinDef { Id = "gun_teal_smg", Key = "item_gun_teal_smg",
            MetalTint = new Color(0.6f,2.4f,2.2f), PolymerTint = new Color(0.5f,2.6f,2.4f),
            AccentTint = new Color(3.6f,2.6f,0.8f), CardTint = new Color(0.10f,0.70f,0.65f) },
        new GunSkinDef { Id = "gun_dragon_sniper", Key = "item_gun_dragon_sniper",
            MetalTint = new Color(3.0f,0.8f,0.6f), PolymerTint = new Color(3.2f,1.0f,0.6f),
            AccentTint = new Color(4.4f,3.2f,0.9f), Emission = new Color(0.5f,0.15f,0.05f),
            EmissionStrength = 0.4f, CardTint = new Color(0.85f,0.30f,0.15f) },
        new GunSkinDef { Id = "gun_khmer_rifle", Key = "item_gun_khmer_rifle",
            MetalTint = new Color(0.7f,0.7f,0.8f), PolymerTint = new Color(0.6f,0.6f,0.7f),
            AccentTint = new Color(4.4f,3.2f,0.9f), Emission = new Color(0.45f,0.32f,0.08f),
            EmissionStrength = 0.35f, CardTint = new Color(0.45f,0.38f,0.20f) },
        new GunSkinDef { Id = "gun_violet_rifle", Key = "item_gun_violet_rifle",
            MetalTint = new Color(2.0f,1.2f,3.2f), PolymerTint = new Color(2.2f,1.4f,3.4f),
            AccentTint = new Color(0.8f,2.4f,2.8f), CardTint = new Color(0.60f,0.40f,0.90f) },
    };

    public static GunSkinDef ById(string id)
    {
        foreach (var skin in All)
            if (skin.Id == id) return skin;
        return All[0];
    }

    // Skin the shop has equipped ("" / unknown = Default).
    public static GunSkinDef Equipped =>
        ById(PlayerProfile.Equipped(Slot));

    public static bool HasEquippedSkin =>
        !string.IsNullOrEmpty(PlayerProfile.Equipped(Slot));

    // Skin a hero's held gun should wear: an explicitly equipped
    // skin always wins (even Default, even on Kosal); with nothing
    // equipped Kosal keeps his neon signature and everyone else
    // the factory look.
    public static GunSkinDef ForHero(bool neonHero)
    {
        if (HasEquippedSkin) return Equipped;
        return neonHero ? ById("gun_neon") : All[0];
    }

    // Loot guns wear the equipped skin (they are the player's
    // future gun); nothing equipped = factory look.
    public static GunSkinDef ForLoot => Equipped;
}
