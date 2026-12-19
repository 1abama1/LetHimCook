using UnityEngine;

public class NightReturn : MonoBehaviour, IInteractable
{
    public static void Install(Vector3 position)
    {
        var marker = new GameObject("Kitchen entrance");
        int layer = LayerMask.NameToLayer("Interactable");
        marker.layer = layer >= 0 ? layer : 0;
        marker.transform.position = position;
        var sphere = marker.AddComponent<SphereCollider>();
        sphere.radius = 0.45f;
        sphere.isTrigger = true;
        marker.AddComponent<NightReturn>();
    }

    public bool CanInteract(PlayerController player) => GameManager.Instance?.State == CampaignState.NightScavenging;
    public string Prompt(PlayerController player) => "E  Return to the kitchen";
    public void Interact(PlayerController player)
    {
        if (CanInteract(player)) GameManager.Instance.AdvancePhase();
    }
}
