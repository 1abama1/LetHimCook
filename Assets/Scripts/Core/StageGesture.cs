using UnityEngine;

// These rigid poses share the scene clock with the caption and camera.
public sealed class StageGesture : MonoBehaviour
{
    public CutsceneActorRole role;

    Transform head, left, right, picture;
    Transform eyeLeft, eyeRight, browLeft, browRight, mouth;
    Vector3 leftBrowRest, rightBrowRest;
    Quaternion entranceFacing;
    CutsceneDialogueBeat[] dialogue;
    string speaker;
    float elapsed;
    float firstBeat, secondBeat, lastBeat;
    bool staged, familyVisit, paidEnding, opening;

    void Awake()
    {
        head = transform.Find("Head");
        left = transform.Find("Left");
        right = transform.Find("Right");
        picture = right.Find("Drawing");
        eyeLeft = head.Find("EyeLeft");
        eyeRight = head.Find("EyeRight");
        browLeft = head.Find("BrowLeft");
        browRight = head.Find("BrowRight");
        mouth = head.Find("Mouth");
        if (browLeft != null) leftBrowRest = browLeft.localPosition;
        if (browRight != null) rightBrowRest = browRight.localPosition;
        speaker = role == CutsceneActorRole.Pasquale ? "Señor P." : role.ToString();
    }

    public void Begin(CutsceneDefinition scene)
    {
        staged = true;
        entranceFacing = transform.localRotation;
        opening = scene.cutsceneId == "opening_ultimatum";
        familyVisit = scene.cutsceneId == "family_visit";
        paidEnding = scene.cutsceneId == "ending_paid";
        dialogue = scene.dialogueBeats ?? System.Array.Empty<CutsceneDialogueBeat>();
        firstBeat = dialogue.Length > 0 ? dialogue[0].startTime : .45f;
        secondBeat = dialogue.Length > 1 ? dialogue[1].startTime : firstBeat + 4f;
        lastBeat = dialogue.Length > 0 ? dialogue[dialogue.Length - 1].endTime : scene.duration;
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
                gesture = 16f + 107f * drawing;
                turn = -7f + 7f * drawing - 5f * relief;
                tilt -= 5f + 4f * drawing;
                break;
        }

        head.localRotation = Quaternion.Euler(tilt, turn, 1.2f * breath);
        left.localRotation = Quaternion.Euler(-reach - 2f * breath, 0f, -5f);
        right.localRotation = role == CutsceneActorRole.Pasquale
            ? Quaternion.identity : Quaternion.Euler(-gesture + 2f * breath, 0f, 5f);

        if (picture != null) picture.localRotation = Quaternion.Euler(gesture - 9f, 0f, -6f);
        PoseFace(time);
    }

    void PoseFace(float time)
    {
        if (mouth == null) return;

        float energy = 0f, syllable = 0f;
        if (dialogue != null)
        {
            foreach (var line in dialogue)
            {
                if (line.speaker != speaker || time < line.startTime || time >= line.endTime) continue;
                float age = time - line.startTime;
                energy = Mathf.SmoothStep(0f, 1f, age / .13f)
                    * Mathf.SmoothStep(0f, 1f, (line.endTime - time) / .18f);
                syllable = .59f + .21f * Mathf.Sin(age * 24f) + .2f * Mathf.Sin(age * 37f);
                break;
            }
        }

        float open, slant, lift, asymmetry, corners;
        switch (role)
        {
            case CutsceneActorRole.Pasquale:
                open = .8f;
                slant = 16f;
                lift = -.006f;
                asymmetry = .008f;
                corners = -.019f;
                break;
            case CutsceneActorRole.Lorenzo:
                open = .88f;
                slant = 6f;
                lift = .001f;
                asymmetry = .023f;
                corners = -.012f;
                break;
            case CutsceneActorRole.Felicia:
                float relief = paidEnding ? Mathf.SmoothStep(0f, 1f, (time - secondBeat) / .65f) : 0f;
                open = .96f;
                slant = Mathf.Lerp(-15f, -2f, relief);
                lift = Mathf.Lerp(.013f, .005f, relief);
                asymmetry = -.004f;
                corners = Mathf.Lerp(-.01f, .012f, relief);
                break;
            default:
                open = 1f + .09f * energy;
                slant = -8f;
                lift = .013f;
                asymmetry = .012f;
                corners = .013f;
                break;
        }

        float blinkPhase = Mathf.Repeat(time + .43f * (int)role, 3.29f);
        float blink = Mathf.SmoothStep(.09f, 1f, Mathf.Abs(blinkPhase - 2.51f) / .089f);
        var eyeScale = new Vector3(1f, open * blink, 1f);
        eyeLeft.localScale = eyeRight.localScale = eyeScale;
        browLeft.localPosition = leftBrowRest + Vector3.up * (lift + .013f * energy);
        browRight.localPosition = rightBrowRest + Vector3.up * (lift + asymmetry + .018f * energy);
        browLeft.localRotation = Quaternion.Euler(0f, 0f, -slant - 7f * energy);
        browRight.localRotation = Quaternion.Euler(0f, 0f, slant + 4f * energy);
        float talking = energy * (.27f + .9f * syllable);
        mouth.localScale = new Vector3(1f - .11f * talking, .22f + talking, 1f);
        mouth.localRotation = Quaternion.Euler(0f, 0f, corners * 380f * (1f - energy));
    }

    static float Hold(float time, float start, float held)
    {
        const float raise = .42f;
        const float lower = .76f;
        return Mathf.SmoothStep(0f, 1f, (time - start) / raise)
            - Mathf.SmoothStep(0f, 1f, (time - start - raise - held) / lower);
    }
}
