using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Main menu restyle, applied at runtime (no Build All needed). Layout in the spirit of modern hero
// shooters: a dark fade on the left holding a big serif title, an art-deco rule and a plain
// left-aligned text menu (amber highlight bar slides in on hover / press); the right side shows a
// live 3D sea battle at dusk — the blue player ship against the red bot ship (MenuBattle).
// Coins / level sit in the top-right next to the language globe. Everything is built in code.
// Called from MainMenu.Start(); it finds the scene objects by name and leaves the wiring alone.
public class MenuStyler : MonoBehaviour
{
    static readonly Color Cream  = new Color(0.93f, 0.88f, 0.76f);
    static readonly Color Amber  = new Color(0.96f, 0.70f, 0.32f);
    static readonly Color Shade  = new Color(0.035f, 0.03f, 0.03f);
    const float LeftX = 110f;

    Text   titleText;
    Text[] menuTexts;
    Font   legacy;

    static Font      s_serif;
    static bool      s_serifSearched;
    static Texture2D s_white, s_fadeH, s_fadeV, s_vignette, s_bar;
    static Sprite    s_barSprite, s_coin;

    public static void Apply(Transform canvas)
    {
        if (canvas == null || canvas.Find("MenuOverlay") != null) return;
        new GameObject("MenuBattle").AddComponent<MenuBattle>();
        var st = canvas.gameObject.AddComponent<MenuStyler>();
        st.Build(canvas);
    }

    void OnEnable()  { Loc.Changed += ApplyFonts; }
    void OnDisable() { Loc.Changed -= ApplyFonts; }

    void Build(Transform canvas)
    {
        legacy = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        BuildOverlay(canvas);
        BuildTitle(canvas);

        menuTexts = new[]
        {
            StyleItem(canvas, "PlayButton", 0.565f, 112f, 84, true),
            StyleItem(canvas, "MapButton",  0.455f,  80f, 52, false),
            StyleItem(canvas, "ShopButton", 0.380f,  80f, 52, false),
            StyleItem(canvas, "QuitButton", 0.305f,  80f, 52, false),
        };

        // thin vertical rule along the menu, art-deco style
        var rule = Solid("MenuRule", canvas, new Color(Cream.r, Cream.g, Cream.b, 0.18f));
        var rrt = (RectTransform)rule.transform;
        rrt.anchorMin = new Vector2(0f, 0.27f);
        rrt.anchorMax = new Vector2(0f, 0.62f);
        rrt.pivot = new Vector2(0.5f, 0.5f);
        rrt.sizeDelta = new Vector2(2f, 0f);
        rrt.anchoredPosition = new Vector2(LeftX - 14f, 0f);
        rule.transform.SetSiblingIndex(1);

        BuildStatus(canvas);
        ApplyFonts();
    }

    // ---------------------------------------------------------------- overlay

    void BuildOverlay(Transform canvas)
    {
        var root = NewUI("MenuOverlay", canvas, Vector2.zero, Vector2.one);
        root.transform.SetAsFirstSibling();

        var left = NewRaw("LeftFade", root.transform, FadeH(), Vector2.zero, new Vector2(0.68f, 1f));
        left.color = Shade;
        var bottom = NewRaw("BottomFade", root.transform, FadeV(), Vector2.zero, new Vector2(1f, 0.30f));
        bottom.color = Shade;
        var vig = NewRaw("Vignette", root.transform, Vignette(), Vector2.zero, Vector2.one);
        vig.color = Shade;
    }

    // ---------------------------------------------------------------- title

    void BuildTitle(Transform canvas)
    {
        var t = canvas.Find("Title");
        if (t == null) return;
        var rt = (RectTransform)t;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(LeftX, -110f);
        rt.sizeDelta = new Vector2(980f, 150f);
        titleText = t.GetComponent<Text>();
        titleText.fontSize  = 112;
        titleText.color     = Cream;
        titleText.alignment = TextAnchor.MiddleLeft;
        titleText.resizeTextForBestFit = true;
        titleText.resizeTextMaxSize    = 112;
        titleText.resizeTextMinSize    = 56;
        var sh = t.gameObject.AddComponent<Shadow>();
        sh.effectColor    = new Color(0f, 0f, 0f, 0.7f);
        sh.effectDistance = new Vector2(4f, -5f);

        // rule under the title: line with a diamond at each end and one in the middle
        float y = -272f;
        Line(canvas, new Vector2(LeftX, y), 560f, new Color(Cream.r, Cream.g, Cream.b, 0.55f));
        Diamond(canvas, new Vector2(LeftX, y), 12f, Amber);
        Diamond(canvas, new Vector2(LeftX + 280f, y), 9f, Cream);
        Diamond(canvas, new Vector2(LeftX + 560f, y), 12f, Amber);
    }

