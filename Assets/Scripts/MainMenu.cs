using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenu : MonoBehaviour
{
    public Text coinsText;
    public Text levelText;

    public GameObject shopPanel;
    public GameObject toBuyContent;
    public GameObject boughtContent;

    public GameObject yellowShipToBuyCard;
    public GameObject yellowShipBoughtCard;
    public Button     buyYellowShipButton;

    public Button blueShipSelectButton;
    public Text   blueShipSelectedLabel;
    public Button yellowShipSelectButton;
    public Text   yellowShipSelectedLabel;
    public Button yellowShipSellButton;

    public GameObject yellowRedShipBoughtCard;
    public Button     yellowRedShipSelectButton;
    public Text       yellowRedShipSelectedLabel;

    public GameObject whiteShipBoughtCard;
    public Button     whiteShipSelectButton;
    public Text       whiteShipSelectedLabel;

    public GameObject sharkShipBoughtCard;
    public Button     sharkShipSelectButton;
    public Text       sharkShipSelectedLabel;

    public GameObject krakenShipBoughtCard;
    public Button     krakenShipSelectButton;
    public Text       krakenShipSelectedLabel;

    public GameObject piratShipToBuyCard;
    public GameObject piratShipBoughtCard;
    public Button     buyPiratShipButton;
    public Button     piratShipSelectButton;
    public Text       piratShipSelectedLabel;
    public Button     piratShipSellButton;

    public InputField promoCodeInput;
    public Text       promoFeedbackText;

    public GameObject statsContent;
    public GameObject lootBoxContent;
    public LootBox    lootBox;

    // Map panel
    public static int levelToPlay = -1;
    public GameObject mapPanel;
    public Image      mapImage;
    public Button     island2Button;
    public Button     island3Button;
    public Button     island4Button;
    public Button     island5Button;
    public Button     island6Button;
    public Button     island7Button;

    private static readonly string[] s_validPromoCodes =
        { "pizza1","pizza2","pizza3","pizza4","pizza5","pizza6","pizza7","pizza8","godship", "щука" };
    private const int PromoCodeReward = 5;
    private const string PikeCode       = "щука";  // Russian for "pike"
    private const int    PikeCodeReward = 250;

    // "10box": one-time code granting free loot boxes (not in s_validPromoCodes — it gives no coins)
    private const string FreeBoxCode       = "10box";
    private const string FreeBoxCodeKey    = "Promo_10box";
    private const int    FreeBoxCodeAmount = 10;

    static int RewardFor(string code) => code == PikeCode ? PikeCodeReward : PromoCodeReward;

    // PlayerPrefs key per code; Cyrillic codes get an ASCII key to stay safe on every platform's prefs store
    static string PromoPrefsKey(string code) => "Promo_" + (code == PikeCode ? "shchuka" : code);

    void Start()
    {
        levelToPlay = -1;
        // Level 7 beaten before Level 8 existed (progress was capped at 7): open Level 8 now
        if (MapProgress.Map2Unlocked && PlayerPrefs.GetInt("CurrentLevel", 1) < 8)
        {
            PlayerPrefs.SetInt("CurrentLevel", 8);
            PlayerPrefs.Save();
        }
        if (coinsText != null) MenuStyler.Apply(coinsText.canvas != null ? coinsText.canvas.transform : coinsText.transform.parent);
        BuildLanguageSelector();
        RefreshShopUI();
        RefreshLevelText();
    }

    void OnEnable()  { Loc.Changed += OnLanguageChanged; }
    void OnDisable() { Loc.Changed -= OnLanguageChanged; }

    void OnLanguageChanged()
    {
        RefreshShopUI();
        RefreshLevelText();
        if (promoFeedbackText != null) promoFeedbackText.text = ""; // old message is in the previous language
    }

    void RefreshLevelText()
    {
        if (levelText != null)
            levelText.text = Loc.F("LEVEL: {0}", PlayerPrefs.GetInt("CurrentLevel", 1));
    }

    // EN / RU / PL in the top-right corner; placed right after the coin text so the shop / map panels cover it.
    void BuildLanguageSelector()
    {
        if (coinsText == null) return;
        var canvas = coinsText.canvas != null ? coinsText.canvas.transform : coinsText.transform.parent;
        var sel = LanguageSelector.Build(canvas);
        sel.transform.SetSiblingIndex(coinsText.transform.GetSiblingIndex() + 1);
    }

    public void OnPlayClicked()
    {
        SceneManager.LoadScene("GameScene");
    }

    public void OnQuitClicked()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    public void OnShopClicked()
    {
        if (shopPanel != null) shopPanel.SetActive(true);
        RefreshShopUI();
        ShowBoughtTab();
    }

    public void OnCloseShopClicked()
    {
        if (shopPanel != null) shopPanel.SetActive(false);
    }

    public void ShowToBuyTab()
    {
        if (toBuyContent  != null) toBuyContent.SetActive(true);
        if (boughtContent != null) boughtContent.SetActive(false);
        if (statsContent  != null) statsContent.SetActive(false);
        if (lootBoxContent != null) lootBoxContent.SetActive(false);
    }

    public void ShowBoughtTab()
    {
        if (toBuyContent  != null) toBuyContent.SetActive(false);
        if (boughtContent != null) boughtContent.SetActive(true);
        if (statsContent  != null) statsContent.SetActive(false);
        if (lootBoxContent != null) lootBoxContent.SetActive(false);
    }

    public void ShowStatsTab()
    {
        if (toBuyContent  != null) toBuyContent.SetActive(false);
        if (boughtContent != null) boughtContent.SetActive(false);
        if (statsContent  != null) statsContent.SetActive(true);
        if (lootBoxContent != null) lootBoxContent.SetActive(false);
    }

    public void ShowLootBoxTab()
    {
        if (toBuyContent  != null) toBuyContent.SetActive(false);
        if (boughtContent != null) boughtContent.SetActive(false);
        if (statsContent  != null) statsContent.SetActive(false);
        if (lootBoxContent != null) lootBoxContent.SetActive(true);
        if (lootBox != null) lootBox.RefreshButton();
    }

    public void RefreshShopUI()
    {
        bool yellowOwned = PlayerPrefs.GetInt("YellowShipOwned", 0) == 1;

        if (yellowShipToBuyCard  != null) yellowShipToBuyCard.SetActive(!yellowOwned);
        if (yellowShipBoughtCard != null) yellowShipBoughtCard.SetActive(yellowOwned);

        if (coinsText != null && CoinManager.Instance != null)
            coinsText.text = Loc.F("COINS: {0}", CoinManager.Instance.Coins);
        if (lootBox != null) lootBox.RefreshButton();

        if (buyYellowShipButton != null)
            buyYellowShipButton.interactable =
                !yellowOwned &&
                CoinManager.Instance != null &&
                CoinManager.Instance.Coins >= 150;

        string selected     = PlayerPrefs.GetString("SelectedShip", "blue");
        bool blueSelected   = selected == "blue";
        bool yellowSelected = selected == "yellow";

        if (blueShipSelectButton   != null) blueShipSelectButton.gameObject.SetActive(!blueSelected);
        if (blueShipSelectedLabel  != null) blueShipSelectedLabel.gameObject.SetActive(blueSelected);
        if (yellowShipSelectButton  != null) yellowShipSelectButton.gameObject.SetActive(yellowOwned && !yellowSelected);
        if (yellowShipSellButton    != null) yellowShipSellButton.gameObject.SetActive(yellowOwned && !yellowSelected);
        if (yellowShipSelectedLabel != null) yellowShipSelectedLabel.gameObject.SetActive(yellowOwned && yellowSelected);

        bool yellowRedOwned    = PlayerPrefs.GetInt("YellowRedShipOwned", 0) == 1;
        bool yellowRedSelected = selected == "yellowred";

        if (yellowRedShipBoughtCard    != null) yellowRedShipBoughtCard.SetActive(yellowRedOwned);
        if (yellowRedShipSelectButton  != null) yellowRedShipSelectButton.gameObject.SetActive(yellowRedOwned && !yellowRedSelected);
        if (yellowRedShipSelectedLabel != null) yellowRedShipSelectedLabel.gameObject.SetActive(yellowRedOwned && yellowRedSelected);

        bool whiteOwned    = PlayerPrefs.GetInt("WhiteShipOwned", 0) == 1;
        bool whiteSelected = selected == "white";

        if (whiteShipBoughtCard    != null) whiteShipBoughtCard.SetActive(whiteOwned);
        if (whiteShipSelectButton  != null) whiteShipSelectButton.gameObject.SetActive(whiteOwned && !whiteSelected);
        if (whiteShipSelectedLabel != null) whiteShipSelectedLabel.gameObject.SetActive(whiteOwned && whiteSelected);

        bool sharkOwned    = PlayerPrefs.GetInt("SharkShipOwned", 0) == 1;
        bool sharkSelected = selected == "shark";

        if (sharkShipBoughtCard    != null) sharkShipBoughtCard.SetActive(sharkOwned);
        if (sharkShipSelectButton  != null) sharkShipSelectButton.gameObject.SetActive(sharkOwned && !sharkSelected);
        if (sharkShipSelectedLabel != null) sharkShipSelectedLabel.gameObject.SetActive(sharkOwned && sharkSelected);

        bool krakenOwned    = KrakenUnlock.Owned;
        bool krakenSelected = selected == KrakenUnlock.ShipId;

        if (krakenShipBoughtCard    != null) krakenShipBoughtCard.SetActive(krakenOwned);
        if (krakenShipSelectButton  != null) krakenShipSelectButton.gameObject.SetActive(krakenOwned && !krakenSelected);
        if (krakenShipSelectedLabel != null) krakenShipSelectedLabel.gameObject.SetActive(krakenOwned && krakenSelected);

        bool piratOwned    = PlayerPrefs.GetInt("PiratShipOwned", 0) == 1;
        bool piratSelected = selected == "pirat";

        if (piratShipToBuyCard  != null) piratShipToBuyCard.SetActive(!piratOwned);
        if (piratShipBoughtCard != null) piratShipBoughtCard.SetActive(piratOwned);
        if (buyPiratShipButton  != null)
            buyPiratShipButton.interactable =
                !piratOwned &&
                CoinManager.Instance != null &&
                CoinManager.Instance.Coins >= 200;
        if (piratShipSelectButton  != null) piratShipSelectButton.gameObject.SetActive(piratOwned && !piratSelected);
        if (piratShipSellButton    != null) piratShipSellButton.gameObject.SetActive(piratOwned && !piratSelected);
        if (piratShipSelectedLabel != null) piratShipSelectedLabel.gameObject.SetActive(piratOwned && piratSelected);
    }

    public void OnSelectBlueShip()
    {
        PlayerPrefs.SetString("SelectedShip", "blue");
        PlayerPrefs.Save();
        RefreshShopUI();
    }

    public void OnSelectYellowShip()
    {
        PlayerPrefs.SetString("SelectedShip", "yellow");
        PlayerPrefs.Save();
        RefreshShopUI();
    }

    public void OnSelectYellowRedShip()
    {
        PlayerPrefs.SetString("SelectedShip", "yellowred");
        PlayerPrefs.Save();
        RefreshShopUI();
    }

    public void OnSelectWhiteShip()
    {
        PlayerPrefs.SetString("SelectedShip", "white");
        PlayerPrefs.Save();
        RefreshShopUI();
    }

    public void OnSelectSharkShip()
    {
        PlayerPrefs.SetString("SelectedShip", "shark");
        PlayerPrefs.Save();
        RefreshShopUI();
    }

    public void OnSelectKrakenShip()
    {
        PlayerPrefs.SetString("SelectedShip", KrakenUnlock.ShipId);
        PlayerPrefs.Save();
        RefreshShopUI();
    }

    public void OnSelectPiratShip()
    {
        PlayerPrefs.SetString("SelectedShip", "pirat");
        PlayerPrefs.Save();
        RefreshShopUI();
    }

    public void OnBuyPiratShipClicked()
    {
        if (CoinManager.Instance == null || CoinManager.Instance.Coins < 200) return;
        CoinManager.Instance.AddCoins(-200);
        PlayerPrefs.SetInt("PiratShipOwned", 1);
        PlayerPrefs.Save();
        RefreshShopUI();
        ShowBoughtTab();
    }

    public void OnSellPiratShipClicked()
    {
        if (PlayerPrefs.GetString("SelectedShip", "blue") == "pirat") return;
        CoinManager.Instance?.AddCoins(100);
        PlayerPrefs.SetInt("PiratShipOwned", 0);
        PlayerPrefs.Save();
        RefreshShopUI();
        ShowToBuyTab();
    }

    public void OnSellYellowShipClicked()
    {
        if (PlayerPrefs.GetString("SelectedShip", "blue") == "yellow") return;

        CoinManager.Instance?.AddCoins(75);
        PlayerPrefs.SetInt("YellowShipOwned", 0);
        PlayerPrefs.Save();

        RefreshShopUI();
        ShowToBuyTab();
    }

    public void OnBuyYellowShipClicked()
    {
        if (CoinManager.Instance == null || CoinManager.Instance.Coins < 150) return;

        CoinManager.Instance.AddCoins(-150);
        PlayerPrefs.SetInt("YellowShipOwned", 1);
        PlayerPrefs.Save();

        RefreshShopUI();
        ShowBoughtTab();
    }

    public void OnRedeemPromoCode()
    {
        if (promoCodeInput == null || promoFeedbackText == null) return;

        string code = promoCodeInput.text.Trim().ToLowerInvariant();

        if (code == "resett")
        {
            int refunded = 0;
            bool pizza1WasReset   = false;
            bool godshipWasReset  = false;
            foreach (var c in s_validPromoCodes)
            {
                string key = PromoPrefsKey(c);
                if (PlayerPrefs.GetInt(key, 0) == 1)
                {
                    CoinManager.Instance?.AddCoins(-RewardFor(c));
                    PlayerPrefs.SetInt(key, 0);
                    refunded++;
                    if (c == "pizza1")  pizza1WasReset  = true;
                    if (c == "godship") godshipWasReset = true;
                }
            }
            if (pizza1WasReset)
            {
                PlayerPrefs.SetInt("YellowRedShipOwned", 0);
                if (PlayerPrefs.GetString("SelectedShip", "blue") == "yellowred")
                    PlayerPrefs.SetString("SelectedShip", "blue");
            }
            if (godshipWasReset)
            {
                PlayerPrefs.SetInt("WhiteShipOwned", 0);
                if (PlayerPrefs.GetString("SelectedShip", "blue") == "white")
                    PlayerPrefs.SetString("SelectedShip", "blue");
            }
            // Shark ship (loot box drop only) — no coins to deduct; also clears the flag of the removed "shark" promo code
            if (PlayerPrefs.GetInt("SharkShipOwned", 0) == 1)
            {
                PlayerPrefs.SetInt("SharkShipOwned", 0);
                PlayerPrefs.DeleteKey("Promo_shark");
                refunded++;
                if (PlayerPrefs.GetString("SelectedShip", "blue") == "shark")
                    PlayerPrefs.SetString("SelectedShip", "blue");
            }
            // Kraken ship (Level 7 reward) and its win progress — no coins to deduct
            if (KrakenUnlock.Reset()) refunded++;
            if (PlayerPrefs.GetInt("PiratShipOwned", 0) == 1)
            {
                CoinManager.Instance?.AddCoins(-200);
                PlayerPrefs.SetInt("PiratShipOwned", 0);
                if (PlayerPrefs.GetString("SelectedShip", "blue") == "pirat")
                    PlayerPrefs.SetString("SelectedShip", "blue");
                refunded++;
            }
            if (PlayerPrefs.GetInt(FreeBoxCodeKey, 0) == 1)
            {
                PlayerPrefs.SetInt(FreeBoxCodeKey, 0);
                PlayerPrefs.SetInt(LootBox.FreeBoxesKey, 0);
                refunded++;
            }
            PlayerPrefs.Save();
            promoCodeInput.text     = "";
            promoFeedbackText.color = Color.cyan;
            promoFeedbackText.text  = refunded > 0 ? Loc.F("Reset {0} code(s).", refunded) : Loc.T("Nothing to reset.");
            RefreshShopUI();
            return;
        }

        if (code == "resetl")
        {
            PlayerPrefs.SetInt("CurrentLevel", 1);
            PlayerPrefs.Save();
            MapProgress.Lock();
            promoCodeInput.text     = "";
            promoFeedbackText.color = Color.cyan;
            promoFeedbackText.text  = Loc.T("Level reset to 1.");
            RefreshLevelText();
            return;
        }

        if (code == FreeBoxCode)
        {
            if (PlayerPrefs.GetInt(FreeBoxCodeKey, 0) == 1)
            {
                promoFeedbackText.color = new Color(1f, 0.6f, 0f);
                promoFeedbackText.text  = Loc.T("Already used.");
                return;
            }
            PlayerPrefs.SetInt(FreeBoxCodeKey, 1);
            LootBox.AddFreeBoxes(FreeBoxCodeAmount); // also saves
            SoundManager.Play("coins");
            promoCodeInput.text     = "";
            promoFeedbackText.color = Color.green;
            promoFeedbackText.text  = Loc.F("+{0} FREE LOOT BOXES!", FreeBoxCodeAmount);
            RefreshShopUI();
            return;
        }

        bool isValid = System.Array.IndexOf(s_validPromoCodes, code) >= 0;
        if (!isValid)
        {
            promoFeedbackText.color = Color.red;
            promoFeedbackText.text  = Loc.T("Invalid code.");
            return;
        }

        string prefsKey = PromoPrefsKey(code);
        int    reward   = RewardFor(code);
        if (PlayerPrefs.GetInt(prefsKey, 0) == 1)
        {
            promoFeedbackText.color = new Color(1f, 0.6f, 0f);
            promoFeedbackText.text  = Loc.T("Already used.");
            return;
        }

        CoinManager.Instance?.AddCoins(reward);
        PlayerPrefs.SetInt(prefsKey, 1);
        PlayerPrefs.Save();
        if (code == "pizza1")
        {
            PlayerPrefs.SetInt("YellowRedShipOwned", 1);
            PlayerPrefs.Save();
            promoCodeInput.text     = "";
            promoFeedbackText.color = Color.green;
            promoFeedbackText.text  = Loc.F("+{0} COINS + SHIP!", PromoCodeReward);
            RefreshShopUI();
            return;
        }
        if (code == "godship")
        {
            PlayerPrefs.SetInt("WhiteShipOwned", 1);
            PlayerPrefs.Save();
            promoCodeInput.text     = "";
            promoFeedbackText.color = Color.green;
            promoFeedbackText.text  = Loc.F("+{0} COINS + SHIP!", PromoCodeReward);
            RefreshShopUI();
            return;
        }
        promoCodeInput.text     = "";
        promoFeedbackText.color = Color.green;
        promoFeedbackText.text  = Loc.F("+{0} COINS!", reward);
        RefreshShopUI();
    }

    public void OnMapClicked()
    {
        EnsureMapPager();
        // Open on the newest unlocked page
        mapPage = MapProgress.UnlockedPages - 1;
        ShowMapPage();
        if (mapPanel != null) mapPanel.SetActive(true);
    }

    public void OnCloseMapClicked()
    {
        if (mapPanel != null) mapPanel.SetActive(false);
    }

    public void OnIsland1Clicked()
    {
        levelToPlay = 1;
        SceneManager.LoadScene("GameScene");
    }

    public void OnIsland2Clicked()
    {
        levelToPlay = 2;
        SceneManager.LoadScene("GameScene");
    }

    public void OnIsland3Clicked()
    {
        levelToPlay = 3;
        SceneManager.LoadScene("GameScene");
    }

    public void OnIsland4Clicked()
    {
        levelToPlay = 4;
        SceneManager.LoadScene("GameScene");
    }

    public void OnIsland5Clicked()
    {
        levelToPlay = 5;
        SceneManager.LoadScene("GameScene");
    }

    public void OnIsland6Clicked()
    {
        levelToPlay = 6;
        SceneManager.LoadScene("GameScene");
    }

    public void OnIsland7Clicked()
    {
        levelToPlay = 7;
        SceneManager.LoadScene("GameScene");
    }

    void RefreshMapImage()
    {
        if (mapImage == null) return;
        int lvl = PlayerPrefs.GetInt("CurrentLevel", 1);
        string spriteName = mapPage >= 1 ? "Level_8"
                          : lvl >= 7 ? "Level_7"
                          : lvl >= 6 ? "Level_6"
                          : lvl >= 5 ? "Level_5"
                          : lvl >= 4 ? "Level_4"
                          : lvl >= 3 ? "Level_3"
                          : lvl >= 2 ? "Level_2"
                                     : "Level_1";
        var sprite = Resources.Load<Sprite>(spriteName);
        if (sprite != null) mapImage.sprite = sprite;
    }

    // ---- Map pages ---------------------------------------------------------------------------------------------
    // Page 0 = levels 1–7 (Level_1…Level_7.png), page 1 = levels 8+ (Level_8.png, unlocked by winning Level 7).
    // The arrows and page dots are built at runtime, so no Build All is needed. Page 1 has no playable island yet.

    int        mapPage;
    Button     mapPrevButton, mapNextButton;
    Image[]    mapPageDots;
    Button[]   mapPage1Islands;
    Button     island8Button;     // map page 2: Jungle Temple

    void ShowMapPage()
    {
        int pages = MapProgress.UnlockedPages;
        mapPage = Mathf.Clamp(mapPage, 0, pages - 1);
        RefreshMapImage();

        bool first = mapPage == 0;
        int lvl = PlayerPrefs.GetInt("CurrentLevel", 1);
        if (mapPage1Islands != null)
            for (int i = 0; i < mapPage1Islands.Length; i++)
            {
                if (mapPage1Islands[i] == null) continue;
                mapPage1Islands[i].gameObject.SetActive(first);
                mapPage1Islands[i].interactable = lvl >= i + 1;
            }

        bool multi = pages > 1;
        if (mapPrevButton != null) mapPrevButton.gameObject.SetActive(multi && mapPage > 0);
        if (mapNextButton != null) mapNextButton.gameObject.SetActive(multi && mapPage < pages - 1);
        if (mapPageDots != null)
            for (int i = 0; i < mapPageDots.Length; i++)
            {
                mapPageDots[i].gameObject.SetActive(multi);
                mapPageDots[i].color = i == mapPage ? new Color(1f, 0.82f, 0.35f, 1f) : new Color(1f, 1f, 1f, 0.45f);
            }
        if (island8Button != null)
        {
            island8Button.gameObject.SetActive(!first);
            island8Button.interactable = lvl >= 8;
        }
    }

    public void OnIsland8Clicked()
    {
        levelToPlay = 8;
        SceneManager.LoadScene("GameScene");
    }

    public void OnMapPrevClicked() { mapPage--; ShowMapPage(); }
    public void OnMapNextClicked() { mapPage++; ShowMapPage(); }

    void Update()
    {
        if (mapPanel == null || !mapPanel.activeSelf || MapProgress.UnlockedPages < 2) return;
        var kb = Keyboard.current;
        if (kb == null) return;
        if (kb.leftArrowKey.wasPressedThisFrame  && mapPage > 0) OnMapPrevClicked();
        if (kb.rightArrowKey.wasPressedThisFrame && mapPage < MapProgress.UnlockedPages - 1) OnMapNextClicked();
    }

    void EnsureMapPager()
    {
        if (mapPanel == null || mapPrevButton != null) return;
        var panel = mapPanel.transform;

        mapPage1Islands = new Button[7];
        for (int i = 0; i < 7; i++)
        {
            var t = panel.Find("Island" + (i + 1) + "Button");
            mapPage1Islands[i] = t != null ? t.GetComponent<Button>() : null;
        }

        var circle   = MakeMapSprite(MapCircleTexture());
        var triangle = MakeMapSprite(MapTriangleTexture());
        mapPrevButton = MakeMapArrow(panel, "MapPrevButton", circle, triangle, left: true);
        mapNextButton = MakeMapArrow(panel, "MapNextButton", circle, triangle, left: false);
        mapPrevButton.onClick.AddListener(OnMapPrevClicked);
        mapNextButton.onClick.AddListener(OnMapNextClicked);
        mapPrevButton.onClick.AddListener(() => SoundManager.Play("click"));
        mapNextButton.onClick.AddListener(() => SoundManager.Play("click"));

        // Page dots, bottom centre
        mapPageDots = new Image[MapProgress.PageCount];
        for (int i = 0; i < mapPageDots.Length; i++)
        {
            var go = new GameObject("MapPageDot" + i, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(panel, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(26f, 26f);
            rt.anchoredPosition = new Vector2((i - (mapPageDots.Length - 1) * 0.5f) * 48f, 40f);
            var img = go.GetComponent<Image>();
            img.sprite = circle;
            img.raycastTarget = false;
            mapPageDots[i] = img;
        }

        // Island 8 — Jungle Temple, bottom-left of Level_8.png (island body ≈ x 50–330, y 600–850 px of 1536×1024,
        // label excluded). Transparent hit area like the page-1 islands.
        var i8 = new GameObject("Island8Button", typeof(RectTransform), typeof(Image), typeof(Button));
        i8.transform.SetParent(panel, false);
        var i8rt = (RectTransform)i8.transform;
        i8rt.anchorMin = new Vector2(0.03f, 0.17f);
        i8rt.anchorMax = new Vector2(0.22f, 0.41f);
        i8rt.offsetMin = i8rt.offsetMax = Vector2.zero;
        i8.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0f);
        island8Button = i8.GetComponent<Button>();
        island8Button.onClick.AddListener(OnIsland8Clicked);
        island8Button.onClick.AddListener(() => SoundManager.Play("click"));

        // Keep the close button on top of everything we added
        var close = panel.Find("CloseButton");
        if (close != null) close.SetAsLastSibling();
    }

    static Button MakeMapArrow(Transform parent, string name, Sprite circle, Sprite triangle, bool left)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(left ? 0f : 1f, 0.5f);
        rt.sizeDelta = new Vector2(150f, 150f);
        rt.anchoredPosition = new Vector2(left ? 100f : -100f, 0f);
        var bg = go.GetComponent<Image>();
        bg.sprite = circle;
        bg.color = new Color(0.08f, 0.05f, 0.02f, 0.75f);
        var btn = go.GetComponent<Button>();
        var colors = btn.colors;
        colors.highlightedColor = new Color(1f, 0.9f, 0.7f, 1f);
        colors.pressedColor     = new Color(1f, 0.7f, 0.3f, 1f);
        btn.colors = colors;

        var arrow = new GameObject("Arrow", typeof(RectTransform), typeof(Image));
        arrow.transform.SetParent(go.transform, false);
        var art = (RectTransform)arrow.transform;
        art.sizeDelta = new Vector2(70f, 70f);
        art.anchoredPosition = new Vector2(left ? -6f : 6f, 0f); // optical centring of the triangle
        art.localScale = new Vector3(left ? -1f : 1f, 1f, 1f);
        var aimg = arrow.GetComponent<Image>();
        aimg.sprite = triangle;
        aimg.color = new Color(1f, 0.82f, 0.35f, 1f);
        aimg.raycastTarget = false;
        return btn;
    }

    static Sprite MakeMapSprite(Texture2D tex) =>
        Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));

    static Texture2D MapCircleTexture()
    {
        const int n = 128;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        float r = n * 0.5f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Mathf.Sqrt((x + 0.5f - r) * (x + 0.5f - r) + (y + 0.5f - r) * (y + 0.5f - r));
                byte a = (byte)(Mathf.Clamp01(r - 1f - d + 0.5f) * 255f);
                px[y * n + x] = new Color32(255, 255, 255, a);
            }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }

    // Right-pointing triangle with anti-aliased edges
    static Texture2D MapTriangleTexture()
    {
        const int n = 128;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        float x0 = n * 0.18f, x1 = n * 0.86f, h = n * 0.40f, cy = n * 0.5f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float fx = x + 0.5f, fy = y + 0.5f;
                float half = h * (x1 - fx) / (x1 - x0);           // half-height of the triangle at this x
                float inside = Mathf.Min(fx - x0, half - Mathf.Abs(fy - cy));
                byte a = (byte)(Mathf.Clamp01(inside + 0.5f) * 255f);
                px[y * n + x] = new Color32(255, 255, 255, a);
            }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }
}
