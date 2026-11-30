using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Round HUD button (bottom-right) for the Kraken ship's ink shot, built at runtime by PlayerShip only when
// that ship is selected. Shows the cooldown as a dark pie plus the seconds left. It sits under the End
// Panel, and FireZone ignores touches that start on it, so tapping it never fires a torpedo.
public class InkButton : MonoBehaviour, IPointerDownHandler
{
    const int TexSize = 128;

    PlayerShip    ship;
    RectTransform rect;
    Image         pie;
    Text          seconds;
    RawImage      icon;
    int           shownSeconds = -1;

    public static InkButton Build(PlayerShip ship, Transform hud)
    {
        var go = NewUI("InkButton", hud);
        var endPanel = hud.Find("EndPanel");
        if (endPanel != null) go.transform.SetSiblingIndex(endPanel.GetSiblingIndex());

        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot            = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(-150f, 150f);
        rt.sizeDelta        = new Vector2(190f, 190f);

        var circle = CircleSprite();
        var bg = go.AddComponent<Image>();
        bg.sprite = circle;
        bg.color  = new Color(0.95f, 0.75f, 0.25f, 0.9f); // gold rim

        var b = go.AddComponent<InkButton>();
        b.ship = ship;
        b.rect = rt;

        var face = NewUI("Face", go.transform).AddComponent<Image>();
        Stretch(face.rectTransform, 0.05f, 0.05f, 0.95f, 0.95f);
        face.sprite        = circle;
        face.color         = new Color(0.46f, 0.24f, 0.62f, 0.95f);
        face.raycastTarget = false;

        b.icon = NewUI("Drop", go.transform).AddComponent<RawImage>();
        Stretch(b.icon.rectTransform, 0.25f, 0.34f, 0.75f, 0.88f);
        b.icon.texture       = DropTexture();
        b.icon.raycastTarget = false;

        Label("Label", go.transform, Loc.T("INK"), 28, 0.15f, 0.13f, 0.85f, 0.34f);

        b.pie = NewUI("Cooldown", go.transform).AddComponent<Image>();
        Stretch(b.pie.rectTransform, 0f, 0f, 1f, 1f);
        b.pie.sprite        = circle;
        b.pie.color         = new Color(0f, 0f, 0f, 0.65f);
        b.pie.type          = Image.Type.Filled;
        b.pie.fillMethod    = Image.FillMethod.Radial360;
        b.pie.fillOrigin    = (int)Image.Origin360.Top;
        b.pie.fillClockwise = false;
        b.pie.fillAmount    = 0f;
        b.pie.raycastTarget = false;

        b.seconds = Label("Seconds", go.transform, "", 64, 0.1f, 0.2f, 0.9f, 0.8f);
        return b;
    }

    public bool Contains(Vector2 screenPos) =>
        isActiveAndEnabled && RectTransformUtility.RectangleContainsScreenPoint(rect, screenPos, null);

    public void OnPointerDown(PointerEventData eventData)
    {
        if (ship != null) ship.TryFireInk();
    }

    void Update()
    {
        if (ship == null || (GameManager.Instance != null && GameManager.Instance.IsGameOver))
        {
            gameObject.SetActive(false);
            return;
        }
        float left = ship.InkCooldownLeft;
        pie.fillAmount = left / InkShot.Cooldown;
        int s = Mathf.CeilToInt(left);
        if (s == shownSeconds) return;
        shownSeconds = s;
        seconds.text = s > 0 ? s.ToString() : "";
        icon.color   = s > 0 ? new Color(1f, 1f, 1f, 0.3f) : Color.white;
    }

    // ---- UI helpers -------------------------------------------------------------------------

    static GameObject NewUI(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    static void Stretch(RectTransform rt, float x0, float y0, float x1, float y1)
    {
        rt.anchorMin = new Vector2(x0, y0);
        rt.anchorMax = new Vector2(x1, y1);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    static Text Label(string name, Transform parent, string content, int size, float x0, float y0, float x1, float y1)
    {
        var t = NewUI(name, parent).AddComponent<Text>();
        Stretch(t.rectTransform, x0, y0, x1, y1);
        t.font          = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.text          = content;
        t.fontSize      = size;
        t.fontStyle     = FontStyle.Bold;
        t.alignment     = TextAnchor.MiddleCenter;
        t.color         = Color.white;
        t.raycastTarget = false;
        Loc.Fit(t);
        return t;
    }

    static Sprite s_circle;
    static Sprite CircleSprite()
    {
        if (s_circle != null) return s_circle;
        var tex = Draw((x, y) => (1f - Mathf.Sqrt(x * x + y * y)) * TexSize * 0.5f, Color.white);
        return s_circle = Sprite.Create(tex, new Rect(0, 0, TexSize, TexSize), new Vector2(0.5f, 0.5f));
    }

    // Ink drop: round bottom, pointed top
    static Texture2D s_drop;
    static Texture2D DropTexture()
    {
        if (s_drop != null) return s_drop;
        return s_drop = Draw((x, y) =>
        {
            const float cy = -0.33f, r = 0.6f;
            float k    = Mathf.Clamp01((0.95f - y) / (0.95f - cy));   // 1 at the widest point, 0 at the tip
            float half = y <= cy ? Mathf.Sqrt(Mathf.Max(0f, r * r - (y - cy) * (y - cy)))
                                 : r * Mathf.Sin(k * k * Mathf.PI * 0.5f);
            return (half - Mathf.Abs(x)) * TexSize * 0.5f;
        }, new Color(0.05f, 0.02f, 0.10f));
    }

    // coverage(x, y) is sampled with x, y in -1 … 1 (y up) and clamped to 0 … 1
    static Texture2D Draw(System.Func<float, float, float> coverage, Color colour)
    {
        var tex = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px  = new Color[TexSize * TexSize];
        for (int y = 0; y < TexSize; y++)
        for (int x = 0; x < TexSize; x++)
        {
            colour.a = Mathf.Clamp01(coverage((x + 0.5f) / TexSize * 2f - 1f, (y + 0.5f) / TexSize * 2f - 1f));
            px[y * TexSize + x] = colour;
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }
}
