// N Zone — CharacterData.cs
// Data for one selectable human character. Male and female variants are
// separate assets with different faces, hair, skin and clothes.
// Original characters for N Zone only — no Free Fire characters.
using UnityEngine;

public enum Gender { Male, Female }
public enum HairStyle { Short, Buzz, Ponytail, Long, Bun, Spiky }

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
}
