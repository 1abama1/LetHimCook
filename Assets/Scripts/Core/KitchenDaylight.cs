using UnityEngine;

[RequireComponent(typeof(Light))]
public sealed class KitchenDaylight : MonoBehaviour
{
    private Light _sun;

    void OnEnable()
    {
        _sun = GetComponent<Light>();
        SetSun(0f);
    }

    void LateUpdate()
    {
        var game = GameManager.Instance;
        if (game == null || game.State != CampaignState.RestaurantOpen) return;

        SetSun(Mathf.Clamp01(1f - game.phaseTimer / CampaignConfig.Active.DayDuration));
    }

    private void SetSun(float service)
    {
        // Keep the sun above the wall at the pass through the last order.
        float elevation = 40f + 10f * Mathf.Sin(service * Mathf.PI) - 8f * service;
        transform.rotation = Quaternion.Euler(elevation, Mathf.Lerp(-121f, -62f, service), 0f);
        _sun.color = Color.Lerp(new Color(1f, .91f, .76f), new Color(1f, .76f, .53f), service * service);
        _sun.intensity = Mathf.Lerp(2.35f, 2.9f, service * service);
    }
}
