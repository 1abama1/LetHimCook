using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

public class MainMenuUI : MonoBehaviour
{
    [Header("Panels")] public CanvasGroup mainPanel;
    public CanvasGroup creditsPanel;
    public CanvasGroup settingsPanel;

    [Header("Main Buttons")] public Button playButton;
    public Button creditsButton;
    public Button settingsButton;
    public Button quitButton;

    [Header("Credits")] public Button creditsBackButton;
    [Header("Settings")] public Slider musicSlider;
    public Button settingsBackButton;

    [Header("Scene")] public string gameScene = "Game";
    [Header("Animations")] public float fadeDuration = 0.4f;

    private enum MenuPage { Home, Campaign, Confirm }
    private MenuPage _page;
    private CampaignSave _save;
    private bool _recovered;
    private bool _hasSlot;
    private bool _loading;
    private VideoPlayer[] _videos;

    private void Awake()
    {
        ModalPause.Reset();
        _videos = FindObjectsByType<VideoPlayer>(FindObjectsSortMode.None);
        foreach (var video in _videos) video.errorReceived += HandleVideoFailure;

        EnsureSettingsPanel();

        ShowPanel(mainPanel);
        HidePanel(creditsPanel);
        HidePanel(settingsPanel);

        if (playButton != null)
        {
            playButton.onClick.AddListener(OnPlay);
            _save = CampaignSave.Read(out _recovered);
            _hasSlot = CampaignSave.Exists;
            SetCaption(playButton, _hasSlot ? "PLAY" : "NEW GAME");
        }
        if (creditsButton != null) creditsButton.onClick.AddListener(() => SwitchTo(creditsPanel));
        if (settingsButton != null) settingsButton.onClick.AddListener(OnSettingsOrNewGame);
        if (quitButton != null) quitButton.onClick.AddListener(OnQuit);
        if (creditsBackButton != null) creditsBackButton.onClick.AddListener(() => SwitchTo(mainPanel));
        if (settingsBackButton != null) settingsBackButton.onClick.AddListener(CloseSettings);

        if (musicSlider != null && settingsPanel.GetComponent<MainMenuSettingsPanel>() == null)
        {
            musicSlider.minValue = 0f;
            musicSlider.maxValue = 1f;
            musicSlider.value = PlayerPrefs.GetFloat("MusicVolume", 0.4f);
            musicSlider.onValueChanged.AddListener(value =>
            {
                PlayerPrefs.SetFloat("MusicVolume", value);
                AudioManager.Instance?.SetMusicVolume(value);
            });
        }

        SetupButtonVisuals();

        if (EventSystem.current != null && playButton != null)
            EventSystem.current.SetSelectedGameObject(playButton.gameObject);
    }

    void Start()
    {
        if (EventSystem.current != null && playButton != null)
            EventSystem.current.SetSelectedGameObject(playButton.gameObject);
    }

    void OnDestroy()
    {
        if (_videos == null) return;
        foreach (var video in _videos)
            if (video != null) video.errorReceived -= HandleVideoFailure;
    }

    static void HandleVideoFailure(VideoPlayer video, string message)
    {
        foreach (var image in FindObjectsByType<RawImage>(FindObjectsSortMode.None))
        {
            if (image.texture != video.targetTexture || image.texture == null) continue;
            image.texture = null;
            image.color = TrattoriaUI.Ink;
        }
        video.Stop();
    }

    void Update()
    {
        if (_loading || Keyboard.current?.escapeKey.wasPressedThisFrame != true) return;
        if (_page != MenuPage.Home) BackToPreviousPage();
        else if (settingsPanel != null && settingsPanel.interactable) CloseSettings();
        else if (creditsPanel != null && creditsPanel.interactable) SwitchTo(mainPanel);
    }

    private void EnsureSettingsPanel()
    {
        if (settingsPanel != null)
            return;

        Transform parent = mainPanel != null ? mainPanel.transform.parent : transform;
        TMP_FontAsset sourceFont = null;

        if (settingsButton != null)
        {
            TMP_Text sourceLabel = settingsButton.GetComponentInChildren<TMP_Text>(true);
            if (sourceLabel != null)
                sourceFont = sourceLabel.font;
        }

        if (sourceFont == null && playButton != null)
        {
            TMP_Text sourceLabel = playButton.GetComponentInChildren<TMP_Text>(true);
            if (sourceLabel != null)
                sourceFont = sourceLabel.font;
        }

        MainMenuSettingsPanel generated = MainMenuSettingsPanel.Create(parent, sourceFont);
        settingsPanel = generated.Group;
        musicSlider = generated.MusicSlider;
        settingsBackButton = generated.BackButton;
    }

    private void SetupButtonVisuals()
    {
        MenuButtonFx.Apply(playButton, MenuButtonFx.Variant.Primary);
        MenuButtonFx.Apply(creditsButton, MenuButtonFx.Variant.Standard);
        MenuButtonFx.Apply(settingsButton, MenuButtonFx.Variant.Standard);
        MenuButtonFx.Apply(quitButton, MenuButtonFx.Variant.Standard);
        MenuButtonFx.Apply(creditsBackButton, MenuButtonFx.Variant.Standard);

        PlaceCommand(playButton, -5f);
        PlaceCommand(settingsButton, -99f);
        PlaceCommand(quitButton, -193f);

        var title = transform.Find("Title")?.GetComponent<TMP_Text>();
        if (title != null)
        {
            if (TrattoriaUI.Font != null) title.font = TrattoriaUI.Font;
            title.color = TrattoriaUI.Cream;
            title.rectTransform.SetParent(mainPanel.transform, false);
            title.rectTransform.anchorMin = title.rectTransform.anchorMax = new Vector2(0f, .5f);
            title.rectTransform.pivot = new Vector2(0f, 0f);
            title.rectTransform.anchoredPosition = new Vector2(144f, 100f);
            title.rectTransform.sizeDelta = new Vector2(640f, 280f);
            title.alignment = TextAlignmentOptions.BottomLeft;
            title.raycastTarget = false;
            title.fontSize = 86f;
            title.lineSpacing = -12f;
            title.text = "LET HIM\n<size=138>COOK<color=#F6B859>!</color></size>";
        }
    }

