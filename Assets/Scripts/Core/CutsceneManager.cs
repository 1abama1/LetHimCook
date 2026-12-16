using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Playables;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;
using UnityEngine.UI;

public sealed class CutsceneManager : MonoBehaviour
{
    public static CutsceneManager Instance { get; private set; }

    private readonly Dictionary<string, CutsceneDefinition> _definitions = new(StringComparer.Ordinal);
    private readonly HashSet<string> _played = new(StringComparer.Ordinal);
    private readonly List<GameObject> _activeActors = new();

    private PlayableDirector _director;
    private Camera _cutsceneCamera;
    private Camera _mainCamera;
    private PlayerController _player;

    private Canvas _uiCanvas;
    private RectTransform _topBar;
    private RectTransform _bottomBar;
    private TMP_Text _titleLabel;
    private TMP_Text _speakerLabel;
    private TMP_Text _captionLabel;
    private Button _skipButton;

    private bool _isPlaying;
    private bool _skipRequested;
    private float _elapsed;

    public bool IsPlaying => _isPlaying;
    public string ActiveCutsceneId { get; private set; }
    public IReadOnlyCollection<string> PlayedCutscenes => _played;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
        SetupDirectorAndCamera();
        BuildLetterboxUI();
        RegisterDefaultDefinitions();
    }

    private void OnDestroy()
    {
        CleanupPlaybackState();
        if (_uiCanvas != null) Destroy(_uiCanvas.gameObject);
        if (_cutsceneCamera != null) Destroy(_cutsceneCamera.gameObject);
        if (Instance == this) Instance = null;
    }

    public static CutsceneManager EnsureInstalled(MonoBehaviour host)
    {
        if (Instance != null) return Instance;
        var existing = FindFirstObjectByType<CutsceneManager>();
        if (existing != null) return existing;
        var target = host != null ? host.gameObject : new GameObject("CutsceneManager");
        return target.AddComponent<CutsceneManager>();
    }

    public void RegisterDefinition(CutsceneDefinition definition)
    {
        if (definition == null || string.IsNullOrWhiteSpace(definition.cutsceneId)) return;
        _definitions[definition.cutsceneId] = definition;
    }

    public bool HasPlayed(string cutsceneId) => !string.IsNullOrEmpty(cutsceneId) && _played.Contains(cutsceneId);

    public bool HasDefinition(string cutsceneId) => !string.IsNullOrEmpty(cutsceneId) && _definitions.ContainsKey(cutsceneId);

    public void ResetPlayedHistory() => _played.Clear();

    public void Skip()
    {
        if (_isPlaying) _skipRequested = true;
    }

    public IEnumerator Play(string cutsceneId, Action onComplete = null)
    {
        if (_isPlaying || string.IsNullOrWhiteSpace(cutsceneId)) yield break;
        if (!_definitions.TryGetValue(cutsceneId, out var def) || def == null)
        {
            Debug.LogWarning($"[CutsceneManager] Cutscene '{cutsceneId}' not found.");
            onComplete?.Invoke();
            yield break;
        }
        if (def.onceOnly && _played.Contains(cutsceneId))
        {
            onComplete?.Invoke();
            yield break;
        }

        _isPlaying = true;
        _skipRequested = false;
        ActiveCutsceneId = cutsceneId;
        if (def.onceOnly) _played.Add(cutsceneId);

        _mainCamera = Camera.main;
        _player = FindFirstObjectByType<PlayerController>();

        ModalPause.Acquire(this);
        if (_player != null) _player.SetDialogueLock(true);

        Transform anchor = ResolveAnchor(def.anchorName);
        StageActors(def, anchor);

        if (def.fadeTransition && ScreenFader.Instance != null)
            yield return ScreenFader.Instance.FadeToBlack(0.25f);

        SwitchToCutsceneCamera(def, anchor, 0f);
        ShowLetterbox(def);
        StartTimeline(def);

        if (!string.IsNullOrEmpty(def.audioCue))
            AudioManager.Instance?.Play(def.audioCue);

        if (def.fadeTransition && ScreenFader.Instance != null)
            yield return ScreenFader.Instance.FadeFromBlack(0.28f);

        bool playedSecondary = string.IsNullOrEmpty(def.secondaryAudioCue);
        _elapsed = 0f;
        float totalDuration = Mathf.Max(0.5f, def.duration);

        while (_elapsed < totalDuration && !_skipRequested)
        {
            if (def.skippable && _elapsed > 0.25f && WasSkipPressed())
            {
                _skipRequested = true;
                break;
            }

            _elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_elapsed / totalDuration);

            if (!playedSecondary && _elapsed >= def.secondaryAudioDelay)
            {
                playedSecondary = true;
                AudioManager.Instance?.Play(def.secondaryAudioCue);
            }

            UpdateCameraDolly(def, anchor, t);
            UpdateDialogueBeats(def, _elapsed);
            yield return null;
        }

        if (def.fadeTransition && ScreenFader.Instance != null && !_skipRequested)
            yield return ScreenFader.Instance.FadeToBlack(0.22f);

        CleanupPlaybackState();

        if (def.fadeTransition && ScreenFader.Instance != null)
            yield return ScreenFader.Instance.FadeFromBlack(0.25f);

        onComplete?.Invoke();
    }

    private void SetupDirectorAndCamera()
    {
        _director = GetComponent<PlayableDirector>();
        if (_director == null) _director = gameObject.AddComponent<PlayableDirector>();
        _director.playOnAwake = false;
        _director.timeUpdateMode = DirectorUpdateMode.UnscaledGameTime;

        var camGo = new GameObject("CutsceneCamera");
        camGo.transform.SetParent(transform, false);
        _cutsceneCamera = camGo.AddComponent<Camera>();
        _cutsceneCamera.enabled = false;
        _cutsceneCamera.depth = 10f;
        if (camGo.GetComponent<UniversalAdditionalCameraData>() == null)
            camGo.AddComponent<UniversalAdditionalCameraData>();
        camGo.SetActive(false);
    }

    private Transform ResolveAnchor(string anchorName)
    {
        if (!string.IsNullOrEmpty(anchorName))
        {
            var found = GameObject.Find(anchorName);
            if (found != null) return found.transform;
        }
        var gm = GameManager.Instance;
        var temp = new GameObject(string.IsNullOrEmpty(anchorName) ? "CutsceneAnchor_Runtime" : anchorName);
        if (temp.scene != gameObject.scene) SceneManager.MoveGameObjectToScene(temp, gameObject.scene);
        temp.transform.position = gm != null ? gm.daySpawnPosition : Vector3.zero;
        return temp.transform;
    }

    private void StageActors(CutsceneDefinition def, Transform anchor)
    {
        ClearStagedActors();
        if (def.actorCues == null) return;
        foreach (var cue in def.actorCues)
        {
            if (cue.hideDuringPlayback) continue;
            var actor = CutsceneActorProxy.CreateStageActor(cue.role, anchor);
            if (actor == null) continue;
            actor.transform.localPosition = cue.localPosition;
            actor.transform.localRotation = Quaternion.Euler(cue.localEulerAngles);
            if (!string.IsNullOrEmpty(cue.animatorStateOrTrigger))
            {
                var anim = actor.GetComponentInChildren<Animator>();
                if (anim != null) anim.Play(cue.animatorStateOrTrigger, 0, 0f);
            }
            _activeActors.Add(actor);
        }
    }

    private void ClearStagedActors()
    {
        foreach (var actor in _activeActors)
            if (actor != null) Destroy(actor);
        _activeActors.Clear();
    }

    private void StartTimeline(CutsceneDefinition def)
    {
        var timeline = def.timelineAsset != null ? def.timelineAsset : CreateRuntimeTimeline(def);
        _director.playableAsset = timeline;
        _director.time = 0d;
        _director.Play();
    }

    private TimelineAsset CreateRuntimeTimeline(CutsceneDefinition def)
    {
        var asset = ScriptableObject.CreateInstance<TimelineAsset>();
        asset.name = $"TL_{def.cutsceneId}";
        var activationTrack = asset.CreateTrack<ActivationTrack>(null, "Stage");
        var clip = activationTrack.CreateDefaultClip();
        clip.start = 0d;
        clip.duration = Mathf.Max(0.5f, def.duration);
        _director.SetGenericBinding(activationTrack, _cutsceneCamera.gameObject);
        return asset;
    }

    private void SwitchToCutsceneCamera(CutsceneDefinition def, Transform anchor, float t)
    {
        if (_mainCamera == null) _mainCamera = Camera.main;
        if (_mainCamera != null)
        {
            var topDown = _mainCamera.GetComponent<TopDownCamera>();
            if (topDown != null) topDown.enabled = false;
            _cutsceneCamera.cullingMask = _mainCamera.cullingMask;
            _cutsceneCamera.clearFlags = _mainCamera.clearFlags;
            _cutsceneCamera.backgroundColor = _mainCamera.backgroundColor;
        }
        _cutsceneCamera.fieldOfView = def.fieldOfView;
        _cutsceneCamera.gameObject.SetActive(true);
        _cutsceneCamera.enabled = true;
        UpdateCameraDolly(def, anchor, t);
    }

    private void UpdateCameraDolly(CutsceneDefinition def, Transform anchor, float t)
    {
        if (_cutsceneCamera == null || anchor == null) return;
        float smooth = Mathf.SmoothStep(0f, 1f, t);
        Vector3 localOffset = Vector3.Lerp(def.cameraStartOffset, def.cameraEndOffset, smooth);
        _cutsceneCamera.transform.position = anchor.TransformPoint(localOffset);
        _cutsceneCamera.transform.LookAt(anchor.TransformPoint(def.cameraLookOffset));
    }

    private void UpdateDialogueBeats(CutsceneDefinition def, float elapsed)
    {
        if (_speakerLabel == null || _captionLabel == null) return;
        string speaker = "";
        string line = "";
        if (def.dialogueBeats != null)
        {
            foreach (var beat in def.dialogueBeats)
            {
                if (elapsed >= beat.startTime && elapsed <= beat.endTime)
                {
                    speaker = beat.speaker;
                    line = beat.line;
                    break;
                }
            }
        }
        _speakerLabel.text = speaker;
        _captionLabel.text = line;
    }

    private void ShowLetterbox(CutsceneDefinition def)
    {
        if (_uiCanvas == null) return;
        _titleLabel.text = def.title;
        _speakerLabel.text = "";
        _captionLabel.text = "";
        _skipButton.gameObject.SetActive(def.skippable);
        _uiCanvas.gameObject.SetActive(true);
        if (def.skippable) EventSystem.current?.SetSelectedGameObject(_skipButton.gameObject);
    }

    private void CleanupPlaybackState()
    {
        if (_director != null && _director.state == PlayState.Playing)
        {
            _director.time = _director.duration;
            _director.Evaluate();
            _director.Stop();
        }
        ClearStagedActors();

        if (_cutsceneCamera != null)
        {
            _cutsceneCamera.enabled = false;
            _cutsceneCamera.gameObject.SetActive(false);
        }
        if (_mainCamera != null)
        {
            var topDown = _mainCamera.GetComponent<TopDownCamera>();
            if (topDown != null) topDown.enabled = true;
        }
        if (_uiCanvas != null) _uiCanvas.gameObject.SetActive(false);

        if (_player != null) _player.SetDialogueLock(false);
        ModalPause.Release(this);
        _isPlaying = false;
        _skipRequested = false;
        ActiveCutsceneId = null;
    }

    private static bool WasSkipPressed()
    {
        if (Keyboard.current != null && (Keyboard.current.escapeKey.wasPressedThisFrame
            || Keyboard.current.spaceKey.wasPressedThisFrame))
            return true;
        return Gamepad.current != null && Gamepad.current.bButton.wasPressedThisFrame;
    }

    private void BuildLetterboxUI()
    {
        var go = new GameObject("CutsceneCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        if (go.scene != gameObject.scene) SceneManager.MoveGameObjectToScene(go, gameObject.scene);
        _uiCanvas = go.GetComponent<Canvas>();
        _uiCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _uiCanvas.sortingOrder = 996;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        _topBar = Bar(go.transform, "TopLetterbox", 1f, 1f, new Vector2(0f, -52f), 104f);
        _bottomBar = Bar(go.transform, "BottomLetterbox", 0f, 0f, new Vector2(0f, 78f), 156f);

        _titleLabel = Label(_topBar, "SceneTitle", 22f, new Color(0.86f, 0.72f, 0.48f), Vector2.zero, new Vector2(1200f, 44f), TextAlignmentOptions.Center);
        _speakerLabel = Label(_bottomBar, "Speaker", 24f, new Color(0.92f, 0.78f, 0.50f), new Vector2(0f, 40f), new Vector2(1400f, 34f), TextAlignmentOptions.Center);
        _captionLabel = Label(_bottomBar, "Caption", 26f, new Color(0.95f, 0.93f, 0.86f), new Vector2(0f, -12f), new Vector2(1450f, 72f), TextAlignmentOptions.Center);
        _captionLabel.textWrappingMode = TextWrappingModes.Normal;

        var skipGo = new GameObject("CutsceneSkipBtn", typeof(RectTransform), typeof(Image), typeof(Button));
        skipGo.transform.SetParent(_bottomBar, false);
        var srt = (RectTransform)skipGo.transform;
        srt.anchorMin = srt.anchorMax = new Vector2(1f, 0.5f);
        srt.sizeDelta = new Vector2(170f, 42f);
        srt.anchoredPosition = new Vector2(-115f, 0f);
        skipGo.GetComponent<Image>().color = new Color(0.18f, 0.16f, 0.14f, 0.92f);
        _skipButton = skipGo.GetComponent<Button>();
        _skipButton.onClick.AddListener(Skip);
        Label(skipGo.transform, "SkipLabel", 18f, new Color(0.86f, 0.80f, 0.68f), Vector2.zero, new Vector2(154f, 36f), TextAlignmentOptions.Center).text = "Skip [Esc]";

        go.SetActive(false);
    }

    private static RectTransform Bar(Transform parent, string name, float anchorY, float pivotY, Vector2 pos, float height)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = new Color(0.02f, 0.02f, 0.02f, 0.94f);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = new Vector2(0f, anchorY);
        rt.anchorMax = new Vector2(1f, anchorY);
        rt.pivot = new Vector2(0.5f, pivotY);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(0f, height);
        return rt;
    }

    private static TMP_Text Label(Transform parent, string name, float size, Color color, Vector2 pos, Vector2 box, TextAlignmentOptions align)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var tmp = go.GetComponent<TextMeshProUGUI>();
        StoryManager.ApplyFont(tmp);
        tmp.fontSize = size;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 14f;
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

    private void RegisterDefaultDefinitions()
    {
        foreach (var loaded in Resources.LoadAll<CutsceneDefinition>("Cutscenes"))
            RegisterDefinition(loaded);

        RegisterFallbackIfMissing("opening_ultimatum", "OCTOBER 1950 · SPACCANAPOLI", 3.2f, "CutsceneAnchor_Pass",
            new Vector3(-2.6f, 1.85f, -2.2f), new Vector3(-2.0f, 1.75f, -1.5f), new Vector3(0f, 1.15f, 0f),
            "warning", null, 0f,
            new[]
            {
                new CutsceneActorCue { role = CutsceneActorRole.Pasquale, localPosition = new Vector3(0.4f, 0f, 0.3f), localEulerAngles = new Vector3(0f, -90f, 0f) },
                new CutsceneActorCue { role = CutsceneActorRole.Angelo, localPosition = new Vector3(-1.3f, 0f, 0.1f), localEulerAngles = new Vector3(0f, 90f, 0f) }
            },
            new[]
            {
                new CutsceneDialogueBeat { startTime = 0.2f, endTime = 1.7f, speaker = "Señor P.", line = "Five years since the heist, Angelo. Three thousand dollars by Day 7 — or the deed." },
                new CutsceneDialogueBeat { startTime = 1.75f, endTime = 3.1f, speaker = "Señor P.", line = "Nino and Il Gufo watch the port road. Keep the stoves lit." }
            });

        RegisterFallbackIfMissing("day2_pressure", "DAY 2 · TALLYING THE DRAWER", 2.6f, "CutsceneAnchor_Kitchen",
            new Vector3(-2.2f, 2.0f, -2.5f), new Vector3(-1.5f, 1.8f, -1.9f), new Vector3(0f, 1.0f, 0f),
            "till", null, 0f,
            new[]
            {
                new CutsceneActorCue { role = CutsceneActorRole.Angelo, localPosition = Vector3.zero, localEulerAngles = new Vector3(0f, 20f, 0f) }
            },
            new[]
            {
                new CutsceneDialogueBeat { startTime = 0.2f, endTime = 2.4f, speaker = "Angelo", line = "Flour, oil, tomatoes... the honest ledger barely covers the lights." }
            });

        RegisterFallbackIfMissing("night3_vincenzo", "ALLEYWAY · NIGHT 3", 3.4f, "CutsceneAnchor_Alley",
            new Vector3(-3.0f, 2.1f, -2.8f), new Vector3(-2.2f, 1.9f, -2.0f), new Vector3(0f, 0.9f, 0f),
            "night_start", "freezer", 1.3f,
            new[]
            {
                new CutsceneActorCue { role = CutsceneActorRole.Vincenzo, localPosition = new Vector3(0.6f, 0f, 0.5f), localEulerAngles = new Vector3(0f, -135f, 0f) }
            },
            new[]
            {
                new CutsceneDialogueBeat { startTime = 0.2f, endTime = 1.7f, speaker = "Alleyway", line = "Shouting near the dumpsters. A heavy crate overturns out of sight." },
                new CutsceneDialogueBeat { startTime = 1.75f, endTime = 3.3f, speaker = "Angelo", line = "Before dawn, the alley is empty. Only Vincenzo's cart remains." }
            });

        RegisterFallbackIfMissing("day4_coldroom", "DAY 4 · THE LOCKED CELLAR", 2.8f, "CutsceneAnchor_Freezer",
            new Vector3(-2.4f, 1.9f, 1.5f), new Vector3(-1.6f, 1.7f, 0.9f), new Vector3(0f, 1.1f, 0f),
            "freezer", "grinder", 1.2f,
            new[]
            {
                new CutsceneActorCue { role = CutsceneActorRole.Angelo, localPosition = new Vector3(-1.0f, 0f, 0.4f), localEulerAngles = new Vector3(0f, 70f, 0f) }
            },
            new[]
            {
                new CutsceneDialogueBeat { startTime = 0.2f, endTime = 2.7f, speaker = "Angelo", line = "Four sealed parcels behind the latch. Nobody asks what the butcher sent." }
            });

        RegisterFallbackIfMissing("inspector_arrival", "MUNICIPAL SANITATION", 2.6f, "CutsceneAnchor_Kitchen",
            new Vector3(-2.4f, 1.8f, -2.3f), new Vector3(-1.6f, 1.7f, -1.7f), new Vector3(0.3f, 1.2f, 0.3f),
            "warning", null, 0f,
            new[]
            {
                new CutsceneActorCue { role = CutsceneActorRole.Corbo, localPosition = new Vector3(0.6f, 0f, 0.5f), localEulerAngles = new Vector3(0f, -135f, 0f), animatorStateOrTrigger = "Inspect" }
            },
            new[]
            {
                new CutsceneDialogueBeat { startTime = 0.2f, endTime = 2.5f, speaker = "Corbo", line = "Pasquale sends his regards, Angelo. Let us inspect your stations." }
            });

        RegisterFallbackIfMissing("family_visit", "FELICIA & BEATRICE", 3.4f, "CutsceneAnchor_Pass",
            new Vector3(-2.5f, 1.75f, -2.0f), new Vector3(-1.9f, 1.65f, -1.4f), new Vector3(0.2f, 1.0f, 0f),
            "day_start", null, 0f,
            new[]
            {
                new CutsceneActorCue { role = CutsceneActorRole.Felicia, localPosition = new Vector3(0.6f, 0f, 0.4f), localEulerAngles = new Vector3(0f, -90f, 0f) },
                new CutsceneActorCue { role = CutsceneActorRole.Beatrice, localPosition = new Vector3(0.9f, 0f, -0.35f), localEulerAngles = new Vector3(0f, -100f, 0f) },
                new CutsceneActorCue { role = CutsceneActorRole.Angelo, localPosition = new Vector3(-1.1f, 0f, 0f), localEulerAngles = new Vector3(0f, 90f, 0f) }
            },
            new[]
            {
                new CutsceneDialogueBeat { startTime = 0.2f, endTime = 1.8f, speaker = "Felicia", line = "We brought fresh aprons and Beatrice's drawing of the bakery in Lyon." },
                new CutsceneDialogueBeat { startTime = 1.85f, endTime = 3.3f, speaker = "Beatrice", line = "Papà, are we really leaving soon?" }
            });

        RegisterFallbackIfMissing("lorenzo_manifestation", "SPOKEN FROM THE CORNER", 2.6f, "CutsceneAnchor_Corner",
            new Vector3(1.8f, 1.7f, 1.8f), new Vector3(1.2f, 1.6f, 1.2f), new Vector3(0f, 1.2f, 0f),
            "freezer", null, 0f,
            new[]
            {
                new CutsceneActorCue { role = CutsceneActorRole.Lorenzo, localPosition = Vector3.zero, localEulerAngles = new Vector3(0f, -135f, 0f) }
            },
            new[]
            {
                new CutsceneDialogueBeat { startTime = 0.2f, endTime = 2.5f, speaker = "Lorenzo", line = "You said you would wait in the car, Angelo. How much was my share?" }
            });

        RegisterFallbackIfMissing("day7_settlement", "20:00 · THE DEADLINE", 3.0f, "CutsceneAnchor_Pass",
            new Vector3(-2.6f, 1.85f, -2.0f), new Vector3(-1.8f, 1.7f, -1.3f), new Vector3(0.2f, 1.15f, 0f),
            "warning", null, 0f,
            new[]
            {
                new CutsceneActorCue { role = CutsceneActorRole.Pasquale, localPosition = new Vector3(0.5f, 0f, 0.2f), localEulerAngles = new Vector3(0f, -90f, 0f) },
                new CutsceneActorCue { role = CutsceneActorRole.Angelo, localPosition = new Vector3(-1.2f, 0f, 0f), localEulerAngles = new Vector3(0f, 90f, 0f) }
            },
            new[]
            {
                new CutsceneDialogueBeat { startTime = 0.2f, endTime = 2.9f, speaker = "Señor P.", line = "Eight o'clock, Angelo. Put the three thousand on the steel — or sign the deed." }
            });

        RegisterFallbackIfMissing("ending_paid", "PORT ROAD · RAIN", 3.6f, "CutsceneAnchor_Street",
            new Vector3(-2.8f, 1.9f, -2.6f), new Vector3(-2.0f, 1.75f, -1.8f), new Vector3(0f, 1.1f, 0f),
            "till", null, 0f,
            new[]
            {
                new CutsceneActorCue { role = CutsceneActorRole.Felicia, localPosition = new Vector3(0.2f, 0f, 0.3f), localEulerAngles = new Vector3(0f, 180f, 0f) },
                new CutsceneActorCue { role = CutsceneActorRole.Beatrice, localPosition = new Vector3(-0.35f, 0f, 0.2f), localEulerAngles = new Vector3(0f, 175f, 0f) },
                new CutsceneActorCue { role = CutsceneActorRole.Angelo, localPosition = new Vector3(0f, 0f, -1.1f), localEulerAngles = Vector3.zero }
            },
            new[]
            {
                new CutsceneDialogueBeat { startTime = 0.2f, endTime = 1.8f, speaker = "Angelo", line = "The Trattoria belongs to Pasquale now. The keys stay on the hook." },
                new CutsceneDialogueBeat { startTime = 1.85f, endTime = 3.5f, speaker = "Felicia", line = "They are alive, Angelo. Come inside out of the rain." }
            });

        RegisterFallbackIfMissing("ending_unpaid", "EMPTY KITCHEN", 3.6f, "CutsceneAnchor_Kitchen",
            new Vector3(-2.5f, 2.2f, -2.5f), new Vector3(-3.3f, 2.6f, -3.3f), new Vector3(0f, 0.9f, 0f),
            "freezer", null, 0f,
            new[]
            {
                new CutsceneActorCue { role = CutsceneActorRole.Angelo, localPosition = Vector3.zero, localEulerAngles = new Vector3(0f, 45f, 0f) }
            },
            new[]
            {
                new CutsceneDialogueBeat { startTime = 0.2f, endTime = 1.8f, speaker = "Señor P.", line = "You came up short, Angelo. We already visited your apartment." },
                new CutsceneDialogueBeat { startTime = 1.85f, endTime = 3.5f, speaker = "Spaccanapoli", line = "The stove goes cold. When he reaches home, the stairwell is quiet." }
            });
    }

    private void RegisterFallbackIfMissing(string id, string title, float duration, string anchor,
        Vector3 camStart, Vector3 camEnd, Vector3 camLook, string audioCue, string secondaryCue, float secondaryDelay,
        CutsceneActorCue[] actors, CutsceneDialogueBeat[] beats)
    {
        if (_definitions.ContainsKey(id)) return;
        var def = ScriptableObject.CreateInstance<CutsceneDefinition>();
        def.name = id;
        def.hideFlags = HideFlags.DontSave;
        def.cutsceneId = id;
        def.title = title;
        def.duration = duration;
        def.anchorName = anchor;
        def.cameraStartOffset = camStart;
        def.cameraEndOffset = camEnd;
        def.cameraLookOffset = camLook;
        def.audioCue = audioCue;
        def.secondaryAudioCue = secondaryCue;
        def.secondaryAudioDelay = secondaryDelay;
        def.actorCues = actors;
        def.dialogueBeats = beats;
        RegisterDefinition(def);
    }
}
