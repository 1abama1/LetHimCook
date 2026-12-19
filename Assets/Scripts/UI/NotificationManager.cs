using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;
using System.Collections.Generic;

public class NotificationManager : MonoBehaviour
{
    private const int MaxVisible = 2;
    public static NotificationManager Instance { get; private set; }

    private GameObject _container;
    private readonly List<(GameObject item, Coroutine animation)> _notices = new();
    
    // Переменные для отслеживания дельты (разницы)
    private int _prevMoney = -1;
    private readonly Dictionary<ResourceType, int> _prevResources = new();

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    // Кеш экономики для корректного OnDestroy.
    private PlayerEconomy _economy;

    void Start()
    {
        // Автоматически подписываемся на экономику игрока
        _economy = PlayerEconomy.Instance;

        if (_economy != null)
        {
            _prevMoney = _economy.Money;
            
            // Запоминаем стартовые значения ресурсов
            _prevResources[ResourceType.FreshIngredient]   = _economy.FreshIngredients;
            _prevResources[ResourceType.SpoiledIngredient] = _economy.SpoiledIngredients;
            _prevResources[ResourceType.JunkLoot]          = _economy.JunkLoot;

            _economy.onMoneyChanged.AddListener(OnMoneyChanged);
            _economy.onResourceChanged.AddListener(OnResourceChanged);
        }
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (_economy != null)
        {
            _economy.onMoneyChanged.RemoveListener(OnMoneyChanged);
            _economy.onResourceChanged.RemoveListener(OnResourceChanged);
        }
    }

    // ── Авто-определение изменения денег ───────────────────────────
    private void OnMoneyChanged(int newTotal)
    {
        if (_prevMoney == -1) { _prevMoney = newTotal; return; }
        int delta = newTotal - _prevMoney;
        _prevMoney = newTotal;
        if (ShopUI.Instance?.IsShopping == true) return;

        if (delta > 0)
            ShowNotification($"+${delta}", TrattoriaUI.Sage);
        else if (delta < 0)
            ShowNotification($"-${Mathf.Abs(delta)}", TrattoriaUI.Tomato);
    }

    // ── Авто-определение изменения ресурсов (Лут/Мясо) ──────────────
    private void OnResourceChanged(ResourceType type, int newTotal)
    {
        if (!_prevResources.ContainsKey(type)) { _prevResources[type] = newTotal; return; }
        int delta = newTotal - _prevResources[type];
        _prevResources[type] = newTotal;

        if (delta <= 0 || ShopUI.Instance?.IsShopping == true) return;

        switch (type)
        {
            case ResourceType.FreshIngredient:
                ShowNotification($"+{delta} safe stock", TrattoriaUI.Cream);
                break;
            case ResourceType.SpoiledIngredient:
                ShowNotification($"+{delta} risky stock", TrattoriaUI.Tomato);
                break;
            case ResourceType.JunkLoot:
                ShowNotification($"+{delta} salvage", TrattoriaUI.Gold);
                break;
        }
    }

    public void ShowCustom(string message, Color color)
    {
        // Custom callers mark warnings yellow or red and confirmations green.
        bool red = color.r > color.g + .18f && color.r > color.b + .22f;
        bool yellow = color.r > .8f && color.g > .65f && color.b < .4f;
        bool green = color.g > color.r + .07f && color.g > color.b;
        ShowNotification(message, red || yellow ? TrattoriaUI.Tomato : green ? TrattoriaUI.Sage : TrattoriaUI.Cream);
    }

    private void ShowNotification(string text, Color color)
    {
        if (_container == null) BuildContainer();
        if (_notices.Count >= MaxVisible)
        {
            var oldest = _notices[0];
            _notices.RemoveAt(0);
            StopCoroutine(oldest.animation);
            oldest.item.SetActive(false);
            Destroy(oldest.item);
        }

        // Создаем плашку уведомления СРАЗУ как RectTransform (чтобы текст не схлопывался!)
        GameObject itemGo = new GameObject("NotifItem", typeof(RectTransform));
        itemGo.transform.SetParent(_container.transform, false);

        // Красивый темный полупрозрачный фон для читаемости
        Image bg = itemGo.AddComponent<Image>();
        bg.color = TrattoriaUI.Panel;
        bg.raycastTarget = false;

        LayoutElement le = itemGo.AddComponent<LayoutElement>();
        le.preferredWidth = 328f;

        // Создаем текст
        GameObject textGo = new GameObject("Text", typeof(RectTransform));
        textGo.transform.SetParent(itemGo.transform, false);
        
        RectTransform textRt = textGo.GetComponent<RectTransform>();
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.offsetMin = new Vector2(15f, 0f);
        textRt.offsetMax = new Vector2(-15f, 0f);

        TextMeshProUGUI tmp = textGo.AddComponent<TextMeshProUGUI>();
        if (TrattoriaUI.Font != null) tmp.font = TrattoriaUI.Font;
        else StoryManager.ApplyFont(tmp);
        tmp.text = text;
        tmp.fontSize = 19f;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.MidlineLeft;
        le.preferredHeight = Mathf.Max(38f, Mathf.Ceil(tmp.GetPreferredValues(text, 298f, 0f).y) + 14f);
        tmp.raycastTarget = false;

        // CanvasGroup для плавного затухания
        CanvasGroup cg = itemGo.AddComponent<CanvasGroup>();
        
        itemGo.transform.SetAsFirstSibling();
        _notices.Add((itemGo, StartCoroutine(AnimateNotification(itemGo, cg))));
    }

    private IEnumerator AnimateNotification(GameObject item, CanvasGroup cg)
    {
        // Плавное появление
        float t = 0f;
        while (t < 0.15f)
        {
            t += Time.deltaTime;
            cg.alpha = Mathf.Lerp(0f, 1f, t / 0.15f);
            yield return null;
        }
        cg.alpha = 1f;

        // Время удержания на экране
        yield return new WaitForSeconds(3.0f);

        // Плавное исчезновение
        t = 0f;
        while (t < 0.25f)
        {
            t += Time.deltaTime;
            cg.alpha = Mathf.Lerp(1f, 0f, t / 0.25f);
            yield return null;
        }

        _notices.RemoveAll(entry => entry.item == item);
        if (item != null) Destroy(item);
    }

    // ── Построение контейнера на Canvas ─────────────────────────────
    private void BuildContainer()
    {
        var hud = GameObject.Find("Debt HUD");
        Transform parentTransform = hud != null ? hud.transform : null;

        // Если Canvas не найден, делаем свой временный overlay
        if (parentTransform == null)
        {
            GameObject canvasGo = new GameObject("[FallbackNotifCanvas]", typeof(RectTransform));
            Canvas c = canvasGo.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 20;
            CanvasScaler cs = canvasGo.AddComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920, 1080);
            cs.matchWidthOrHeight = .5f;
            parentTransform = canvasGo.transform;

        }

        _container = new GameObject("NotificationContainer", typeof(RectTransform));
        _container.transform.SetParent(parentTransform, false);

        RectTransform rt = _container.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(1f, 1f);
        rt.sizeDelta = new Vector2(328f, 178f);
        rt.anchoredPosition = new Vector2(-28f, -134f);

        // Вертикальная автоматическая укладка плашек
        var layout = _container.AddComponent<VerticalLayoutGroup>();
        layout.childAlignment = TextAnchor.UpperRight;
        layout.spacing = 6f;
        layout.childControlHeight = true;
        layout.childControlWidth = true;
        layout.childForceExpandHeight = false;
        layout.childForceExpandWidth = true;
    }
}
