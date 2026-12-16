using UnityEngine;

// The room is a separate set in Morning. Each doorway uses the same interaction
// selector as the kitchen. The grinder commits only after a second, timed input.
public sealed class ColdRoom : MonoBehaviour, IInteractionAnchored
{
    public Transform InteractionAnchor => transform;
    public Transform interior;
    public Transform kitchen;
    public Transform crank;
    public GameObject[] parcels;
    public FreezerAction action;
    public ColdRoom entrance;
    public ColdRoom grinder;
    public enum FreezerAction { Enter, Exit, Grind }

    public bool Inside { get; private set; }
    public bool Loaded { get; private set; }
    public bool Grinding => _remaining > 0f;
    float _remaining;
    AudioManager.LoopHandle _motor;
    PlayerController _visitor;
    private StoryManager Story => StoryManager.Instance;
    private bool Prep => GameManager.Instance != null && GameManager.Instance.State == CampaignState.MorningPreparation;

    public bool CanInteract(PlayerController player)
    {
        if (!Prep || player == null || player.HeldPlate != null || player.HeldIngredient != null) return false;
        if (action == FreezerAction.Enter) return !Inside && Story != null && Story.StoryBatchAvailable;
        return entrance.Inside && (action == FreezerAction.Exit || Story.StoryBatchAvailable);
    }

    public string Prompt(PlayerController player) => action switch
    {
        FreezerAction.Enter => $"E  Enter freezer  /  {Story.BatchesRemaining} sealed",
        FreezerAction.Exit => "E  Back to kitchen",
        _ when Grinding => $"Grinding  /  {_remaining:0.0}s",
        _ when Loaded => "E  Turn crank  /  +15 paranoia",
        _ => "E  Load one portion"
    };

    public void Interact(PlayerController player)
    {
        if (!CanInteract(player) || !GameManager.Instance.IsWorldAvailable || ModalPause.IsPaused) return;
        switch (action)
        {
            case FreezerAction.Enter:
                Inside = true;
                _visitor = player;
                RefreshStock();
                Transfer(interior);
                break;
            case FreezerAction.Exit:
                entrance.Leave();
                break;
            case FreezerAction.Grind:
                if (Grinding) return;
                if (!Loaded)
                {
                    Loaded = true;
                    AudioManager.Instance?.PlayAt("plate_place", transform.position);
                    return;
                }
                if (GameManager.Instance.phaseTimer <= CampaignConfig.Active.GrindSeconds + 0.1f)
                {
                    NotificationManager.Instance?.ShowCustom("Too late. The portion stays sealed.", Color.yellow);
                    return;
                }
                _remaining = CampaignConfig.Active.GrindSeconds;
                _motor = AudioManager.Instance?.PlayLoop("grinder", transform.position);
                break;
        }
    }

    void Transfer(Transform destination)
    {
        var body = _visitor.GetComponent<Rigidbody>();
        body.linearVelocity = Vector3.zero;
        body.position = destination.position;
        body.rotation = destination.rotation;
        _visitor.ResetPhaseInput();
        Physics.SyncTransforms();
        AudioManager.Instance?.PlayAt("freezer", destination.position);
    }

    public void Leave()
    {
        if (!Inside) return;
        grinder.Cancel();
        Inside = false;
        Transfer(kitchen);
        _visitor = null;
    }

    void RefreshStock()
    {
        for (int i = 0; i < parcels.Length; i++) parcels[i].SetActive(i < Story.BatchesRemaining);
    }

    void Update()
    {
        if (action != FreezerAction.Grind || !Grinding || ModalPause.IsPaused) return;
        if (!Prep || !entrance.Inside) { Cancel(); return; }
        crank.Rotate(Vector3.forward, 410 * Time.deltaTime);
        _remaining -= Time.deltaTime;
        if (_remaining > 0) return;
        Cancel();
        if (!Story.FinishGrinding()) return;
        entrance.RefreshStock();
        AudioManager.Instance?.Play("cook_done");
        NotificationManager.Instance?.ShowCustom("Unmarked patty in cupboard. Fry before plating.", Color.yellow);
    }

    void OnDisable() => Cancel();

    void Cancel()
    {
        _motor?.Dispose();
        _motor = null;
        _remaining = 0;
        Loaded = false;
        if (crank != null) crank.localRotation = Quaternion.identity;
    }
}
