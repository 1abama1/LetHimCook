using UnityEngine;

// The room is a separate set in Morning. Each doorway uses the same interaction
// selector as the kitchen. The grinder commits only after a second, timed input.
public sealed class ColdRoom : MonoBehaviour, IInteractable
{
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

    private float _remaining;
    private float _totalGrind;
    private AudioManager.LoopHandle _motor;
    private PlayerController _visitor;
    private WorldSpaceBar _grindBar;
    private Light _coldBulb;
    private float _bulbBaseIntensity = 1f;
    private ParticleSystem _frostParticles;
    private bool _warnedPhaseEnd;
    private bool _savedAtmosphere;
    private bool _savedFog;
    private Color _savedAmbient;
    private Color _savedFogColor;
    private float _savedFogDensity;
    private Vector3 _grinderRestLocalPos;
    private Transform _grinderVisual;

    private StoryManager Story => StoryManager.Instance;
    private bool Prep => GameManager.Instance != null && GameManager.Instance.State == CampaignState.MorningPreparation;
    private bool Unlocked => Story != null && Story.HasFlag("grinder_choice");

    private void Start()
    {
        if (action == FreezerAction.Enter)
        {
            _coldBulb = GetComponentInChildren<Light>(true);
            if (_coldBulb != null) _bulbBaseIntensity = _coldBulb.intensity;
        }
        if (action == FreezerAction.Grind)
        {
            var barGo = new GameObject("GrinderProgressBar");
            barGo.transform.SetParent(transform, false);
            barGo.transform.localPosition = new Vector3(0f, 1.55f, 0f);
            _grindBar = barGo.AddComponent<WorldSpaceBar>();
            _grindBar.SetColor(new Color(0.68f, 0.16f, 0.14f));
            _grindBar.UpdateProgress(0f);

            _grinderVisual = transform.Find("LOOKOUT grinder");
            if (_grinderVisual != null) _grinderRestLocalPos = _grinderVisual.localPosition;
        }
    }

    public bool CanInteract(PlayerController player)
    {
        if (!Prep || player == null) return false;
        if (action == FreezerAction.Exit) return entrance != null && entrance.Inside;
        if (player.HeldPlate != null || player.HeldIngredient != null) return false;
        if (action == FreezerAction.Enter) return !Inside && Unlocked;
        if (entrance == null || !entrance.Inside) return false;
        return Story != null && Story.StoryBatchAvailable;
    }

