#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using Unity.Profiling;
using UnityEngine;

// Bounded, aggregate local measurements for the Windows candidate.
// No player inputs, screenshots, identifiers, remote calls or debug controls.
public sealed class FrameReport : MonoBehaviour
{
    readonly float[] frames = new float[4096];
    readonly FrameTiming[] timing = new FrameTiming[1];
    static readonly string[] counters = { "Draw Calls Count", "SetPass Calls Count", "Batches Count",
        "Texture Memory", "GC Allocated In Frame", "Total Used Memory" };
    readonly ProfilerRecorder[] recorders = new ProfilerRecorder[counters.Length];
    readonly long[] sums = new long[counters.Length];
    CampaignState phase;
    int width, height;
    int count, day, gpuSamples, cpuSamples, renderSamples, collections;
    double elapsed, cpu, render, gpu;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        var host = new GameObject("Frame report");
        DontDestroyOnLoad(host);
        host.AddComponent<FrameReport>();
    }

    void Start()
    {
        Debug.Log($"[Frames] {SystemInfo.processorType} / {SystemInfo.graphicsDeviceName} / {SystemInfo.graphicsDeviceType} / {SystemInfo.graphicsDeviceVersion} / {SystemInfo.systemMemorySize} MiB / {QualitySettings.names[QualitySettings.GetQualityLevel()]} / vSync {QualitySettings.vSyncCount}");
        for (int i = 0; i < counters.Length; i++)
            recorders[i] = ProfilerRecorder.StartNew(i < 3 ? ProfilerCategory.Render : ProfilerCategory.Memory, counters[i]);
    }

    void LateUpdate()
    {
        var game = GameManager.Instance;
        if (!Application.isFocused || game == null || !game.IsWorldAvailable || ModalPause.IsPaused)
        {
            Flush();
            return;
        }
        if (phase != game.State || day != game.Day || width != Screen.width || height != Screen.height) Flush();
        width = Screen.width;
        height = Screen.height;
        day = game.Day;
        phase = game.State;
        if (count == 0)
        {
            collections = GC.CollectionCount(0);
            count = -1; // Skip first frame after a transition or pause.
            return;
        }
        if (count < 0) count = 0;
        float ms = Time.unscaledDeltaTime * 1000f;
        elapsed += ms;
        frames[count++] = ms;
        for (int i = 0; i < recorders.Length; i++)
            if (recorders[i].Valid) sums[i] += recorders[i].LastValue;
        if (FrameTimingManager.IsFeatureEnabled())
        {
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, timing) > 0)
            {
                var t = timing[0];
                if (t.cpuMainThreadFrameTime > 0) { cpu += t.cpuMainThreadFrameTime; cpuSamples++; }
                if (t.cpuRenderThreadFrameTime > 0) { render += t.cpuRenderThreadFrameTime; renderSamples++; }
                if (t.gpuFrameTime > 0) { gpu += t.gpuFrameTime; gpuSamples++; }
            }
        }
        if (elapsed >= 15000 || count == frames.Length) Flush();
    }

    void Flush()
    {
        if (count == 0) return;
        if (count >= 30 && elapsed >= 2000)
        {
            Array.Sort(frames, 0, count);
            float p99 = frames[Mathf.CeilToInt(count * 0.99f) - 1];
            string stats = FormattableString.Invariant($"[Frames] day={day} phase={phase} size={width}x{height} api={SystemInfo.graphicsDeviceType} n={count} ms={elapsed:F0} fps={count*1000/elapsed:F2} avgMs={elapsed/count:F2} p99ms={p99:F2} lowFPS={1000/p99:F2} mainMs={Mean(cpu,cpuSamples)} renderMs={Mean(render,renderSamples)} gpuMs={Mean(gpu,gpuSamples)} gc={GC.CollectionCount(0)-collections}");
            for (int i = 0; i < counters.Length; i++)
                if (recorders[i].Valid) stats += $" {counters[i]}={sums[i]/count}";
            Debug.Log(stats);
        }
        Array.Clear(sums, 0, sums.Length);
        count = gpuSamples = cpuSamples = renderSamples = 0;
        elapsed = cpu = gpu = render = 0;
    }

    static string Mean(double sum, int n) => n == 0 ? "na" : FormattableString.Invariant($"{sum/n:F2}");

    void OnDestroy()
    {
        Flush();
        foreach (var recorder in recorders) recorder.Dispose();
    }
}
#endif
