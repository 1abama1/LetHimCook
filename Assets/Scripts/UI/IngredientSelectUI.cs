using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

public class IngredientSelectUI : MonoBehaviour
{
    public static IngredientSelectUI Instance { get; private set; }
    public bool IsOpen { get; private set; }

    private GameObject       _root;
    private GameObject       _panel;
    private Transform        _grid;
    private ScrollRect       _scroll;
    private GameObject       _lastSelection;
    private TMP_Text         _hint;
    private PlayerController _pendingPlayer;
    private Canvas           _canvas;

    void Awake()
    {
        if (Instance != null && Instance != this) { 
            Debug.LogWarning("[IngredientSelectUI] Awake: Duplicate instance found, destroying.");
            Destroy(gameObject); 
            return; 
        }
        Instance = this;

        EnsureEventSystem();
        BuildUI();
        Close();
    }

    void OnDestroy()
    {
        ModalPause.Release(this);
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        if (IsOpen && PlayerController.CancelPressed()) Close();
    }

    void LateUpdate()
    {
        if (!IsOpen || _scroll == null || _scroll.viewport == null || _grid == null) return;
        var selected = EventSystem.current?.currentSelectedGameObject;
        if (selected == _lastSelection) return;
        _lastSelection = selected;
        if (selected == null || !selected.transform.IsChildOf(_grid)) return;
        var content = RectTransformUtility.CalculateRelativeRectTransformBounds(_scroll.viewport, _grid);
        float scrollableHeight = content.size.y - _scroll.viewport.rect.height;
        if (scrollableHeight <= 0f) return;
        var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(_scroll.viewport, selected.transform);
        float above = bounds.max.y - _scroll.viewport.rect.yMax;
        float below = bounds.min.y - _scroll.viewport.rect.yMin;
        float offset = above > 0f ? above : Mathf.Min(0f, below);
        _scroll.verticalNormalizedPosition = Mathf.Clamp01(_scroll.verticalNormalizedPosition + offset / scrollableHeight);
    }

    // ── Public API ────────────────────────────────────────────────────────────

    public void Open(PlayerController player)
    {
        if (player.HeldIngredient != null || player.HeldPlate != null) {
            Debug.LogWarning("[IngredientSelectUI] Open denied: Player hands are full.");
            return;
        }
        _pendingPlayer = player;
        _lastSelection = null;
        if (_hint != null)
            _hint.text = player.UsesGamepad ? "[A] Take     [B] Back" : "[Esc] or click outside";
        RefreshGrid();
        _root.SetActive(true);
        IsOpen = true;
        ModalPause.Acquire(this);
        if (_scroll != null) _scroll.verticalNormalizedPosition = 1f;
        var first = _grid != null ? _grid.GetComponentInChildren<Button>(false) : null;
        if (first != null) EventSystem.current?.SetSelectedGameObject(first.gameObject);
    }

    public void Close()
    {
        if (_root != null) _root.SetActive(false);
        IsOpen = false;
        ModalPause.Release(this);
        _pendingPlayer = null;
    }

    public void Toggle(PlayerController player)
    {
        if (IsOpen) Close();
        else        Open(player);
    }

    // ── Private ───────────────────────────────────────────────────────────────

    private void RefreshGrid()
    {
        if (_grid == null) { Debug.LogError("[IngredientSelectUI] Grid Transform is NULL!"); return; }

        foreach (Transform child in _grid)
            if (child != null) Destroy(child.gameObject);

        if (PlayerEconomy.Instance == null) { Debug.LogError("[IngredientSelectUI] PlayerEconomy.Instance is NULL!"); return; }
        if (PlayerEconomy.Instance.inventory == null) { Debug.LogError("[IngredientSelectUI] Inventory list is NULL!"); return; }

        bool any = false;
        foreach (var stack in PlayerEconomy.Instance.inventory)
        {
            if (stack == null || stack.ingredient == null || stack.amount <= 0) continue;
            CreateButton(stack);
            any = true;
        }

        if (!any)
        {
            var go  = new GameObject("Empty", typeof(RectTransform));
            go.transform.SetParent(_grid, false);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            StoryManager.ApplyFont(tmp);
            tmp.text          = "Inventory is empty";
            tmp.fontSize      = 18f;
            tmp.alignment     = TextAlignmentOptions.Center;
            tmp.color         = TrattoriaUI.Muted;
            tmp.raycastTarget = false;
        }
    }

