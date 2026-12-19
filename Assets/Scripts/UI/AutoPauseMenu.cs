using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class AutoPauseMenu : MonoBehaviour
{
    private GameObject _root;
    private GameObject _main;
    private CanvasGroup _settings;
    private Button _resume;
    private bool _paused;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void EnsurePauseMenu()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (GameManager.Instance != null && FindFirstObjectByType<AutoPauseMenu>() == null)
            new GameObject("Pause menu").AddComponent<AutoPauseMenu>();
    }

    void Start()
    {
        _root = new GameObject("Pause canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        _root.transform.SetParent(transform, false);
        var canvas = _root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1100;
        var scaler = _root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        _main = new GameObject("Pause panel", typeof(RectTransform), typeof(Image));
        _main.transform.SetParent(_root.transform, false);
        var rect = (RectTransform)_main.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        var shade = TrattoriaUI.Ink;
        shade.a = .62f;
        _main.GetComponent<Image>().color = shade;

        var panel = Block(_main.transform, "Pause ledger", new Vector2(498f, 490f), 0f, TrattoriaUI.Panel);
        var title = Label(panel, "Title", "PAUSED", 42f);
        title.rectTransform.sizeDelta = new Vector2(404f, 56f);
        title.rectTransform.anchoredPosition = new Vector2(0f, 188f);
        Block(panel, "Header rule", new Vector2(404f, 2f), 145f, TrattoriaUI.Rule);
        _resume = AddButton(panel, "Resume", 105f, Toggle, MenuButtonFx.Variant.Primary);
        AddButton(panel, "Settings", 43f, OpenSettings);
        Block(panel, "Session rule", new Vector2(404f, 2f), 2f, TrattoriaUI.Rule);
        AddButton(panel, "Restart campaign", -39f, () => Load(SceneManager.GetActiveScene().name));
        AddButton(panel, "Main menu", -101f, () => Load("MainMenu"));
        AddButton(panel, "Quit", -163f, Application.Quit);
        _settings = MainMenuSettingsPanel.Create(_root.transform, StoryManager.Instance?.globalFont).Group;
        _settings.GetComponent<MainMenuSettingsPanel>().BackButton.onClick.AddListener(CloseSettings);
        _root.SetActive(false);
    }

    void Update()
    {
        if (!_paused)
        {
            if (PlayerController.ActionPressed("Pause") && !ModalPause.WasBlockedThisFrame
                && GameManager.Instance?.IsWorldAvailable == true)
                Toggle();
            return;
        }
        if (!PlayerController.CancelPressed()) return;
        if (!_main.activeSelf) CloseSettings();
        else Toggle();
    }

    void OnDestroy() => ModalPause.Release(this);

    public void Toggle()
    {
        if (_root == null || (!_paused && (ModalPause.IsPaused || GameManager.Instance?.IsWorldAvailable != true))) return;
        _paused = !_paused;
        _root.SetActive(_paused);
        if (_paused)
        {
            ModalPause.Acquire(this);
            CloseSettings();
        }
        else ModalPause.Release(this);
    }

    void OpenSettings()
    {
        _main.SetActive(false);
        _settings.alpha = 1f;
        _settings.interactable = _settings.blocksRaycasts = true;
        EventSystem.current?.SetSelectedGameObject(_settings.GetComponent<MainMenuSettingsPanel>().MusicSlider.gameObject);
    }

    void CloseSettings()
    {
        _main.SetActive(true);
        _settings.alpha = 0f;
        _settings.interactable = _settings.blocksRaycasts = false;
        EventSystem.current?.SetSelectedGameObject(_resume.gameObject);
    }

    void Load(string scene)
    {
        ModalPause.Release(this);
        SceneManager.LoadScene(scene);
    }

    private static RectTransform Block(Transform parent, string name, Vector2 size, float y, Color color)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        var rect = image.rectTransform;
        rect.SetParent(parent, false);
        rect.sizeDelta = size;
        rect.anchoredPosition = new Vector2(0f, y);
        return rect;
    }

    private static TMP_Text Label(Transform parent, string name, string caption, float size)
    {
        var text = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        text.transform.SetParent(parent, false);
        StoryManager.ApplyFont(text);
        if (TrattoriaUI.Font != null) text.font = TrattoriaUI.Font;
        text.text = caption;
        text.fontSize = size;
        text.color = TrattoriaUI.Cream;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.raycastTarget = false;
        return text;
    }

    private static Button AddButton(Transform parent, string caption, float y,
        UnityEngine.Events.UnityAction action, MenuButtonFx.Variant style = MenuButtonFx.Variant.Standard)
    {
        var rect = Block(parent, caption, new Vector2(404f, 52f), y, TrattoriaUI.Panel);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = rect.GetComponent<Image>();
        button.onClick.AddListener(action);
        Label(rect, "Label", caption, 26f);
        MenuButtonFx.Apply(button, style);
        return button;
    }
}
