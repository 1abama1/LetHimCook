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
    private readonly List<Renderer> _hiddenWorldRenderers = new();
    private readonly List<StageGesture> _stageGestures = new();
    private Transform _stagedAngelo;
    private Quaternion _angeloFacing;
    private AngeloExpression _expression;
    private readonly List<CutsceneDefinition> _fallbackDefinitions = new();

    private PlayableDirector _director;
    private Camera _cutsceneCamera;
    private Camera _mainCamera;
    private PlayerController _player;
    private GameObject _stageRoot;
    private GameObject _temporaryAnchor;
    private GameObject _previousSelection;
    private ScreenFader _activeFader;
    private bool _mainCameraWasEnabled;
    private bool _viewActive;

    private Canvas _uiCanvas;
    private RectTransform _topBar;
    private RectTransform _bottomBar;
    private TMP_Text _titleLabel;
    private TMP_Text _speakerLabel;
    private TMP_Text _captionLabel;
    private Button _skipButton;

    private bool _isPlaying;
    private bool _skipRequested;
    private bool _canSkip;
    private int _visibleBeat = -1;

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
        if (_isPlaying)
        {
            if (_activeFader != null) _activeFader.SetTransparent();
            CleanupPlaybackState();
        }
        foreach (var definition in _fallbackDefinitions)
            if (definition != null) Destroy(definition);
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

    internal void RestorePlayedHistory(string[] ids)
    {
        _played.Clear();
        _played.UnionWith(ids);
    }

    public void ResetPlayedHistory() => _played.Clear();

    public void Skip()
    {
        if (_isPlaying && _canSkip) _skipRequested = true;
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
        _canSkip = def.skippable;
        ActiveCutsceneId = cutsceneId;
        _mainCamera = Camera.main;
        _player = FindFirstObjectByType<PlayerController>();
        _activeFader = def.fadeTransition ? ScreenFader.Instance : null;

        ModalPause.Acquire(this);
        if (_player != null) _player.SetDialogueLock(true);

        try
        {
            if (_activeFader != null)
                yield return _activeFader.FadeToBlack(0.25f);

            if (!_skipRequested)
            {
                Transform anchor = ResolveAnchor(def.anchorName);
                StageActors(def, anchor);
                SwitchToCutsceneCamera(def, anchor);
                ShowLetterbox(def);

                if (_activeFader != null)
                    yield return _activeFader.FadeFromBlack(0.28f);

                if (!_skipRequested)
                    yield return PlaySequence(def, anchor);
            }

            if (_activeFader != null && _viewActive)
                yield return _activeFader.FadeToBlack(_skipRequested ? 0.12f : 0.22f);

            _canSkip = false;
            RestoreWorldView();
            if (_activeFader != null)
            {
                yield return _activeFader.FadeFromBlack(0.25f);
                _activeFader = null;
            }
        }
        finally
        {
            if (_activeFader != null) _activeFader.SetTransparent();
            CleanupPlaybackState();
        }

        if (def.onceOnly) _played.Add(cutsceneId);
        onComplete?.Invoke();
    }

    private IEnumerator PlaySequence(CutsceneDefinition def, Transform anchor)
    {
        StartTimeline(def);
        if (!string.IsNullOrEmpty(def.audioCue))
            AudioManager.Instance?.Play(def.audioCue);

        bool playedSecondary = string.IsNullOrEmpty(def.secondaryAudioCue);
        float elapsed = 0f;
        float totalDuration = Mathf.Max(0.5f, def.duration);
        while (elapsed < totalDuration && !_skipRequested)
        {
            if (elapsed > 0.25f && WasSkipPressed()) Skip();
            if (_skipRequested) break;

            if (!playedSecondary && elapsed >= def.secondaryAudioDelay)
            {
                playedSecondary = true;
                AudioManager.Instance?.Play(def.secondaryAudioCue);
            }

            foreach (var gesture in _stageGestures) gesture.Evaluate(elapsed);
            DirectAngelo(def.cutsceneId, elapsed);
            _expression?.Evaluate(elapsed);
            FrameShot(def, anchor, elapsed, totalDuration);
            UpdateDialogueBeats(def, elapsed);
            yield return null;
            elapsed += Time.unscaledDeltaTime;
        }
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
        var temp = _temporaryAnchor = new GameObject("CutsceneAnchor_Runtime");
        if (temp.scene != gameObject.scene) SceneManager.MoveGameObjectToScene(temp, gameObject.scene);
        temp.transform.position = gm != null ? gm.daySpawnPosition : Vector3.zero;
        return temp.transform;
    }

    private void StageActors(CutsceneDefinition def, Transform anchor)
    {
        _stageRoot = new GameObject("CutsceneStage");
        _stageRoot.transform.SetParent(anchor, false);
        if (def.stageLightIntensity > 0f)
        {
            var fill = new GameObject("StageFill").AddComponent<Light>();
            fill.transform.SetParent(_stageRoot.transform, false);
            var offset = Vector3.Lerp(def.cameraStartOffset, def.cameraLookOffset, 0.45f);
            fill.transform.localPosition = offset + Vector3.up * 1.4f;
            fill.type = LightType.Point;
            fill.shadows = LightShadows.None;
            fill.color = def.stageLightColor;
            fill.intensity = def.stageLightIntensity * 2.8f;
            fill.range = 7f;

            // A low light behind the cast separates dark coats from the shutters.
            var rim = new GameObject("Window light").AddComponent<Light>();
            rim.transform.SetParent(_stageRoot.transform, false);
            var back = Vector3.ProjectOnPlane(def.cameraLookOffset - def.cameraStartOffset, Vector3.up).normalized;
            rim.transform.localPosition = def.cameraLookOffset + back * 1.5f + Vector3.up * 1.65f;
            rim.type = LightType.Point;
            rim.color = new Color(.49f, .76f, 1f);
            rim.range = 4.6f;
            rim.intensity = def.stageLightIntensity * 1.9f;
        }
        // The gameplay spawn may be visible even in a shot without Angelo.
        HideWorldActor(_player);
        if (def.actorCues == null) return;

        foreach (var cue in def.actorCues)
        {
            if (cue.hideDuringPlayback) continue;
            var actor = CutsceneActorProxy.CreateStageActor(cue, _stageRoot.transform);
            actor.transform.localPosition = cue.localPosition;
            actor.transform.localRotation = Quaternion.Euler(cue.localEulerAngles);
            if (cue.role == CutsceneActorRole.Angelo)
            {
                _stagedAngelo = actor.transform;
                _angeloFacing = actor.transform.localRotation;
                _expression = new AngeloExpression(actor.gameObject, def);
            }
            if (actor.TryGetComponent<StageGesture>(out var gesture))
            {
                gesture.Begin(def);
                _stageGestures.Add(gesture);
            }

            Component worldActor = cue.role switch
            {
                CutsceneActorRole.Corbo => FindFirstObjectByType<InspectorAI>(),
                CutsceneActorRole.Vincenzo => FindFirstObjectByType<HomelessNPC>(),
                _ => null
            };
            HideWorldActor(worldActor);

            if (string.IsNullOrEmpty(cue.animatorStateOrTrigger)) continue;
            var animator = actor.GetComponentInChildren<Animator>();
            if (animator == null || animator.runtimeAnimatorController == null) continue;
            int state = Animator.StringToHash($"{animator.GetLayerName(0)}.{cue.animatorStateOrTrigger}");
            if (animator.HasState(0, state)) animator.Play(state, 0, 0f);
        }
    }

    private void HideWorldActor(Component actor)
    {
        if (actor == null) return;
        foreach (var renderer in actor.GetComponentsInChildren<Renderer>())
        {
            if (renderer.forceRenderingOff) continue;
            renderer.forceRenderingOff = true;
            _hiddenWorldRenderers.Add(renderer);
        }
    }

    private void StartTimeline(CutsceneDefinition def)
    {
        if (def.timelineAsset == null) return;
        _director.playableAsset = def.timelineAsset;
        foreach (var track in def.timelineAsset.GetOutputTracks())
            if (track is ActivationTrack) _director.SetGenericBinding(track, _stageRoot);
        _director.time = 0d;
        _director.Play();
    }

    private void SwitchToCutsceneCamera(CutsceneDefinition def, Transform anchor)
    {
        _viewActive = true;
        if (_mainCamera != null)
        {
            _mainCameraWasEnabled = _mainCamera.enabled;
            _cutsceneCamera.cullingMask = _mainCamera.cullingMask;
            _cutsceneCamera.clearFlags = _mainCamera.clearFlags;
            _cutsceneCamera.backgroundColor = _mainCamera.backgroundColor;
            if (_mainCamera.TryGetComponent<UniversalAdditionalCameraData>(out var sourceData))
            {
                var targetData = _cutsceneCamera.GetUniversalAdditionalCameraData();
                targetData.renderPostProcessing = sourceData.renderPostProcessing;
                targetData.volumeLayerMask = sourceData.volumeLayerMask;
                targetData.volumeTrigger = sourceData.volumeTrigger;
            }
            _mainCamera.enabled = false;
        }
        // Keep the skyline local to the shot so the kitchen's ambient probe stays unchanged.
        if (!_cutsceneCamera.TryGetComponent(out Skybox sky))
            sky = _cutsceneCamera.gameObject.AddComponent<Skybox>();
        sky.material = Resources.Load<Material>(def.stageLightColor.b > def.stageLightColor.r
            ? "NaplesNight" : "NaplesDusk");
        _cutsceneCamera.clearFlags = CameraClearFlags.Skybox;
        FrameShot(def, anchor, 0f, Mathf.Max(0.5f, def.duration));
        _cutsceneCamera.gameObject.SetActive(true);
        _cutsceneCamera.enabled = true;
    }

    private void FrameShot(CutsceneDefinition def, Transform anchor, float elapsed, float totalDuration)
    {
        if (_cutsceneCamera == null || anchor == null) return;

        Vector3 position = Vector3.Lerp(def.cameraStartOffset, def.cameraEndOffset,
            Mathf.SmoothStep(0f, 1f, elapsed / totalDuration));
        Vector3 lookAt = def.cameraLookOffset;
        float fieldOfView = def.fieldOfView;
        var shots = def.cameraShots;
        if (shots != null)
        {
            for (int i = shots.Length - 1; i >= 0; i--)
            {
                var shot = shots[i];
                if (elapsed < shot.startTime) continue;
                float endTime = i + 1 < shots.Length ? shots[i + 1].startTime : totalDuration;
                float progress = Mathf.InverseLerp(shot.startTime, endTime, elapsed);
                position = shot.localPosition + shot.localTravel * Mathf.SmoothStep(0f, 1f, progress);
                lookAt = shot.localLookAt;
                fieldOfView = shot.fieldOfView;
                break;
            }
        }

        _cutsceneCamera.fieldOfView = fieldOfView;
        _cutsceneCamera.transform.position = anchor.TransformPoint(position);
        _cutsceneCamera.transform.LookAt(anchor.TransformPoint(lookAt), anchor.up);
    }

    private void DirectAngelo(string cutsceneId, float elapsed)
    {
        if (_stagedAngelo == null) return;

        Vector3 posture = cutsceneId switch
        {
            "opening_ultimatum" => Vector3.Lerp(new Vector3(0f, 1f, 0f), new Vector3(9f, 10f, 3f),
                EaseIntoReaction(elapsed, 6.55f, 1.1f)),
            "day2_pressure" => Vector3.Lerp(Vector3.zero, new Vector3(11f, -10f, -2f),
                EaseIntoReaction(elapsed, 2.1f, 1.4f)),
            "day4_coldroom" => Vector3.Lerp(Vector3.zero, new Vector3(10f, 3f, -4f),
                EaseIntoReaction(elapsed, 1.6f, 1.35f)),
            "family_visit" => Vector3.Lerp(Vector3.zero, new Vector3(7f, 13f, -3f),
                EaseIntoReaction(elapsed, 6.42f, 0.82f)),
            "day7_settlement" => Vector3.Lerp(new Vector3(4f, 0f, 0f), new Vector3(-5f, -6f, 2f),
                EaseIntoReaction(elapsed, 3.2f, 0.9f)),
            "ending_paid" => Vector3.Lerp(new Vector3(8f, -3f, 0f), new Vector3(-3f, 10f, -3f),
                EaseIntoReaction(elapsed, 6.02f, 1.28f)),
            "ending_unpaid" => Vector3.Lerp(Vector3.zero, new Vector3(15f, -14f, 4f),
                EaseIntoReaction(elapsed, 5.22f, 1.6f)),
            _ => Vector3.zero
        };

        _stagedAngelo.localRotation = _angeloFacing * Quaternion.Euler(posture);
    }

    private static float EaseIntoReaction(float elapsed, float onset, float duration)
    {
        return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(onset, onset + duration, elapsed));
    }

    private void UpdateDialogueBeats(CutsceneDefinition def, float elapsed)
    {
        if (def.dialogueBeats == null) return;
        int visibleBeat = -1;
        for (int i = 0; i < def.dialogueBeats.Length; i++)
        {
            var beat = def.dialogueBeats[i];
            if (elapsed < beat.startTime || elapsed > beat.endTime) continue;
            visibleBeat = i;
            break;
        }
        if (visibleBeat == _visibleBeat) return;
        _visibleBeat = visibleBeat;
        _speakerLabel.text = visibleBeat >= 0 ? def.dialogueBeats[visibleBeat].speaker : "";
        _captionLabel.text = visibleBeat >= 0 ? def.dialogueBeats[visibleBeat].line : "";
    }

    private void ShowLetterbox(CutsceneDefinition def)
    {
        if (_uiCanvas == null) return;
        _titleLabel.text = def.title;
        _visibleBeat = -1;
        _speakerLabel.text = "";
        _captionLabel.text = "";
        _skipButton.gameObject.SetActive(def.skippable);
        if (def.skippable)
        {
            var skipText = _skipButton.GetComponentInChildren<TMP_Text>();
            if (skipText != null)
                skipText.text = PlayerController.ActiveUsesGamepad() ? "Skip [B]" : "Skip [Esc]";
        }
        _uiCanvas.gameObject.SetActive(true);
        if (def.skippable && EventSystem.current != null)
        {
            _previousSelection = EventSystem.current.currentSelectedGameObject;
            EventSystem.current.SetSelectedGameObject(_skipButton.gameObject);
        }
    }

    private void RestoreWorldView()
    {
        if (_director != null && _director.playableAsset is TimelineAsset timeline)
        {
            _director.Stop();
            foreach (var track in timeline.GetOutputTracks())
                if (track is ActivationTrack) _director.ClearGenericBinding(track);
            _director.playableAsset = null;
        }

        if (_stageRoot != null)
        {
            _stageRoot.SetActive(false);
            Destroy(_stageRoot);
        }
        if (_temporaryAnchor != null) Destroy(_temporaryAnchor);
        _stageRoot = null;
        _stageGestures.Clear();
        _stagedAngelo = null;
        _expression = null;
        _temporaryAnchor = null;
        foreach (var renderer in _hiddenWorldRenderers)
            if (renderer != null) renderer.forceRenderingOff = false;
        _hiddenWorldRenderers.Clear();

        if (_cutsceneCamera != null)
        {
            _cutsceneCamera.enabled = false;
            _cutsceneCamera.gameObject.SetActive(false);
        }
        if (_viewActive && _mainCamera != null)
            _mainCamera.enabled = _mainCameraWasEnabled;
        _viewActive = false;

        var events = EventSystem.current;
        if (events != null && _skipButton != null && events.currentSelectedGameObject == _skipButton.gameObject)
            events.SetSelectedGameObject(_previousSelection != null && _previousSelection.activeInHierarchy ? _previousSelection : null);
        _previousSelection = null;
        if (_uiCanvas != null) _uiCanvas.gameObject.SetActive(false);
    }

    private void CleanupPlaybackState()
    {
        if (!_isPlaying) return;
        RestoreWorldView();
        if (_player != null) _player.SetDialogueLock(false);
        ModalPause.Release(this);
        _player = null;
        _mainCamera = null;
        _activeFader = null;
        _isPlaying = false;
        _canSkip = false;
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

        _topBar = Bar(go.transform, "TopLetterbox", 1f, 92f);
        _bottomBar = Bar(go.transform, "BottomLetterbox", 0f, 166f);

        _titleLabel = Label(_topBar, "SceneTitle", 24f, TrattoriaUI.Muted, Vector2.zero, new Vector2(0f, 44f), TextAlignmentOptions.Center);
        _titleLabel.characterSpacing = 7f;
        SetLabelWidth(_titleLabel, 0.24f, 0.76f);
        _speakerLabel = Label(_bottomBar, "Speaker", 26f, TrattoriaUI.Gold, new Vector2(0f, 37f), new Vector2(0f, 34f), TextAlignmentOptions.Center);
        _speakerLabel.characterSpacing = 3f;
        SetLabelWidth(_speakerLabel, 0.12f, 0.88f);
        _captionLabel = Label(_bottomBar, "Caption", 32f, TrattoriaUI.Cream, new Vector2(0f, -13f), new Vector2(0f, 78f), TextAlignmentOptions.Center);
        SetLabelWidth(_captionLabel, 0.12f, 0.88f);
        _captionLabel.textWrappingMode = TextWrappingModes.Normal;

        var skipGo = new GameObject("CutsceneSkipBtn", typeof(RectTransform), typeof(Image), typeof(Button));
        skipGo.transform.SetParent(_topBar, false);
        var srt = (RectTransform)skipGo.transform;
        srt.anchorMin = srt.anchorMax = new Vector2(1f, 0.5f);
        srt.sizeDelta = new Vector2(170f, 42f);
        srt.anchoredPosition = new Vector2(-115f, 0f);
        skipGo.GetComponent<Image>().color = TrattoriaUI.Panel;
        _skipButton = skipGo.GetComponent<Button>();
        _skipButton.onClick.AddListener(Skip);
        Label(skipGo.transform, "SkipLabel", 21f, TrattoriaUI.Cream, Vector2.zero, new Vector2(154f, 36f), TextAlignmentOptions.Center).text = "Skip [Esc]";

        go.SetActive(false);
    }

    private static void SetLabelWidth(TMP_Text label, float left, float right)
    {
        label.rectTransform.anchorMin = new Vector2(left, 0.5f);
        label.rectTransform.anchorMax = new Vector2(right, 0.5f);
        label.rectTransform.anchoredPosition = new Vector2(0f, label.rectTransform.anchoredPosition.y);
    }

    private static RectTransform Bar(Transform parent, string name, float edge, float height)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = TrattoriaUI.Ink;
        var rt = (RectTransform)go.transform;
        rt.anchorMin = new Vector2(0f, edge);
        rt.anchorMax = new Vector2(1f, edge);
        rt.pivot = new Vector2(0.5f, edge);
        rt.anchoredPosition = Vector2.zero;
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
        _fallbackDefinitions.Add(def);
        RegisterDefinition(def);
    }
}
