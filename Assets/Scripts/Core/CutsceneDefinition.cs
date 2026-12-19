using System;
using UnityEngine;
using UnityEngine.Timeline;

public enum CutsceneActorRole
{
    Angelo,
    Corbo,
    Vincenzo,
    Pasquale,
    Lorenzo,
    Felicia,
    Beatrice
}

[Serializable]
public struct CutsceneActorCue
{
    public CutsceneActorRole role;
    public GameObject model;
    public RuntimeAnimatorController animatorController;
    public Avatar avatar;
    public Vector3 localPosition;
    public Vector3 localEulerAngles;
    public string animatorStateOrTrigger;
    public bool hideDuringPlayback;
}

[Serializable]
public struct CutsceneDialogueBeat
{
    public float startTime;
    public float endTime;
    public string speaker;
    [TextArea(1, 3)] public string line;
}

[Serializable]
public struct CutsceneCameraShot
{
    [Min(0f)] public float startTime;
    public Vector3 localPosition;
    public Vector3 localTravel;
    public Vector3 localLookAt;
    [Range(25f, 70f)] public float fieldOfView;
}

[CreateAssetMenu(menuName = "Let Him Cook/Cutscene Definition")]
public sealed class CutsceneDefinition : ScriptableObject
{
    public string cutsceneId;
    public string title;
    public bool onceOnly = true;
    public bool skippable = true;
    public bool fadeTransition = true;
    [Min(0.5f)] public float duration = 3.2f;

    [Header("Staging")]
    public string anchorName = "CutsceneAnchor_Pass";
    public Vector3 cameraStartOffset = new(-2.2f, 1.85f, -2.1f);
    public Vector3 cameraEndOffset = new(-1.7f, 1.75f, -1.6f);
    public Vector3 cameraLookOffset = new(0f, 1.15f, 0f);
    [Range(25f, 70f)] public float fieldOfView = 45f;
    public CutsceneCameraShot[] cameraShots = Array.Empty<CutsceneCameraShot>();
    public Color stageLightColor = Color.white;
    [Min(0f)] public float stageLightIntensity;

    [Header("Timeline & Audio")]
    public TimelineAsset timelineAsset;
    public string audioCue;
    public string secondaryAudioCue;
    [Min(0f)] public float secondaryAudioDelay = 1.0f;

    [Header("Performers & Dialogue")]
    public CutsceneActorCue[] actorCues = Array.Empty<CutsceneActorCue>();
    public CutsceneDialogueBeat[] dialogueBeats = Array.Empty<CutsceneDialogueBeat>();
}
