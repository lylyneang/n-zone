// N Zone — CharacterSelect.cs
// Character select (Lyly 2026-12-13): FOUR selectable real-human
// heroes for the player (Sokha F, Vannak M, Dara F, Rith M) and
// FIVE bots, every bot a different-looking person: the three
// heroes the player did not pick plus Maly and Piseth.
// No two combatants ever look the same.
using System.Collections.Generic;
using UnityEngine;

public class CharacterSelect : MonoBehaviour
{
    // Selectable by the player in the lobby (exactly 4).
    public List<CharacterData> characters = new List<CharacterData>();
    // Bot-only people (exactly 2); with the 3 unpicked heroes they
    // make the 5 distinct bots. Bots keep their existing look this
    // round (Lyly: selectable four first, bots for later).
    public List<CharacterData> botCharacters = new List<CharacterData>();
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
        // Round-3 people pass (original N Zone designs): natural
        // adult streetwear, muted colour stories — layered jacket
        // over hoodie, jeans, sneakers. Sokha grey-blue/orange,
        // Vannak charcoal/red, Dara cream-olive/crimson, Rith
        // navy/amber. Skin tones stay matched to each face atlas;
        // identities/heights/builds unchanged. Bots below keep
        // their existing look this round.
        characters.Add(Make("Sokha", Gender.Female, new Color(0.788f, 0.553f, 0.392f), HairStyle.Ponytail, new Color(0.16f, 0.11f, 0.08f), new Color(0.52f, 0.56f, 0.60f), new Color(0.27f, 0.34f, 0.46f), "face_f1", 0.45f, 0.4f, 1.68f,
            build: 0.38f, jaw: 0.30f, hairVol: 0.75f,
            accent: new Color(0.78f, 0.42f, 0.18f), backpack: new Color(0.30f, 0.38f, 0.46f),
            vest: new Color(0.46f, 0.50f, 0.54f), boot: new Color(0.86f, 0.84f, 0.80f),
            headgear: Headgear.Cap, jacket: new Color(0.34f, 0.42f, 0.50f), scarf: new Color(0.72f, 0.36f, 0.20f)));
        characters.Add(Make("Vannak", Gender.Male, new Color(0.710f, 0.494f, 0.337f), HairStyle.Short, new Color(0.10f, 0.08f, 0.07f), new Color(0.30f, 0.30f, 0.32f), new Color(0.20f, 0.22f, 0.28f), "face_m1", 0.6f, 0.55f, 1.78f,
            build: 0.78f, jaw: 0.82f, hairVol: 0.45f,
            accent: new Color(0.62f, 0.20f, 0.18f), backpack: new Color(0.18f, 0.19f, 0.21f),
            vest: new Color(0.28f, 0.28f, 0.30f), boot: new Color(0.82f, 0.80f, 0.76f),
            headgear: Headgear.Boonie, jacket: new Color(0.21f, 0.22f, 0.24f), scarf: new Color(0.62f, 0.22f, 0.20f)));
        characters.Add(Make("Dara", Gender.Female, new Color(0.878f, 0.667f, 0.494f), HairStyle.Long, new Color(0.20f, 0.12f, 0.09f), new Color(0.78f, 0.73f, 0.62f), new Color(0.38f, 0.40f, 0.30f), "face_f2", 0.55f, 0.65f, 1.70f,
            build: 0.30f, jaw: 0.22f, hairVol: 0.95f,
            accent: new Color(0.58f, 0.16f, 0.20f), backpack: new Color(0.42f, 0.44f, 0.34f),
            vest: new Color(0.72f, 0.68f, 0.56f), boot: new Color(0.88f, 0.84f, 0.76f),
            headgear: Headgear.Headset, jacket: new Color(0.56f, 0.55f, 0.42f), scarf: new Color(0.60f, 0.20f, 0.24f)));
        characters.Add(Make("Rith", Gender.Male, new Color(0.588f, 0.376f, 0.235f), HairStyle.Buzz, new Color(0.09f, 0.07f, 0.06f), new Color(0.24f, 0.30f, 0.42f), new Color(0.22f, 0.28f, 0.40f), "face_m2", 0.35f, 0.35f, 1.74f,
            build: 0.92f, jaw: 0.95f, hairVol: 0.15f,
            accent: new Color(0.78f, 0.52f, 0.20f), backpack: new Color(0.14f, 0.19f, 0.30f),
            vest: new Color(0.26f, 0.32f, 0.42f), boot: new Color(0.84f, 0.82f, 0.78f),
            headgear: Headgear.Helmet, jacket: new Color(0.16f, 0.22f, 0.36f), scarf: new Color(0.74f, 0.48f, 0.22f)));
        botCharacters.Add(Make("Maly", Gender.Female, new Color(0.663f, 0.435f, 0.278f), HairStyle.Bun, new Color(0.33f, 0.21f, 0.14f), new Color(0.40f, 0.28f, 0.48f), new Color(0.42f, 0.38f, 0.33f), "face_f3", 0.65f, 0.5f, 1.66f,
            build: 0.48f, jaw: 0.42f, hairVol: 0.60f,
            accent: new Color(0.28f, 0.62f, 0.56f), backpack: new Color(0.32f, 0.26f, 0.38f),
            vest: new Color(0.28f, 0.24f, 0.30f), boot: new Color(0.24f, 0.19f, 0.14f),
            headgear: Headgear.Bandana, jacket: new Color(0.38f, 0.26f, 0.50f), scarf: new Color(0.26f, 0.50f, 0.46f)));
        botCharacters.Add(Make("Piseth", Gender.Male, new Color(0.824f, 0.604f, 0.431f), HairStyle.Spiky, new Color(0.44f, 0.29f, 0.19f), new Color(0.18f, 0.24f, 0.38f), new Color(0.22f, 0.25f, 0.31f), "face_m3", 0.5f, 0.45f, 1.80f,
            build: 0.58f, jaw: 0.62f, hairVol: 0.85f,
            accent: new Color(0.72f, 0.28f, 0.22f), backpack: new Color(0.18f, 0.20f, 0.24f),
            vest: new Color(0.20f, 0.22f, 0.26f), boot: new Color(0.22f, 0.22f, 0.24f),
            headgear: Headgear.Headset, jacket: new Color(0.15f, 0.21f, 0.36f), scarf: new Color(0.62f, 0.28f, 0.24f)));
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
            HeroFactory.Build(Selected, "Preview_" + Selected.characterName)
                .transform.SetParent(previewAnchor, false);
        }
    }

    // The 5 bots: the three heroes the player did not pick plus
    // Maly and Piseth — five different faces/hair/outfits,
    // none of them the player's hero.
    public List<CharacterData> BotRoster()
    {
        EnsureInitialized();
        var list = new List<CharacterData>(characters);
        list.Remove(Selected);
        list.AddRange(botCharacters);
        return list; // exactly 5, all distinct
    }
}