    public string Prompt(PlayerController player) => action switch
    {
        FreezerAction.Enter => Story != null && Story.BatchesRemaining > 0
            ? $"E  Enter freezer  /  {Story.BatchesRemaining} sealed"
            : "E  Enter freezer (Empty)",
        FreezerAction.Exit => "E  Back to kitchen",
        _ when Grinding => $"Grinding  /  {_remaining:0.0}s",
        _ when Loaded => "E  Turn crank  /  +15 paranoia",
        _ when Story == null || !Story.StoryBatchAvailable => "No sealed portions remaining",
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
                _warnedPhaseEnd = false;
                RefreshStock();
                ApplyFreezerAtmosphere(true);
                Transfer(interior);
                if (Story != null && Story.BatchesRemaining == 0)
                    NotificationManager.Instance?.ShowCustom("The cellar hooks are empty.", new Color(0.75f, 0.82f, 0.88f));
                break;
            case FreezerAction.Exit:
                entrance.Leave();
                break;
            case FreezerAction.Grind:
                if (Grinding) return;
                if (Story == null || !Story.StoryBatchAvailable)
                {
                    NotificationManager.Instance?.ShowCustom("No sealed portions left to grind.", Color.yellow);
                    return;
                }
                if (!Loaded)
                {
                    Loaded = true;
                    AudioManager.Instance?.PlayAt("plate_place", transform.position);
                    NotificationManager.Instance?.ShowCustom("Portion loaded. Turn crank to process.", new Color(0.88f, 0.82f, 0.72f));
                    return;
                }
                if (GameManager.Instance.phaseTimer <= CampaignConfig.Active.GrindSeconds + 0.1f)
                {
                    NotificationManager.Instance?.ShowCustom("Too late. The portion stays sealed.", Color.yellow);
                    return;
                }
                _totalGrind = CampaignConfig.Active.GrindSeconds;
                _remaining = _totalGrind;
                _motor = AudioManager.Instance?.PlayLoop("grinder", transform.position);
                break;
        }
    }

    void Transfer(Transform destination)
    {
        if (_visitor == null || destination == null) return;
        var body = _visitor.GetComponent<Rigidbody>();
        if (body != null)
        {
            body.linearVelocity = Vector3.zero;
            body.position = destination.position;
            body.rotation = destination.rotation;
        }
        else _visitor.transform.SetPositionAndRotation(destination.position, destination.rotation);
        _visitor.ResetPhaseInput();
        Physics.SyncTransforms();
        AudioManager.Instance?.PlayAt("freezer", destination.position);
    }

    public void Leave()
    {
        if (!Inside) return;
        if (grinder != null) grinder.Cancel();
        Inside = false;
        ApplyFreezerAtmosphere(false);
        Transfer(kitchen);
        _visitor = null;
    }

    void RefreshStock()
    {
        if (parcels == null || Story == null) return;
        for (int i = 0; i < parcels.Length; i++)
            if (parcels[i] != null) parcels[i].SetActive(i < Story.BatchesRemaining);
    }

    void Update()
    {
        if (action == FreezerAction.Enter && Inside && !ModalPause.IsPaused)
        {
            if (_coldBulb != null)
            {
                float flicker = 0.86f + 0.14f * Mathf.Sin(Time.time * 13.7f) * Mathf.Cos(Time.time * 5.3f);
                _coldBulb.intensity = _bulbBaseIntensity * flicker;
            }
            if (Prep && !_warnedPhaseEnd && GameManager.Instance != null && GameManager.Instance.phaseTimer <= 5.5f)
            {
                _warnedPhaseEnd = true;
                AudioManager.Instance?.Play("warning");
                NotificationManager.Instance?.ShowCustom("Service opens in 5s — leave freezer!", Color.yellow);
            }
            return;
        }

        if (action != FreezerAction.Grind || !Grinding || ModalPause.IsPaused) return;
        if (!Prep || entrance == null || !entrance.Inside) { Cancel(); return; }

        if (crank != null) crank.Rotate(Vector3.forward, 410f * Time.deltaTime);
        if (_grinderVisual != null)
        {
            float jitter = Mathf.Sin(Time.time * 42f) * 0.005f;
            _grinderVisual.localPosition = _grinderRestLocalPos + new Vector3(jitter, 0f, -jitter);
        }

        _remaining -= Time.deltaTime;
        if (_grindBar != null && _totalGrind > 0f)
            _grindBar.UpdateProgress(1f - Mathf.Clamp01(_remaining / _totalGrind));

        if (_remaining > 0f) return;
        Cancel();
        if (Story == null || !Story.FinishGrinding()) return;
        entrance.RefreshStock();
        AudioManager.Instance?.Play("cook_done");
        NotificationManager.Instance?.ShowCustom("Unmarked patty in cupboard. Fry before plating.", Color.yellow);
    }

    private void ApplyFreezerAtmosphere(bool entering)
    {
        if (entering)
        {
            if (!_savedAtmosphere)
            {
                _savedAtmosphere = true;
                _savedAmbient = RenderSettings.ambientLight;
                _savedFog = RenderSettings.fog;
                _savedFogColor = RenderSettings.fogColor;
                _savedFogDensity = RenderSettings.fogDensity;
            }
            RenderSettings.ambientLight = new Color(0.28f, 0.36f, 0.44f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.08f, 0.11f, 0.14f);
            RenderSettings.fogDensity = 0.05f;
            EnsureFrostParticles(true);
        }
        else
        {
            if (_savedAtmosphere)
            {
                _savedAtmosphere = false;
                RenderSettings.ambientLight = _savedAmbient;
                RenderSettings.fog = _savedFog;
                RenderSettings.fogColor = _savedFogColor;
                RenderSettings.fogDensity = _savedFogDensity;
            }
            if (_coldBulb != null) _coldBulb.intensity = _bulbBaseIntensity;
            EnsureFrostParticles(false);
        }
    }

    private void EnsureFrostParticles(bool active)
    {
        if (_frostParticles == null && active && interior != null)
        {
            var go = new GameObject("FreezerFrostMist");
            go.transform.SetParent(interior, false);
            go.transform.localPosition = new Vector3(0f, 1.8f, 0.5f);
            _frostParticles = go.AddComponent<ParticleSystem>();
            var main = _frostParticles.main;
            main.loop = true;
            main.startLifetime = 2.4f;
            main.startSpeed = 0.15f;
            main.startSize = 0.25f;
            main.startColor = new Color(0.75f, 0.86f, 0.94f, 0.20f);
            main.maxParticles = 24;
            var shape = _frostParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(3.5f, 1.5f, 3.5f);
            var emission = _frostParticles.emission;
            emission.rateOverTime = 8f;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = Resources.Load<Material>("CookingParticles");
        }
        if (_frostParticles == null) return;
        if (active) _frostParticles.Play();
        else _frostParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    void OnDisable()
    {
        if (action == FreezerAction.Enter && Inside)
        {
            Leave();
        }
        Cancel();
    }

    void Cancel()
    {
        _motor?.Dispose();
        _motor = null;
        _remaining = 0f;
        Loaded = false;
        if (_grindBar != null) _grindBar.UpdateProgress(0f);
        if (crank != null) crank.localRotation = Quaternion.identity;
        if (_grinderVisual != null) _grinderVisual.localPosition = _grinderRestLocalPos;
    }
}