    private static void PlaceCommand(Button button, float y)
    {
        if (button == null) return;
        var rect = (RectTransform)button.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, .5f);
        rect.localScale = Vector3.one;
        rect.anchoredPosition = new Vector2(148f, y);
        rect.sizeDelta = new Vector2(416f, 76f);
        var label = button.GetComponentInChildren<TMP_Text>(true);
        if (label != null) label.fontSizeMax = 38f;
    }

    private void OpenSettings()
    {
        SwitchTo(settingsPanel);

        if (EventSystem.current != null && musicSlider != null)
            EventSystem.current.SetSelectedGameObject(musicSlider.gameObject);
    }

    private void CloseSettings()
    {
        SwitchTo(mainPanel);

        if (EventSystem.current != null && settingsButton != null)
            EventSystem.current.SetSelectedGameObject(settingsButton.gameObject);
    }

    private static void SetCaption(Button button, string text)
    {
        var label = button.GetComponentInChildren<TMP_Text>(true);
        if (label == null) return;
        label.enableAutoSizing = true;
        label.fontSizeMin = 14f;
        label.text = text;
    }

    private void ShowPage(MenuPage page)
    {
        _page = page;
        bool home = page == MenuPage.Home;
        bool confirm = page == MenuPage.Confirm;
        string resume = _save == null ? "SAVE UNAVAILABLE"
            : (_recovered ? "BACKUP" : "CONTINUE") + $" / DAY {_save.day}";
        SetCaption(playButton, home ? "PLAY" : confirm ? "ERASE SAVE" : resume);
        SetCaption(settingsButton, home ? "SETTINGS" : confirm ? "CANCEL" : "NEW GAME");
        SetCaption(quitButton, home ? "EXIT" : "BACK");
        playButton.interactable = home || confirm || _save != null;
        MenuButtonFx.Apply(playButton, confirm ? MenuButtonFx.Variant.Danger : MenuButtonFx.Variant.Primary);
        PlaceCommand(playButton, -5f);
        if (creditsButton != null) creditsButton.gameObject.SetActive(home);
        EventSystem.current?.SetSelectedGameObject((confirm || !playButton.interactable ? settingsButton : playButton).gameObject);
    }

    private void BackToPreviousPage() =>
        ShowPage(_page == MenuPage.Confirm ? MenuPage.Campaign : MenuPage.Home);

    private void OnSettingsOrNewGame()
    {
        if (_page == MenuPage.Home) OpenSettings();
        else ShowPage(_page == MenuPage.Confirm ? MenuPage.Campaign : MenuPage.Confirm);
    }

    private void OnPlay()
    {
        if (_loading) return;
        if (_hasSlot && _page == MenuPage.Home)
        {
            ShowPage(MenuPage.Campaign);
            return;
        }
        if (_page == MenuPage.Confirm && !CampaignSave.Clear())
        {
            SetCaption(playButton, "ERASE FAILED");
            return;
        }
        _loading = true;
        CampaignSave.Pending = _page == MenuPage.Campaign ? _save : null;
        CampaignConfig.Select(CampaignSave.Pending?.standard ?? (PlayerPrefs.GetInt("StandardCampaign", 0) == 1));
        StartCoroutine(FadeAndLoad());
    }

    private void OnQuit()
    {
        if (_page != MenuPage.Home)
        {
            BackToPreviousPage();
            return;
        }
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void SwitchTo(CanvasGroup target)
    {
        if (target == null || _loading)
            return;

        StopAllCoroutines();
        StartCoroutine(CrossFade(target));
    }

    private IEnumerator CrossFade(CanvasGroup target)
    {
        CanvasGroup[] panels = { mainPanel, creditsPanel, settingsPanel };

        foreach (CanvasGroup panel in panels)
        {
            if (panel != null && panel.alpha > 0.1f && panel != target)
                yield return StartCoroutine(Fade(panel, 0f));
        }

        yield return StartCoroutine(Fade(target, 1f));
        Selectable focus = target == mainPanel ? playButton
            : target == creditsPanel ? creditsBackButton
            : musicSlider;
        if (focus != null) EventSystem.current?.SetSelectedGameObject(focus.gameObject);
    }

    private IEnumerator Fade(CanvasGroup group, float to)
    {
        if (group == null)
            yield break;

        float from = group.alpha;
        float elapsed = 0f;

        group.blocksRaycasts = to > 0.5f;
        group.interactable = to > 0.5f;

        while (elapsed < fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            group.alpha = Mathf.Lerp(from, to, elapsed / fadeDuration);
            yield return null;
        }

        group.alpha = to;
    }

    private IEnumerator FadeAndLoad()
    {
        if (mainPanel != null)
            yield return StartCoroutine(Fade(mainPanel, 0f));

        SceneManager.LoadScene(gameScene);
    }

    private static void ShowPanel(CanvasGroup group)
    {
        if (group == null)
            return;

        group.alpha = 1f;
        group.blocksRaycasts = true;
        group.interactable = true;
    }

    private static void HidePanel(CanvasGroup group)
    {
        if (group == null)
            return;

        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;
    }
}
