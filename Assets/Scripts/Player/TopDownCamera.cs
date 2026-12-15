using UnityEngine;

public class TopDownCamera : MonoBehaviour
{
    public Transform target;
    public Vector3 offset = new Vector3(0f, 10f, -5f);
    public float smoothSpeed = 5f;

    private Vector3 _smoothPosition;
    private bool _initialized;

    void LateUpdate()
    {
        if (target == null) return;

        var game = GameManager.Instance;
        bool scene = game != null && game.State is CampaignState.Prologue or CampaignState.StoryEvent or CampaignState.DebtSettlement or CampaignState.Ending;
        float push = scene ? Mathf.Lerp(0.87f, 0.79f, Mathf.SmoothStep(0,1,Time.unscaledTime % 18 / 18)) : 1;
        Vector3 desiredPosition = target.position + offset * push;
        if (!_initialized || (desiredPosition - _smoothPosition).sqrMagnitude > 64f)
        {
            _smoothPosition = desiredPosition;
            _initialized = true;
        }
        float blend = 1f - Mathf.Exp(-smoothSpeed * (scene ? Time.unscaledDeltaTime : Time.deltaTime));
        _smoothPosition = Vector3.Lerp(_smoothPosition, desiredPosition, blend);
        float amount = ModalPause.IsPaused ? 0f : Mathf.InverseLerp(35f, 100f, StoryManager.Instance?.Paranoia ?? 0f)
            * Mathf.Clamp01(PlayerPrefs.GetFloat("CameraShake", 0.4f)) * 0.13f;
        Vector3 sway = new Vector3(Mathf.Sin(Time.time * 9f), 0f, Mathf.Cos(Time.time * 7f)) * amount;
        transform.position = _smoothPosition + sway;

        transform.LookAt(target);
    }
}
