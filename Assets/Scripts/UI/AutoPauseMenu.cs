using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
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
        _main.GetComponent<Image>().color = new Color(0.04f, 0.06f, 0.045f, 0.95f);

        _resume = AddButton("Resume", 175, Toggle);
        AddButton("Settings", 95, OpenSettings);
        AddButton("Restart campaign", 15, () => Load(SceneManager.GetActiveScene().name));
        AddButton("Main menu", -65, () => Load("MainMenu"));
        AddButton("Quit", -145, Application.Quit);
        _settings = MainMenuSettingsPanel.Create(_root.transform, StoryManager.Instance?.globalFont).Group;
        _settings.GetComponent<MainMenuSettingsPanel>().BackButton.onClick.AddListener(CloseSettings);
        _root.SetActive(false);
    }

    void Update()
    {
        if (Keyboard.current?.escapeKey.wasPressedThisFrame != true) return;
        if (_paused && !_main.activeSelf) CloseSettings();
        else if (_paused || (!ModalPause.WasBlockedThisFrame && GameManager.Instance?.IsWorldAvailable == true)) Toggle();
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

    Button AddButton(string caption, float y, UnityEngine.Events.UnityAction action)
    {
        var go = new GameObject(caption, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(_main.transform, false);
        var rect = (RectTransform)go.transform;
        rect.sizeDelta = new Vector2(390f, 60f);
        rect.anchoredPosition = new Vector2(0f, y);
        go.GetComponent<Image>().color = new Color(0.16f, 0.26f, 0.15f);
        var button = go.GetComponent<Button>();
        button.onClick.AddListener(action);

        var label = new GameObject("Label", typeof(RectTransform));
        label.transform.SetParent(go.transform, false);
        var text = label.AddComponent<TextMeshProUGUI>();
        StoryManager.ApplyFont(text);
        text.text = caption;
        text.fontSize = 25f;
        text.alignment = TextAlignmentOptions.Center;
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.offsetMin = text.rectTransform.offsetMax = Vector2.zero;
        text.raycastTarget = false;
        return button;
    }
}
