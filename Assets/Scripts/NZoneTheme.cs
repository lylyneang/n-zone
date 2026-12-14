// N Zone — single neon theme palette (Lyly lobby colours):
// deep navy/purple panels, cyan + violet/magenta neon accents.
// Every screen (lobby, profile, setting, shop, invite, control
// editor, HUD, pause/end, notices) draws from here.
using UnityEngine;

public static class NZoneTheme
{
    public static readonly Color Navy = new Color(0.03f, 0.04f, 0.14f, 0.97f);
    public static readonly Color NavyDeep = new Color(0.02f, 0.02f, 0.09f, 0.98f);
    public static readonly Color Purple = new Color(0.20f, 0.08f, 0.42f, 0.97f);
    public static readonly Color PurpleDeep = new Color(0.10f, 0.04f, 0.26f, 0.98f);
    public static readonly Color Cyan = new Color(0.10f, 0.90f, 0.95f, 1f);
    public static readonly Color CyanDeep = new Color(0.02f, 0.45f, 0.58f, 1f);
    public static readonly Color Magenta = new Color(0.85f, 0.30f, 0.95f, 1f);
    public static readonly Color Violet = new Color(0.48f, 0.25f, 0.95f, 1f);
    public static readonly Color TextMain = new Color(0.94f, 0.98f, 1f, 1f);
    public static readonly Color TextSoft = new Color(0.72f, 0.88f, 0.98f, 1f);
}
