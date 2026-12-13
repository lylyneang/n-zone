// N Zone — CharacterSelect.cs
// Character select: male and female, each with a different face, hair,
// skin and clothes. The player picks one before the match; bots get the
// remaining characters so no two combatants look the same.
using System.Collections.Generic;
using UnityEngine;

public class CharacterSelect : MonoBehaviour
{
    public List<CharacterData> characters = new List<CharacterData>();
    public CharacterData Selected { get; private set; }
    public Transform previewAnchor;

    void Start()
    {
        EnsureInitialized();
    }

    // The menu is built from GameBootstrap.Awake (before this Start
    // runs), so the roster must be creatable on demand.
    public void EnsureInitialized()
    {
        if (characters.Count == 0) CreateDefaultRoster();
        if (Selected == null) Select(0);
    }

    void CreateDefaultRoster()
    {
        characters.Add(Make("Sokha", Gender.Female, new Color(0.85f, 0.65f, 0.48f), HairStyle.Ponytail, new Color(0.35f, 0.25f, 0.18f), new Color(0.2f, 0.45f, 0.7f), new Color(0.25f, 0.3f, 0.45f), "face_f1", 0.45f, 0.4f, 1.68f));
        characters.Add(Make("Vannak", Gender.Male, new Color(0.72f, 0.52f, 0.38f), HairStyle.Short, new Color(0.22f, 0.2f, 0.2f), new Color(0.3f, 0.6f, 0.25f), new Color(0.35f, 0.32f, 0.25f), "face_m1", 0.6f, 0.55f, 1.78f));
        characters.Add(Make("Dara", Gender.Female, new Color(0.9f, 0.72f, 0.55f), HairStyle.Long, new Color(0.45f, 0.3f, 0.2f), new Color(0.75f, 0.3f, 0.35f), new Color(0.2f, 0.2f, 0.28f), "face_f2", 0.55f, 0.65f, 1.70f));
        characters.Add(Make("Rith", Gender.Male, new Color(0.65f, 0.47f, 0.33f), HairStyle.Buzz, new Color(0.25f, 0.25f, 0.25f), new Color(0.85f, 0.65f, 0.2f), new Color(0.3f, 0.38f, 0.3f), "face_m2", 0.35f, 0.35f, 1.74f));
        characters.Add(Make("Maly", Gender.Female, new Color(0.8f, 0.6f, 0.45f), HairStyle.Bun, new Color(0.4f, 0.3f, 0.22f), new Color(0.5f, 0.25f, 0.6f), new Color(0.45f, 0.4f, 0.35f), "face_f3", 0.65f, 0.5f, 1.66f));
        characters.Add(Make("Piseth", Gender.Male, new Color(0.78f, 0.58f, 0.42f), HairStyle.Spiky, new Color(0.5f, 0.35f, 0.22f), new Color(0.15f, 0.2f, 0.35f), new Color(0.22f, 0.25f, 0.32f), "face_m3", 0.5f, 0.45f, 1.80f));
    }

    static CharacterData Make(string name, Gender g, Color skin, HairStyle hair, Color hairC,
                              Color shirt, Color pants, string face, float faceW, float eyes,
                              float height)
    {
        var d = ScriptableObject.CreateInstance<CharacterData>();
        d.characterName = name; d.gender = g; d.skinTone = skin;
        d.hairStyle = hair; d.hairColor = hairC; d.shirtColor = shirt;
        d.pantsColor = pants; d.faceTexture = face;
        d.faceWidth = faceW; d.eyeSpacing = eyes; d.height = height;
        return d;
    }

    public void Select(int index)
    {
        if (characters.Count == 0) return;
        Selected = characters[Mathf.Clamp(index, 0, characters.Count - 1)];
        if (previewAnchor != null)
        {
            foreach (Transform c in previewAnchor) Destroy(c.gameObject);
            CharacterBuilder.Build(Selected, "Preview_" + Selected.characterName)
                .transform.SetParent(previewAnchor, false);
        }
    }

    // Bots take the characters the player did not pick.
    public List<CharacterData> BotRoster()
    {
        if (characters.Count == 0) return new List<CharacterData>();
        var list = new List<CharacterData>(characters);
        list.Remove(Selected);
        // Fill up to 11 by cycling through the full roster. (The old code
        // indexed the shrinking list with list.Count % characters.Count,
        // which is out of range as soon as list.Count > list size — it
        // threw ArgumentOutOfRangeException the first time it was called.)
        while (list.Count < 11) list.Add(characters[list.Count % characters.Count]);
        return list.GetRange(0, 11);
    }
}