    static void Line(Transform canvas, Vector2 pos, float width, Color c)
    {
        var go = Solid("Rule", canvas, c);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(width, 2f);
    }

    static RectTransform Diamond(Transform parent, Vector2 pos, float size, Color c)
    {
        var go = Solid("Diamond", parent, c);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(size, size);
        rt.localRotation = Quaternion.Euler(0f, 0f, 45f);
        return rt;
    }

    // ---------------------------------------------------------------- menu items

    Text StyleItem(Transform canvas, string name, float y, float height, int fontSize, bool primary)
    {
        var t = canvas.Find(name);
        if (t == null) return null;
        var rt = (RectTransform)t;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, y);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = new Vector2(LeftX - 14f, 0f);
        rt.sizeDelta = new Vector2(640f, height);

        // the button image becomes the hover bar: invisible until highlighted / pressed
        var img = t.GetComponent<Image>();
        img.sprite = BarSprite();
        img.type   = Image.Type.Simple;
        img.color  = Color.white;
        var btn = t.GetComponent<Button>();
        var c = btn.colors;
        c.normalColor      = new Color(1f, 1f, 1f, 0f);
        c.selectedColor    = new Color(1f, 1f, 1f, 0f);
        c.highlightedColor = new Color(1f, 1f, 1f, 0.8f);
        c.pressedColor     = new Color(1f, 1f, 1f, 1f);
        c.colorMultiplier  = 1f;
        c.fadeDuration     = 0.12f;
        btn.colors = c;

        var txt = t.GetComponentInChildren<Text>();
        if (txt != null)
        {
            var trt = (RectTransform)txt.transform;
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(36f, 0f);
            trt.offsetMax = Vector2.zero;
            txt.fontSize  = fontSize;
            txt.fontStyle = FontStyle.Normal;
            txt.alignment = TextAnchor.MiddleLeft;
            txt.color     = primary ? Amber : Cream;
            txt.resizeTextMaxSize = fontSize;
            var sh = txt.gameObject.AddComponent<Shadow>();
            sh.effectColor    = new Color(0f, 0f, 0f, 0.75f);
            sh.effectDistance = new Vector2(3f, -3f);
        }

        // diamond marker on the vertical rule
        var mk = Solid("Marker", t, primary ? Amber : new Color(Cream.r, Cream.g, Cream.b, 0.45f));
        var mrt = (RectTransform)mk.transform;
        mrt.anchorMin = mrt.anchorMax = new Vector2(0f, 0.5f);
        mrt.pivot = new Vector2(0.5f, 0.5f);
        mrt.anchoredPosition = Vector2.zero;
        mrt.sizeDelta = primary ? new Vector2(14f, 14f) : new Vector2(9f, 9f);
        mrt.localRotation = Quaternion.Euler(0f, 0f, 45f);