    private void CreateButton(IngredientStack stack)
    {
        var ingredient = stack.ingredient;
        int count = stack.amount;
        var portion = stack.Portion;
        // ── Card root ─────────────────────────────────────────────────────────
        var card    = new GameObject("Card_" + ingredient.ingredientName, typeof(RectTransform));
        card.transform.SetParent(_grid, false);

        var cardImg = card.AddComponent<Image>();
        cardImg.color = Color.white;

        var btn = card.AddComponent<Button>();
        btn.targetGraphic = cardImg;
        btn.colors = TrattoriaUI.ButtonColors(false);
        btn.onClick.AddListener(() => OnSelect(stack));

        // ── Icon ──────────────────────────────────────────────────────────────
        var iconGo  = new GameObject("Icon", typeof(RectTransform));
        iconGo.transform.SetParent(card.transform, false);
        var iconImg = iconGo.AddComponent<Image>();
        iconImg.preserveAspect = true;
        iconImg.raycastTarget  = false;
        if (ingredient.sprite != null) iconImg.sprite = ingredient.sprite;
        else                           iconImg.color  = Color.clear;

        var ir = iconImg.rectTransform;
        ir.anchorMin = new Vector2(0.1f, 0.32f);
        ir.anchorMax = new Vector2(0.9f, 0.93f);
        ir.offsetMin = ir.offsetMax = Vector2.zero;

        // ── Name label ────────────────────────────────────────────────────────
        var nameGo  = new GameObject("Name", typeof(RectTransform));
        nameGo.transform.SetParent(card.transform, false);
        var nameTmp = nameGo.AddComponent<TextMeshProUGUI>();
        StoryManager.ApplyFont(nameTmp);
        nameTmp.text = portion.source == IngredientSource.Story ? "Unmarked patty" : ingredient.ingredientName;
        nameTmp.fontSize      = 23f;
        nameTmp.alignment     = TextAlignmentOptions.Center;
        nameTmp.color         = TrattoriaUI.Cream;
        nameTmp.enableAutoSizing = true;
        nameTmp.fontSizeMin = 16f;
        nameTmp.fontSizeMax = 23f;
        nameTmp.textWrappingMode = TextWrappingModes.NoWrap;
        nameTmp.overflowMode  = TextOverflowModes.Ellipsis;
        nameTmp.raycastTarget = false;

        var nr = nameTmp.rectTransform;
        nr.anchorMin = new Vector2(0f, 0.16f);
        nr.anchorMax = new Vector2(1f, 0.32f);
        nr.offsetMin = new Vector2(4, 2);
        nr.offsetMax = new Vector2(-4, -2);

        // ── Type label ────────────────────────────────────────────────────────
        var typeGo  = new GameObject("Type", typeof(RectTransform));
        typeGo.transform.SetParent(card.transform, false);
        var typeTmp = typeGo.AddComponent<TextMeshProUGUI>();
        StoryManager.ApplyFont(typeTmp);
        string ready = portion.processed == IngredientData.ProcessType.None ? "" : "Ready / ";
        typeTmp.text = $"{ready}{portion.QualityLabel} {portion.freshness}%";
        typeTmp.color = portion.IsUnsafe ? TrattoriaUI.Tomato : TrattoriaUI.Sage;
        typeTmp.fontSize = 19f;
        typeTmp.enableAutoSizing = true;
        typeTmp.fontSizeMin = 14f;
        typeTmp.fontSizeMax = 19f;
        typeTmp.textWrappingMode = TextWrappingModes.NoWrap;
        typeTmp.alignment     = TextAlignmentOptions.Center;
        typeTmp.raycastTarget = false;

        var tr = typeTmp.rectTransform;
        tr.anchorMin = new Vector2(0f, 0f);
        tr.anchorMax = new Vector2(1f, 0.16f);
        tr.offsetMin = new Vector2(4, 2);
        tr.offsetMax = new Vector2(-4, 0);

        // ── Count badge ───────────────────────────────────────────────────────
        var badgeGo  = new GameObject("Badge", typeof(RectTransform));
        badgeGo.transform.SetParent(card.transform, false);
        var badgeImg = badgeGo.AddComponent<Image>();
        badgeImg.color        = TrattoriaUI.Ink;
        badgeImg.raycastTarget = false;

        var br = badgeImg.rectTransform;
        br.anchorMin = new Vector2(0.62f, 0.78f);
        br.anchorMax = new Vector2(1f, 1f);
        br.offsetMin = br.offsetMax = Vector2.zero;

        var cntGo  = new GameObject("Cnt", typeof(RectTransform));
        cntGo.transform.SetParent(badgeGo.transform, false);
        var cntTmp = cntGo.AddComponent<TextMeshProUGUI>();
        StoryManager.ApplyFont(cntTmp);
        cntTmp.text           = count.ToString();
        cntTmp.fontSize       = 22f;
        cntTmp.fontStyle      = FontStyles.Bold;
        cntTmp.alignment      = TextAlignmentOptions.Center;
        cntTmp.color          = TrattoriaUI.Gold;
        cntTmp.raycastTarget  = false;

        var cr = cntTmp.rectTransform;
        cr.anchorMin = Vector2.zero;
        cr.anchorMax = Vector2.one;
        cr.offsetMin = cr.offsetMax = Vector2.zero;
    }

