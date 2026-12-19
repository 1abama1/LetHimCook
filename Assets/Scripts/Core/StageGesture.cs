using UnityEngine;

// These rigid poses share the scene clock with the caption and camera.
public sealed class StageGesture : MonoBehaviour
{
    public CutsceneActorRole role;

    Transform head, left, right;
    Quaternion entranceFacing;
    float elapsed;
    float firstBeat, secondBeat, lastBeat;
    bool staged, familyVisit, paidEnding, opening;

    void Awake()
    {
        head = transform.Find("Head");
        left = transform.Find("Left");
        right = transform.Find("Right");
    }

    public void Begin(CutsceneDefinition scene)
    {
        staged = true;
        entranceFacing = transform.localRotation;
        opening = scene.cutsceneId == "opening_ultimatum";
        familyVisit = scene.cutsceneId == "family_visit";
        paidEnding = scene.cutsceneId == "ending_paid";
        var beats = scene.dialogueBeats ?? System.Array.Empty<CutsceneDialogueBeat>();
        firstBeat = beats.Length > 0 ? beats[0].startTime : .45f;
        secondBeat = beats.Length > 1 ? beats[1].startTime : firstBeat + 4f;
        lastBeat = beats.Length > 0 ? beats[beats.Length - 1].endTime : scene.duration;
        Evaluate(0f);
    }

    void Update()
    {
        if (staged) return;
        elapsed += Time.unscaledDeltaTime;
        Evaluate(elapsed);
    }

    public void Evaluate(float time)
    {
        float breath = Mathf.Sin(time * 2.5f);
        float turn = 0f, tilt = 1.4f * breath, reach = 0f, gesture = 0f;
        switch (role)
        {
            case CutsceneActorRole.Pasquale:
                // An advance of the deed, held long enough for the player to read the seal.
                float demand = Hold(time, firstBeat + .35f, 1.85f);
                float dismissal = opening ? Hold(time, secondBeat + .1f, .5f) : 0f;
                reach = 28f + 45f * demand + 11f * dismissal;
                tilt += 7f * demand - 5f * dismissal;
                if (opening)
                {
                    float away = Mathf.SmoothStep(0f, 1f, (time - lastBeat + .52f) / .9f);
                    transform.localRotation = entranceFacing * Quaternion.Euler(0f, 68f * away, 0f);
                    turn = 18f * away;
                }
                break;
            case CutsceneActorRole.Lorenzo:
                turn = Mathf.SmoothStep(-28f, 10f, time / 3.5f);
                tilt -= 6f;
                break;
            case CutsceneActorRole.Felicia:
                float apron = familyVisit ? Hold(time, firstBeat + .1f, 2f) : 0f;
                float reassurance = paidEnding ? Hold(time, secondBeat, 1.45f) : 0f;
                float listen = familyVisit ? Hold(time, secondBeat - .2f, 2.1f) : 0f;
                reach = 41f + 33f * apron;
                tilt += 8f * apron + 10f * listen + 7f * reassurance;
                turn = 14f * listen;
                gesture = 25f * reassurance;
                break;
            case CutsceneActorRole.Beatrice:
                float drawing = familyVisit ? Hold(time, secondBeat - .2f, 2.2f) : 0f;
                float relief = paidEnding ? Hold(time, secondBeat + .4f, 1.6f) : 0f;
                reach = 29f + 18f * relief;
                gesture = 16f + 43f * drawing;
                turn = -22f + 22f * drawing + 12f * relief;
                tilt -= 9f + 9f * drawing;
                break;
        }

        head.localRotation = Quaternion.Euler(tilt, turn, 1.2f * breath);
        left.localRotation = Quaternion.Euler(-reach - 2f * breath, 0f, -5f);
        right.localRotation = role == CutsceneActorRole.Pasquale
            ? Quaternion.identity : Quaternion.Euler(-gesture + 2f * breath, 0f, 5f);
    }

    static float Hold(float time, float start, float held)
    {
        const float raise = .42f;
        const float lower = .76f;
        return Mathf.SmoothStep(0f, 1f, (time - start) / raise)
            - Mathf.SmoothStep(0f, 1f, (time - start - raise - held) / lower);
    }
}
