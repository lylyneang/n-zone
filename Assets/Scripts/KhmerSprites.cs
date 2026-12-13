// N Zone — KhmerSprites.cs
// Pre-shaped Khmer UI text sprites.
//
// Unity 2022.3 legacy UI Text (and TextMeshPro) does NOT shape Khmer
// complex script: subscript consonants and vowel signs render in the
// wrong place, so "កំពុងផ្ទុក..." came out garbled on the phone.
// Every Khmer UI string is therefore pre-rendered offline with a
// real shaping engine (Pillow + libraqm/HarfBuzz, Noto Sans Khmer
// Bold — font + OFL license in Assets/Fonts) into PNGs under
// Assets/Resources/KhmerText/, and the UI displays those sprites
// whenever the language is Khmer. English keeps using normal Text.
using System.Collections.Generic;
using UnityEngine;

public static class KhmerSprites
{
    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    public static Sprite Get(string key)
    {
        if (cache.TryGetValue(key, out var cached)) return cached;
        Sprite sprite = null;
        var tex = Resources.Load<Texture2D>("KhmerText/" + key);
        if (tex != null)
            sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height),
                new Vector2(0.5f, 0.5f), 100f);
        cache[key] = sprite;
        return sprite;
    }

    public static bool Exists(string key) => Get(key) != null;
}
