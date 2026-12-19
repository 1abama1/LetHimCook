using UnityEngine;

// Rigid pieces keep the angular silhouettes intact while the campaign clock is paused.
public sealed class StageGesture : MonoBehaviour
{
    public CutsceneActorRole role;
    Transform head, left, right;
    float elapsed;

    void Awake()
    {
        head = transform.Find("Head");
        left = transform.Find("Left");
        right = transform.Find("Right");
    }

    void Update()
    {
        elapsed += Time.unscaledDeltaTime;
        float breath = Mathf.Sin(elapsed * 2.5f);
        float offer = Mathf.SmoothStep(0, 1, (elapsed - .55f) / .65f)
                    - Mathf.SmoothStep(0, 1, (elapsed - 3.5f) / 1.1f);
        float nod = Mathf.Sin(Mathf.PI * offer);
        float turn = 0, tilt = 2 * breath, reach = 0, gesture = 0;
        switch (role)
        {
            case CutsceneActorRole.Pasquale:
                reach = 32 + 38 * offer;
                tilt += 9 * nod;
                break;
            case CutsceneActorRole.Lorenzo:
                turn = Mathf.SmoothStep(-28, 10, elapsed / 3.5f);
                tilt -= 6;
                break;
            case CutsceneActorRole.Felicia:
                reach = 44 + 28 * offer;
                tilt += 11 * nod;
                turn = -10 * (1 - offer);
                break;
            case CutsceneActorRole.Beatrice:
                reach = 29;
                gesture = 18 + 35 * offer;
                turn = -31 * (1 - offer);
                tilt -= 12;
                break;
        }
        head.localRotation = Quaternion.Euler(tilt, turn, 1.7f * breath);
        left.localRotation = Quaternion.Euler(-reach - 2 * breath, 0, -5);
        right.localRotation = role == CutsceneActorRole.Pasquale
            ? Quaternion.identity : Quaternion.Euler(-gesture + 2 * breath, 0, 5);
    }
}
