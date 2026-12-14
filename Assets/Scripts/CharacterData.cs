// N Zone — CharacterData.cs
// Data for one selectable human character. Male and female variants are
// separate assets with different faces, hair, skin and clothes.
// Original characters for N Zone only — no Free Fire characters.
using UnityEngine;

public enum Gender { Male, Female }
public enum HairStyle { Short, Buzz, Ponytail, Long, Bun, Spiky }
// Original N Zone hero headgear (battle-royale quality level,
// designs belong to N Zone only).
public enum Headgear { None, Cap, Helmet, Bandana, Headset, Boonie }

[CreateAssetMenu(fileName = "CharacterData", menuName = "N Zone/Character Data")]
public class CharacterData : ScriptableObject
{
    public string characterName = "Nara";
    public Gender gender = Gender.Female;
    public Color skinTone = new Color(0.85f, 0.65f, 0.48f);
    public HairStyle hairStyle = HairStyle.Ponytail;
    public Color hairColor = new Color(0.12f, 0.08f, 0.05f);
    public Color shirtColor = new Color(0.2f, 0.45f, 0.7f);
    public Color pantsColor = new Color(0.15f, 0.15f, 0.2f);
    public Color shoeColor = new Color(0.9f, 0.9f, 0.92f);
    // Original painted face texture in Resources/Textures.
    public string faceTexture = "face_f1";
    [Range(0f, 1f)] public float faceWidth = 0.5f;   // distinct face shape
    [Range(0f, 1f)] public float eyeSpacing = 0.5f;  // distinct face features
    [Range(1.65f, 1.9f)] public float height = 1.75f;
    public float moveSpeed = 6f;
    public int maxHealth = 100;

    // --- v1.2.0 realism / identity fields (defaults keep old
    // assets and any code that only sets the fields above valid) ---
    [Range(0f, 1f)] public float build = 0.5f;       // 0 slim .. 1 muscular
    [Range(0f, 1f)] public float jawWidth = 0.5f;    // 0 narrow chin .. 1 strong jaw
    [Range(0f, 1f)] public float hairVolume = 0.5f;  // cap/clump fullness
    public Color accentColor = new Color(0.9f, 0.45f, 0.15f);   // trim, patch, tie
    public Color backpackColor = new Color(0.25f, 0.3f, 0.28f);
    public Color vestColor = new Color(0.22f, 0.24f, 0.22f);
    public Color bootColor = new Color(0.23f, 0.18f, 0.13f);

    // --- hero outfit identity (original N Zone designs) ---
    public Headgear headgear = Headgear.None;
    public Color jacketColor = new Color(0.2f, 0.45f, 0.7f);
    public Color scarfColor = new Color(0.85f, 0.25f, 0.2f); // krama check tint
    public Color gloveColor = new Color(0.18f, 0.17f, 0.16f);
    public bool camoPants = false;

    // Blender-sculpted hero asset name under Resources/Heroes/
    // ("Sokha" -> Resources/Heroes/Sokha.fbx). Empty = use
    // characterName. HeroFactory falls back to the Sokha placeholder
    // (tinted per hero) and then to the procedural model if the asset
    // is missing, so a missing hero can never break the game.
    public string heroAsset = "";
    // Extra yaw (degrees) if a licensed hero FBX faces a different
    // way than the pipeline's auto-detection expects.
    public float heroYawOffset = 0f;

    // v1.9.0 shop cosmetics (runtime only; MenuUI applies the
    // locally equipped outfit/krama/shoes before building heroes).
    public bool useCosmeticColors;
    public Color cosmeticPrimary = Color.white;
    public Color cosmeticAccent = Color.white;
    public bool useCosmeticShoes;
    public Color cosmeticShoeColor = Color.white;
}
