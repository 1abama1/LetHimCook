using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class InspectorPanelUI : MonoBehaviour
{
    private static readonly Color Paper = new(0.13f, 0.14f, 0.13f, 0.97f);
    private static readonly Color Border = new(0.45f, 0.42f, 0.33f, 1f);
    private static readonly Color Ink = new(0.93f, 0.90f, 0.80f, 1f);
    private static readonly Color Muted = new(0.70f, 0.72f, 0.67f, 1f);
    private static readonly Color Gold = new(0.88f, 0.70f, 0.38f, 1f);
    private static readonly Color Warn = new(0.95f, 0.56f, 0.32f, 1f);

    private GameObject _modalRoot;
    private GameObject _hudBanner;
    private TMP_Text _bannerText;
    private TMP_Text _activityValue;
    private TMP_Text _suspicionValue;
    private TMP_Text _resultValue;
    private TMP_Text _consequenceValue;
    private TMP_Text _findingsBody;
    private Button _bribeButton;
    private TMP_Text _bribeLabel;
    private Button _closeButton;
    private Action _onBribe;
    private Action _onClose;

    public bool IsOpen => _modalRoot != null && _modalRoot.activeSelf;

    private void Awake() => Build();

    private void Update()
    {
        if (IsOpen && PlayerController.ActionPressed("Pause"))
            HandleClose();
    }

    public void UpdateBanner(bool visible, string activity, float suspicionPercent, int findingsCount, int secondsLeft)
    {
        if (_hudBanner == null) return;
        _hudBanner.SetActive(visible);
        if (!visible) return;
        string issues = findingsCount == 0 ? "0 issues" : findingsCount == 1 ? "1 issue" : $"{findingsCount} issues";
        _bannerText.text = $"CORBO: {activity}  ·  Suspicion {suspicionPercent:P0}  ·  {issues}  ·  {secondsLeft}s";
        _bannerText.color = suspicionPercent >= 0.70f ? Warn : Gold;
    }

    public void Open(string activity, float suspicionPercent, IReadOnlyList<string> findings,
        string forecast, int bribeCost, int fineCost, int cash, bool alreadyBribed,
        Action onBribe, Action onClose)
    {
        _onBribe = onBribe;
        _onClose = onClose;
        _activityValue.text = activity;
        _suspicionValue.text = $"{suspicionPercent:P0}";
        _suspicionValue.color = suspicionPercent >= 0.70f ? Warn : Ink;
        _resultValue.text = forecast;
        _consequenceValue.text = alreadyBribed
            ? $"Bribe paid (${bribeCost}) — inspection concluding"
            : $"Bribe: ${bribeCost} + 1938 Taurasi  |  Potential Fine: ${fineCost}";
        _findingsBody.text = findings == null || findings.Count == 0
            ? "• No violations recorded during this inspection yet."
            : "• " + string.Join("\n• ", findings);

        bool canBribe = !alreadyBribed && cash >= bribeCost;
        _bribeButton.interactable = canBribe;
        _bribeLabel.text = alreadyBribed
            ? "Bribe accepted"
            : canBribe
                ? $"Offer ${bribeCost} + 1938 Taurasi"
                : $"Offer ${bribeCost} (Need ${bribeCost - cash} more)";

        _modalRoot.SetActive(true);
        EventSystem.current?.SetSelectedGameObject((canBribe ? _bribeButton : _closeButton).gameObject);
    }

    public void CloseSilent()
    {
        if (_modalRoot != null) _modalRoot.SetActive(false);
    }

    private void HandleBribe() => _onBribe?.Invoke();

    private void HandleClose()
    {
        CloseSilent();
        _onClose?.Invoke();
    }

    private void Build()
    {
        var canvasGo = new GameObject("InspectorUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        if (canvasGo.scene != gameObject.scene) SceneManager.MoveGameObjectToScene(canvasGo, gameObject.scene);
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 994;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // Compact live activity strip under the top HUD
        _hudBanner = Panel(canvasGo.transform, "InspectionBanner", new Color(0.06f, 0.07f, 0.06f, 0.86f),
            new Vector2(0.5f, 1f), new Vector2(820f, 34f), new Vector2(0f, -158f));
        _bannerText = Label(_hudBanner.transform, "BannerText", 18f, Gold, Vector2.zero, new Vector2(790f, 30f), TextAlignmentOptions.Center);
        _hudBanner.SetActive(false);

        // Modal Inspection Dialogue / Confirmation Panel
        _modalRoot = new GameObject("InspectionModal", typeof(RectTransform), typeof(Image));
        _modalRoot.transform.SetParent(canvasGo.transform, false);
        var scrim = _modalRoot.GetComponent<Image>();
        scrim.color = new Color(0.02f, 0.03f, 0.02f, 0.78f);
        var srt = scrim.rectTransform;
        srt.anchorMin = Vector2.zero;
        srt.anchorMax = Vector2.one;
        srt.offsetMin = srt.offsetMax = Vector2.zero;

        var box = Panel(_modalRoot.transform, "InspectionCard", Paper, new Vector2(0.5f, 0.5f), new Vector2(860f, 590f), Vector2.zero);
        var outline = box.AddComponent<Outline>();
        outline.effectColor = Border;
        outline.effectDistance = new Vector2(2f, -2f);

        Label(box.transform, "Title", 34f, Gold, new Vector2(0f, 245f), new Vector2(780f, 48f), TextAlignmentOptions.Left, "MUNICIPAL HEALTH INSPECTION — CORBO");
        Label(box.transform, "Sub", 18f, Muted, new Vector2(0f, 210f), new Vector2(780f, 28f), TextAlignmentOptions.Left,
            "Spaccanapoli Sanitation Office · Spoken review & settlement");

        _activityValue = Row(box.transform, "Activity", 156f);
        _suspicionValue = Row(box.transform, "Suspicion", 114f);
        _resultValue = Row(box.transform, "Projected Result", 72f);
        _consequenceValue = Row(box.transform, "Financial Terms", 30f);

        Label(box.transform, "FindingsTitle", 20f, Gold, new Vector2(0f, -20f), new Vector2(780f, 28f), TextAlignmentOptions.Left, "OBSERVED PROBLEMS");
        var findingsBox = Panel(box.transform, "FindingsBox", new Color(0.08f, 0.09f, 0.08f, 0.95f), new Vector2(0.5f, 0.5f), new Vector2(780f, 150f), new Vector2(0f, -112f));
        _findingsBody = Label(findingsBox.transform, "FindingsBody", 19f, Ink, Vector2.zero, new Vector2(746f, 132f), TextAlignmentOptions.TopLeft);
        _findingsBody.textWrappingMode = TextWrappingModes.Normal;

        _bribeButton = MakeButton(box.transform, "InspectorBribeBtn", new Color(0.35f, 0.25f, 0.11f), new Vector2(-195f, -236f), new Vector2(370f, 56f), HandleBribe, out _bribeLabel);
        _closeButton = MakeButton(box.transform, "InspectorCloseBtn", new Color(0.16f, 0.26f, 0.18f), new Vector2(195f, -236f), new Vector2(370f, 56f), HandleClose, out var closeLabel);
        closeLabel.text = "Continue Inspection";

        _modalRoot.SetActive(false);
    }

    private TMP_Text Row(Transform parent, string caption, float y)
    {
        Label(parent, caption + "Label", 19f, Muted, new Vector2(-235f, y), new Vector2(310f, 32f), TextAlignmentOptions.MidlineLeft, caption);
        return Label(parent, caption + "Value", 20f, Ink, new Vector2(155f, y), new Vector2(470f, 32f), TextAlignmentOptions.MidlineRight);
    }

    private static GameObject Panel(Transform parent, string name, Color color, Vector2 anchor, Vector2 size, Vector2 pos)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = true;
        var rt = img.rectTransform;
        rt.anchorMin = rt.anchorMax = anchor;
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
        return go;
    }

    private static TMP_Text Label(Transform parent, string name, float size, Color color, Vector2 pos, Vector2 box,
        TextAlignmentOptions align, string text = "")
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var tmp = go.GetComponent<TextMeshProUGUI>();
        StoryManager.ApplyFont(tmp);
        tmp.text = text;
        tmp.fontSize = size;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 13f;
        tmp.fontSizeMax = size;
        tmp.color = color;
        tmp.alignment = align;
        tmp.raycastTarget = false;
        var rt = tmp.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = box;
        rt.anchoredPosition = pos;
        return tmp;
    }

    private static Button MakeButton(Transform parent, string name, Color fill, Vector2 pos, Vector2 size, Action onClick, out TMP_Text label)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
        var img = go.GetComponent<Image>();
        img.color = Color.white;
        var btn = go.GetComponent<Button>();
        btn.targetGraphic = img;
        btn.colors = new ColorBlock
        {
            normalColor = fill,
            highlightedColor = Color.Lerp(fill, Color.white, 0.18f),
            selectedColor = Color.Lerp(fill, Color.white, 0.18f),
            pressedColor = Color.Lerp(fill, Color.black, 0.22f),
            disabledColor = new Color(0.22f, 0.22f, 0.22f, 0.85f),
            colorMultiplier = 1f,
            fadeDuration = 0.08f
        };
        btn.onClick.AddListener(() => onClick?.Invoke());
        label = Label(go.transform, "Label", 21f, Ink, Vector2.zero, size - new Vector2(18f, 8f), TextAlignmentOptions.Center);
        return btn;
    }
}
