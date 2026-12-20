using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using TMPro;
using System.Collections;

/// <summary>
/// Простой экран концовки. Показывает текст поверх чёрного ScreenFader.
/// Вызывай ShowVictory() или ShowDefeat() из StoryManager / кнопки.
/// </summary>
public class EndingScreen : MonoBehaviour
{
    public static EndingScreen Instance { get; private set; }

    private const string PaidMessage =
        "Señor P. took the restaurant. Felicia and Beatrice were alive when Angelo got home.";
    private const string UnpaidMessage =
        "Angelo returned home and found Felicia and Beatrice dead.";

    [Header("Внешний вид")]
    public float titleFontSize   = 72f;
    public float messageFontSize = 28f;
    public TMP_FontAsset customFont;                              // опциональный переопределитель шрифта

    [Header("Кнопки")]
    public string restartSceneName = ""; // пусто = текущая сцена
    public string mainMenuSceneName = "MainMenu";

    [Header("Тайминг")]
    public float fadeInDelay    = 0.5f;   // задержка перед появлением текста
    public float fadeInDuration = 1.2f;

    private Canvas      _canvas;
    private CanvasGroup _group;
    private TMP_Text    _titleLabel;
    private TMP_Text    _messageLabel, _accountsLabel, _serviceLabel;
    private bool        _built;
    private Button _playAgain;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;


