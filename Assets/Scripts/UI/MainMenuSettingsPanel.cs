using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class MainMenuSettingsPanel : MonoBehaviour
{
    private const string MusicVolumeKey = "MusicVolume";
    private const string MasterVolumeKey = "MasterVolume";
    private const string FullscreenKey = "Fullscreen";
    private const string VSyncKey = "VSync";

    private static Color OverlayColor => new(TrattoriaUI.Ink.r, TrattoriaUI.Ink.g, TrattoriaUI.Ink.b, .72f);
    private static Color CardColor => TrattoriaUI.Panel;
    private static Color SurfaceColor => TrattoriaUI.Raised;
    private static Color AccentColor => TrattoriaUI.Gold;
    private static Color MainTextColor => TrattoriaUI.Cream;
    private static Color MutedTextColor => TrattoriaUI.Muted;

    public CanvasGroup Group { get; private set; }
    public Slider MusicSlider { get; private set; }
    public Button BackButton { get; private set; }

    private TMP_FontAsset font;
    private Slider masterSlider;
    private TMP_Text musicValueText;
    private TMP_Text masterValueText;
    private TMP_Text resolutionValueText;
    private TMP_Text fullscreenValueText;
    private TMP_Text vSyncValueText;
    private Button fullscreenButton;
    private Button vSyncButton;

    private readonly List<Vector2Int> resolutions = new List<Vector2Int>(16);
    private int resolutionIndex;

    public static MainMenuSettingsPanel Create(Transform parent, TMP_FontAsset sourceFont)
    {
        GameObject root = new GameObject(
            "SettingsPanel",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(CanvasGroup),
            typeof(MainMenuSettingsPanel));

        RectTransform rootRect = root.GetComponent<RectTransform>();
        rootRect.SetParent(parent, false);
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;
        rootRect.SetAsLastSibling();

        MainMenuSettingsPanel panel = root.GetComponent<MainMenuSettingsPanel>();
        panel.font = TrattoriaUI.Font != null ? TrattoriaUI.Font : sourceFont != null ? sourceFont : TMP_Settings.defaultFontAsset;
        panel.Build();
        return panel;
    }

    private void Build()
    {
        Image overlay = GetComponent<Image>();
        overlay.color = OverlayColor;
        overlay.raycastTarget = true;

        Group = GetComponent<CanvasGroup>();
        Group.alpha = 0f;
        Group.interactable = false;
        Group.blocksRaycasts = false;

        RectTransform card = CreateRect("SettingsCard", transform, new Vector2(1320f, 740f), Vector2.zero);
        Image cardImage = card.gameObject.AddComponent<Image>();
        cardImage.color = CardColor;
        cardImage.raycastTarget = false;

        CreateText("Title", card, "SETTINGS", 44f, MainTextColor,
            TextAlignmentOptions.MidlineLeft, new Vector2(1200f, 56f), new Vector2(0f, 296f));
        var left = CreateRect("Audio and accessibility", card, Vector2.zero, new Vector2(-308f, 0f));
        var right = CreateRect("Display and campaign", card, Vector2.zero, new Vector2(308f, 0f));

        CreateDivider(left, 249f);
        CreateSectionLabel(left, "AUDIO", 218f);
        MusicSlider = CreateSliderRow(left, "MUSIC", 166f, out musicValueText);
        masterSlider = CreateSliderRow(left, "MASTER", 112f, out masterValueText);
        AddPreferenceSlider(left, "EFFECTS", 58f, "SfxVolume", 1f, value => AudioManager.Instance?.SetSfxVolume(value));
        AddPreferenceSlider(left, "AMBIENCE", 4f, "AmbienceVolume", 0.6f, value => AudioManager.Instance?.SetAmbienceVolume(value));

        CreateDivider(right, 249f);
        CreateSectionLabel(right, "DISPLAY", 218f);
        CreateResolutionRow(right, 166f);
        fullscreenButton = CreateToggleRow(right, "FULLSCREEN", 112f, out fullscreenValueText);
        vSyncButton = CreateToggleRow(right, "V-SYNC", 58f, out vSyncValueText);
        var qualityButton = CreateToggleRow(right, "GRAPHICS", 4f, out var qualityValue);
        int quality = Mathf.Clamp(PlayerPrefs.GetInt("GraphicsPreset", 2), 0, 2);
        void ApplyQuality()
        {
            QualitySettings.SetQualityLevel(quality == 0 ? 0 : QualitySettings.names.Length - 1, true);
            QualitySettings.shadows = quality == 0 ? ShadowQuality.Disable : ShadowQuality.All;
            QualitySettings.shadowDistance = quality == 2 ? 50f : 22f;
            qualityValue.text = quality == 0 ? "LOW" : quality == 1 ? "MEDIUM" : "HIGH";
        }
        ApplyQuality();
        qualityButton.onClick.AddListener(() =>
        {
            quality = (quality + 1) % 3;
            PlayerPrefs.SetInt("GraphicsPreset", quality);
            PlayerPrefs.Save();
            ApplyQuality();
            QualitySettings.vSyncCount = PlayerPrefs.GetInt(VSyncKey, 1);
        });

        CreateDivider(left, -40f);
        CreateSectionLabel(left, "ACCESSIBILITY", -74f);
        AddPreferenceSlider(left, "HORROR FX", -127f, "HorrorIntensity", 1f, null);
        AddPreferenceSlider(left, "CAMERA SHAKE", -181f, "CameraShake", 0.4f, null);

        if (GameManager.Instance == null)
        {
            CreateDivider(right, -40f);
            CreateSectionLabel(right, "CAMPAIGN", -74f);
            var campaignButton = CreateToggleRow(right, "PRESET", -127f, out var campaignValue);
            void RefreshCampaign() => campaignValue.text = PlayerPrefs.GetInt("StandardCampaign", 0) == 1 ? "STANDARD" : "SHOWCASE";
            RefreshCampaign();
            campaignButton.onClick.AddListener(() =>
            {
                PlayerPrefs.SetInt("StandardCampaign", 1 - PlayerPrefs.GetInt("StandardCampaign", 0));
                PlayerPrefs.Save();
                RefreshCampaign();
            });
            CreateText("Preset description", right, "Showcase has shorter shifts.", 19f, MutedTextColor,
                TextAlignmentOptions.MidlineLeft, new Vector2(570f, 40f), new Vector2(0f, -181f));
        }

        CreateDivider(left, -240f);
        CreateDivider(right, -240f);
        BackButton = CreateButton(card, "BackButton", "BACK", new Vector2(208f, 58f),
            new Vector2(-496f, -298f), TextAlignmentOptions.MidlineLeft);
        CreateText("Credits", card, "RBS Lite  /  1ABAMA1  /  Uz0r0  /  BobbikMan", 17f,
            MutedTextColor, TextAlignmentOptions.MidlineRight, new Vector2(650f, 40f), new Vector2(275f, -298f));

        SetupResolutions();
        LoadAndApplyValues();
        BindEvents();
    }

    private void AddPreferenceSlider(Transform parent, string label, float y, string key, float fallback,
        System.Action<float> apply)
    {
        var slider = CreateSliderRow(parent, label, y, out var valueText);
        float initial = PlayerPrefs.GetFloat(key, fallback);
        slider.SetValueWithoutNotify(initial);
        valueText.text = $"{Mathf.RoundToInt(initial * 100f)}%";
        slider.onValueChanged.AddListener(value =>
        {
            PlayerPrefs.SetFloat(key, value);
            PlayerPrefs.Save();
            valueText.text = $"{Mathf.RoundToInt(value * 100f)}%";
            apply?.Invoke(value);
        });
    }

    private void BindEvents()
    {
        MusicSlider.onValueChanged.AddListener(OnMusicChanged);
        masterSlider.onValueChanged.AddListener(OnMasterChanged);
        fullscreenButton.onClick.AddListener(ToggleFullscreen);
        vSyncButton.onClick.AddListener(ToggleVSync);
    }

    private void LoadAndApplyValues()
    {
        float music = PlayerPrefs.GetFloat(MusicVolumeKey, 0.4f);
        float master = PlayerPrefs.GetFloat(MasterVolumeKey, 1f);

        MusicSlider.SetValueWithoutNotify(music);
        masterSlider.SetValueWithoutNotify(master);

        AudioListener.volume = master;
        AudioManager.Instance?.SetMusicVolume(music);

        bool fullscreen = PlayerPrefs.HasKey(FullscreenKey)
            ? PlayerPrefs.GetInt(FullscreenKey, Screen.fullScreen ? 1 : 0) == 1
            : Screen.fullScreen;

        if (fullscreen != Screen.fullScreen)
            Screen.fullScreen = fullscreen;

        int vSync = PlayerPrefs.GetInt(VSyncKey, QualitySettings.vSyncCount > 0 ? 1 : 0);
        QualitySettings.vSyncCount = vSync == 1 ? 1 : 0;

        UpdateMusicLabel(music);
        UpdateMasterLabel(master);
        UpdateFullscreenLabel(fullscreen);
        UpdateVSyncLabel(vSync == 1);
        int width = PlayerPrefs.GetInt("ResolutionWidth", Screen.width);
        int height = PlayerPrefs.GetInt("ResolutionHeight", Screen.height);
        int savedIndex = resolutions.FindIndex(item => item.x == width && item.y == height);
        if (savedIndex >= 0)
        {
            resolutionIndex = savedIndex;
            if (width != Screen.width || height != Screen.height) Screen.SetResolution(width, height, Screen.fullScreenMode);
        }
        UpdateResolutionLabel();
    }

    private void OnMusicChanged(float value)
    {
        PlayerPrefs.SetFloat(MusicVolumeKey, value);
        PlayerPrefs.Save();
        AudioManager.Instance?.SetMusicVolume(value);
        UpdateMusicLabel(value);
    }

    private void OnMasterChanged(float value)
    {
        PlayerPrefs.SetFloat(MasterVolumeKey, value);
        PlayerPrefs.Save();
        AudioListener.volume = value;
        UpdateMasterLabel(value);
    }

    private void ToggleFullscreen()
    {
        bool next = !Screen.fullScreen;
        Screen.fullScreen = next;
        PlayerPrefs.SetInt(FullscreenKey, next ? 1 : 0);
        PlayerPrefs.Save();
        UpdateFullscreenLabel(next);
    }

    private void ToggleVSync()
    {
        bool enabled = QualitySettings.vSyncCount == 0;
        QualitySettings.vSyncCount = enabled ? 1 : 0;
        PlayerPrefs.SetInt(VSyncKey, enabled ? 1 : 0);
        PlayerPrefs.Save();
        UpdateVSyncLabel(enabled);
    }

    private void SetupResolutions()
    {
        resolutions.Clear();

        Resolution[] available = Screen.resolutions;
        for (int i = 0; i < available.Length; i++)
        {
            Vector2Int candidate = new Vector2Int(available[i].width, available[i].height);
            bool duplicate = false;

            for (int j = 0; j < resolutions.Count; j++)
            {
                if (resolutions[j] == candidate)
                {
                    duplicate = true;
                    break;
                }
            }

            if (!duplicate)
                resolutions.Add(candidate);
        }

        if (resolutions.Count == 0)
            resolutions.Add(new Vector2Int(Screen.width, Screen.height));

        resolutionIndex = 0;
        int bestDistance = int.MaxValue;

        for (int i = 0; i < resolutions.Count; i++)
        {
            int dx = resolutions[i].x - Screen.width;
            int dy = resolutions[i].y - Screen.height;
            int distance = Mathf.Abs(dx) + Mathf.Abs(dy);

            if (distance < bestDistance)
            {
                bestDistance = distance;
                resolutionIndex = i;
            }
        }
    }

    private void ChangeResolution(int direction)
    {
        if (resolutions.Count == 0)
            return;

        resolutionIndex += direction;

        if (resolutionIndex < 0)
            resolutionIndex = resolutions.Count - 1;
        else if (resolutionIndex >= resolutions.Count)
            resolutionIndex = 0;

        Vector2Int resolution = resolutions[resolutionIndex];
        Screen.SetResolution(resolution.x, resolution.y, Screen.fullScreenMode);

        PlayerPrefs.SetInt("ResolutionWidth", resolution.x);
        PlayerPrefs.SetInt("ResolutionHeight", resolution.y);
        PlayerPrefs.Save();

        UpdateResolutionLabel();
    }

    private void UpdateMusicLabel(float value)
    {
        if (musicValueText != null)
            musicValueText.text = Mathf.RoundToInt(value * 100f) + "%";
    }

    private void UpdateMasterLabel(float value)
    {
        if (masterValueText != null)
            masterValueText.text = Mathf.RoundToInt(value * 100f) + "%";
    }

    private void UpdateResolutionLabel()
    {
        if (resolutionValueText == null || resolutions.Count == 0)
            return;

        Vector2Int resolution = resolutions[resolutionIndex];
        resolutionValueText.text = resolution.x + " x " + resolution.y;
    }

    private void UpdateFullscreenLabel(bool enabled)
    {
        if (fullscreenValueText == null)
            return;

        fullscreenValueText.text = enabled ? "ON" : "OFF";
    }

    private void UpdateVSyncLabel(bool enabled)
    {
        if (vSyncValueText == null)
            return;

        vSyncValueText.text = enabled ? "ON" : "OFF";
    }

    private Slider CreateSliderRow(Transform parent, string labelText, float y, out TMP_Text valueText)
    {
        CreateText(
            labelText + "Label",
            parent,
            labelText,
            22f,
            MainTextColor,
            TextAlignmentOptions.MidlineLeft,
            new Vector2(205f, 38f),
            new Vector2(-182.5f, y));

        RectTransform sliderRect = CreateRect(labelText + "Slider", parent, new Vector2(285f, 34f), new Vector2(74f, y));
        Slider slider = sliderRect.gameObject.AddComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.wholeNumbers = false;

        RectTransform backgroundRect = CreateStretchRect("Background", sliderRect, new Vector2(0f, 12f), new Vector2(0f, -12f));
        var hitArea = sliderRect.gameObject.AddComponent<Image>();
        hitArea.color = Color.clear;
        Image background = backgroundRect.gameObject.AddComponent<Image>();
        background.color = SurfaceColor;
        background.raycastTarget = false;

        RectTransform fillArea = CreateStretchRect("FillArea", sliderRect, new Vector2(4f, 13f), new Vector2(-4f, -13f));
        RectTransform fillRect = CreateStretchRect("Fill", fillArea, Vector2.zero, Vector2.zero);
        Image fill = fillRect.gameObject.AddComponent<Image>();
        fill.color = AccentColor;
        fill.raycastTarget = false;

        RectTransform handleArea = CreateStretchRect("HandleArea", sliderRect, new Vector2(8f, 0f), new Vector2(-8f, 0f));
        RectTransform handleRect = CreateRect("Handle", handleArea, new Vector2(16f, 28f), Vector2.zero);
        handleRect.anchorMin = new Vector2(0f, 0.5f);
        handleRect.anchorMax = new Vector2(0f, 0.5f);
        Image handle = handleRect.gameObject.AddComponent<Image>();
        handle.color = MainTextColor;

        slider.fillRect = fillRect;
        slider.handleRect = handleRect;
        slider.targetGraphic = handle;
        slider.direction = Slider.Direction.LeftToRight;
        var sliderColors = ColorBlock.defaultColorBlock;
        sliderColors.normalColor = MainTextColor;
        sliderColors.highlightedColor = sliderColors.selectedColor = AccentColor;
        sliderColors.pressedColor = MutedTextColor;
        slider.colors = sliderColors;
        handle.color = Color.white;

        valueText = CreateText(
            labelText + "Value",
            parent,
            "0%",
            20f,
            MainTextColor,
            TextAlignmentOptions.MidlineRight,
            new Vector2(70f, 34f),
            new Vector2(255f, y));

        return slider;
    }

    private void CreateResolutionRow(Transform parent, float y)
    {
        CreateText(
            "ResolutionLabel",
            parent,
            "RESOLUTION",
            22f,
            MainTextColor,
            TextAlignmentOptions.MidlineLeft,
            new Vector2(205f, 40f),
            new Vector2(-182.5f, y));

        Button previous = CreateButton(parent, "PreviousResolution", "<", new Vector2(46f, 40f), new Vector2(28f, y), TextAlignmentOptions.Center);
        Button next = CreateButton(parent, "NextResolution", ">", new Vector2(46f, 40f), new Vector2(268f, y), TextAlignmentOptions.Center);

        RectTransform valuePlate = CreateRect("ResolutionPlate", parent, new Vector2(182f, 40f), new Vector2(148f, y));
        Image plateImage = valuePlate.gameObject.AddComponent<Image>();
        plateImage.color = SurfaceColor;
        plateImage.raycastTarget = false;

        resolutionValueText = CreateText(
            "ResolutionValue",
            valuePlate,
            "",
            20f,
            MainTextColor,
            TextAlignmentOptions.Center,
            new Vector2(176f, 36f),
            Vector2.zero);

        previous.onClick.AddListener(() => ChangeResolution(-1));
        next.onClick.AddListener(() => ChangeResolution(1));
    }

    private Button CreateToggleRow(Transform parent, string labelText, float y, out TMP_Text valueText)
    {
        CreateText(
            labelText + "Label",
            parent,
            labelText,
            22f,
            MainTextColor,
            TextAlignmentOptions.MidlineLeft,
            new Vector2(205f, 40f),
            new Vector2(-182.5f, y));

        Button button = CreateButton(
            parent,
            labelText + "Button",
            "OFF",
            new Vector2(150f, 40f),
            new Vector2(198f, y),
            TextAlignmentOptions.Center);

        valueText = button.GetComponentInChildren<TMP_Text>();
        valueText.characterSpacing = 1f;
        return button;
    }

    private Button CreateButton(
        Transform parent,
        string name,
        string text,
        Vector2 size,
        Vector2 position,
        TextAlignmentOptions alignment)
    {
        RectTransform rect = CreateRect(name, parent, size, position);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = SurfaceColor;

        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        CreateText(
            "Label",
            rect,
            text,
            20f,
            MainTextColor,
            alignment,
            size - new Vector2(8f, 4f),
            Vector2.zero);
        MenuButtonFx.Apply(button, MenuButtonFx.Variant.Standard, alignment);
        return button;
    }

    private void CreateSectionLabel(Transform parent, string text, float y)
    {
        TMP_Text section = CreateText(
            text + "Section",
            parent,
            text,
            17f,
            AccentColor,
            TextAlignmentOptions.MidlineLeft,
            new Vector2(570f, 28f),
            new Vector2(0f, y));
        section.characterSpacing = 2.5f;
    }

    private void CreateDivider(Transform parent, float y)
    {
        RectTransform line = CreateRect("Divider", parent, new Vector2(570f, 2f), new Vector2(0f, y));
        Image image = line.gameObject.AddComponent<Image>();
        image.color = TrattoriaUI.Rule;
        image.raycastTarget = false;
    }

    private TMP_Text CreateText(
        string name,
        Transform parent,
        string text,
        float fontSize,
        Color color,
        TextAlignmentOptions alignment,
        Vector2 size,
        Vector2 position)
    {
        RectTransform rect = CreateRect(name, parent, size, position);
        TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.font = font;
        label.fontSize = fontSize;
        label.color = color;
        label.alignment = alignment;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Overflow;
        label.raycastTarget = false;
        return label;
    }

    private static RectTransform CreateRect(string name, Transform parent, Vector2 size, Vector2 position)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        return rect;
    }

    private static RectTransform CreateStretchRect(string name, Transform parent, Vector2 minOffset, Vector2 maxOffset)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = minOffset;
        rect.offsetMax = maxOffset;
        return rect;
    }
}
