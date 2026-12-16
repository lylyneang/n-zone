// N Zone — CharacterSelect.cs
// Character select: THREE selectable real-human heroes for the
// player (Sokha F, Vannak M, Dara F, Rith M, Kosal M neon
// techwear) and FIVE bots, every bot a different-looking person.
// No two combatants ever look the same.
using System.Collections.Generic;
using UnityEngine;

public class CharacterSelect : MonoBehaviour
{
    // Selectable by the player in the lobby (exactly 5).
    public List<CharacterData> characters = new List<CharacterData>();
    // Bot-only people (exactly 2). Kosal never becomes a bot, so
    // the existing bot people/looks stay unchanged.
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
        // Lyly roster: THREE selectable original N Zone heroes
        // in the style-reference language (never copied faces):
        // Lyfa denim/high ponytail, Roby orange zip hoodie,
        // Tongfa olive military + cap. Distinct licensed
        // Rocketbox models via heroAsset, doll-like pretty,
        // subtle krama accent (scarf colour).
        characters.Add(Make("Lyfa", Gender.Female, new Color(0.878f, 0.667f, 0.494f), HairStyle.Ponytail, new Color(0.14f, 0.09f, 0.07f), new Color(0.10f, 0.10f, 0.12f), new Color(0.10f, 0.10f, 0.12f), "face_f2", 0.50f, 0.55f, 1.70f,
            build: 0.32f, jaw: 0.24f, hairVol: 0.85f,
            accent: new Color(0.72f, 0.20f, 0.16f), backpack: new Color(0.16f, 0.18f, 0.22f),
            vest: new Color(0.18f, 0.38f, 0.62f), boot: new Color(0.09f, 0.09f, 0.11f),
            headgear: Headgear.None, jacket: new Color(0.18f, 0.38f, 0.62f), scarf: new Color(0.72f, 0.20f, 0.16f),
            heroAsset: "Vannak", defaultOutfit: "denim_jacket"));
        characters.Add(Make("Roby", Gender.Male, new Color(0.820f, 0.604f, 0.439f), HairStyle.Short, new Color(0.08f, 0.06f, 0.05f), new Color(0.92f, 0.42f, 0.08f), new Color(0.42f, 0.44f, 0.47f), "face_m1", 0.52f, 0.48f, 1.76f,
            build: 0.52f, jaw: 0.50f, hairVol: 0.55f,
            accent: new Color(0.08f, 0.08f, 0.10f), backpack: new Color(0.14f, 0.15f, 0.18f),
            vest: new Color(0.92f, 0.42f, 0.08f), boot: new Color(0.09f, 0.09f, 0.11f),
            headgear: Headgear.None, jacket: new Color(0.92f, 0.42f, 0.08f), scarf: new Color(0.78f, 0.52f, 0.20f),
            heroAsset: "Sokha", defaultOutfit: "orange_hoodie"));
        characters.Add(Make("Tongfa", Gender.Male, new Color(0.710f, 0.494f, 0.337f), HairStyle.Buzz, new Color(0.09f, 0.07f, 0.06f), new Color(0.10f, 0.10f, 0.12f), new Color(0.10f, 0.11f, 0.12f), "face_m2", 0.55f, 0.50f, 1.78f,
            build: 0.72f, jaw: 0.78f, hairVol: 0.25f,
            accent: new Color(0.78f, 0.52f, 0.20f), backpack: new Color(0.24f, 0.28f, 0.18f),
            vest: new Color(0.32f, 0.38f, 0.22f), boot: new Color(0.13f, 0.12f, 0.10f),
            headgear: Headgear.Cap, jacket: new Color(0.32f, 0.38f, 0.22f), scarf: new Color(0.62f, 0.22f, 0.20f),
            heroAsset: "Dara", defaultOutfit: "olive_military"));
        // TRIAL (separate copy only): Bot 20 realistic human —
        // older bearded man, grey tactical jacket, black cargo.
        // Portrait/full-body pictures in Resources/hero_bot20*;
        // 3D gameplay body reuses the Rith male model tinted
        // grey/black so movement/animation stay unchanged.
        characters.Add(Make("Bot20", Gender.Male, new Color(0.663f, 0.463f, 0.337f), HairStyle.Buzz, new Color(0.16f, 0.16f, 0.16f), new Color(0.10f, 0.10f, 0.10f), new Color(0.08f, 0.08f, 0.09f), "face_m2", 0.58f, 0.50f, 1.76f,
            build: 0.66f, jaw: 0.82f, hairVol: 0.18f,
            accent: new Color(0.30f, 0.32f, 0.30f), backpack: new Color(0.12f, 0.12f, 0.12f),
            vest: new Color(0.26f, 0.28f, 0.26f), boot: new Color(0.10f, 0.10f, 0.10f),
            headgear: Headgear.None, jacket: new Color(0.28f, 0.30f, 0.28f), scarf: new Color(0.20f, 0.20f, 0.20f),
            heroAsset: "Rith", defaultOutfit: ""));
        // Bots: 5 distinct real-human people, identities from
        // Neang's bot portraits (Tools/gen_bot_textures.py):
        // Sokha=white jacket/long hair, Vannak=glasses/navy,
        // Dara=pink/short bob, Rith=mohawk/muscular red-camo,
        // Kosal=teal hoodie/streak. Own Bot<Name>_* textures,
        // skin/hair/clothes colours, build-width silhouettes.
        botCharacters.Add(Make("Sokha", Gender.Female, new Color(0.90f, 0.70f, 0.55f), HairStyle.Long, new Color(0.10f, 0.08f, 0.09f), new Color(0.92f, 0.92f, 0.94f), new Color(0.20f, 0.36f, 0.62f), "face_f1", 0.45f, 0.4f, 1.68f,
            build: 0.38f, jaw: 0.30f, hairVol: 0.75f,
            accent: new Color(0.78f, 0.42f, 0.18f), backpack: new Color(0.30f, 0.38f, 0.46f),
            vest: new Color(0.46f, 0.50f, 0.54f), boot: new Color(0.86f, 0.84f, 0.80f),
            headgear: Headgear.None, jacket: new Color(0.92f, 0.92f, 0.94f), scarf: new Color(0.72f, 0.36f, 0.20f), heroAsset: "Sokha"));
        botCharacters.Add(Make("Vannak", Gender.Male, new Color(0.72f, 0.52f, 0.38f), HairStyle.Short, new Color(0.16f, 0.12f, 0.10f), new Color(0.12f, 0.20f, 0.38f), new Color(0.10f, 0.11f, 0.14f), "face_m1", 0.6f, 0.55f, 1.78f,
            build: 0.78f, jaw: 0.82f, hairVol: 0.45f,
            accent: new Color(0.62f, 0.20f, 0.18f), backpack: new Color(0.18f, 0.19f, 0.21f),
            vest: new Color(0.28f, 0.28f, 0.30f), boot: new Color(0.82f, 0.80f, 0.76f),
            headgear: Headgear.None, jacket: new Color(0.12f, 0.20f, 0.38f), scarf: new Color(0.62f, 0.22f, 0.20f), heroAsset: "Vannak"));
        botCharacters.Add(Make("Dara", Gender.Female, new Color(0.88f, 0.66f, 0.50f), HairStyle.Bun, new Color(0.07f, 0.06f, 0.08f), new Color(0.94f, 0.52f, 0.62f), new Color(0.10f, 0.10f, 0.12f), "face_f2", 0.55f, 0.65f, 1.70f,
            build: 0.30f, jaw: 0.22f, hairVol: 0.95f,
            accent: new Color(0.58f, 0.16f, 0.20f), backpack: new Color(0.42f, 0.44f, 0.34f),
            vest: new Color(0.72f, 0.68f, 0.56f), boot: new Color(0.88f, 0.84f, 0.76f),
            headgear: Headgear.None, jacket: new Color(0.94f, 0.52f, 0.62f), scarf: new Color(0.60f, 0.20f, 0.24f), heroAsset: "Dara"));
        botCharacters.Add(Make("Rith", Gender.Male, new Color(0.58f, 0.40f, 0.28f), HairStyle.Spiky, new Color(0.05f, 0.05f, 0.06f), new Color(0.72f, 0.16f, 0.14f), new Color(0.36f, 0.40f, 0.24f), "face_m2", 0.35f, 0.35f, 1.74f,
            build: 0.92f, jaw: 0.95f, hairVol: 0.15f,
            accent: new Color(0.78f, 0.52f, 0.20f), backpack: new Color(0.14f, 0.19f, 0.30f),
            vest: new Color(0.26f, 0.32f, 0.42f), boot: new Color(0.84f, 0.82f, 0.78f),
            headgear: Headgear.None, jacket: new Color(0.72f, 0.16f, 0.14f), scarf: new Color(0.74f, 0.48f, 0.22f), camoPants: true, heroAsset: "Rith"));
        botCharacters.Add(Make("Kosal", Gender.Male, new Color(0.80f, 0.60f, 0.44f), HairStyle.Short, new Color(0.06f, 0.16f, 0.18f), new Color(0.05f, 0.55f, 0.58f), new Color(0.08f, 0.09f, 0.11f), "face_m3", 0.48f, 0.46f, 1.76f,
            build: 0.42f, jaw: 0.45f, hairVol: 0.80f,
            accent: new Color(0f, 0.86f, 1f), backpack: new Color(0.06f, 0.08f, 0.10f),
            vest: new Color(0.08f, 0.10f, 0.13f), boot: new Color(0.05f, 0.06f, 0.08f),
            headgear: Headgear.None, jacket: new Color(0.05f, 0.55f, 0.58f), scarf: new Color(0.07f, 0.36f, 0.40f), heroAsset: "Kosal"));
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
        botCharacters.Add(Make("Sreyneang", Gender.Female, new Color(0.85f,0.62f,0.46f), HairStyle.Long, new Color(0.25f,0.12f,0.08f), new Color(0.10f,0.65f,0.45f), new Color(0.15f,0.15f,0.20f), "face_f1", 0.5f, 0.42f, 1.67f, build:0.36f, jaw:0.28f, hairVol:0.85f, accent:new Color(0.95f,0.75f,0.25f), backpack:new Color(0.20f,0.30f,0.25f), vest:new Color(0.25f,0.35f,0.30f), boot:new Color(0.90f,0.88f,0.85f), headgear:Headgear.Cap, jacket:new Color(0.10f,0.60f,0.42f), scarf:new Color(0.90f,0.70f,0.20f), heroAsset:"Sokha"));
        botCharacters.Add(Make("Vuthy", Gender.Male, new Color(0.66f,0.46f,0.32f), HairStyle.Short, new Color(0.08f,0.08f,0.10f), new Color(0.85f,0.55f,0.12f), new Color(0.25f,0.28f,0.22f), "face_m2", 0.58f, 0.52f, 1.82f, build:0.85f, jaw:0.88f, hairVol:0.35f, accent:new Color(0.15f,0.15f,0.18f), backpack:new Color(0.30f,0.22f,0.15f), vest:new Color(0.35f,0.28f,0.20f), boot:new Color(0.20f,0.18f,0.16f), headgear:Headgear.None, jacket:new Color(0.82f,0.52f,0.12f), scarf:new Color(0.20f,0.20f,0.22f), heroAsset:"Rith"));
        botCharacters.Add(Make("Chenda", Gender.Female, new Color(0.78f,0.55f,0.40f), HairStyle.Bun, new Color(0.12f,0.10f,0.22f), new Color(0.25f,0.35f,0.90f), new Color(0.12f,0.12f,0.16f), "face_f2", 0.52f, 0.48f, 1.72f, build:0.44f, jaw:0.38f, hairVol:0.70f, accent:new Color(0.90f,0.30f,0.55f), backpack:new Color(0.15f,0.18f,0.35f), vest:new Color(0.20f,0.25f,0.45f), boot:new Color(0.85f,0.85f,0.88f), headgear:Headgear.Headset, jacket:new Color(0.22f,0.32f,0.85f), scarf:new Color(0.85f,0.28f,0.50f), heroAsset:"Dara"));
    }

    static CharacterData Make(string name, Gender g, Color skin, HairStyle hair, Color hairC,
                              Color shirt, Color pants, string face, float faceW, float eyes,
                              float height, float build, float jaw, float hairVol,
                              Color accent, Color backpack, Color vest, Color boot,
                              Headgear headgear = Headgear.None,
                              Color? jacket = null, Color? scarf = null,
                              bool camoPants = false,
                              bool neonTechwear = false,
                              string heroAsset = "",
                              string defaultOutfit = "")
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
        d.neonTechwear = neonTechwear;
        d.heroAsset = heroAsset;
        d.defaultOutfitStyle = defaultOutfit;
        d.cosmeticOutfitStyle = defaultOutfit;
        d.defaultPantsColor = pants;
        d.defaultShoeColor = boot;
        d.cosmeticHighPonytail = defaultOutfit == "denim_jacket";
        return d;
    }

    public void Select(int index)
    {
        if (characters.Count == 0) return;
        Selected = characters[Mathf.Clamp(index, 0, characters.Count - 1)];
        if (previewAnchor != null)
        {
            foreach (Transform c in previewAnchor) Destroy(c.gameObject);
            // Bot20 lobby shows his realistic picture instead of a
            // 3D preview model (MenuUI.BuildLobbyHero).
            if (Selected.characterName != "Bot20")
                HeroFactory.Build(Selected, "Preview_" + Selected.characterName)
                    .transform.SetParent(previewAnchor, false);
        }
    }

    // The 5 bots stay the existing people: unpicked original
    // heroes plus Maly and Piseth. Kosal is player-only; when he
    // is selected Sokha sits out so the count stays exactly five.
    public List<CharacterData> BotRoster()
    {
        EnsureInitialized();
        // 5 distinct bots, different from player heroes.
        var list = new List<CharacterData>();
        foreach (var d in botCharacters)
        {
            if (list.Count >= 10) break;
            list.Add(d);
        }
        return list;
    }
}