        Build();
        _canvas.gameObject.SetActive(false);
    }

    void Start()
    {
        RefreshFonts();
    }


    public void ShowOutcome(bool paid, string accounts, string service = "")
    {
        if (_showing) return;
        _showing = true;
        _titleLabel.text = paid ? "DEBT PAID" : "DEBT UNPAID";
        var narrative = CampaignConfig.Active.Narrative;
        string ending = paid ? narrative?.paidEnding : narrative?.unpaidEnding;
        if (string.IsNullOrWhiteSpace(ending)) ending = paid ? PaidMessage : UnpaidMessage;
        _messageLabel.enableAutoSizing = true;
        _messageLabel.fontSizeMin = 19;
        _messageLabel.fontSizeMax = messageFontSize;
        AudioManager.Instance?.Play(paid ? "till" : "freezer");
        _messageLabel.text = ending;
        _accountsLabel.text = accounts;
        _serviceLabel.text = service;
        _titleLabel.color = paid ? TrattoriaUI.Gold : TrattoriaUI.Tomato;
        ModalPause.Acquire(this);
        StartCoroutine(ShowRoutine());
    }

    private bool _showing;

    void OnDestroy()
    {
        ModalPause.Release(this);
        if (Instance == this) Instance = null;
    }


    IEnumerator ShowRoutine()
    {
        // Убеждаемся что ScreenFader чёрный
        ScreenFader.Instance?.SetTransparent();

        RefreshFonts();


        yield return new WaitForSecondsRealtime(fadeInDelay);

        _canvas.gameObject.SetActive(true);
        _group.alpha = 0f;

        // Плавное появление
        float elapsed = 0f;
        while (elapsed < fadeInDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / fadeInDuration);
            _group.alpha = t * t * (3f - 2f * t); // SmoothStep
            yield return null;
        }
        _group.alpha = 1f;
        if (_playAgain != null) EventSystem.current?.SetSelectedGameObject(_playAgain.gameObject);
    }


    public void OnRestart()
    {
        ModalPause.Release(this);
        string scene = string.IsNullOrEmpty(restartSceneName)
            ? SceneManager.GetActiveScene().name
            : restartSceneName;
        SceneManager.LoadScene(scene);
    }

    public void OnMainMenu()
    {
        ModalPause.Release(this);
        SceneManager.LoadScene(mainMenuSceneName);
    }

    public void OnQuit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }


    void Build()
    {
        if (_built) return;
        _built = true;

        // Canvas
        var canvasGO = new GameObject("[EndingScreen]");
        canvasGO.transform.SetParent(transform, false);

        _canvas = canvasGO.AddComponent<Canvas>();
        _canvas.renderMode   = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 9998; // чуть ниже ScreenFader (9999), но выше всего остального

        var scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode         = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode    = CanvasScaler.ScreenMatchMode.Expand;
        canvasGO.AddComponent<GraphicRaycaster>();

        _group               = canvasGO.AddComponent<CanvasGroup>();
        _group.alpha         = 0f;
        _group.blocksRaycasts = true;

        var bgGO = new GameObject("BlackBackground", typeof(RectTransform));
        bgGO.transform.SetParent(canvasGO.transform, false);
        var bgRt = bgGO.GetComponent<RectTransform>();
        bgRt.anchorMin = Vector2.zero;
        bgRt.anchorMax = Vector2.one;
        bgRt.offsetMin = Vector2.zero;
        bgRt.offsetMax = Vector2.zero;
        var bgImg = bgGO.AddComponent<Image>();
        bgImg.color = TrattoriaUI.Ink;

        // Центральная колонка
        var column = MakeRect(canvasGO.transform, "Column");
        column.anchorMin        = new Vector2(0.2f, 0.2f);
        column.anchorMax        = new Vector2(0.8f, 0.8f);
        column.offsetMin        = Vector2.zero;
        column.offsetMax        = Vector2.zero;

        var vlg = column.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.childAlignment       = TextAnchor.MiddleCenter;
        vlg.spacing              = 26f;
        vlg.childControlHeight   = false;
        vlg.childControlWidth    = false;
        vlg.childForceExpandHeight = false;
        vlg.childForceExpandWidth  = false;

        // Заголовок
        _titleLabel = MakeText(column, "Title", titleFontSize, FontStyles.Bold, TrattoriaUI.Gold);
        _titleLabel.rectTransform.sizeDelta = new Vector2(1240f, 96f);

        // Сообщение
        _messageLabel = MakeText(column, "Message", messageFontSize, FontStyles.Normal, TrattoriaUI.Cream);
        _messageLabel.rectTransform.sizeDelta = new Vector2(1080f, 144f);
        _messageLabel.lineSpacing = 9f;

        var report = MakeRect(column, "Campaign Report");
        report.sizeDelta = new Vector2(1024f, 246f);
        report.gameObject.AddComponent<Image>().color = TrattoriaUI.Panel;
        _accountsLabel = MakeReportColumn(report, "Accounts", "FINAL ACCOUNTS", 0f);
        _serviceLabel = MakeReportColumn(report, "Service", "RESTAURANT & HOUSEHOLD", 0.5f);

        // Строка кнопок
        var btnRow = MakeRect(column, "BtnRow");
        btnRow.sizeDelta = new Vector2(888f, 74f);
        var hlg = btnRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        hlg.childAlignment       = TextAnchor.MiddleCenter;
        hlg.spacing              = 24f;
        hlg.childControlHeight   = false;
        hlg.childControlWidth    = false;
        hlg.childForceExpandHeight = false;
        hlg.childForceExpandWidth  = false;

        _playAgain = MakeButton(btnRow, "PLAY AGAIN", OnRestart, true);
        MakeButton(btnRow, "MAIN MENU", OnMainMenu);
        MakeButton(btnRow, "QUIT", OnQuit);

        var credits = MakeText(column, "Team Credits", 21f, FontStyles.Normal, TrattoriaUI.Muted);
        credits.rectTransform.sizeDelta = new Vector2(1080f, 140f);
        credits.lineSpacing = 5f;
        credits.text = "<b>RBS LITE</b>\n" +
            "1ABAMA1 · Systems, Design & Build Engineering\n" +
            "Uz0r0 · Environment, Characters & Technical Art\n" +
            "BobbikMan · Writing, Horror, Inspection & Sound";
    }

    private static TMP_Text MakeReportColumn(RectTransform report, string name, string heading, float left)
    {
        var column = MakeRect(report, name + " Column");
        column.anchorMin = new Vector2(left, 0f);
        column.anchorMax = new Vector2(left + 0.5f, 1f);
        column.offsetMin = new Vector2(42f, 23f);
        column.offsetMax = new Vector2(-28f, -23f);

        var label = MakeText(column, name + " Heading", 21f, FontStyles.Normal, TrattoriaUI.Gold);
        label.text = heading;
        label.alignment = TextAlignmentOptions.TopLeft;
        label.rectTransform.anchorMin = new Vector2(0f, 1f);
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = new Vector2(0f, -32f);
        label.rectTransform.offsetMax = Vector2.zero;

        var values = MakeText(column, name, 26f, FontStyles.Normal, TrattoriaUI.Cream);
        values.alignment = TextAlignmentOptions.TopLeft;
        values.lineSpacing = 8f;
        values.rectTransform.anchorMin = Vector2.zero;
        values.rectTransform.anchorMax = Vector2.one;
        values.rectTransform.offsetMin = Vector2.zero;
        values.rectTransform.offsetMax = new Vector2(0f, -44f);
        return values;
    }

    private void RefreshFonts()
    {
        TMP_FontAsset font = customFont;
        if (font == null && StoryManager.Instance != null)
            font = StoryManager.Instance.globalFont;

        if (font != null)
        {
            foreach (var t in GetComponentsInChildren<TMP_Text>(true))
            {
                t.font = font;
            }
        }
    }


    static RectTransform MakeRect(Transform parent, string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go.GetComponent<RectTransform>();
    }

    static TMP_Text MakeText(Transform parent, string name, float size, FontStyles style, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.font = TrattoriaUI.Font;
        tmp.fontSize             = size;
        tmp.fontStyle            = style;
        tmp.color                = color;
        tmp.alignment            = TextAlignmentOptions.Center;
        tmp.textWrappingMode     = TextWrappingModes.Normal;
        tmp.raycastTarget        = false;
        tmp.characterSpacing     = style == FontStyles.Bold ? 8f : 2f;
        return tmp;
    }

    Button MakeButton(Transform parent, string label, UnityEngine.Events.UnityAction onClick, bool primary = false)
    {
        var go = new GameObject("Btn_" + label, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(264f, 70f);

        var img = go.AddComponent<Image>();
        img.color = Color.white;

        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.onClick.AddListener(onClick);

        btn.colors = TrattoriaUI.ButtonColors(primary);

        var textGo = new GameObject("Label", typeof(RectTransform));
        textGo.transform.SetParent(go.transform, false);
        var txtRt = textGo.GetComponent<RectTransform>();
        txtRt.anchorMin = Vector2.zero;
        txtRt.anchorMax = Vector2.one;
        txtRt.offsetMin = txtRt.offsetMax = Vector2.zero;

        var tmp = textGo.AddComponent<TextMeshProUGUI>();
        tmp.font = TrattoriaUI.Font;
        tmp.text            = label;
        tmp.fontSize        = 25f;
        tmp.fontStyle       = FontStyles.Bold;
        tmp.alignment       = TextAlignmentOptions.Center;
        tmp.color           = primary ? TrattoriaUI.Ink : TrattoriaUI.Cream;
        tmp.characterSpacing = 3f;
        return btn;
    }
}
