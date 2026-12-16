// N Zone — KhmerSprites.cs / LocalizedSprites
// Pre-shaped localized UI text sprites for every non-English
// language (Khmer, Vietnamese, Thai, Indonesian, Chinese).
//
// Unity 2022.3 legacy UI Text (and TextMeshPro) does NOT shape
// Khmer/Thai complex script and the built-in font has no
// CJK/Vietnamese glyphs, so every non-English UI string is
// pre-rendered offline with a real shaping engine (Pillow +
// libraqm/HarfBuzz, Noto fonts) into PNGs under
// Assets/Resources/<folder>/<key>.png, and the UI displays those
// sprites. English keeps using normal Text.
//
//   Khmer      -> Resources/KhmerText  (Tools/gen_khmer_sprites.py)
//   Vietnamese -> Resources/TextVi     (Tools/gen_localized_sprites.py)
//   Thai       -> Resources/TextTh
//   Indonesian -> Resources/TextId
//   Chinese    -> Resources/TextZh
using System.Collections.Generic;
using UnityEngine;

public static class LocalizedSprites
{
    static readonly Dictionary<string, Sprite> cache =
        new Dictionary<string, Sprite>();

    public static string Folder(Language lang) => lang switch
    {
        Language.Khmer => "KhmerText",
        Language.Vietnamese => "TextVi",
        Language.Thai => "TextTh",
        Language.Indonesian => "TextId",
        Language.Chinese => "TextZh",
        _ => null
    };

    // Sprite for key in the given language (null for English or
    // when the sprite is missing — caller falls back to Text).
    public static Sprite Get(Language lang, string key)
    {
        string folder = Folder(lang);
        if (folder == null || string.IsNullOrEmpty(key)) return null;
        string cacheKey = folder + "/" + key;
        if (cache.TryGetValue(cacheKey, out var cached)) return cached;
        Sprite sprite = null;
        var tex = Resources.Load<Texture2D>(cacheKey);
        if (tex != null)
            sprite = Sprite.Create(tex,
                new Rect(0, 0, tex.width, tex.height),
                new Vector2(0.5f, 0.5f), 100f);
        cache[cacheKey] = sprite;
        return sprite;
    }

    public static Sprite GetCurrent(string key) =>
        Get(Localization.Current, key);

    public static bool Exists(Language lang, string key) =>
        Get(lang, key) != null;

    // Native language name sprite for the picker (always shown in
    // its own language, whatever the current UI language is).
    public static Sprite LangName(Language lang)
    {
        string cacheKey = "LangNames/" + Localization.Code(lang);
        if (cache.TryGetValue(cacheKey, out var cached)) return cached;
        Sprite sprite = null;
        var tex = Resources.Load<Texture2D>(cacheKey);
        if (tex != null)
            sprite = Sprite.Create(tex,
                new Rect(0, 0, tex.width, tex.height),
                new Vector2(0.5f, 0.5f), 100f);
        cache[cacheKey] = sprite;
        return sprite;
    }
}

// Back-compat wrapper (older call sites / play test).
public static class KhmerSprites
{
    public static Sprite Get(string key) =>
        LocalizedSprites.Get(Language.Khmer, key);

    public static bool Exists(string key) =>
        LocalizedSprites.Exists(Language.Khmer, key);
}