    private void OnSelect(IngredientStack stack)
    {
        var player = _pendingPlayer;
        if (!IsOpen || player == null || player.HeldIngredient != null || player.HeldPlate != null) return;
        if (PlayerEconomy.Instance != null && PlayerEconomy.Instance.TryTakeIngredient(stack, out var portion))
        {
            if (player.TryReceiveIngredient(portion)) Close();
            else PlayerEconomy.Instance.AddIngredient(portion);
        }
    }

    // ── UI Construction ───────────────────────────────────────────────────────

    private void BuildUI()
    {
        var cvGo = new GameObject("IngSelectCanvas");

        _canvas = cvGo.AddComponent<Canvas>();
        _canvas.renderMode   = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 200;

        var cvs = cvGo.AddComponent<CanvasScaler>();
        cvs.uiScaleMode         = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cvs.referenceResolution = new Vector2(1920, 1080);
        cvs.matchWidthOrHeight  = 0.5f;

        cvGo.AddComponent<GraphicRaycaster>();

        // ── Root container ──
        _root = new GameObject("SelectUI_Root", typeof(RectTransform));
        _root.transform.SetParent(cvGo.transform, false);
        Stretch(_root.GetComponent<RectTransform>());

        // ── Overlay (затемнение фона) ──
        var overlayGo  = new GameObject("SelectUI_Overlay", typeof(RectTransform));
        overlayGo.transform.SetParent(_root.transform, false);
        var overlayImg = overlayGo.AddComponent<Image>();
        overlayImg.color = new Color(0f, 0f, 0f, 0.55f);
        Stretch(overlayImg.rectTransform);
        var overlayBtn = overlayGo.AddComponent<Button>();
        overlayBtn.targetGraphic = overlayImg;
        overlayBtn.transition    = Selectable.Transition.None;
        overlayBtn.onClick.AddListener(Close);

        // ── Panel ──
        _panel = new GameObject("Panel", typeof(RectTransform));
        _panel.transform.SetParent(_root.transform, false);

        var panelImg = _panel.AddComponent<Image>();
        panelImg.color        = TrattoriaUI.Panel;
        panelImg.raycastTarget = false;

        var pr = panelImg.rectTransform;
        pr.anchorMin = new Vector2(0.2f, 0.12f);
        pr.anchorMax = new Vector2(0.8f, 0.88f);
        pr.offsetMin = pr.offsetMax = Vector2.zero;

        // Title
        var titleGo  = new GameObject("Title", typeof(RectTransform));
        titleGo.transform.SetParent(_panel.transform, false);
        var titleTmp = titleGo.AddComponent<TextMeshProUGUI>();
        StoryManager.ApplyFont(titleTmp);
        titleTmp.text          = "SELECT INGREDIENT";
        titleTmp.fontSize      = 34f;
        titleTmp.fontStyle     = FontStyles.Bold;
        titleTmp.alignment     = TextAlignmentOptions.Center;
        titleTmp.color         = TrattoriaUI.Cream;
        titleTmp.raycastTarget = false;
        var tr = titleTmp.rectTransform;
        tr.anchorMin = new Vector2(0f, 0.88f);
        tr.anchorMax = new Vector2(1f, 1f);
        tr.offsetMin = tr.offsetMax = Vector2.zero;

        // Hint
        var hintGo  = new GameObject("Hint", typeof(RectTransform));
        hintGo.transform.SetParent(_panel.transform, false);
        var hintTmp = hintGo.AddComponent<TextMeshProUGUI>();
        _hint = hintTmp;
        StoryManager.ApplyFont(hintTmp);
        hintTmp.text          = "[Esc] or click outside";
        hintTmp.fontSize      = 22f;
        hintTmp.alignment     = TextAlignmentOptions.Center;
        hintTmp.color         = TrattoriaUI.Muted;
        hintTmp.raycastTarget = false;
        var hr = hintTmp.rectTransform;
        hr.anchorMin = new Vector2(0f, 0f);
        hr.anchorMax = new Vector2(1f, 0.09f);
        hr.offsetMin = hr.offsetMax = Vector2.zero;

        // Scroll view
        var scrollGo   = new GameObject("Scroll", typeof(RectTransform));
        scrollGo.transform.SetParent(_panel.transform, false);
        var scrollRect = scrollGo.AddComponent<ScrollRect>();
        _scroll = scrollRect;
        var scrollR    = scrollGo.GetComponent<RectTransform>();
        scrollR.anchorMin = new Vector2(0.01f, 0.1f);
        scrollR.anchorMax = new Vector2(0.99f, 0.87f);
        scrollR.offsetMin = scrollR.offsetMax = Vector2.zero;

        var scrollBg = scrollGo.AddComponent<Image>();
        scrollBg.color        = TrattoriaUI.Panel;
        scrollBg.raycastTarget = false;

        // Content (grid)
        var contentGo   = new GameObject("Content", typeof(RectTransform));
        contentGo.transform.SetParent(scrollGo.transform, false);
        var contentRect = contentGo.GetComponent<RectTransform>();
        contentRect.anchorMin = new Vector2(0f, 1f);
        contentRect.anchorMax = new Vector2(1f, 1f);
        contentRect.pivot     = new Vector2(0.5f, 1f);
        contentRect.offsetMin = contentRect.offsetMax = Vector2.zero;

        var glg = contentGo.AddComponent<GridLayoutGroup>();
        glg.cellSize       = new Vector2(201f, 179f);
        glg.spacing        = new Vector2(12f, 12f);
        glg.padding        = new RectOffset(16, 16, 16, 16);
        glg.childAlignment = TextAnchor.UpperCenter;

        var csf = contentGo.AddComponent<ContentSizeFitter>();
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scrollRect.content     = contentRect;
        scrollRect.horizontal  = false;
        scrollRect.vertical    = true;
        scrollRect.movementType = ScrollRect.MovementType.Clamped;

        _grid = contentGo.transform;
    }

    private static void EnsureEventSystem()
    {
        var es = FindAnyObjectByType<EventSystem>();
        if (es == null)
        {
            var esGo = new GameObject("EventSystem");

            es = esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();
        }
        else
        {
            if (es.GetComponent<InputSystemUIInputModule>() == null)
            {
                Debug.LogWarning("[IngredientSelectUI] Найден старый EventSystem. Добавляю InputSystemUIInputModule.");
                var old = es.GetComponent<StandaloneInputModule>();
                if (old != null) Destroy(old);
                es.gameObject.AddComponent<InputSystemUIInputModule>();
            }
        }
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}
