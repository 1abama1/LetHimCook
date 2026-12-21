using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public partial class DemoSceneTests
{
    // Capture presentation evidence only on request. Batch mode has no screen backbuffer.
    static readonly bool CaptureFrames = Environment.GetCommandLineArgs().Contains("-captureDemoFrames");

    static readonly bool CaptureLayoutMatrix = Environment.GetCommandLineArgs().Contains("-captureLayoutMatrix");
    static readonly (int Width, int Height)[] LayoutResolutions =
    {
        (1024, 768), (1280, 720), (1366, 768), (1600, 900), (1920, 1080), (2560, 1440), (3440, 1440)
    };

    static bool menuCaptured;

    static void CheckLayout(Camera camera, string screen, params Component[] controls)
    {
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            Assert.Inconclusive("The UI matrix requires a graphics device.");

        var canvas = controls[0].GetComponentInParent<Canvas>().rootCanvas;
        var corners = new Vector3[4];
        foreach (var (width, height) in LayoutResolutions)
        {
            bool capture = CaptureLayoutMatrix || (CaptureFrames && width == 1280);

            WithCanvasTarget(camera, canvas, screen, width, height, capture, () =>
            {
                const float padding = 1f; // Allow subpixel rounding at the edge.
                var screenBounds = new Rect(-padding, -padding, width + 2f * padding, height + 2f * padding);
                var bounds = new Rect[controls.Length];
                for (int i = 0; i < controls.Length; i++)
                {
                    var control = controls[i];
                    string context = $"{screen} {width}x{height}: {control.name}";
                    Assert.That(control.gameObject.activeInHierarchy, Is.True, context);
                    var rect = (RectTransform)control.transform;
                    Assert.That(rect.rect.width, Is.Positive, context);
                    Assert.That(rect.rect.height, Is.Positive, context);
                    rect.GetWorldCorners(corners);
                    foreach (Vector3 corner in corners)
                    {
                        Vector3 viewport = camera.WorldToViewportPoint(corner);
                        Assert.That(viewport.z, Is.Positive, context);
                        Assert.That(screenBounds.Contains(new Vector2(viewport.x * width, viewport.y * height)),
                            Is.True, $"{context}: corner at {viewport.x:P1}, {viewport.y:P1}");
                    }

                    Vector3 bottomLeft = camera.WorldToViewportPoint(corners[0]);
                    Vector3 topRight = camera.WorldToViewportPoint(corners[2]);
                    bounds[i] = Rect.MinMaxRect(bottomLeft.x, bottomLeft.y, topRight.x, topRight.y);

                    // The content inside a scroll viewport is intentionally clipped.
                    if (control.GetComponent<RectMask2D>() == null)
                    {
                        foreach (var label in control.GetComponentsInChildren<TMP_Text>())
                        {
                            if (string.IsNullOrWhiteSpace(label.text)) continue;
                            label.ForceMeshUpdate();
                            Assert.That(label.isTextTruncated, Is.False, $"{context}: {label.name}");

                            var text = label.textBounds;
                            var textMin = camera.WorldToViewportPoint(label.transform.TransformPoint(text.min));
                            var textMax = camera.WorldToViewportPoint(label.transform.TransformPoint(text.max));
                            Assert.That(screenBounds.Contains(new Vector2(textMin.x * width, textMin.y * height))
                                && screenBounds.Contains(new Vector2(textMax.x * width, textMax.y * height)),
                                Is.True, $"{context}: {label.name} text leaves the frame");

                            // Text boxes can share padding, so check where their text actually lands.
                            if (control.transform == label.transform)
                                bounds[i] = Rect.MinMaxRect(textMin.x, textMin.y, textMax.x, textMax.y);
                        }
                    }

                    for (int j = 0; j < i; j++)
                    {
                        Assert.That(bounds[i].Overlaps(bounds[j]), Is.False,
                            $"{context} overlaps {controls[j].name}");
                    }
                }
            });
        }
    }

    static void CapturePanel(Component child, string name)
    {
        if (!CaptureFrames) return;
        var canvas = child.GetComponentInParent<Canvas>().rootCanvas;
        foreach (var (w, h) in new[] { (1280, 720), (1600, 900), (1920, 1080) })
            CaptureFrame(Camera.main, canvas, name, w, h);
    }

    static void CaptureFrame(Camera camera, Canvas canvas, string name, int width, int height)
    {
        if (!CaptureFrames) return;
        WithCanvasTarget(camera, canvas, name, width, height, true);
    }

    static void WithCanvasTarget(Camera camera, Canvas canvas, string name, int width, int height, bool capture,
        Action check = null)
    {
        var scaler = canvas.GetComponent<CanvasScaler>();
        var reference = scaler.referenceResolution;
        float x = width / reference.x, y = height / reference.y;
        float scale = scaler.screenMatchMode switch
        {
            CanvasScaler.ScreenMatchMode.Expand => Mathf.Min(x, y),
            CanvasScaler.ScreenMatchMode.Shrink => Mathf.Max(x, y),
            _ => Mathf.Pow(x, 1 - scaler.matchWidthOrHeight) * Mathf.Pow(y, scaler.matchWidthOrHeight)
        };
        var previousTexture = camera.targetTexture;
        var previousActive = RenderTexture.active;
        var previousMode = canvas.renderMode;
        var previousCamera = canvas.worldCamera;
        float previousDistance = canvas.planeDistance;
        float previousScale = canvas.scaleFactor;
        bool scalerWasEnabled = scaler.enabled;
        var target = RenderTexture.GetTemporary(width, height, capture ? 24 : 0);
        Texture2D image = null;
        try
        {
            // Reuse the live UI and its CanvasScaler settings on the camera's render target.
            camera.targetTexture = target;
            scaler.enabled = false;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = camera.nearClipPlane + 0.1f;
            canvas.scaleFactor = scale;
            Canvas.ForceUpdateCanvases();
            check?.Invoke();
            if (!capture) return;

            image = new Texture2D(width, height, TextureFormat.RGB24, false);
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            image.Apply();
            System.IO.Directory.CreateDirectory("Logs/Frames");
            System.IO.File.WriteAllBytes($"Logs/Frames/{name}-{width}x{height}.png", image.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previousActive;
            camera.targetTexture = previousTexture;
            canvas.worldCamera = previousCamera;
            canvas.planeDistance = previousDistance;
            canvas.renderMode = previousMode;
            canvas.scaleFactor = previousScale;
            scaler.enabled = scalerWasEnabled;
            Canvas.ForceUpdateCanvases();
            RenderTexture.ReleaseTemporary(target);
            if (image != null) Object.Destroy(image);
        }
    }

    static Type Game(string name) => Type.GetType(name + ", Assembly-CSharp", true);
    static object Read(object target, string property) => target.GetType().GetProperty(property).GetValue(target);
    static object Field(object target, string name) => target.GetType().GetField(name).GetValue(target);
    static object Call(object target, string method, params object[] args) =>
        target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Invoke(target, args);

    static Object Find(string type) => Object.FindFirstObjectByType(Game(type));
    static Object Manager => Find("GameManager");
    static string State => Read(Manager, "State").ToString();
    static object Economy => Find("PlayerEconomy");

    static IEnumerator WaitUntil(Func<bool> condition, string expected, float timeout = 12f)
    {
        float deadline = Time.realtimeSinceStartup + timeout;
        while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.That(condition(), Is.True, expected);
    }

    static Button ButtonNamed(string name) => Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
        .FirstOrDefault(button => button.name == name && button.interactable);

    static Button TopButtonAt(Button button)
    {
        Canvas.ForceUpdateCanvases();
        var rect = (RectTransform)button.transform;
        var pointer = new PointerEventData(EventSystem.current)
        {
            position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center))
        };
        var hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(pointer, hits);
        return hits.Count > 0 ? hits[0].gameObject.GetComponentInParent<Button>() : null;
    }

    static IEnumerator EnterCampaign(bool standard = false)
    {
        bool hadPreset = PlayerPrefs.HasKey("StandardCampaign");
        int oldPreset = PlayerPrefs.GetInt("StandardCampaign");
        PlayerPrefs.SetInt("StandardCampaign", standard ? 1 : 0);
        yield return SceneManager.LoadSceneAsync("MainMenu");
        var menu = Find("MainMenuUI");
        Assert.That(menu, Is.Not.Null);
        var play = (Button)menu.GetType().GetField("playButton").GetValue(menu);
        yield return WaitUntil(() => TopButtonAt(play) == play, "New Game receives pointer clicks");
        if (CaptureFrames && !menuCaptured)
        {
            var preview = new GameObject("Menu preview").AddComponent<Camera>();
            preview.enabled = false;
            preview.clearFlags = CameraClearFlags.SolidColor;
            preview.backgroundColor = Color.black;
            preview.cullingMask = 1 << play.gameObject.layer;
            try
            {
                CaptureFrame(preview, play.GetComponentInParent<Canvas>().rootCanvas, "title", 1280, 720);
                menuCaptured = true;
            }
            finally { Object.Destroy(preview.gameObject); }
        }
        Click(play);
        if (hadPreset) PlayerPrefs.SetInt("StandardCampaign", oldPreset);
        else PlayerPrefs.DeleteKey("StandardCampaign");
        // Skip the opening through the same public action used by the cinematic HUD.
        yield return WaitUntil(() => Find("CutsceneManager") != null &&
            (bool)Read(Find("CutsceneManager"), "IsPlaying"), "Opening cinematic", 25f);
        Call(Find("CutsceneManager"), "Skip");
        yield return WaitUntil(() => Manager != null && ButtonNamed("Continue") != null, "Prologue button");
        var continueButton = ButtonNamed("Continue");
        yield return WaitUntil(() => TopButtonAt(continueButton) == continueButton,
            "The prologue receives clicks above the gameplay HUD");
        Click(continueButton);
        yield return WaitUntil(() => State == "NightScavenging" && (bool)Read(Manager, "IsWorldAvailable"), "The initial night");
    }

    static void Click(Button button) => ExecuteEvents.Execute(button.gameObject,
        new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);

    static IEnumerator ReachService(Action onMarket = null, bool grind = false)
    {
        int day = (int)Read(Manager, "Day");
        Call(Manager, "AdvancePhase");
        if (day == 4)
        {
            yield return WaitUntil(() => State == "MorningPreparation" && ButtonNamed("Continue") != null,
                "Day 4 grinder scene");
            var story = Find("StoryManager");
            Assert.That(Read(story, "StoryBatchAvailable"), Is.False, "The batch is locked until the grinder scene");
            ButtonNamed("Continue").onClick.Invoke();
            Assert.That(Read(Manager, "IsWorldAvailable"), Is.False, "Morning remains paused for the market");
        }

        yield return WaitUntil(() => Find("ShopUI") != null && (bool)Read(Find("ShopUI"), "IsShopping"), "Morning market");
        if (day == 4)
            Assert.That(Read(Find("StoryManager"), "StoryBatchAvailable"), Is.True, "The grinder scene unlocks the batch");
        if (CaptureFrames && onMarket != null)
            yield return new WaitForSecondsRealtime(.35f);
        onMarket?.Invoke();
        Call(Find("ShopUI"), "OnContinuePressed");
        yield return WaitUntil(() => State == "MorningPreparation" && (bool)Read(Manager, "IsWorldAvailable"), "Preparation");
        if (grind)
        {
            var story = Find("StoryManager");
            var entrance = (Component)Read(Manager, "Freezer");
            Assert.That(entrance, Is.Not.Null);
            var grinder = (Component)Field(entrance, "grinder");
            var visitor = (Component)Find("PlayerController");
            var before = (float)Read(story, "Paranoia");
            Assert.That(Read(story, "BatchesRemaining"), Is.EqualTo(4));
            Call(entrance, "Interact", visitor);
            yield return new WaitForFixedUpdate();
            Assert.That(Read(entrance, "Inside"), Is.True);
            Assert.That(Vector3.Distance(visitor.transform.position, ((Transform)Field(entrance,"interior")).position), Is.LessThan(1));
            Call(grinder, "Interact", visitor);
            Assert.That(Read(grinder, "Loaded"), Is.True);
            Call(grinder, "Interact", visitor);
            Call(grinder, "Interact", visitor);
            Assert.That(Read(grinder, "Grinding"), Is.True);
            ScreenCapture.CaptureScreenshot("Logs/cold-room.png");
            yield return WaitUntil(() => (bool)Call(story, "HasFlag", "batch_processed"), "Day 4 grinder");
            Assert.That(Read(story, "BatchesRemaining"), Is.EqualTo(3));
            Assert.That(Read(story, "Paranoia"), Is.EqualTo(Mathf.Min(100, before + 15)));
            Assert.That(((IList)Field(Economy, "inventory")).Cast<object>()
                .Count(stack => Field(Read(stack, "Portion"), "source").ToString() == "Story"), Is.EqualTo(1));
        }
        Call(Manager, "AdvancePhase");
        if (grind) Assert.That(Read(Read(Manager,"Freezer"), "Inside"), Is.False);
        yield return WaitUntil(() => State == "RestaurantOpen" && (bool)Read(Manager, "IsWorldAvailable"), "Restaurant service");
    }

    [UnityTest]
    public IEnumerator NewGameSpawnsPlayerAndResetsOnReturningToMenu()
    {
        yield return EnterCampaign();
        Assert.That(Find("PlayerController"), Is.Not.Null);
        Assert.That(Find("Dumpster"), Is.Not.Null);
        Assert.That(Read(Manager, "Day"), Is.EqualTo(1));
        Assert.That(Read(Economy, "Money"), Is.EqualTo(100));
        Call(Economy, "EarnMoney", 80);
        yield return EnterCampaign();
        Assert.That(Read(Manager, "Day"), Is.EqualTo(1));
        Assert.That(Read(Economy, "Money"), Is.EqualTo(100));
    }

    [UnityTest]
    public IEnumerator NotebookPagesStayReadableAndLongStockListsScroll()
    {
        var previousSettings = InputSystem.settings;
        var settings = Object.Instantiate(previousSettings);
        settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
        settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
        InputSystem.settings = settings;
        var keyboard = InputSystem.AddDevice<Keyboard>();
        var mouse = InputSystem.AddDevice<Mouse>();
        try
        {
            yield return EnterCampaign();
            var input = ((Component)Find("PlayerController")).GetComponent<PlayerInput>();
            input.neverAutoSwitchControlSchemes = true;
            input.SwitchCurrentControlScheme("Keyboard&Mouse", keyboard, mouse);
            keyboard.MakeCurrent();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.R));
            yield return WaitUntil(() => GameObject.Find("NotebookPanel") != null, "R opens the recipe book");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;

            var panel = GameObject.Find("NotebookPanel");
            var scroll = panel.GetComponentInChildren<ScrollRect>();
            var title = panel.transform.Find("Title").GetComponent<TMP_Text>();
            var entries = scroll.content.GetComponent<TMP_Text>();
            Assert.That(panel.GetComponent<Image>().color.a, Is.EqualTo(1f));
            Assert.That(scroll.viewport.GetComponent<RectMask2D>(), Is.Not.Null);
            CheckLayout(Camera.main, "recipe-book", title, scroll.viewport);
            Assert.That(title.text, Is.EqualTo("RECIPE BOOK"));
            Assert.That(entries.text, Does.Contain("Passata (Boil)").And.Contain("Day 4+"));
            Assert.That(Time.timeScale, Is.Zero);

            var inventory = (IList)Field(Economy, "inventory");
            object firstStack = inventory[0];
            for (int i = 0; i < 24; i++) inventory.Add(firstStack);

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Tab));
            yield return WaitUntil(() => title.text == "INVENTORY", "Tab switches to inventory");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            Canvas.ForceUpdateCanvases();

            CheckLayout(Camera.main, "inventory", title, scroll.viewport);
            Assert.That(entries.text, Does.Contain("Salvage"));
            Assert.That(scroll.content.rect.height, Is.GreaterThan(scroll.viewport.rect.height));
            Assert.That(scroll.verticalNormalizedPosition, Is.EqualTo(1f).Within(0.001f));
            scroll.OnScroll(new PointerEventData(EventSystem.current) { scrollDelta = Vector2.down });
            Assert.That(scroll.verticalNormalizedPosition, Is.LessThan(1f));

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.R));
            yield return WaitUntil(() => title.text == "RECIPE BOOK", "R switches back to recipes");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            Assert.That(scroll.content.anchoredPosition.y, Is.EqualTo(0f).Within(0.01f));

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
            yield return WaitUntil(() => !panel.activeInHierarchy, "Escape closes the notebook");
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }
        finally
        {
            InputSystem.RemoveDevice(keyboard);
            InputSystem.RemoveDevice(mouse);
            InputSystem.settings = previousSettings;
            Object.Destroy(settings);
        }
    }

    [UnityTest]
    public IEnumerator GameKeyboardMovesPlayerAndControlsPauseCrouchAndLight()
    {
        var previousSettings = InputSystem.settings;
        var testSettings = Object.Instantiate(previousSettings);
        testSettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
        testSettings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
        InputSystem.settings = testSettings;
        var keyboard = InputSystem.AddDevice<Keyboard>();
        var mouse = InputSystem.AddDevice<Mouse>();
        bool hadPreset = PlayerPrefs.HasKey("StandardCampaign");
        int preset = PlayerPrefs.GetInt("StandardCampaign");
        PlayerPrefs.SetInt("StandardCampaign", 0);
        try
        {
            yield return EnterCampaign();
            var player = (Component)Find("PlayerController");
            var input = player.GetComponent<PlayerInput>();
            input.neverAutoSwitchControlSchemes = true;
            input.SwitchCurrentControlScheme("Keyboard&Mouse", keyboard, mouse);
            keyboard.MakeCurrent();
            var origin = player.transform.position;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.LeftShift));
            yield return WaitUntil(() => (bool)Read(player, "IsSprinting"), "Sprint input");
            yield return WaitUntil(() => (float)Read(player, "Stamina") < 0.99f
                && (player.transform.position - origin).sqrMagnitude > 0.001f, "Sprint moves the player and drains stamina");

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.C, Key.G));
            var flashlight = Find("FlashlightController");
            yield return WaitUntil(() => (bool)Read(player, "IsSneaking") && (bool)Read(flashlight, "IsOn"),
                "Crouch and flashlight keyboard input");
            yield return WaitUntil(() => (float)Read(flashlight, "BatteryPercent") < 0.99f, "Battery drains");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
            yield return WaitUntil(() => Time.timeScale == 0f && ButtonNamed("Resume") != null, "Escape pauses");
            float stopped = (float)Field(Manager, "phaseTimer");
            yield return new WaitForSecondsRealtime(0.15f);
            Assert.That(Field(Manager, "phaseTimer"), Is.EqualTo(stopped));
            CapturePanel(ButtonNamed("Resume"), "pause");
            if (CaptureFrames)
            {
                var pause = ButtonNamed("Resume").GetComponentInParent<Canvas>().rootCanvas;
                Click(pause.GetComponentsInChildren<Button>().Single(b => b.name == "Settings"));
                yield return null;
                CapturePanel(pause, "settings");
                Call(Find("AutoPauseMenu"), "CloseSettings");
            }
            Click(ButtonNamed("Resume"));
            yield return WaitUntil(() => Time.timeScale == 1f, "Resume releases the modal");
        }
        finally
        {
            InputSystem.RemoveDevice(keyboard);
            InputSystem.RemoveDevice(mouse);
            InputSystem.settings = previousSettings;
            Object.Destroy(testSettings);
            if (hadPreset) PlayerPrefs.SetInt("StandardCampaign", preset);
            else PlayerPrefs.DeleteKey("StandardCampaign");
        }
    }

    [UnityTest]
    public IEnumerator ThreeWindowOrdersCookAndPayThroughTheRealDeliveryCounter()
    {
        yield return EnterCampaign();
        yield return ReachService();
        var recipes = new HashSet<string>();
        for (int order = 0; order < 3; order++)
            yield return CookAndServeNext(recipes, spawnDuringReaction: order == 0);
        Assert.That(recipes, Is.EquivalentTo(new[] { "Burger", "Salad", "Vodka" }));
        Assert.That(Read(Find("StoryManager"), "CustomersServed"), Is.EqualTo(3));
        Assert.That(Field(Find("RestaurantReputation"), "reputation"), Is.EqualTo(62f));
    }

    [UnityTest]
    public IEnumerator MarketSeparatesSpoiledStockAndShowsThePriceBeforeBuying()
    {
        yield return EnterCampaign();
        var tomato = Resources.Load("Ingredients/Ing_Tomato_Fresh", Game("IngredientData"));
        var rottenTomato = Resources.Load("Ingredients/Ing_Tomato_Poisonous", Game("IngredientData"));
        Assert.That(tomato, Is.Not.Null);
        Assert.That(rottenTomato, Is.Not.Null);
        var add = Economy.GetType().GetMethod("AddIngredient", new[] { Game("IngredientData") });
        add.Invoke(Economy, new object[] { tomato });
        add.Invoke(Economy, new object[] { rottenTomato });

        yield return ReachService(() =>
        {
            var shop = (Component)Find("ShopUI");
            Button FindButton(string name) => shop.GetComponentsInChildren<Button>().Single(button => button.name == name);
            Transform FindRow(string name) => shop.GetComponentsInChildren<RectTransform>().Single(row => row.name == name);
            string Label(Component root, string name) =>
                root.GetComponentsInChildren<TMP_Text>().Single(label => label.name == name).text;
            string[] TomatoConditions() => shop.GetComponentsInChildren<RectTransform>()
                .Where(row => row.name == "StockCard_Tomato").Select(row => Label(row, "Condition")).ToArray();

            var usable = FindButton("UsableStock");
            var unsafeStock = FindButton("UnsafeStock");
            CheckLayout(Camera.main, "market", usable, unsafeStock, FindButton("IncreaseQuantity"),
                FindButton("DecreaseQuantity"), FindRow("MoneyValue"), FindRow("QuantityValue"));
            var marketTomato = FindRow("MarketCard_Tomato");
            var buy = marketTomato.GetComponentInChildren<Button>();
            int price = 5;
            int startingCash = (int)Read(Economy, "Money");
            int usableTomatoes = (int)Call(Economy, "GetIngredientCount", tomato);

            Assert.That(TomatoConditions(), Is.Not.Empty);
            Assert.That(TomatoConditions().All(condition => !condition.Contains("Contaminated")), Is.True);
            Assert.That(Label(marketTomato, "Stock"), Is.EqualTo($"Usable in stock: {usableTomatoes}"));
            Click(unsafeStock);
            Assert.That(Label(FindRow("StockCard_Tomato"), "Condition"), Is.EqualTo("Rotten + Contaminated"));
            Assert.That(Label(unsafeStock, "Label"), Is.EqualTo("Unsafe  (1)"));
            Assert.That(Label(marketTomato, "Stock"), Is.EqualTo($"Usable in stock: {usableTomatoes}"));

            Click(FindButton("IncreaseQuantity"));
            Assert.That(Label(marketTomato, "UnitPrice"), Is.EqualTo($"${price} each"));
            Assert.That(Label(buy, "Label"), Is.EqualTo($"Buy 2 / ${price * 2}"));
            Click(buy);
            Assert.That(Read(Economy, "Money"), Is.EqualTo(startingCash - price * 2));
            Assert.That(Label(marketTomato, "Stock"), Is.EqualTo($"Usable in stock: {usableTomatoes + 2}"));
            Assert.That(Label(FindRow("StockCard_Tomato"), "Condition"), Is.EqualTo("Rotten + Contaminated"));

            int remaining = (int)Read(Economy, "Money");
            Assert.That(Call(Economy, "SpendMoney", remaining), Is.True);
            Click(FindButton("DecreaseQuantity"));
            Assert.That(buy.interactable, Is.False);
            Assert.That(Label(buy, "Label"), Does.Contain($"short ${price}"));
            Click(usable);
            Assert.That(TomatoConditions(), Is.Not.Empty);
            Assert.That(TomatoConditions().All(condition => !condition.Contains("Contaminated")), Is.True);
        });
    }

    [UnityTest]
    public IEnumerator PastaPassataAndVodkaKeepTheirSizeAndOrientation()
    {
        yield return EnterCampaign();
        yield return ReachService();
        var player = (Component)Find("PlayerController");
        var hand = (Transform)Field(player, "holdAnchor");
        var counter = Object.FindObjectsByType(Game("Countertop"), FindObjectsSortMode.None).OfType<Component>()
            .First(item => Field(item, "itemAnchor") != null && Field(item, "storedPlate") == null);
        var boiler = Object.FindObjectsByType(Game("CookingStation"), FindObjectsSortMode.None).OfType<Component>()
            .Single(station => Field(station, "stationType").ToString() == "Boil");
        foreach (var name in new[] { "Pasta", "Passata", "Vodka" })
        {
            var ingredient = Resources.Load("Ingredients/Ing_" + name, Game("IngredientData"));
            var portion = Activator.CreateInstance(Game("IngredientPortion"), ingredient,
                Enum.ToObject(Game("IngredientSource"), 0));
            string visualName = ((GameObject)Field(ingredient, "modelPrefab")).name + "(Clone)";

            void CheckPosition(Transform anchor, float height)
            {
                var visual = anchor.Find(visualName);
                Assert.That(visual, Is.Not.Null, name);
                Assert.That(Vector3.Dot(visual.TransformVector(Vector3.up).normalized, Vector3.up),
                    Is.GreaterThan(0.999f), name);
                var bounds = visual.GetComponent<Renderer>().bounds;
                Assert.That(bounds.size.x, Is.InRange(0.14f, 0.48f), name);
                if (name == "Vodka")
                    Assert.That(bounds.size.y, Is.InRange(0.34f, 0.45f), "The bottle keeps its world height");
                Assert.That(bounds.min.y, Is.EqualTo(anchor.position.y + height).Within(0.02f), name);
            }

            Assert.That(Call(player, "TryReceiveIngredient", portion), Is.True);
            CheckPosition(hand, 0.025f);
            Call(counter, "Interact", player);
            CheckPosition((Transform)Field(counter, "itemAnchor"), 0f);
            Call(counter, "Interact", player);
            if (name == "Vodka")
            {
                CheckPosition(hand, 0.025f);
                Call(player, "TakePortion");
                yield return null;
                continue;
            }
            Call(boiler, "Interact", player);
            yield return new WaitForSeconds(0.18f);
            CheckPosition((Transform)Field(boiler, "itemAnchor"), 0f);
            Call(boiler, "ClearSlot");
            yield return null;
        }
    }

    [UnityTest]
    public IEnumerator AllSixDishesStayAboveThePlateOnTheCounterAndInHand()
    {
        yield return EnterCampaign();
        yield return ReachService();
        var player = (Component)Find("PlayerController");
        var dispenser = Find("PlateDispenser");
        var prefab = (Component)Read(dispenser, "PlatePrefab");
        var counter = Object.FindObjectsByType(Game("Countertop"), FindObjectsSortMode.None).OfType<Component>()
            .First(item => Field(item, "itemAnchor") != null);
        var anchor = (Transform)Field(counter, "itemAnchor");
        var recipes = ((IList)Field(Find("RecipeManager"), "allRecipes")).Cast<object>().ToArray();
        Assert.That(recipes, Has.Length.EqualTo(6));

        object Portion(string name, bool prepared)
        {
            var ingredient = Resources.Load("Ingredients/Ing_" + name + "_Fresh", Game("IngredientData"))
                ?? Resources.Load("Ingredients/Ing_" + name, Game("IngredientData"));
            Assert.That(ingredient, Is.Not.Null, name);
            var portion = Activator.CreateInstance(Game("IngredientPortion"), ingredient,
                Enum.ToObject(Game("IngredientSource"), 0));
            if (prepared) portion.GetType().GetField("processed").SetValue(portion, Field(ingredient, "requiredProcess"));
            return portion;
        }

        foreach (var recipe in recipes)
        {
            var model = (GameObject)Field(recipe, "platedModel");
            Assert.That(model, Is.Not.Null, (string)Field(recipe, "recipeName"));
            var plate = Object.Instantiate(prefab, anchor.position, anchor.rotation);
            string[] required = (string[])Field(recipe, "requiredIngredientNames");
            string visualName = model.name + "(Clone)";
            if (required.Length > 1)
            {
                Assert.That(Call(plate, "TryAddIngredient", Portion(required[0], true)), Is.True);
                Assert.That(plate.transform.Find(visualName), Is.Null, recipe.ToString());
                Call(plate, "Clear");
            }

            foreach (var name in required)
                Assert.That(Call(plate, "TryAddIngredient", Portion(name, true)), Is.True, name);

            var food = plate.transform.Find(visualName);
            var dishRenderer = food.GetComponent<Renderer>();
            var plateRenderer = plate.GetComponent<Renderer>();
            Assert.That(dishRenderer.sharedMaterials.All(material => material != null), Is.True);

            void CheckPose(string location)
            {
                string description = $"{recipe} {location}";
                Assert.That(Vector3.Dot(plate.transform.TransformVector(Vector3.forward).normalized,
                    Vector3.up), Is.GreaterThan(0.999f), description);
                Assert.That(Vector3.Dot(food.TransformVector(Vector3.up).normalized, Vector3.up),
                    Is.GreaterThan(0.999f), description);
                Assert.That(dishRenderer.bounds.min.y, Is.EqualTo(plateRenderer.bounds.max.y).Within(0.02f), description);
                Assert.That(dishRenderer.bounds.size.x, Is.LessThan(plateRenderer.bounds.size.x), description);
                Assert.That(dishRenderer.bounds.size.z, Is.LessThan(plateRenderer.bounds.size.z), description);
                Assert.That(plateRenderer.forceRenderingOff, Is.False);
            }

            CheckPose("on counter");
            Assert.That(Call(player, "TryGivePlate", plate), Is.True);
            CheckPose("in hand");
            Assert.That(Call(player, "TryPlaceHeldPlate", counter, anchor), Is.True);
            CheckPose("returned to counter");

            Call(plate, "Clear");
            Assert.That(food.gameObject.activeSelf, Is.False);
            Call(plate, "Remove");
            yield return null;
        }
    }

    [UnityTest]
    [Timeout(300000)]
    public IEnumerator TenOrdersDuringOneShiftDoNotAccumulatePlatesOrDuplicatePayments()
    {
        yield return EnterCampaign();
        yield return ReachService(() =>
        {
            Call(Economy, "EarnMoney", 300);
            Restock(8);
        });
        Manager.GetType().GetField("phaseTimer").SetValue(Manager, 360f);
        int initialPlates = Object.FindObjectsByType(Game("Plate"), FindObjectsSortMode.None).Length;
        for (int order = 0; order < 10; order++)
        {
            yield return CookAndServeNext();
            Assert.That(Object.FindObjectsByType(Game("Plate"), FindObjectsSortMode.None).Length, Is.EqualTo(initialPlates));
        }
        Assert.That(Read(Find("StoryManager"), "CustomersServed"), Is.EqualTo(10));
    }

    [UnityTest]
    public IEnumerator DispenserKeyboardReturnAndPausedSummaryUseTheRealScene()
    {
        var previous = InputSystem.settings;
        var settings = Object.Instantiate(previous);
        settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
        settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
        InputSystem.settings = settings;
        var keyboard = InputSystem.AddDevice<Keyboard>();
        var mouse = InputSystem.AddDevice<Mouse>();
        try
        {
            yield return EnterCampaign();
            yield return ReachService();
            var player = (Component)Find("PlayerController");
            var input = player.GetComponent<PlayerInput>();
            input.neverAutoSwitchControlSchemes = true;
            input.SwitchCurrentControlScheme("Keyboard&Mouse", keyboard, mouse);
            keyboard.MakeCurrent();
            var dispenser = (Component)Find("PlateDispenser");
            Assert.That(Call(dispenser, "CanInteract", player), Is.False, "The dispenser is out of range at the day spawn");
            PositionAtDispenser(player, dispenser);
            yield return WaitUntil(() => (string)Read(player, "CurrentPrompt") == "E  Take clean plate", "Dispenser prompt");
#if UNITY_EDITOR
            ScreenCapture.CaptureScreenshot("Logs/stabilization-plate-dispenser.png");
            yield return null;
#endif
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
            yield return WaitUntil(() => Read(player, "HeldPlate") is Object plate && plate != null, "E takes a clean plate");
            var held = (Object)Read(player, "HeldPlate");
            Assert.That(Read(player, "HeldIngredient"), Is.Null);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            Call(Find("DeliveryCounter"), "Interact", player);
            Assert.That(Read(player, "HeldPlate"), Is.SameAs(held), "No order or an empty dish preserves the plate");
            yield return WaitUntil(() => (string)Read(player, "CurrentPrompt") == "E  Return empty plate", "Return prompt");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
            yield return WaitUntil(() => Read(player, "HeldPlate") == null, "E returns the empty plate");
            yield return null;
            Assert.That(held == null, Is.True);

            var inventory = (IList)Field(Economy, "inventory");
            object stack = inventory.Cast<object>().First();
            var definition = (Object)Field(stack, "ingredient");
            int CountDefinition() => inventory.Cast<object>().Where(item => Equals(Field(item, "ingredient"), definition))
                .Sum(item => (int)Field(item, "amount"));
            int before = CountDefinition();
            Call(Find("IngredientCabinet"), "Interact", player);
            Call(Find("IngredientSelectUI"), "OnSelect", stack);
            yield return null;
            Assert.That(Read(player, "CurrentPrompt"), Is.Not.EqualTo("E  Take clean plate"));
            Call(dispenser, "Interact", player);
            Assert.That(Read(player, "HeldIngredient"), Is.SameAs(definition));
            Assert.That(Read(player, "HeldPlate"), Is.Null);
            var portion = Call(player, "TakePortion");
            var plateWithFood = EquipFromDispenser(player);
            Assert.That(Call(plateWithFood, "TryAddIngredient", portion), Is.True);
            Call(dispenser, "Interact", player);
            Assert.That(Read(player, "HeldPlate"), Is.SameAs(plateWithFood));
            Assert.That(((ICollection)Read(plateWithFood, "Contents")).Count, Is.EqualTo(1));

            var temporaryAssembly = new GameObject("Test assembly table");
            var assembly = temporaryAssembly.AddComponent(Game("AssemblyStation"));
            Call(assembly, "Interact", player);
            Assert.That(Read(assembly, "PlateOnStation"), Is.SameAs(plateWithFood));
            Assert.That(Call(player, "TryGivePlate", plateWithFood), Is.False);
            Call(plateWithFood, "Interact", player);
            Assert.That(Read(player, "HeldPlate"), Is.Null);
            Call(assembly, "Interact", player);
            Assert.That(Read(assembly, "PlateOnStation"), Is.Null);
            Call(assembly, "Interact", player);

            Call(Manager, "AdvancePhase");
            yield return WaitUntil(() => ButtonNamed("Summary Continue") != null, "Day summary opened");
            Assert.That(CountDefinition(), Is.EqualTo(before), "Closing the day returns the plated portion exactly once");
            Assert.That(Read(assembly, "PlateOnStation"), Is.Null);
            Object.Destroy(temporaryAssembly);
            var button = ButtonNamed("Summary Continue");
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(button.gameObject));
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
            yield return null;
            yield return null;
            Assert.That(ButtonNamed("Resume"), Is.Null);
            Assert.That(Time.timeScale, Is.Zero);
#if UNITY_EDITOR
            var details = ButtonNamed("Summary Details");
            Assert.That(TopButtonAt(details), Is.SameAs(details));
            Assert.That(GameObject.Find("Sales breakdown"), Is.Null);
            Click(details);
            Assert.That(GameObject.Find("Sales breakdown"), Is.Not.Null);
            Assert.That(TopButtonAt(button), Is.SameAs(button));
            CheckLayout(Camera.main, "accounts", details, button, GameObject.Find("Sales breakdown").transform);
            Click(details);
            Assert.That(GameObject.Find("Sales breakdown"), Is.Null);
            ScreenCapture.CaptureScreenshot("Logs/stabilization-day-summary.png");
            var ledger = button.transform.parent;
            CheckLayout(Camera.main, "shift", details, button, ledger.Find("Day"), ledger.Find("Days remaining"),
                ledger.Find("Shift totals/Funding status"));
            yield return null;
#endif
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            EventSystem.current.SetSelectedGameObject(null);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Enter));
            yield return WaitUntil(() => ButtonNamed("Summary Continue") == null, "Enter works even after the paper loses selection");
            Assert.That(Time.timeScale, Is.Zero, "The campaign still owns the modal for the next briefing");
            yield return WaitUntil(() => ButtonNamed("Continue") != null, "Day 2 briefing");
            Click(ButtonNamed("Continue"));
            yield return WaitUntil(() => (bool)Read(Manager, "IsWorldAvailable") && State == "NightScavenging", "Day 2 night");
            Assert.That(Read(Manager, "Day"), Is.EqualTo(2));
        }
        finally
        {
            InputSystem.RemoveDevice(keyboard);
            InputSystem.RemoveDevice(mouse);
            InputSystem.settings = previous;
            Object.Destroy(settings);
        }
    }

    [UnityTest]
    public IEnumerator CookingLoopKeepsItsSourceUnderLoadAndStopsAtDayClose()
    {
        yield return EnterCampaign();
        yield return ReachService();
        var player = Find("PlayerController");
        var inventory = (IList)Field(Economy, "inventory");
        var raw = inventory.Cast<object>().First(stack =>
            Field(Field(stack, "ingredient"), "requiredProcess").ToString() == "Fry");
        var fryer = Object.FindObjectsByType(Game("CookingStation"), FindObjectsSortMode.None)
            .Single(station => Field(station, "stationType").ToString() == "Fry");
        Call(Find("IngredientCabinet"), "Interact", player);
        Call(Find("IngredientSelectUI"), "OnSelect", raw);
        Call(fryer, "Interact", player);
        Assert.That(Read(fryer, "IsCooking"), Is.True);

        var audio = (Component)Find("AudioManager");
        var loop = audio.GetComponentsInChildren<AudioSource>().Single(source =>
            source.loop && source.gameObject.name.StartsWith("SFX_Source_"));
        var clip = loop.clip;
        Assert.That(clip.name, Is.EqualTo("Skillet"));
        string[] cueKeys = { "day_start", "night_start", "customer_arrive", "cook_done", "warning" };
        var signals = cueKeys.Select(key => (AudioClip)Call(audio, "Cue", key)).ToArray();
        Assert.That(signals.All(signal => signal != null), Is.True);
        Assert.That(signals.Distinct().Count(), Is.EqualTo(cueKeys.Length),
            "Service, danger and time of day each have a distinct audible signal");
        var modal = Game("ModalPause");
        modal.GetMethod("Acquire").Invoke(null, new object[] { fryer });
        try
        {
            yield return null;
            Assert.That(loop.isPlaying, Is.False, "A modal pauses frying");
            Assert.That(loop.clip, Is.SameAs(clip));
        }
        finally
        {
            modal.GetMethod("Release").Invoke(null, new object[] { fryer });
        }
        yield return null;
        Assert.That(loop.isPlaying, Is.True, "Frying resumes without a new station interaction");
        for (int cue = 0; cue < 32; cue++) Call(audio, "Play", "plate_pickup");
        Assert.That(loop.clip, Is.SameAs(clip));
        Assert.That(loop.loop, Is.True);
        Call(audio, "SetSfxVolume", 0f);
        Assert.That(loop.volume, Is.Zero);
        Call(audio, "SetSfxVolume", 0.5f);
        Assert.That(loop.volume, Is.GreaterThan(0f));
#if UNITY_EDITOR
        LogAssert.Expect(LogType.Warning, "Missing audio cue: demo_test_missing_cue");
#endif
        Call(audio, "Play", "demo_test_missing_cue");
        Call(audio, "Play", "demo_test_missing_cue");
        Call(Manager, "AdvancePhase");
        yield return WaitUntil(() => ButtonNamed("Summary Continue") != null, "Day summary while closing an active station");
        Assert.That(Read(fryer, "IsCooking"), Is.False);
        Assert.That(loop.loop, Is.False);
        Assert.That(loop.clip, Is.Null);
        Assert.That(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Count(item => item.isActiveAndEnabled),
            Is.EqualTo(1));
    }

    static Object EquipFromDispenser(Object player)
    {
        var dispenser = (Component)Find("PlateDispenser");
        Assert.That(dispenser, Is.Not.Null);
        var stack = (Transform)Read(dispenser, "VisualStackRoot");
        Assert.That(stack.GetComponentsInChildren(Game("Plate")), Is.Empty);
        Assert.That(stack.GetComponentsInChildren<Collider>(), Is.Empty);
        Assert.That(stack.GetComponentsInChildren<Rigidbody>(), Is.Empty);
        PositionAtDispenser((Component)player, dispenser);
        Call(dispenser, "Interact", player);
        var plate = (Object)Read(player, "HeldPlate");
        Assert.That(plate, Is.Not.Null, "The real dispenser supplies a plate within interaction range");
        Assert.That(((ICollection)Read(plate, "Contents")).Count, Is.Zero);
        Assert.That(((Component)plate).GetComponentsInChildren<Collider>().All(collider => !collider.enabled), Is.True);
        return plate;
    }

    static void PositionAtDispenser(Component player, Component dispenser)
    {
        Vector3 target = dispenser.transform.position;
        Vector3 position = new Vector3(target.x, 0.49f, target.z - 1.05f);
        var body = player.GetComponent<Rigidbody>();
        body.position = position;
        body.rotation = Quaternion.identity;
        player.transform.SetPositionAndRotation(position, Quaternion.identity);
        Call(player, "ResetPhaseInput");
        Physics.SyncTransforms();
    }

    static IEnumerator CookAndServeNext(HashSet<string> recipes = null, bool spawnDuringReaction = false,
        bool contaminated = false, bool reserve = false)
    {
        var spawner = Find("ClientSpawner");
        yield return WaitUntil(() => Read(spawner, "WindowCustomer") != null, "Customer at serving window", 35f);
        var customer = Read(spawner, "WindowCustomer");
        var recipe = Read(customer, "WantedRecipe");
        bool showOrder = recipes?.Count == 0;
        if (showOrder)
        {
            yield return null;
            var hud = GameObject.Find("Debt HUD").GetComponent<Canvas>();
            CheckLayout(Camera.main, "service", hud.transform.Find("Service clock"), hud.transform.Find("Window order"));
            var phase = hud.transform.Find("Service clock/Day and phase").GetComponent<TMP_Text>();
            phase.ForceMeshUpdate();
            Assert.That(phase.text, Does.Contain("SERVICE"));
            Assert.That(phase.isTextTruncated, Is.False, "Full service phase must fit the clock");
        }
        recipes?.Add((string)Field(recipe, "recipeName"));
        var names = (string[])Field(recipe, "requiredIngredientNames");
        var stationType = Game("CookingStation");
        var player = Find("PlayerController");
        var plate = EquipFromDispenser(player);
        var prepCounter = Object.FindObjectsByType(Game("Countertop"), FindObjectsSortMode.None)
            .First(counter => (Object)Field(counter, "storedPlate") == null);
        Call(prepCounter, "Interact", player);
        Assert.That(Field(prepCounter, "storedPlate"), Is.SameAs(plate));
        Assert.That(Read(player, "HeldPlate"), Is.Null);
        var economy = Economy;
        var cabinet = Find("IngredientCabinet");
        for (int index = 0; index < names.Length; index++)
        {
            string name = names[index];
            var inventory = (IList)Field(economy, "inventory");
            var stack = inventory.Cast<object>().Where(item => (string)Field(Field(item, "ingredient"), "ingredientName") == name
                && (reserve && name == "Patty" ? Field(Read(item, "Portion"), "source").ToString() == "Story"
                    : !(bool)Read(Read(item, "Portion"), "IsUnsafe")))
                .OrderByDescending(item => (int)Field(Read(item, "Portion"), "freshness")).FirstOrDefault();
            Assert.That(stack, Is.Not.Null, $"Usable {name} in the cupboard");
            var definition = Field(stack, "ingredient");
            var required = Field(definition, "requiredProcess");
            Call(cabinet, "Interact", player);
            var cupboard = Find("IngredientSelectUI");
            Assert.That(Read(cupboard, "IsOpen"), Is.True);

            if (showOrder && index == 0)
                CaptureFrame(Camera.main, GameObject.Find("IngSelectCanvas").GetComponent<Canvas>(), "pantry", 1280, 720);
            Call(cupboard, "OnSelect", stack);
            Assert.That(Read(player, "HeldIngredient"), Is.SameAs(definition));
            if (contaminated && name == "Patty")
            {
                var portion = Call(player, "TakePortion");
                portion.GetType().GetField("contamination").SetValue(portion, 100);
                player.GetType().GetMethod("GiveIngredient", new[] { Game("IngredientPortion") })
                    .Invoke(player, new[] { portion });
            }
            if (Convert.ToInt32(required) != 0)
            {
                var station = Object.FindObjectsByType(stationType, FindObjectsSortMode.None)
                    .First(item => Equals(Field(item, "stationType"), required));
                Call(station, "Interact", player);
                Assert.That(Read(player, "HeldIngredient"), Is.Null);
                if (required.ToString() == "Chop")
                {
                    Assert.That(Read(station, "State").ToString(), Is.EqualTo("Loaded"));
                    Call(station, "StartManualProcessing", player);
                    Call(station, "AdvanceManualProcessing", player, (float)Field(definition, "processingSeconds"));
                }
                yield return WaitUntil(() => (bool)Read(station, "IsReady"), $"Cooked {name}");
                Call(station, "Interact", player);
            }
            InteractWithPlate(plate, player);
            Assert.That(Read(player, "HeldIngredient") == null, Is.True);
            if (contaminated && index == 0)
            {
                Call(prepCounter, "Interact", player);
                int balance = (int)Read(economy, "Money");
                Call(Find("DeliveryCounter"), "Interact", player);
                float reputation = (float)Field(Find("RestaurantReputation"), "reputation");
                Call(Find("DeliveryCounter"), "Interact", player);
                Assert.That(Field(Find("RestaurantReputation"), "reputation"), Is.EqualTo(reputation));
                Assert.That(Read(economy, "Money"), Is.EqualTo(balance));
                Assert.That(Read(player, "HeldPlate"), Is.SameAs(plate));
                Assert.That(((ICollection)Read(plate, "Contents")).Count, Is.EqualTo(1));
                Call(prepCounter, "Interact", player);
            }
            yield return null;
        }

        InteractWithPlate(plate, player);
        Assert.That(Read(player, "HeldPlate"), Is.SameAs(plate));
        Assert.That(Field(prepCounter, "storedPlate"), Is.Null);
        var delivery = Find("DeliveryCounter");
        int before = (int)Read(economy, "Money");
        var reputationAtSale = (float)Field(Find("RestaurantReputation"), "reputation");
        float patience = (float)Read(customer, "PatiencePercent");
        int tip = contaminated || reserve || patience < 0.5f ? 0 : Field(customer, "profile").ToString() switch
        {
            "Loyal" => 6,
            "Demanding" => 10,
            "Impatient" when patience >= 0.65f => 5,
            _ => 0
        };
        Call(delivery, "Interact", player);
        int after = (int)Read(economy, "Money");
        int expectedPayment = contaminated ? 0 : Mathf.RoundToInt((int)Field(recipe, "basePayment")
            * (1f + Mathf.Clamp((reputationAtSale - 50) / 500f, -0.1f, 0.1f)));
        if (reserve)
        {
            Assert.That(Field(recipe,"recipeName"), Is.EqualTo("Naples ragù"));
            Assert.That(after-before, Is.EqualTo(0).Or.EqualTo(Mathf.RoundToInt((int)Field(recipe, "basePayment") * 1.4f)));
            Assert.That(Call(Find("StoryManager"),"HasFlag","reserve_served"), Is.True);
        }
        else Assert.That(after - before, Is.EqualTo(expectedPayment + tip));
        Assert.That(Read(player, "HeldPlate"), Is.Null);
        Assert.That(((ICollection)Read(plate, "Contents")).Count, Is.Zero);
        Assert.That(((Component)plate).gameObject.activeSelf, Is.False, "Served plate is immediately excluded from interaction");
        if (spawnDuringReaction) Call(spawner, "SpawnClient");
        Call(delivery, "Interact", player);
        Assert.That(Read(economy, "Money"), Is.EqualTo(after));
        yield return null;
        Assert.That(plate == null, Is.True, "Served plate is destroyed at the end of the frame");
    }

    static void InteractWithPlate(Object plate, Object player)
    {
        var counter = ((Component)plate).GetComponentInParent(Game("Countertop"));
        Call(counter != null ? counter : plate, "Interact", player);
    }

    [UnityTest]
    public IEnumerator LivePoliceArrestAndNightAmbienceUseActualSceneSystems()
    {
        yield return EnterCampaign();
        // The transition releases ModalPause after AudioManager.Update on the reveal frame.
        AudioSource[] NightLoops() => Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None)
            .Where(source => source.loop && source.clip != null
                && source.clip.name == "outdoorNightAmbienceClip").ToArray();
        yield return WaitUntil(() => NightLoops().Any(source => source.isPlaying), "Night audio resumes after reveal", 2f);
        var ambience = NightLoops().Single();
        Assert.That(ambience.isPlaying, Is.True, "One copy of the night ambience loop");

        var player = (Component)Find("PlayerController");
        var cop = Object.FindObjectsByType(Game("CopNPC"), FindObjectsSortMode.None).OfType<Component>()
            .OrderBy(item => (item.transform.position - player.transform.position).sqrMagnitude).First();
        var points = (Transform[])Field(cop, "patrolPoints");
        var direction = (points[1].position - points[0].position).normalized;
        cop.transform.rotation = Quaternion.LookRotation(direction);
        var body = player.GetComponent<Rigidbody>();
        Vector3 destination = cop.transform.position + direction * 2.6f;
        destination.y = player.transform.position.y;
        body.position = destination;
        body.linearVelocity = Vector3.zero;
        Physics.SyncTransforms();

        yield return WaitUntil(() => (int)Read(Economy, "Money") == 65, "Police vision drove an actual arrest", 14f);
        Assert.That(Read(Manager, "IsTransitioning"), Is.True);
        yield return null;
        Assert.That(NightLoops(), Is.EqualTo(new[] { ambience }), "Arrest retains only the original ambience");
        Assert.That(ambience.isPlaying, Is.False, "Arrest notice pauses the alley");
    }

    [UnityTest]
    public IEnumerator CorboPatrolsTheKitchenAndContaminatedServiceHasConsequences()
    {
        yield return EnterCampaign();
        Call(Manager, "DebugSetDay", 5);
        yield return ReachService();
        var inspector = (Component)Find("InspectorAI");
        Assert.That(inspector, Is.Not.Null);
        var initial = inspector.transform.position;
        Assert.That(Vector3.Distance(initial, (Vector3)Field(Manager, "daySpawnPosition")), Is.LessThan(2f));
        Assert.That(inspector.GetComponentsInChildren<Renderer>().Length, Is.GreaterThan(0));

        var story = Find("StoryManager");
        float paranoia = (float)Read(story, "Paranoia");
        float reputation = (float)Field(Find("RestaurantReputation"), "reputation");
        yield return CookAndServeNext(contaminated: true);

        Assert.That(Vector3.Distance(initial, inspector.transform.position), Is.GreaterThan(1f));
        Assert.That(Call(story, "HasFlag", "customer_sick"), Is.True);
        Assert.That(Read(story, "Paranoia"), Is.EqualTo(paranoia + 12f));
        Assert.That(Field(Find("RestaurantReputation"), "reputation"), Is.EqualTo(reputation - 16f));
        Assert.That((float)Read(inspector, "SuspicionPercent"), Is.GreaterThan(0f));
    }

    [UnityTest]
    public IEnumerator NightLootIsAwardedOnceAndArrestIsChargedOnce()
    {
        yield return EnterCampaign();
        var player = (Component)Find("PlayerController");
        var dumpsters = Object.FindObjectsByType(Game("Dumpster"), FindObjectsSortMode.None).OfType<Component>();
        foreach (var bin in dumpsters)
        {
            var clean = (IList)bin.GetType().GetField("freshIngredientPool").GetValue(bin);
            var spoiled = (IList)bin.GetType().GetField("spoiledIngredientPool").GetValue(bin);
            Assert.That(clean.Count, Is.GreaterThan(0));
            Assert.That(spoiled.Count, Is.GreaterThan(0));
            Assert.That(clean.Cast<object>().Intersect(spoiled.Cast<object>()), Is.Empty);
        }
        var dumpster = dumpsters.Where(item => Read(item, "Source").ToString() == "Dumpster")
            .OrderBy(item => (item.transform.position - player.transform.position).sqrMagnitude).First();
        var body = player.GetComponent<Rigidbody>();
        var bounds = dumpster.GetComponent<Collider>().bounds;
        body.position = new Vector3(bounds.max.x + 0.5f, player.transform.position.y, bounds.center.z);
        body.linearVelocity = Vector3.zero;
        Physics.SyncTransforms();
        yield return new WaitForFixedUpdate();
        yield return WaitUntil(() => ((string)Read(player, "CurrentPrompt")).Contains("Search dumpster"),
            "Dumpster is reachable via the player's interaction selection");
        var economy = Economy;
        var stock = (IList)economy.GetType().GetField("inventory").GetValue(economy);
        int before = stock.Count;
        Call(player, "TryInteract");
        yield return WaitUntil(() => (bool)dumpster.GetType().GetField("alreadySearched").GetValue(dumpster),
            "A completed dumpster search");
        Assert.That(stock.Count, Is.GreaterThan(before));
        int afterSearch = stock.Count;
        Call(dumpster, "Interact", player);
        Assert.That(stock.Count, Is.EqualTo(afterSearch));

        Call(Manager, "TriggerArrest");
        Call(Manager, "TriggerArrest");
        Assert.That(Read(economy, "Money"), Is.EqualTo(65));
        Assert.That(stock.Count, Is.EqualTo(before));
        ButtonNamed("Continue")?.onClick.Invoke();
    }

    [UnityTest]
    public IEnumerator CorboBribeChargesOnlyOnceAndInsufficientFundsPreservesSuspicion()
    {
        yield return EnterCampaign();
        yield return ReachService();
        var inspectorType = Game("InspectorAI");
        var begin = inspectorType.GetMethod("BeginVisits");
        begin.Invoke(null, new object[] { 5 });
        var inspector = Find("InspectorAI");
        Assert.That(inspector, Is.Not.Null);

        var economy = Economy;
        Call(economy, "SpendMoney", 100);
        Call(inspector, "AddSuspicion", 40f);
        Assert.That(Call(inspector, "TryBribe"), Is.False);
        Assert.That(Read(inspector, "SuspicionPercent"), Is.EqualTo(0.4f).Within(0.01f));
        Call(economy, "EarnMoney", 100);
        Assert.That(Call(inspector, "TryBribe"), Is.True);
        Assert.That(Call(inspector, "TryBribe"), Is.False);
        Assert.That(Read(economy, "Money"), Is.EqualTo(50));
    }

    [UnityTest]
    public IEnumerator GamepadMovementNormalizesDiagonalsAndClearsHeldInputOnPause()
    {
        var previous = InputSystem.settings;
        var settings = Object.Instantiate(previous);
        settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
        settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
        InputSystem.settings = settings;
        var pad = InputSystem.AddDevice<Gamepad>();
        try
        {
            yield return EnterCampaign();
            foreach (var officer in Object.FindObjectsByType(Game("CopNPC"), FindObjectsSortMode.None).OfType<Component>())
                officer.gameObject.SetActive(false);

            var player = (Component)Find("PlayerController");
            var input = player.GetComponent<PlayerInput>();
            input.neverAutoSwitchControlSchemes = true;
            input.SwitchCurrentControlScheme("Gamepad", pad);
            Teleport(player, new Vector3(21.1f, 0.52f, -31.4f), Quaternion.identity, true);
            var diagonal = new GamepadState { leftStick = new Vector2(0.7071f, 0.7071f) };
            InputSystem.QueueStateEvent(pad, diagonal);
            yield return WaitUntil(() => ((Vector3)Read(player, "PlanarVelocity")).magnitude >= 4.8f,
                "The stick reaches walking speed", 1f);
            var velocity = (Vector3)Read(player, "PlanarVelocity");
            Assert.That(velocity.magnitude, Is.LessThanOrEqualTo(5.05f));
            Assert.That(velocity.x, Is.EqualTo(velocity.z).Within(0.2f));

            InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = -diagonal.leftStick });
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.That(Vector3.Dot(velocity, (Vector3)Read(player, "PlanarVelocity")), Is.LessThan(0f),
                "The player follows a reversal within two physics steps");
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return WaitUntil(() => ((Vector3)Read(player, "PlanarVelocity")).magnitude < 0.05f, "Release stops movement", 0.25f);

            InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = Vector2.up }.WithButton(GamepadButton.Start));
            yield return WaitUntil(() => Time.timeScale == 0f && ButtonNamed("Resume") != null, "Start pauses");
            var pausedAt = player.transform.position;
            yield return new WaitForSecondsRealtime(0.18f);
            Assert.That(Vector3.Distance(pausedAt, player.transform.position), Is.LessThan(0.025f));
            Click(ButtonNamed("Resume"));
            InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = Vector2.up });
            yield return new WaitForSecondsRealtime(0.18f);
            Assert.That(((Vector3)Read(player, "PlanarVelocity")).sqrMagnitude, Is.LessThan(0.01f),
                "A stick held across pause needs a fresh input");
        }
        finally
        {
            InputSystem.RemoveDevice(pad);
            InputSystem.settings = previous;
            Object.Destroy(settings);
        }
    }

    [UnityTest]
    public IEnumerator GamepadControlsOpenSwitchAndCancelMenus()
    {
        var previous = InputSystem.settings;
        var settings = Object.Instantiate(previous);
        settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
        settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
        InputSystem.settings = settings;
        var pad = InputSystem.AddDevice<Gamepad>();
        try
        {
            yield return EnterCampaign();
            yield return ReachService();

            var player = (Component)Find("PlayerController");
            var input = player.GetComponent<PlayerInput>();
            input.neverAutoSwitchControlSchemes = true;
            input.SwitchCurrentControlScheme("Gamepad", pad);

            var notebook = (Component)Find("RecipeBookUI");
            var shop = (Component)Find("ShopUI");
            Assert.That(notebook, Is.Not.Null);
            Assert.That(shop, Is.Not.Null);

            // View / Select opens Inventory
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.Select));
            yield return WaitUntil(() => Time.timeScale == 0f
                && notebook.GetComponentsInChildren<TMP_Text>(false).Any(t => t.text == "INVENTORY"),
                "Select opens Inventory");
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return null;

            // D-Pad Up switches to Recipe Book
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.DpadUp));
            yield return WaitUntil(() => notebook.GetComponentsInChildren<TMP_Text>(false).Any(t => t.text == "RECIPE BOOK"),
                "D-Pad Up switches to Recipe Book");
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return null;

            // B closes Recipe Book without crouching
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.East));
            yield return WaitUntil(() => Time.timeScale == 1f, "B closes Recipe Book");
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return null;
            Assert.That((bool)Read(player, "IsSneaking"), Is.False, "Closing notebook with B does not crouch");

            // D-Pad Down opens Market, B closes it
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.DpadDown));
            yield return WaitUntil(() => (bool)Read(shop, "IsShopping"), "D-Pad Down opens Market");
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return null;
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.East));
            yield return WaitUntil(() => !(bool)Read(shop, "IsShopping") && Time.timeScale == 1f, "B closes Market");
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return null;

            // Start pauses, B resumes without crouching
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.Start));
            yield return WaitUntil(() => Time.timeScale == 0f && ButtonNamed("Resume") != null, "Start pauses");
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return null;
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.East));
            yield return WaitUntil(() => Time.timeScale == 1f && ButtonNamed("Resume") == null, "B resumes from Pause");
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return null;
            Assert.That((bool)Read(player, "IsSneaking"), Is.False, "Resuming with B does not crouch");

            // IngredientSelectUI focuses first button and closes with B
            var cabinet = Object.FindObjectsByType(Game("IngredientCabinet"), FindObjectsSortMode.None).Cast<Component>().First();
            Call(cabinet, "Interact", player);
            yield return WaitUntil(() =>
            {
                var ui = Find("IngredientSelectUI");
                return ui != null && (bool)Read(ui, "IsOpen");
            }, "Cupboard opens IngredientSelectUI");
            var selectUI = (Component)Find("IngredientSelectUI");
            var selected = UnityEngine.EventSystems.EventSystem.current?.currentSelectedGameObject;
            Assert.That(selected, Is.Not.Null, "Cupboard selects first ingredient for gamepad");
            Assert.That(selected.GetComponent<Button>(), Is.Not.Null, "Selected object is a Button");
            var selectCanvas = GameObject.Find("IngSelectCanvas");
            Assert.That(selectCanvas, Is.Not.Null, "Cupboard canvas exists");
            Assert.That(selected.transform.IsChildOf(selectCanvas.transform), Is.True);
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.East));
            yield return WaitUntil(() => !(bool)Read(selectUI, "IsOpen") && Time.timeScale == 1f, "B closes cupboard");
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return null;
            Assert.That((bool)Read(player, "IsSneaking"), Is.False, "Closing cupboard with B does not crouch");
        }
        finally
        {
            InputSystem.RemoveDevice(pad);
            InputSystem.settings = previous;
            Object.Destroy(settings);
        }
    }

    [UnityTest]
    public IEnumerator CuttingBoardUsesSpaceAndRetainsProgressWhenReleasedOrOutOfReach()
    {
        var previous = InputSystem.settings;
        var settings = Object.Instantiate(previous);
        settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
        settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
        InputSystem.settings = settings;
        var keyboard = InputSystem.AddDevice<Keyboard>();
        var mouse = InputSystem.AddDevice<Mouse>();
        try
        {
            yield return EnterCampaign();
            yield return ReachService();
            var player = (Component)Find("PlayerController");
            var animator = player.GetComponent<Animator>();
            var hand = player.GetComponentsInChildren<Transform>().First(bone => bone.name == "hand.r");
            bool InChopState() => animator.GetCurrentAnimatorStateInfo(0).IsName("Chop");
            var input = player.GetComponent<PlayerInput>();
            input.neverAutoSwitchControlSchemes = true;
            input.SwitchCurrentControlScheme("Keyboard&Mouse", keyboard, mouse);
            var board = Object.FindObjectsByType(Game("CookingStation"), FindObjectsSortMode.None).OfType<Component>()
                .Where(item => Field(item, "stationType").ToString() == "Chop")
                .OrderByDescending(item => item.transform.position.z).First();
            var inventory = (IList)Field(Economy, "inventory");
            var stack = inventory.Cast<object>().First(item => Equals(
                Field(Field(item, "ingredient"), "requiredProcess").ToString(), "Chop"));
            var definition = Field(stack, "ingredient");
            var whole = (GameObject)Field(definition, "modelPrefab");
            var chopped = (GameObject)Field(definition, "choppedModelPrefab");
            Assert.That(chopped, Is.Not.Null);
            bool Shows(Component holder, GameObject model) =>
                holder.GetComponentsInChildren<Transform>().Any(child => child.name == model.name + "(Clone)");
            var collider = board.GetComponent<Collider>();
            var bounds = collider.bounds;
            var workPosition = new Vector3(bounds.center.x, player.transform.position.y, bounds.min.z - 0.7f);
            Teleport(player, workPosition, Quaternion.identity, true);
            Call(Find("IngredientCabinet"), "Interact", player);
            Call(Find("IngredientSelectUI"), "OnSelect", stack);
            yield return WaitUntil(() => ((string)Read(player, "CurrentPrompt")).Contains("Place on"),
                "Raw vegetables can be placed at the board");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
            yield return WaitUntil(() => Read(board, "State").ToString() == "Loaded", "E loads the real board");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return new WaitForSeconds(0.22f);
            Assert.That(Read(board, "CookProgress"), Is.EqualTo(0f));
            Assert.That(Shows(board, whole), Is.True);
            Assert.That(Shows(board, chopped), Is.False);

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
            yield return WaitUntil(() => (float)Read(board, "CookProgress") > 0.09f && InChopState(),
                "Hold Space starts both chopping and the player's animation");
            var initialHand = player.transform.InverseTransformPoint(hand.position);
            yield return WaitUntil(() => Vector3.Distance(initialHand, player.transform.InverseTransformPoint(hand.position)) > 0.01f,
                "The right hand moves while the board processes the ingredient");
            yield return WaitUntil(() => InChopState() && animator.GetCurrentAnimatorStateInfo(0).normalizedTime > 1.05f,
                "A continuous hold repeats the cooking clip");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return WaitUntil(() => Read(board, "State").ToString() == "Paused", "Releasing Space pauses");
            var released = Read(board, "CookProgress");
            yield return new WaitForSeconds(0.18f);
            Assert.That(Read(board, "CookProgress"), Is.EqualTo(released));
            Assert.That(animator.GetBool("IsChopping"), Is.False);
            Assert.That(InChopState(), Is.False);

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
            yield return WaitUntil(() => (float)Read(board, "CookProgress") > (float)released + 0.04f, "Repressing resumes");
            Teleport(player, workPosition + Vector3.back * 4f, Quaternion.identity, false);
            yield return WaitUntil(() => Read(board, "State").ToString() == "Paused", "Leaving the station pauses");
            float left = (float)Read(board, "CookProgress");
            yield return new WaitForSeconds(0.18f);
            Assert.That(Read(board, "CookProgress"), Is.EqualTo(left));
            Assert.That(animator.GetBool("IsChopping"), Is.False);
            Teleport(player, workPosition, Quaternion.identity, false);
            yield return WaitUntil(() => (float)Read(board, "CookProgress") > left + 0.06f, "Returning resumes the saved progress");

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space, Key.Escape));
            yield return WaitUntil(() => Time.timeScale == 0f && ButtonNamed("Resume") != null, "Pause owns gameplay");
            float paused = (float)Read(board, "CookProgress");
            yield return new WaitForSecondsRealtime(0.18f);
            Assert.That(Read(board, "CookProgress"), Is.EqualTo(paused));
            Assert.That(animator.GetBool("IsChopping"), Is.False);
            Click(ButtonNamed("Resume"));
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
            yield return WaitUntil(() => (bool)Read(board, "IsReady"), "Chopping finishes after another deliberate hold");
            Assert.That(animator.GetBool("IsChopping"), Is.False);
            Assert.That(Shows(board, chopped), Is.True, "The board shows cut pieces when chopping finishes");
            Assert.That(Shows(board, whole), Is.False);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
            yield return WaitUntil(() => Read(player, "HeldIngredient") != null, "E collects the processed ingredient");
            Assert.That(Field(Read(player, "HeldPortion"), "processed").ToString(), Is.EqualTo("Chop"));
            Assert.That(Read(board, "CurrentIngredient"), Is.Null);
            Assert.That(Shows(player, chopped), Is.True, "Collecting preserves the cut model");
            Assert.That(Shows(player, whole), Is.False);

            var counter = Object.FindObjectsByType(Game("Countertop"), FindObjectsSortMode.None).OfType<Component>()
                .First(item => Field(item, "itemAnchor") != null && Field(item, "storedPlate") == null
                    && Field(item, "storedIngredient") == null);
            Call(counter, "Interact", player);
            Assert.That(Shows(counter, chopped), Is.True, "Putting the tomato down preserves the cut model");
            Call(counter, "Interact", player);
            Assert.That(Shows(player, chopped), Is.True);

            var portion = Call(player, "TakePortion");
            var dispenser = Find("PlateDispenser");
            var anchor = (Transform)Field(counter, "itemAnchor");
            var plate = Object.Instantiate((Component)Read(dispenser, "PlatePrefab"), anchor.position, anchor.rotation);
            Assert.That(Call(plate, "TryAddIngredient", portion), Is.True);
            Assert.That(Shows(plate, chopped), Is.True, "The part-assembled dish shows chopped pieces");
            Assert.That(Field(portion, "definition"), Is.SameAs(definition), "Processing preserves the stock definition");
            Call(plate, "Remove");
            Assert.That(Field(definition, "requiredProcess").ToString(), Is.EqualTo("Chop"));
        }
        finally
        {
            InputSystem.RemoveDevice(keyboard);
            InputSystem.RemoveDevice(mouse);
            InputSystem.settings = previous;
            Object.Destroy(settings);
        }
    }

    [UnityTest]
    public IEnumerator PassiveStovesFinishWithoutThePlayerAndRejectRuinedFoodOnAPlate()
    {
        yield return EnterCampaign();
        yield return ReachService();
        var player = Find("PlayerController");
        var stations = Object.FindObjectsByType(Game("CookingStation"), FindObjectsSortMode.None)
            .Where(station => Field(station, "stationType").ToString() is "Fry" or "Boil").ToArray();
        Assert.That(stations.Length, Is.EqualTo(2));
        foreach (var pair in new[] { (Process: "Fry", Asset: "Ing_Patty_Fresh"), (Process: "Boil", Asset: "Ing_Pasta") })
        {
            var station = stations.Single(item => Field(item, "stationType").ToString() == pair.Process);
            var definition = Resources.Load("Ingredients/" + pair.Asset, Game("IngredientData"));
            var portion = Activator.CreateInstance(Game("IngredientPortion"), definition, Enum.ToObject(Game("IngredientSource"), 2));
            portion.GetType().GetField("freshness").SetValue(portion, 68);
            portion.GetType().GetField("contamination").SetValue(portion, 31);
            Assert.That(Call(station, "PlaceIngredient", portion), Is.True);
            Assert.That(Call(station, "PlaceIngredient", portion), Is.False);
        }
        yield return WaitUntil(() => stations.All(station => (bool)Read(station, "IsReady")), "Both stoves cook unattended");

        var fryer = stations.Single(item => Field(item, "stationType").ToString() == "Fry");
        Call(fryer, "Interact", player);
        var cooked = Call(player, "TakePortion");
        Assert.That(Field(cooked, "freshness"), Is.EqualTo(68));
        Assert.That(Field(cooked, "contamination"), Is.EqualTo(31));
        Assert.That(Field(cooked, "processed").ToString(), Is.EqualTo("Fry"));

        var boiler = stations.Single(item => Field(item, "stationType").ToString() == "Boil");
        yield return WaitUntil(() => Read(boiler, "State").ToString() == "Overcooked", "A missed grace period ruins the portion");
        var plate = EquipFromDispenser(player);
        Call(boiler, "Interact", player);
        Assert.That(((ICollection)Read(plate, "Contents")).Count, Is.Zero);
        Assert.That(Read(boiler, "State").ToString(), Is.EqualTo("Overcooked"));
        Call(Find("PlateDispenser"), "Interact", player);
        Call(boiler, "Interact", player);
        Assert.That(Field(Read(player, "HeldPortion"), "ruined"), Is.True);
        Assert.That(Read(boiler, "State").ToString(), Is.EqualTo("Empty"));
    }

    [UnityTest]
    public IEnumerator StreetPoliceUseBakedPathsAndKeepVisualAndNoiseEvidenceSeparate()
    {
        yield return EnterCampaign();
        var player = (Component)Find("PlayerController");
        var officer = Object.FindObjectsByType(Game("CopNPC"), FindObjectsSortMode.None).OfType<Component>()
            .OrderBy(item => item.transform.position.x).First();
        var agent = officer.GetComponent<NavMeshAgent>();
        Assert.That(agent.isOnNavMesh, Is.True);
        var route = (Transform[])Field(officer, "patrolPoints");
        var baked = new NavMeshPath();
        Assert.That(NavMesh.CalculatePath(route[0].position, route[1].position, NavMesh.AllAreas, baked), Is.True);
        Assert.That(baked.status, Is.EqualTo(NavMeshPathStatus.PathComplete));
        Assert.That(baked.corners.Length, Is.GreaterThan(2), "The patrol path detours around street geometry");

        Call(officer, "ResetForNewNight");
        var start = officer.transform.position;
        var forward = officer.transform.forward;
        float floor = player.transform.position.y;
        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.layer = LayerMask.NameToLayer("Obstacle");
        wall.transform.SetPositionAndRotation(start + forward * 1.65f + Vector3.up, officer.transform.rotation);
        wall.transform.localScale = new Vector3(3f, 2f, 0.28f);
        var target = start + forward * 3f;
        target.y = floor;
        Teleport(player, target, Quaternion.identity, true);
        Physics.SyncTransforms();
        yield return new WaitForSeconds(0.32f);
        Assert.That((float)Read(officer, "SuspicionPercent"), Is.EqualTo(0f).Within(0.001f));
        Assert.That(Read(Manager, "Heat"), Is.EqualTo(0f));
        wall.SetActive(false);
        Object.Destroy(wall);

        Teleport(player, new Vector3(50.55f, 0.49f, -47.63f), Quaternion.identity, true);
        var noisePosition = officer.transform.position + Vector3.right * 2f;
        Game("NightNoise").GetMethod("Emit").Invoke(null, new object[] { noisePosition, 1f, 10f, false });
        Assert.That(Read(officer, "State").ToString(), Is.EqualTo("Investigate"));
        Assert.That(Read(officer, "LastHeardPosition"), Is.EqualTo(noisePosition));
        Assert.That(Read(officer, "LastKnownPosition"), Is.EqualTo(Vector3.zero));
        yield return WaitUntil(() => Read(officer, "State").ToString() == "Search", "The officer searches where it heard a sound");
        yield return WaitUntil(() => Read(officer, "State").ToString() is "ReturnToPatrol" or "Patrol", "Search times out");
        Assert.That(Read(Manager, "Heat"), Is.EqualTo(0f), "An ordinary sound does not add Heat");
    }

    [UnityTest]
    public IEnumerator AlleyMerchantUpdatesStockCashAndTrustAndDoesNotDuplicateLoot()
    {
        yield return EnterCampaign();
        var merchant = Find("HomelessNPC");
        Call(merchant, "OpenTrade");
        Assert.That(Field(merchant, "state").ToString(), Is.EqualTo("Trading"));
        Assert.That(Time.timeScale, Is.Zero);
        Assert.That(ButtonNamed("Leave"), Is.Not.Null);
        var offers = ((IEnumerable)Read(merchant, "Offers")).Cast<object>().ToArray();
        var offer = offers.First(item => !(bool)Field(Read(item, "Product"), "battery"));
        var economy = Economy;
        int cash = (int)Read(economy, "Money");
        int price = (int)Call(merchant, "Price", offer);
        int stock = (int)Read(offer, "Quantity");
        int trust = (int)Read(merchant, "Trust");
        var buy = merchant.GetType().GetMethod("TryBuy");
        Assert.That(buy.Invoke(merchant, new[] { offer, (object)(stock + 1), null }), Is.False);
        Assert.That(Read(economy, "Money"), Is.EqualTo(cash));
        Call(economy, "SpendMoney", cash);
        Assert.That(buy.Invoke(merchant, new[] { offer, (object)1, null }), Is.False);
        Assert.That(Read(offer, "Quantity"), Is.EqualTo(stock));
        Call(economy, "EarnMoney", cash);
        Assert.That(buy.Invoke(merchant, new[] { offer, (object)1, null }), Is.True);
        Assert.That(Read(offer, "Quantity"), Is.EqualTo(stock - 1));
        Assert.That(Read(economy, "Money"), Is.EqualTo(cash - price));
        Assert.That((int)Read(merchant, "Trust"), Is.GreaterThan(trust));
        var inventory = (IList)Field(economy, "inventory");
        Assert.That(inventory.Cast<object>().Select(item => Read(item, "Portion")),
            Does.Contain(Read(offer, "Portion")), "The acquired portion has exactly the listed quality");
        var sellable = inventory.Cast<object>().First(item => (int)Call(merchant, "SalePrice", item) > 0);
        int payout = (int)Call(merchant, "SalePrice", sellable);
        var sell = merchant.GetType().GetMethod("TrySell");
        Assert.That(sell.Invoke(merchant, new[] { sellable, (object)1, null }), Is.True);
        Assert.That(Read(economy, "Money"), Is.EqualTo(cash - price + payout));

        yield return null;
        Click(ButtonNamed("Leave"));
        Assert.That(Time.timeScale, Is.EqualTo(1f));
        Call(merchant, "OnNegotiateSuccess");
        int baseJunk = (int)Read(economy, "JunkLoot");
        Call(merchant, "OnNegotiateSuccess");
        Call(merchant, "ResetForNewNight");
        Assert.That(Read(economy, "JunkLoot"), Is.EqualTo(baseJunk));
        Assert.That(Read(offer, "Quantity"), Is.EqualTo(stock - 1), "Same-night reset does not restock");
        Call(merchant, "Kill", false);
        Assert.That(Read(economy, "JunkLoot"), Is.EqualTo(baseJunk + 2));
        Call(merchant, "Kill", false);
        Call(merchant, "ResetForNewNight");
        Assert.That(Read(economy, "JunkLoot"), Is.EqualTo(baseJunk + 2));
        Assert.That(Field(merchant, "state").ToString(), Is.EqualTo("Dead"));
        Assert.That(((Component)merchant).gameObject.activeSelf, Is.False);
    }

    static void Teleport(Component player, Vector3 position, Quaternion rotation, bool resetInput)
    {
        var body = player.GetComponent<Rigidbody>();
        body.position = position;
        body.rotation = rotation;
        body.linearVelocity = Vector3.zero;
        player.transform.SetPositionAndRotation(position, rotation);
        if (resetInput) Call(player, "ResetPhaseInput");
        Physics.SyncTransforms();
    }

    [UnityTest]
    [Timeout(240000)]
    public IEnumerator ReserveMakesOneRiskyRaguAndTriggersConsequences()
    {
        yield return EnterCampaign(true);
        Call(Manager, "DebugSetDay", 3);
        yield return ReachService();
        Call(Manager, "AdvancePhase");
        yield return WaitUntil(() => ButtonNamed("Summary Continue") != null, "Day 3 closing");
        Click(ButtonNamed("Summary Continue"));
        yield return WaitUntil(() => State == "StoryEvent" && ButtonNamed("Continue") != null, "Accident", 20f);
        Click(ButtonNamed("Continue"));
        yield return WaitUntil(() => State == "NightScavenging" && (bool)Read(Manager,"IsWorldAvailable"), "Day 4");
        yield return ReachService(null, true);
        var spawner = Find("ClientSpawner");
        Assert.That(spawner, Is.Not.Null);
        var seen = new HashSet<string>();
        for (int i = 0; i < 6; ++i)
        {
            yield return WaitUntil(() => Read(spawner, "WindowCustomer") != null, "Window customer", 35f);
            var recipe = Read(Read(spawner, "WindowCustomer"), "WantedRecipe");
            if ((string)Field(recipe, "recipeName") == "Naples ragù") break;
            yield return CookAndServeNext(seen);
        }
        Assert.That(seen.Count, Is.LessThan(6), "The signature dish must enter the rotation on Day 4");
        var story = Find("StoryManager");
        int hygiene = (int)Read(story, "Hygiene");
        float paranoia = (float)Read(story, "Paranoia");
        yield return CookAndServeNext(reserve: true);
        Assert.That((float)Read(story, "Paranoia"), Is.GreaterThan(paranoia));
        Assert.That((int)Read(story, "Hygiene"), Is.LessThan(hygiene));
        Assert.That(((IList)Field(Economy, "inventory")).Cast<object>()
            .Any(stack => Field(Read(stack, "Portion"), "source").ToString() == "Story"), Is.False);
    }

    [UnityTest]
    public IEnumerator DaySevenUnpaidCannotStartAnotherNight() => ResolveCampaign(false, true);

    [UnityTest]
    [Timeout(900000)]
    public IEnumerator AssistedSevenDaysEarnAndPayTheDebt() => ResolveCampaign(true, false);

    static IEnumerator ResolveCampaign(bool paid, bool standard)
    {
        yield return EnterCampaign(standard);
        var manager = Manager;
        for (int day = 1; day <= 7; day++)
        {
            int start = (int)Read(Economy, "Money");
            var story = Find("StoryManager");
            if (day == 3) Assert.That(Call(story, "HasFlag", "consequences"), Is.True);
            if (day == 4) Assert.That(Call(story, "HasFlag", "alley_death"), Is.True);
            if (day == 6)
            {
                bool clean = (bool)Call(story, "HasFlag", "family_clean");
                bool concerned = (bool)Call(story, "HasFlag", "family_concerned");
                Assert.That(clean ^ concerned, Is.True, "Exactly one Day 6 household response");
            }
            int served = (int)Read(story, "CustomersServed");
            Assert.That(Read(manager, "Day"), Is.EqualTo(day));
            var forager = (Component)Read(Find("NightManager"), "AlleyForager");
            Assert.That(forager, Is.Not.Null);
            Assert.That(forager.gameObject.activeInHierarchy, Is.EqualTo(day < 4),
                $"The forager's presence on night {day} follows the alley incident");
            yield return ReachService(paid ? Restock : null, !paid && day == 4);
            int afterMarket = (int)Read(Economy, "Money");
            if (paid)
            {
                for (int order = 0; order < 5; order++)
                    yield return CookAndServeNext();
            }
            int end = (int)Read(Economy, "Money");
            Debug.Log($"QA Day {day} · Start ${start} · Market ${start - afterMarket} · Shift net ${end - afterMarket} · "
                + $"End ${end} · Served {(int)Read(story, "CustomersServed") - served} · "
                + $"Stock {Read(Economy, "FreshIngredients")}/{Read(Economy, "SpoiledIngredients")} · "
                + $"Reputation {Field(Find("RestaurantReputation"), "reputation")} · Paranoia {Read(story, "Paranoia")}");
            var player = Find("PlayerController");
            var held = EquipFromDispenser(player);
            Call(manager, "AdvancePhase");
            yield return WaitUntil(() => State == "DaySummary" && ButtonNamed("Summary Continue") != null, "Daily summary");
            var summary = ButtonNamed("Summary Continue");
            var canvas = summary.GetComponentInParent<Canvas>();
            var labels = canvas.GetComponentsInChildren<TMPro.TMP_Text>();
            Assert.That(labels.Single(label => label.name == "ORDERS SERVED value").text, Is.EqualTo((paid ? 5 : 0).ToString()));
            var closingCash = (int)Read(Economy, "Money");
            Assert.That(closingCash, Is.EqualTo(Mathf.Max(0, end - 18)));
            Assert.That(labels.Single(label => label.name == "Cash available value").text, Is.EqualTo($"${closingCash:N0}"));
            Assert.That(labels.Single(label => label.name == "Continue label").text,
                Is.EqualTo(day == 7 ? "Face Señor P." : "Continue to night"));
            Assert.That(Read(player, "HeldPlate"), Is.Null);
            Assert.That(held == null || !((Component)held).gameObject.activeSelf, Is.True);
            Assert.That(Find("PlateDispenser"), Is.Not.Null);
            Assert.That(Time.timeScale, Is.Zero);
            Assert.That(TopButtonAt(summary), Is.SameAs(summary));
            Click(summary);
            summary.onClick.Invoke();
            Assert.That(canvas.gameObject.activeSelf, Is.False);
            if (day < 7)
            {
                yield return WaitUntil(() => State == "StoryEvent" && ButtonNamed("Continue") != null, "Next day's briefing", 20f);
                ButtonNamed("Continue").onClick.Invoke();
                yield return WaitUntil(() => State == "NightScavenging" && (bool)Read(manager, "IsWorldAvailable"), "Next night");
            }
        }

        yield return WaitUntil(() => State == "DebtSettlement" && ButtonNamed("Continue") != null, "Señor P. settlement");
        int before = (int)Read(Economy, "Money");
        if (paid) Assert.That(before, Is.GreaterThanOrEqualTo(3000), "Funds earned through the shop and delivery counter");
        ButtonNamed("Continue").onClick.Invoke();
        yield return WaitUntil(() => State == "Ending" && ButtonNamed("Btn_PLAY AGAIN") != null, "Ending and restart button", 20f);
        var restart = ButtonNamed("Btn_PLAY AGAIN");
        yield return WaitUntil(() => EventSystem.current.currentSelectedGameObject == restart.gameObject, "Ending fade completes");
        var endingCanvas = restart.GetComponentInParent<Canvas>();
        var reportLabels = endingCanvas.GetComponentsInChildren<TMP_Text>()
            .Where(label => label.GetComponentInParent<Button>() == null);
        var endingControls = endingCanvas.GetComponentsInChildren<Button>().Cast<Component>().Concat(reportLabels);
        CheckLayout(Camera.main, paid ? "ending-paid" : "ending-unpaid", endingControls.ToArray());

        Assert.That(Read(Economy, "DebtSettled"), Is.EqualTo(paid));
        Assert.That(Read(Economy, "Money"), Is.EqualTo(before - (paid ? 3000 : 0)));
        Call(manager, "AdvancePhase");
        Assert.That(State, Is.EqualTo("Ending"));
        Assert.That(Read(manager, "Day"), Is.EqualTo(7));
        Assert.That(System.IO.File.Exists(slot), Is.False, "The ending clears the campaign");
        Assert.That(System.IO.File.Exists(slot + ".bak"), Is.False, "The backup cannot resurrect a finished run");
        if (CaptureFrames)
        {
            var again = ButtonNamed("Btn_PLAY AGAIN");
            yield return WaitUntil(() => EventSystem.current.currentSelectedGameObject == again.gameObject, "Ending fade completes");
            CapturePanel(again, paid ? "paid-report" : "unpaid-report");
        }
        Click(ButtonNamed("Btn_PLAY AGAIN"));
        yield return WaitUntil(() => Manager != null && State == "Prologue" && ButtonNamed("Continue") != null,
            "Play Again starts a fresh prologue", 25f);
        Assert.That(Read(Manager, "Day"), Is.EqualTo(1));
        Assert.That(Read(Economy, "Money"), Is.EqualTo(100));
        Assert.That(Read(Economy, "DebtSettled"), Is.False);
    }

    [UnityTest]
    public IEnumerator RawPattyCannotCombineWithBunUntilFried()
    {
        yield return EnterCampaign();
        yield return ReachService();

        var player = Find("PlayerController");
        var counters = Object.FindObjectsByType(Game("Countertop"), FindObjectsSortMode.None).OfType<Component>()
            .Where(item => Field(item, "itemAnchor") != null && Field(item, "storedPlate") == null
                && Field(item, "storedIngredient") == null).ToArray();
        var plateCounter = counters[0];
        var rawCounter = counters[1];

        var bun = Resources.Load("Ingredients/Ing_Bun_Fresh", Game("IngredientData"));
        var patty = Resources.Load("Ingredients/Ing_Patty_Fresh", Game("IngredientData"));
        var giveIngredient = player.GetType().GetMethod("GiveIngredient", new[] { Game("IngredientData") });

        var plate = EquipFromDispenser(player);
        Call(plateCounter, "Interact", player);
        Assert.That(Field(plateCounter, "storedPlate"), Is.SameAs(plate));

        giveIngredient.Invoke(player, new object[] { bun });
        Call(plateCounter, "Interact", player);
        Assert.That(((ICollection)Read(plate, "Contents")).Count, Is.EqualTo(1));

        giveIngredient.Invoke(player, new object[] { patty });
        Assert.That(Call(plateCounter, "CanExecute", player), Is.False);
        Assert.That(Call(plateCounter, "Prompt", player), Is.EqualTo("Fry Patty first"));
        Call(plateCounter, "Interact", player);
        Assert.That(((ICollection)Read(plate, "Contents")).Count, Is.EqualTo(1));
        Assert.That(Read(player, "HeldIngredient"), Is.SameAs(patty));

        Call(rawCounter, "Interact", player);
        Assert.That(Field(rawCounter, "storedIngredient"), Is.SameAs(patty));
        Call(plateCounter, "Interact", player);
        Assert.That(Read(player, "HeldPlate"), Is.SameAs(plate));
        Assert.That(Call(rawCounter, "CanExecute", player), Is.False);
        Assert.That(Call(rawCounter, "Prompt", player), Is.EqualTo("Fry Patty first"));
        Call(rawCounter, "Interact", player);
        Assert.That(((ICollection)Read(plate, "Contents")).Count, Is.EqualTo(1));
        Assert.That(Field(rawCounter, "storedIngredient"), Is.SameAs(patty));

        Call(plateCounter, "Interact", player);
        Call(rawCounter, "Interact", player);
        var fryer = Object.FindObjectsByType(Game("CookingStation"), FindObjectsSortMode.None).OfType<Component>()
            .Single(station => Field(station, "stationType").ToString() == "Fry");
        Call(fryer, "Interact", player);
        Assert.That(Read(fryer, "State").ToString(), Is.EqualTo("Processing"));

        Call(plateCounter, "Interact", player);
        Assert.That(Call(fryer, "CanInteract", player), Is.False, "Undercooked patty on fryer cannot be plated");
        yield return WaitUntil(() => (bool)Read(fryer, "IsReady"), "Patty finishes frying");
        Assert.That(Call(fryer, "CanInteract", player), Is.True);
        Call(fryer, "Interact", player);
        Assert.That(((ICollection)Read(plate, "Contents")).Count, Is.EqualTo(2));
        Assert.That(((Component)plate).transform.Find("PF_Food_Dish_Burger(Clone)"), Is.Not.Null);
    }

    [UnityTest]
    public IEnumerator FryerTakesPriorityOverAdjacentPlateAndCleaningRestoresHygiene()
    {
        yield return EnterCampaign();
        yield return ReachService();

        var player = (Component)Find("PlayerController");
        var fryer = Object.FindObjectsByType(Game("CookingStation"), FindObjectsSortMode.None).OfType<Component>()
            .Single(station => Field(station, "stationType").ToString() == "Fry");
        var adjacentCounter = Object.FindObjectsByType(Game("Countertop"), FindObjectsSortMode.None).OfType<Component>()
            .Where(counter => counter != null && (Object)Field(counter, "storedPlate") == null
                && (Object)Field(counter, "storedIngredient") == null)
            .OrderBy(counter => Vector3.Distance(counter.transform.position, fryer.transform.position))
            .First();

        var plate = EquipFromDispenser(player);
        Call(adjacentCounter, "Interact", player);
        Assert.That(Field(adjacentCounter, "storedPlate"), Is.SameAs(plate));

        var patty = Resources.Load("Ingredients/Ing_Patty_Fresh", Game("IngredientData"));
        player.GetType().GetMethod("GiveIngredient", new[] { Game("IngredientData") }).Invoke(player, new object[] { patty });
        Call(fryer, "Interact", player);
        Assert.That(Read(fryer, "IsCooking"), Is.True);

        // Stand directly between the fryer and the counter holding the plate, slightly closer to the plate.
        Vector3 mid = Vector3.Lerp(fryer.transform.position, adjacentCounter.transform.position, 0.58f);
        mid.y = player.transform.position.y;
        mid.z = Mathf.Min(fryer.transform.position.z, adjacentCounter.transform.position.z) - 0.95f;
        Teleport(player, mid, Quaternion.identity, true);
        yield return new WaitForFixedUpdate();
        yield return null;
        Assert.That((string)Read(player, "CurrentPrompt"), Is.EqualTo("E  Pick up plate"),
            "While the fryer is busy, the adjacent plate is the valid target");

        yield return WaitUntil(() => (bool)Read(fryer, "IsReady"), "Patty finishes cooking");
        yield return null;
        Assert.That((string)Read(player, "CurrentPrompt"), Is.EqualTo("E  Collect Patty"),
            "Ready food on the fryer must take contextual priority over the adjacent plate");
        Call(player, "TryInteract");
        Assert.That(Read(player, "HeldIngredient"), Is.SameAs(patty));
        Assert.That(Read(player, "HeldPlate"), Is.Null);
        Call(player, "TakePortion");

        // Wall occlusion prevents interacting through walls.
        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.layer = LayerMask.NameToLayer("Obstacle");
        wall.transform.position = new Vector3(mid.x, player.transform.position.y + 1f, mid.z + 0.55f);
        wall.transform.localScale = new Vector3(4f, 2.5f, 0.2f);
        Physics.SyncTransforms();
        yield return null;
        Assert.That((string)Read(player, "CurrentPrompt"), Is.EqualTo(""));
        wall.SetActive(false);
        Object.Destroy(wall);

        // Cleaning dirty station restores StoryManager hygiene.
        var story = Find("StoryManager");
        Call(story, "SoilKitchen", 12);
        int soiledHygiene = (int)Read(story, "Hygiene");
        Call(fryer, "ForceDirtyForTest", 0.8f, false);
        Assert.That(Read(fryer, "IsDirty"), Is.True);
        Call(fryer, "AdvanceManualWork", player, 2.0f);
        Assert.That(Read(fryer, "IsDirty"), Is.False);
        Assert.That((int)Read(story, "Hygiene"), Is.EqualTo(Mathf.Min(100, soiledHygiene + 6)));
        Call(fryer, "AdvanceManualWork", player, 2.0f);
        Assert.That((int)Read(story, "Hygiene"), Is.EqualTo(Mathf.Min(100, soiledHygiene + 6)),
            "Cleaning an already clean station must not grant another hygiene bonus");
    }

    [UnityTest]
    public IEnumerator Inspector2UsesNavMeshObservationDialogueAndRecovery()
    {
        yield return EnterCampaign();
        Call(Manager, "DebugSetDay", 5);
        yield return ReachService();

        var inspector = (Component)Find("InspectorAI");
        Assert.That(inspector, Is.Not.Null);
        var agent = inspector.GetComponent<NavMeshAgent>();
        Assert.That(agent, Is.Not.Null);
        Assert.That(agent.isOnNavMesh, Is.True, "Corbo navigates on the baked kitchen NavMesh");
        Assert.That(inspector.GetComponent<Collider>().isTrigger, Is.True, "Corbo never physically pins the player");

        // 1. No omniscient suspicion gain from distant dirty/overcooked stations when facing away.
        var story = Find("StoryManager");
        Call(story, "SoilKitchen", 60); // Hygiene drops to 40
        float beforeSuspicion = (float)Read(inspector, "SuspicionPercent");
        yield return new WaitForSeconds(1.2f);
        // Baseline may be set at arrival, but distant Hygiene<45 must NOT tick suspicion up every frame!
        Assert.That((float)Read(inspector, "SuspicionPercent"), Is.LessThanOrEqualTo(beforeSuspicion + 0.01f),
            "General hygiene must not tick suspicion independently of Corbo's observation");

        // 2. Player cleaning restores hygiene and reduces suspicion when nearby.
        Call(story, "RestoreHygiene", 60);
        Assert.That((int)Read(story, "Hygiene"), Is.EqualTo(100));

        // 3. Contextual dialogue panel replaces instant E payment.
        var player = Find("PlayerController");
        Call(inspector, "SetState", Enum.Parse(Game("InspectorState"), "Inspect"), 1.75f, "Checking the stove");
        Call(inspector, "Interact", player);
        Assert.That(Time.timeScale, Is.Zero, "Inspection panel pauses gameplay");
        Assert.That(Read(inspector, "CurrentState").ToString(), Is.EqualTo("Dialogue"));
        var bribeBtn = GameObject.Find("InspectorBribeBtn")?.GetComponent<Button>();
        var closeBtn = GameObject.Find("InspectorCloseBtn")?.GetComponent<Button>();
        Assert.That(bribeBtn, Is.Not.Null);
        Assert.That(closeBtn, Is.Not.Null);
        Assert.That(bribeBtn.interactable, Is.True);
        Click(closeBtn);
        Assert.That(Read(inspector, "CurrentState").ToString(), Is.EqualTo("Inspect"));
        Assert.That(inspector.GetType().GetField("_stateTimer", BindingFlags.Instance | BindingFlags.NonPublic)
            .GetValue(inspector), Is.EqualTo(1.75f), "Closing the report preserves the time remaining at a station");
        yield return null;
        Assert.That(Time.timeScale, Is.EqualTo(1f), "Closing dialogue resumes gameplay");
        Assert.That((bool)Read(inspector, "Present"), Is.True);

        // 4. Unreachable target & Recovery state: block a station with an obstacle and ensure Corbo stays operational.
        var boiler = Object.FindObjectsByType(Game("CookingStation"), FindObjectsSortMode.None).OfType<Component>()
            .Single(station => Field(station, "stationType").ToString() == "Boil");
        var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
        block.layer = LayerMask.NameToLayer("Obstacle");
        block.transform.position = boiler.transform.position + Vector3.forward * 1.1f;
        block.transform.localScale = new Vector3(2.2f, 2f, 2.2f);
        inspector.GetType().GetMethod("SetState", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(inspector, new object[] { Enum.ToObject(Game("InspectorState"), 11), 0f, "Test recovery" }); // Recovery
        yield return null;
        Assert.That(Read(inspector, "CurrentState").ToString(), Is.Not.EqualTo("Departed"));
        Object.Destroy(block);

        // 5. Shift ending during an inspection cleanly closes & departs without hanging ModalPause.
        Call(inspector, "Interact", player);
        Assert.That(Time.timeScale, Is.Zero);
        Game("InspectorAI").GetMethod("EndVisits").Invoke(null, null);
        Assert.That((bool)Read(inspector, "Present"), Is.False);
        Assert.That(Time.timeScale, Is.EqualTo(1f), "Ending visit releases modal pause");

        // 6. Clean inspection passes when timer evaluates report with clean kitchen.
        Game("InspectorAI").GetMethod("BeginVisits").Invoke(null, new object[] { 5 });
        Assert.That((bool)Read(inspector, "Present"), Is.True);
        float repBefore = (float)Field(Find("RestaurantReputation"), "reputation");
        inspector.GetType().GetField("_remaining", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(inspector, 0.05f);
        yield return WaitUntil(() => !(bool)Read(inspector, "Present"), "Clean report evaluates and departs");
        Assert.That((string)Read(inspector, "LastResultSummary"), Is.EqualTo("Passed"));
        Assert.That((float)Field(Find("RestaurantReputation"), "reputation"), Is.EqualTo(repBefore + 2f));

        // 7. An unfinished visit at closing still writes a single fine to the day's ledger.
        Game("InspectorAI").GetMethod("EndVisits").Invoke(null, null);
        Call(story, "SoilKitchen", 60);
        Game("InspectorAI").GetMethod("BeginVisits").Invoke(null, new object[] { 5 });
        float arrivalSuspicion = (float)Field(inspector, "suspicion");
        Assert.That(arrivalSuspicion, Is.GreaterThan(0f), "Poor hygiene contributes to arrival suspicion");
        Call(inspector, "AddSuspicion", 56f - arrivalSuspicion);
        Call(Economy, "EarnMoney", 100);
        Call(Manager, "AdvancePhase");
        yield return WaitUntil(() => State == "DaySummary" && ButtonNamed("Summary Continue") != null, "Closing after a failed inspection");
        Assert.That((bool)Read(inspector, "Present"), Is.False);
        int fine = (int)Field(inspector, "fineAmount");
        Assert.That(Read(inspector, "LastResultSummary"), Is.EqualTo($"Fined ${fine}"));
        var fines = ((IEnumerable)Read(Economy, "Transactions")).Cast<object>()
            .Where(entry => Field(entry, "Type").ToString() == "Fine");
        Assert.That(fines.Select(entry => (int)Field(entry, "Amount")), Is.EqualTo(new[] { -fine }));
    }

    [UnityTest]
    [Timeout(180000)]
    public IEnumerator AllTenCinematicsPlayOnceSkipSafelyAndRestoreControl()
    {
        yield return EnterCampaign();
        var cutscenes = Find("CutsceneManager");
        Assert.That(cutscenes, Is.Not.Null);
        string[] expectedIds =
        {
            "opening_ultimatum", "day2_pressure", "night3_vincenzo", "day4_coldroom",
            "inspector_arrival", "family_visit", "lorenzo_manifestation",
            "day7_settlement", "ending_paid", "ending_unpaid"
        };
        foreach (string id in expectedIds)
            Assert.That((bool)Call(cutscenes, "HasDefinition", id), Is.True, id);

        // opening_ultimatum already played once in EnterCampaign; calling again must be a no-op.
        Assert.That((bool)Call(cutscenes, "HasPlayed", "opening_ultimatum"), Is.True);
        bool completed = false;
        yield return (IEnumerator)Call(cutscenes, "Play", "opening_ultimatum", (Action)(() => completed = true));
        Assert.That(completed, Is.True);
        Assert.That(Time.timeScale, Is.EqualTo(1f));

        // Replay the opening on stage too. EnterCampaign skips during the initial fade.
        Call(cutscenes, "ResetPlayedHistory");
        var player = Find("PlayerController");
        var camera = Camera.main;
        foreach (var id in expectedIds)
        {
            bool skipDone = false;
            var routine = (IEnumerator)Call(cutscenes, "Play", id, (Action)(() => skipDone = true));
            ((MonoBehaviour)cutscenes).StartCoroutine(routine);
            yield return WaitUntil(() => GameObject.Find("CutsceneStage") != null && !camera.enabled, id + " staged");
            var director = ((Component)cutscenes).GetComponent<UnityEngine.Playables.PlayableDirector>();
            var caption = GameObject.Find("Caption").GetComponent<TMP_Text>();
            yield return WaitUntil(() => director.playableAsset != null && director.time > 0 && caption.text.Length > 0,
                id + " plays the Timeline and shows dialogue");
            var cutsceneCamera = GameObject.Find("CutsceneCamera").GetComponent<Camera>();
            var definition = Resources.Load("Cutscenes/" + id);
            var shots = (Array)Field(definition, "cameraShots");
            Assert.That(shots.Length, Is.GreaterThan(0), id + " has authored coverage");
            Assert.That(cutsceneCamera.fieldOfView, Is.EqualTo((float)Field(definition, "fieldOfView")), id + " starts wide");
            if (CaptureFrames)
            {
                yield return new WaitForSecondsRealtime(0.92f);
                if (id != "opening_ultimatum")
                    CaptureFrame(cutsceneCamera, caption.GetComponentInParent<Canvas>().rootCanvas, id, 1280, 720);
            }
            Assert.That(Time.timeScale, Is.Zero, id);
            Assert.That(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Count(l => l.isActiveAndEnabled), Is.EqualTo(1));
            var actors = GameObject.Find("CutsceneStage").GetComponentsInChildren(Game("CutsceneActorProxy"), true);
            Assert.That(actors, Is.Not.Empty, id);
            foreach (var actor in actors)
            {
                string role = Field(actor, "role").ToString();
                Assert.That(actor.GetComponentsInChildren<Collider>(true).Any(c => c.enabled), Is.False, role);
                if (role == "Angelo" && id == "opening_ultimatum")
                {
                    var expression = new MaterialPropertyBlock();
                    Assert.That(actor.GetComponentsInChildren<Renderer>().Any(part =>
                    {
                        part.GetPropertyBlock(expression);
                        return expression.GetTexture("_BaseMap")?.name == "AngeloWorried";
                    }), Is.True, "Angelo reacts to the ultimatum");
                }
                if (role is "Pasquale" or "Lorenzo" or "Felicia" or "Beatrice")
                {
                    var parts = actor.GetComponentsInChildren<MeshFilter>();
                    Assert.That(parts.Length, Is.EqualTo(role == "Beatrice" ? 10 : 9), role);
                    Assert.That(actor.transform.Find("Head/EyeLeft"), Is.Not.Null, role);
                    Assert.That(actor.transform.Find("Head/EyeRight"), Is.Not.Null, role);
                    Assert.That(actor.transform.Find("Head/BrowLeft"), Is.Not.Null, role);
                    Assert.That(actor.transform.Find("Head/BrowRight"), Is.Not.Null, role);
                    Assert.That(actor.transform.Find("Head/Mouth"), Is.Not.Null, role);
                    Assert.That(parts.Sum(p => p.sharedMesh.triangles.Length / 3), Is.InRange(1, 2000), role);
                    var texture = actor.GetComponentInChildren<Renderer>().sharedMaterial.mainTexture;
                    Assert.That(texture.width, Is.EqualTo(1024));
                    Assert.That(texture.height, Is.EqualTo(1024));
                    Assert.That(texture.filterMode, Is.EqualTo(FilterMode.Point));
                    if (id == "opening_ultimatum" && role == "Pasquale")
                    {
                        var gesture = actor.GetComponent(Game("StageGesture"));
                        var left = actor.transform.Find("Left");
                        Call(gesture, "Evaluate", 0f);
                        var restingArm = left.localRotation;
                        var mouth = actor.transform.Find("Head/Mouth");
                        float closed = mouth.localScale.y;
                        Call(gesture, "Evaluate", .65f);
                        Assert.That(mouth.localScale.y, Is.GreaterThan(closed * 1.5f), "Mouth opens on the demand");
                        Call(gesture, "Evaluate", 0f);
                        Assert.That(mouth.localScale.y, Is.EqualTo(closed).Within(.001f), "Pose can be scrubbed");
                        var facing = actor.transform.localRotation;
                        Call(gesture, "Evaluate", 1.35f);
                        Assert.That(Quaternion.Angle(restingArm, left.localRotation), Is.GreaterThan(35f), "Deed presented");
                        Call(gesture, "Evaluate", 12.65f);
                        Assert.That(Quaternion.Angle(facing, actor.transform.localRotation), Is.GreaterThan(50f), "Pasquale turns away");
                    }
                    if (id == "family_visit" && role == "Beatrice")
                    {
                        var gesture = actor.GetComponent(Game("StageGesture"));
                        var drawingArm = actor.transform.Find("Right");
                        Call(gesture, "Evaluate", 1f);
                        var listening = drawingArm.localRotation;
                        var mouth = actor.transform.Find("Head/Mouth");
                        float closed = mouth.localScale.y;
                        Call(gesture, "Evaluate", 6.51f);
                        Assert.That(mouth.localScale.y, Is.GreaterThan(closed * 1.5f), "Beatrice speaks on her own beat");
                        Call(gesture, "Evaluate", 7f);
                        var drawing = drawingArm.Find("Drawing");
                        Assert.That(Vector3.Dot(drawing.up, Vector3.up), Is.GreaterThan(.9f));
                        Assert.That(drawing.position.y, Is.GreaterThan(actor.transform.position.y + .9f));
                        Assert.That(Quaternion.Angle(listening, drawingArm.localRotation), Is.GreaterThan(35f), "Drawing raised on Beatrice's line");
                    }
                }
                Assert.That(Field(actor, "isTemporaryFallbackProxy"), Is.False, id + " / " + role);
                Assert.That(actor.GetComponentInChildren<Renderer>(true), Is.Not.Null, role);
            }
            var firstShot = shots.GetValue(0);
            float firstLens = (float)Field(firstShot, "fieldOfView");
            yield return WaitUntil(() => Mathf.Approximately(cutsceneCamera.fieldOfView, firstLens),
                id + " cuts to its first authored shot", 5f);
            Assert.That(cutsceneCamera.isActiveAndEnabled, Is.True, id);
            Assert.That(caption.text, Is.Not.Empty, id + " keeps dialogue visible across the cut");
            if (CaptureFrames)
            {
                yield return new WaitForSecondsRealtime(0.42f);
                CaptureFrame(cutsceneCamera, caption.GetComponentInParent<Canvas>().rootCanvas, id + "-coverage", 1280, 720);

                if (shots.Length > 1)
                {
                    float secondLens = (float)Field(shots.GetValue(1), "fieldOfView");
                    yield return WaitUntil(() => Mathf.Approximately(cutsceneCamera.fieldOfView, secondLens),
                        id + " cuts to its second authored shot", 8f);
                    yield return new WaitForSecondsRealtime(0.55f);
                    CaptureFrame(cutsceneCamera, caption.GetComponentInParent<Canvas>().rootCanvas, id + "-response", 1280, 720);
                }
            }
            // Rendering seven sizes can advance the unscaled clock past a cut on the next frame.
            // Capture the live subtitles after the shot checks, before requesting Skip.
            if (id == "opening_ultimatum")
            {
                var speaker = GameObject.Find("Speaker").GetComponent<TMP_Text>();
                CheckLayout(cutsceneCamera, id, caption, speaker, GameObject.Find("CutsceneSkipBtn").transform);
                speaker.ForceMeshUpdate();
                Assert.That(speaker.text, Does.Contain("Señor"));
                Assert.That(speaker.textInfo.characterInfo.Take(speaker.textInfo.characterCount)
                    .Any(c => c.isVisible && c.textElement.unicode == 0xF1), Is.True, "Rendered ñ in the opening");
            }
            Call(cutscenes, "Skip");
            yield return WaitUntil(() => skipDone && !(bool)Read(cutscenes, "IsPlaying"), id + " skipped");
            yield return null;
            Assert.That(GameObject.Find("CutsceneStage"), Is.Null, id);
            Assert.That(director.playableAsset, Is.Null, id);
            Assert.That((bool)Call(cutscenes, "HasPlayed", id), Is.True, id);
            Assert.That(Time.timeScale, Is.EqualTo(1f), id);
            Assert.That(camera.isActiveAndEnabled, Is.True, id);
            Assert.That((bool)Read(player, "GameplayInputAvailable"), Is.True, id);
        }
    }

    [UnityTest]
    [Timeout(300000)]
    public IEnumerator CustomerProfilesConsumeAndExhaustedFreezerChainThroughControls()
    {
        yield return EnterCampaign(true);
        Call(Manager, "DebugSetDay", 3);
        yield return ReachService();
        Call(Manager, "AdvancePhase");
        yield return WaitUntil(() => ButtonNamed("Summary Continue") != null, "Day 3 close");
        Click(ButtonNamed("Summary Continue"));
        yield return WaitUntil(() => State == "StoryEvent" && ButtonNamed("Continue") != null, "Day 4 story", 20f);
        Click(ButtonNamed("Continue"));
        yield return WaitUntil(() => State == "NightScavenging" && (bool)Read(Manager, "IsWorldAvailable"), "Day 4 night");

        // Advance to Day 4 morning prep (skipping shop via OnContinuePressed)
        Call(Manager, "AdvancePhase");
        yield return WaitUntil(() => State == "MorningPreparation" && ButtonNamed("Continue") != null, "Day 4 morning cutscene/notice");
        ButtonNamed("Continue").onClick.Invoke();
        yield return WaitUntil(() => Find("ShopUI") != null && (bool)Read(Find("ShopUI"), "IsShopping"), "Day 4 market");
        Call(Find("ShopUI"), "OnContinuePressed");
        yield return WaitUntil(() => State == "MorningPreparation" && (bool)Read(Manager, "IsWorldAvailable"), "Day 4 prep");

        var spawner = (Component)Find("ClientSpawner");
        var recipe = ((IList)Field(Find("RecipeManager"), "allRecipes")).Cast<object>().First();
        var profileType = Game("CustomerProfile");
        var init = Game("ClientNPC").GetMethod("Init", new[] { Game("ClientSpawner"), typeof(long), Game("RecipeData"), typeof(float), profileType });
        var profiles = new[]
        {
            (Name: "Normal", Patience: 30f, Tip: 0),
            (Name: "Impatient", Patience: 23.4f, Tip: 5),
            (Name: "Loyal", Patience: 37.2f, Tip: 6),
            (Name: "Demanding", Patience: 26.4f, Tip: 10),
            (Name: "StoryRelated", Patience: 33.6f, Tip: 0)
        };
        foreach (var profile in profiles)
        {
            var dummyGo = new GameObject("ProfileProbe");
            var npc = dummyGo.AddComponent(Game("ClientNPC"));
            init.Invoke(npc, new object[] { spawner, 999L, recipe, 30f, Enum.Parse(profileType, profile.Name) });
            Assert.That((float)Field(npc, "patienceTime"), Is.EqualTo(profile.Patience).Within(0.01f), profile.Name);
            Assert.That((int)Call(npc, "CalculateTip", false, false), Is.EqualTo(profile.Tip), profile.Name);
            Assert.That((int)Call(npc, "CalculateTip", false, true), Is.Zero, profile.Name);
            Object.Destroy(dummyGo);
        }

        // Enter freezer through ordinary player movement & E interaction (TryInteract)
        var player = (Component)Find("PlayerController");
        var entrance = (Component)Read(Manager, "Freezer");
        var grinder = (Component)Field(entrance, "grinder");
        var story = Find("StoryManager");

        bool originalFog = RenderSettings.fog;
        RenderSettings.fog = false;
        Color kitchenFogColor = RenderSettings.fogColor;
        float kitchenFogDensity = RenderSettings.fogDensity;

        IEnumerator AwaitPrompt(string expected)
        {
            float deadline = Time.realtimeSinceStartup + 3f;
            while (!((string)Read(player, "CurrentPrompt")).Contains(expected) && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That((string)Read(player, "CurrentPrompt"), Does.Contain(expected),
                $"State={State}, input={Read(player, "GameplayInputAvailable")}, position={player.transform.position}, inside={Read(entrance, "Inside")}");
        }

        Assert.That(Call(entrance, "CanInteract", player), Is.True, "Day four briefing unlocks the freezer");
        // Face the freezer door and use the player's normal interaction.
        Teleport(player, entrance.transform.position + Vector3.back * 1.15f, Quaternion.identity, true);
        yield return new WaitForFixedUpdate();
        yield return null;
        yield return AwaitPrompt("Enter freezer");
        Call(player, "TryInteract");
        yield return new WaitForFixedUpdate();
        Assert.That((bool)Read(entrance, "Inside"), Is.True);

        Assert.That(RenderSettings.fog, Is.True, "The freezer enables its fog on entry");

        // Start the grinder, then leave before the first portion finishes.
        Teleport(player, grinder.transform.position + Vector3.back * 0.9f, Quaternion.identity, true);
        yield return new WaitForFixedUpdate();
        yield return null;
        yield return AwaitPrompt("Load one portion");
        Call(player, "TryInteract");
        yield return null;
        yield return AwaitPrompt("Turn crank");
        Call(player, "TryInteract");
        Assert.That((bool)Read(grinder, "Grinding"), Is.True);
        // Cancel via Exit door!
        var exitDoor = ((Component[])entrance.GetComponentsInChildren(Game("ColdRoom"), true))
            .Single(c => Field(c, "action").ToString() == "Exit");
        Teleport(player, exitDoor.transform.position + Vector3.forward * 0.85f, Quaternion.LookRotation(Vector3.back), true);
        yield return new WaitForFixedUpdate();
        yield return AwaitPrompt("Back to kitchen");
        Call(player, "TryInteract");
        Assert.That((bool)Read(entrance, "Inside"), Is.False);
        Assert.That((bool)Read(grinder, "Grinding"), Is.False);
        Assert.That((int)Read(story, "BatchesRemaining"), Is.EqualTo(4), "Cancelled grind grants zero extra resources");
        Assert.That(RenderSettings.fog, Is.False, "Leaving restores the kitchen's fog toggle");
        Assert.That(RenderSettings.fogColor, Is.EqualTo(kitchenFogColor));
        Assert.That(RenderSettings.fogDensity, Is.EqualTo(kitchenFogDensity));
        RenderSettings.fog = originalFog;

        // Standard has 25 s of preparation. A grind takes 4.5 s and costs another 2.5 s.
        // Two mornings exercise persistence without extending the clock or bypassing the penalty.
        IEnumerator GrindPair(int start)
        {
            Teleport(player, entrance.transform.position + Vector3.back * 1.15f, Quaternion.identity, true);
            yield return new WaitForFixedUpdate();
            yield return AwaitPrompt("Enter freezer");
            Call(player, "TryInteract");
            Teleport(player, grinder.transform.position + Vector3.back * 0.9f, Quaternion.identity, true);
            yield return new WaitForFixedUpdate();
            yield return null;
            for (int remaining = start; remaining > start - 2; remaining--)
            {
                yield return AwaitPrompt("Load one portion");
                Call(player, "TryInteract");
                yield return null;
                yield return AwaitPrompt("Turn crank");
                Call(player, "TryInteract");
                Assert.That((bool)Read(grinder, "Grinding"), Is.True, $"Day {Read(Manager, "Day")}, {remaining} sealed, {Field(Manager, "phaseTimer")}s left");
                int expectedRemaining = remaining - 1;
                yield return WaitUntil(() => (int)Read(story, "BatchesRemaining") == expectedRemaining,
                    $"Grinder leaves {expectedRemaining} sealed portions");
                yield return null;
            }
            Teleport(player, exitDoor.transform.position + Vector3.forward * 0.85f, Quaternion.LookRotation(Vector3.back), true);
            yield return new WaitForFixedUpdate();
            yield return AwaitPrompt("Back to kitchen");
            Call(player, "TryInteract");
            Assert.That((bool)Read(entrance, "Inside"), Is.False);
        }

        yield return GrindPair(4);
        Assert.That(Read(story, "BatchesRemaining"), Is.EqualTo(2));
        // Complete the cold-room-to-ragu chain through service!
        Call(Manager, "AdvancePhase");
        yield return WaitUntil(() => State == "RestaurantOpen" && (bool)Read(Manager, "IsWorldAvailable"), "Day 4 service");
        for (int i = 0; i < 6; i++)
        {
            yield return WaitUntil(() => Read(spawner, "WindowCustomer") != null, "Customer at window", 35f);
            var c = Read(spawner, "WindowCustomer");
            if ((string)Field(Read(c, "WantedRecipe"), "recipeName") == "Naples ragù") break;
            yield return CookAndServeNext();
            yield return WaitUntil(() => Read(spawner, "WindowCustomer") == null || !ReferenceEquals(Read(spawner, "WindowCustomer"), c),
                "Served customer frees window immediately even while consuming aside");
        }
        yield return CookAndServeNext(reserve: true);
        Assert.That((bool)Call(story, "HasFlag", "reserve_served"), Is.True);

        Call(Manager, "AdvancePhase");
        yield return WaitUntil(() => ButtonNamed("Summary Continue") != null, "Day 4 close");
        Click(ButtonNamed("Summary Continue"));
        yield return WaitUntil(() => State == "StoryEvent" && ButtonNamed("Continue") != null, "Day 5 story", 20f);
        Click(ButtonNamed("Continue"));
        yield return WaitUntil(() => State == "NightScavenging" && (bool)Read(Manager, "IsWorldAvailable"), "Day 5 night");
        Call(Manager, "AdvancePhase");
        yield return WaitUntil(() => (bool)Read(Find("ShopUI"), "IsShopping"), "Day 5 market");
        Call(Find("ShopUI"), "OnContinuePressed");
        yield return WaitUntil(() => State == "MorningPreparation" && (bool)Read(Manager, "IsWorldAvailable"), "Day 5 prep");
        Assert.That(Read(story, "BatchesRemaining"), Is.EqualTo(2), "The sealed stock survives the night");
        yield return GrindPair(2);
        Teleport(player, entrance.transform.position + Vector3.back * 1.15f, Quaternion.identity, true);
        yield return new WaitForFixedUpdate();
        yield return null;
        yield return AwaitPrompt("Empty");
        Call(player, "TryInteract");
        Assert.That((bool)Read(entrance, "Inside"), Is.True, "Exhausted cold room remains accessible for narrative staging");
        Assert.That((bool)Call(grinder, "CanInteract", player), Is.False, "Grinder cannot grant additional resources when empty");
        Call(exitDoor, "Interact", player);
    }

    static void Restock() => Restock(3);

    static void Restock(int desired)
    {
        var economy = Economy;
        var shop = Find("ShopUI");
        var definitions = Resources.LoadAll("Ingredients", Game("IngredientData"));
        foreach (var definition in definitions.Where(item => (bool)Read(item, "IsSafe")))
        {
            var inventory = (IList)Field(economy, "inventory");
            int count = inventory.Cast<object>().Where(stack => (Object)Field(stack, "ingredient") == definition
                && !(bool)Read(Read(stack, "Portion"), "IsUnsafe")).Sum(stack => (int)Field(stack, "amount"));
            if (count >= desired) continue;
            var card = GameObject.Find("MarketCard_" + Field(definition, "ingredientName"));
            var price = card.GetComponentsInChildren<TMP_Text>().Single(label => label.name == "UnitPrice").text;
            int quoted = int.Parse(price.Split(' ')[0].TrimStart('$'));
            Assert.That(quoted, Is.InRange(1, (int)Read(definition, "MarketPrice")));
            for (int unit = count; unit < desired; unit++)
            {
                int before = (int)Read(economy, "Money");
                Call(shop, "BuyIngredient", definition);
                Assert.That(Read(economy, "Money"), Is.EqualTo(before - quoted), $"Market purchase of {definition.name}");
            }
        }
    }
}