        var fx = t.gameObject.AddComponent<MenuItemFx>();
        fx.label  = txt != null ? (RectTransform)txt.transform : null;
        fx.marker = mrt;
        return txt;
    }

    // ---------------------------------------------------------------- coins / level (top-right)

    void BuildStatus(Transform canvas)
    {
        var coin  = canvas.Find("CoinText");
        var level = canvas.Find("LevelText");
        if (coin == null) return;

        var crt = (RectTransform)coin;
        crt.anchorMin = crt.anchorMax = Vector2.one;
        crt.pivot = Vector2.one;
        crt.anchoredPosition = new Vector2(-170f, -26f);
        crt.sizeDelta = new Vector2(380f, 46f);
        var ct = coin.GetComponent<Text>();
        ct.fontSize = 34;
        ct.resizeTextMaxSize = 34;
        ct.fontStyle = FontStyle.Bold;
        ct.color = Amber;
        ct.alignment = TextAnchor.MiddleRight;
        var cs = coin.gameObject.AddComponent<Shadow>();
        cs.effectColor = new Color(0f, 0f, 0f, 0.8f);
        cs.effectDistance = new Vector2(2f, -2f);

        var icon = NewUI("CoinIcon", canvas, Vector2.one, Vector2.one);
        icon.transform.SetSiblingIndex(coin.GetSiblingIndex() + 1);
        var irt = (RectTransform)icon.transform;
        irt.pivot = Vector2.one;
        irt.anchoredPosition = new Vector2(-124f, -31f);
        irt.sizeDelta = new Vector2(36f, 36f);
        var ii = icon.AddComponent<Image>();
        ii.sprite = CoinSprite();
        ii.raycastTarget = false;

        if (level != null)
        {
            var lrt = (RectTransform)level;
            lrt.anchorMin = lrt.anchorMax = Vector2.one;
            lrt.pivot = Vector2.one;
            lrt.anchoredPosition = new Vector2(-124f, -78f);
            lrt.sizeDelta = new Vector2(380f, 40f);
            var lt = level.GetComponent<Text>();
            lt.fontSize = 28;
            lt.resizeTextMaxSize = 28;
            lt.fontStyle = FontStyle.Normal;
            lt.color = Cream;
            lt.alignment = TextAnchor.MiddleRight;
            var ls = level.gameObject.AddComponent<Shadow>();
            ls.effectColor = new Color(0f, 0f, 0f, 0.8f);
            ls.effectDistance = new Vector2(2f, -2f);
        }
    }

    // ---------------------------------------------------------------- fonts

    // Serif display font for the title and menu (an OS font, nothing bundled). Chinese and Arabic
    // keep the built-in font, whose OS fallback covers those scripts.
    void ApplyFonts()
    {
        bool serifOk = Loc.Current != Loc.Lang.ZH && Loc.Current != Loc.Lang.AR;
        var f = serifOk ? Serif() : null;
        if (f == null) f = legacy;
        if (titleText != null) titleText.font = f;
        if (menuTexts != null)
            foreach (var t in menuTexts) if (t != null) t.font = f;
    }

    static Font Serif()
    {
        if (s_serifSearched) return s_serif;
        s_serifSearched = true;
        string[] wanted = { "Georgia", "Palatino Linotype", "Book Antiqua", "Times New Roman",
                            "Noto Serif", "NotoSerif", "Droid Serif", "DroidSerif", "serif" };
        try
        {
            var installed = new System.Collections.Generic.HashSet<string>(
                Font.GetOSInstalledFontNames(), System.StringComparer.OrdinalIgnoreCase);
            foreach (var w in wanted)
                if (installed.Contains(w)) { s_serif = Font.CreateDynamicFontFromOSFont(w, 64); break; }
        }
        catch { s_serif = null; }
        return s_serif;
    }

    // ---------------------------------------------------------------- helpers

    static GameObject NewUI(string name, Transform parent, Vector2 aMin, Vector2 aMax)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = aMin; rt.anchorMax = aMax;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        return go;
    }

    static RawImage NewRaw(string name, Transform parent, Texture tex, Vector2 aMin, Vector2 aMax)
    {
        var ri = NewUI(name, parent, aMin, aMax).AddComponent<RawImage>();
        ri.texture = tex;
        ri.raycastTarget = false;
        return ri;
    }

    static GameObject Solid(string name, Transform parent, Color c)
    {
        var ri = NewRaw(name, parent, White(), Vector2.zero, Vector2.zero);
        ri.color = c;
        return ri.gameObject;
    }

    static Texture2D NewTex(int w, int h)
    {
        return new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave
        };
    }

    static Texture2D White()
    {
        if (s_white != null) return s_white;
        s_white = NewTex(2, 2);
        s_white.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
        s_white.Apply();
        return s_white;
    }

    // White, opaque on the left, fading out to the right (tinted by the RawImage colour).
    static Texture2D FadeH()
    {
        if (s_fadeH != null) return s_fadeH;
        const int W = 256;
        s_fadeH = NewTex(W, 1);
        var px = new Color[W];
        for (int x = 0; x < W; x++)
        {
            float u = x / (W - 1f);
            float a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1f, u));
            px[x] = new Color(1f, 1f, 1f, a * 0.94f);
        }
        s_fadeH.SetPixels(px);
        s_fadeH.Apply();
        return s_fadeH;
    }

    static Texture2D FadeV()
    {
        if (s_fadeV != null) return s_fadeV;
        const int H = 128;
        s_fadeV = NewTex(1, H);
        var px = new Color[H];
        for (int y = 0; y < H; y++)
            px[y] = new Color(1f, 1f, 1f, Mathf.Pow(1f - y / (H - 1f), 1.6f) * 0.7f);
        s_fadeV.SetPixels(px);
        s_fadeV.Apply();
        return s_fadeV;
    }

    static Texture2D Vignette()
    {
        if (s_vignette != null) return s_vignette;
        const int W = 128, H = 72;
        s_vignette = NewTex(W, H);
        var px = new Color[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float dx = (x + 0.5f) / W - 0.5f, dy = (y + 0.5f) / H - 0.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy) / 0.7071f;
                float a = Mathf.Clamp01((d - 0.55f) / 0.45f);
                px[y * W + x] = new Color(1f, 1f, 1f, a * a * 0.8f);
            }
        s_vignette.SetPixels(px);
        s_vignette.Apply();
        return s_vignette;
    }

    // Hover bar: amber on the left, fading out to the right, with a brighter left edge.
    static Sprite BarSprite()
    {
        if (s_barSprite != null) return s_barSprite;
        const int W = 128, H = 8;
        s_bar = NewTex(W, H);
        var px = new Color[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float u = x / (W - 1f);
                float a = Mathf.Pow(1f - u, 1.5f) * 0.45f;
                if (x < 3) a = 1f;
                px[y * W + x] = new Color(Amber.r, Amber.g, Amber.b, a);
            }
        s_bar.SetPixels(px);
        s_bar.Apply();
        s_barSprite = Sprite.Create(s_bar, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f));
        s_barSprite.hideFlags = HideFlags.DontSave;
        return s_barSprite;
    }

    static Sprite CoinSprite()
    {
        if (s_coin != null) return s_coin;
        const int S = 64;
        var tex = NewTex(S, S);
        var px = new Color[S * S];
        var c0 = new Vector2(S / 2f, S / 2f);
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                float d = Vector2.Distance(p, c0);
                Color c = d > 24f ? new Color(0.80f, 0.50f, 0.05f) : new Color(1f, 0.78f, 0.15f);
                if (d < 24f && (p - c0 - new Vector2(-6f, 6f)).magnitude < 9f) c = new Color(1f, 0.93f, 0.55f);
                if (d > 17f && d < 19f) c = new Color(0.82f, 0.55f, 0.08f);
                c.a = Mathf.Clamp01(30f - d);
                px[y * S + x] = c;
            }
        tex.SetPixels(px);
        tex.Apply();
        s_coin = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f));
        s_coin.hideFlags = HideFlags.DontSave;
        return s_coin;
    }
}

// Menu item feedback: the label slides right and the diamond marker grows on hover / press.
public class MenuItemFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    public RectTransform label;
    public RectTransform marker;
    bool over, down;
    float k;
    Vector2 baseMin, baseMax;
    Vector3 markerScale;

    void Start()
    {
        if (label != null) { baseMin = label.offsetMin; baseMax = label.offsetMax; }
        if (marker != null) markerScale = marker.localScale;
    }

    public void OnPointerEnter(PointerEventData e) => over = true;
    public void OnPointerExit(PointerEventData e)  { over = false; down = false; }
    public void OnPointerDown(PointerEventData e)  => down = true;
    public void OnPointerUp(PointerEventData e)    => down = false;

    void Update()
    {
        float target = (over || down) ? 1f : 0f;
        k = Mathf.MoveTowards(k, target, Time.unscaledDeltaTime * 7f);
        float e = k * k * (3f - 2f * k);
        if (label != null)
        {
            var shift = new Vector2(18f * e, 0f);
            label.offsetMin = baseMin + shift;
            label.offsetMax = baseMax + shift;
        }
        if (marker != null) marker.localScale = markerScale * (1f + 0.6f * e);
    }
}
