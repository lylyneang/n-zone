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

    // Roster order/names/genders are stable (menu + bots depend on
    // them). v1.2.0 adds per-character build, jaw, hair volume and
    // accent/backpack/vest/boot colours so silhouettes differ from
    // behind as well as from the front.
    void CreateDefaultRoster()
    {
        characters.Add(Make("Sokha", Gender.Female, new Color(0.85f, 0.65f, 0.48f), HairStyle.Ponytail, new Color(0.30f, 0.20f, 0.14f), new Color(0.2f, 0.45f, 0.7f), new Color(0.25f, 0.3f, 0.45f), "face_f1", 0.45f, 0.4f, 1.68f,
            build: 0.38f, jaw: 0.30f, hairVol: 0.75f,
            accent: new Color(0.95f, 0.55f, 0.15f), backpack: new Color(0.16f, 0.22f, 0.38f),
            vest: new Color(0.20f, 0.23f, 0.26f), boot: new Color(0.25f, 0.20f, 0.15f),
            headgear: Headgear.Cap, jacket: new Color(0.10f, 0.38f, 0.85f), scarf: new Color(0.98f, 0.52f, 0.10f)));
        characters.Add(Make("Vannak", Gender.Male, new Color(0.72f, 0.52f, 0.38f), HairStyle.Short, new Color(0.20f, 0.18f, 0.18f), new Color(0.3f, 0.6f, 0.25f), new Color(0.35f, 0.32f, 0.25f), "face_m1", 0.6f, 0.55f, 1.78f,
            build: 0.78f, jaw: 0.82f, hairVol: 0.45f,
            accent: new Color(0.85f, 0.75f, 0.25f), backpack: new Color(0.30f, 0.34f, 0.20f),
            vest: new Color(0.26f, 0.30f, 0.20f), boot: new Color(0.20f, 0.16f, 0.11f),
            headgear: Headgear.Boonie, jacket: new Color(0.24f, 0.44f, 0.18f), scarf: new Color(0.82f, 0.16f, 0.14f), camoPants: true));
        characters.Add(Make("Dara", Gender.Female, new Color(0.9f, 0.72f, 0.55f), HairStyle.Long, new Color(0.42f, 0.26f, 0.17f), new Color(0.75f, 0.3f, 0.35f), new Color(0.2f, 0.2f, 0.28f), "face_f2", 0.55f, 0.65f, 1.70f,
            build: 0.30f, jaw: 0.22f, hairVol: 0.95f,
            accent: new Color(0.95f, 0.85f, 0.55f), backpack: new Color(0.45f, 0.20f, 0.24f),
            vest: new Color(0.30f, 0.22f, 0.24f), boot: new Color(0.28f, 0.20f, 0.16f),
            headgear: Headgear.Headset, jacket: new Color(0.78f, 0.16f, 0.24f), scarf: new Color(0.95f, 0.78f, 0.30f)));
        characters.Add(Make("Rith", Gender.Male, new Color(0.65f, 0.47f, 0.33f), HairStyle.Buzz, new Color(0.22f, 0.22f, 0.22f), new Color(0.85f, 0.65f, 0.2f), new Color(0.3f, 0.38f, 0.3f), "face_m2", 0.35f, 0.35f, 1.74f,
            build: 0.92f, jaw: 0.95f, hairVol: 0.15f,
            accent: new Color(0.20f, 0.35f, 0.55f), backpack: new Color(0.22f, 0.26f, 0.30f),
            vest: new Color(0.24f, 0.26f, 0.22f), boot: new Color(0.16f, 0.14f, 0.12f),
            headgear: Headgear.Helmet, jacket: new Color(0.92f, 0.62f, 0.12f), scarf: new Color(0.16f, 0.36f, 0.72f), camoPants: true));
        characters.Add(Make("Maly", Gender.Female, new Color(0.8f, 0.6f, 0.45f), HairStyle.Bun, new Color(0.36f, 0.23f, 0.16f), new Color(0.5f, 0.25f, 0.6f), new Color(0.45f, 0.4f, 0.35f), "face_f3", 0.65f, 0.5f, 1.66f,
            build: 0.48f, jaw: 0.42f, hairVol: 0.60f,
            accent: new Color(0.30f, 0.80f, 0.70f), backpack: new Color(0.32f, 0.24f, 0.40f),
            vest: new Color(0.28f, 0.24f, 0.30f), boot: new Color(0.24f, 0.19f, 0.14f),
            headgear: Headgear.Bandana, jacket: new Color(0.46f, 0.22f, 0.72f), scarf: new Color(0.10f, 0.72f, 0.66f)));
        characters.Add(Make("Piseth", Gender.Male, new Color(0.78f, 0.58f, 0.42f), HairStyle.Spiky, new Color(0.48f, 0.32f, 0.20f), new Color(0.15f, 0.2f, 0.35f), new Color(0.22f, 0.25f, 0.32f), "face_m3", 0.5f, 0.45f, 1.80f,
            build: 0.58f, jaw: 0.62f, hairVol: 0.85f,
            accent: new Color(0.85f, 0.25f, 0.20f), backpack: new Color(0.18f, 0.20f, 0.24f),
            vest: new Color(0.20f, 0.22f, 0.26f), boot: new Color(0.22f, 0.22f, 0.24f),
            headgear: Headgear.Headset, jacket: new Color(0.10f, 0.16f, 0.34f), scarf: new Color(0.88f, 0.20f, 0.18f)));
    }

    static CharacterData Make(string name, Gender g, Color skin, HairStyle hair, Color hairC,
                              Color shirt, Color pants, string face, float faceW, float eyes,
                              float height, float build, float jaw, float hairVol,
                              Color accent, Color backpack, Color vest, Color boot,
                              Headgear headgear = Headgear.None,
                              Color? jacket = null, Color? scarf = null,
                              bool camoPants = false)
    {
        var d = ScriptableObject.CreateInstance<CharacterData>();
        d.characterName = name; d.gender = g; d.skinTone = skin;
        d.hairStyle = hair; d.hairColor = hairC; d.shirtColor = shirt;
        d.pantsColor = pants; d.faceTexture = face;
        d.faceWidth = faceW; d.eyeSpacing = eyes; d.height = height;
        d.build = build; d.jawWidth = jaw; d.hairVolume = hairVol;
        d.accentColor = accent; d.backpackColor = backpack;
        d.vestColor = vest; d.bootColor = boot;
        d.headgear = headgear;
        d.jacketColor = jacket ?? shirt;
        d.scarfColor = scarf ?? accent;
        d.gloveColor = new Color(0.16f, 0.15f, 0.14f);
        d.camoPants = camoPants;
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
