using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[System.Serializable]
public class RunParameters
{
    [Tooltip("Sign mounting height (Y position in meters).")]
    public float signHeight = 2.3f;

    [Tooltip("Sign downward pitch tilt angle in degrees.")]
    public float signTilt = 0f;

    [Tooltip("Crowd density / spawn rate multiplier in LegacySpawnRate mode (or fallback initial multiplier).")]
    public float crowdDensity = 1.0f;

    [Tooltip("Continuum density factor alpha (sets SimulationGrid.alpha; in ClosedLoopAlpha mode, target density = alpha * maxPackingDensity).")]
    [Min(0.01f)]
    public float alpha = 1.0f;

    [Tooltip("Target crowd density in ped/m^2 (used in ClosedLoopTargetDensity mode).")]
    [Min(0f)]
    public float targetDensity = 0.5f;
}

public class RunManager : MonoBehaviour
{
    public enum DensityControlMode
    {
        LegacySpawnRate,
        ClosedLoopAlpha,
        ClosedLoopTargetDensity
    }

    public static RunManager instance;

    [Header("Run Configuration")]
    [Tooltip("Simulation duration per run in seconds.")]
    public float simulationTimePerRun = 60f;

    [Tooltip("Individual parameters for each run (sign height, tilt, crowd density / alpha).")]
    public List<RunParameters> runs = new List<RunParameters>();

    [Header("Density & Alpha Control")]
    [Tooltip("LegacySpawnRate: crowdDensity scales spawn rates directly. ClosedLoopAlpha: holds density = alpha * rho_max by adjusting spawn rate. ClosedLoopTargetDensity: holds targetDensity and sets alpha = targetDensity / rho_max.")]
    public DensityControlMode densityControlMode = DensityControlMode.LegacySpawnRate;

    [Tooltip("If enabled in LegacySpawnRate mode, also applies each run's alpha to SimulationGrid.instance.alpha.")]
    public bool applyAlphaInLegacyMode = true;

    [Tooltip("Uses ringDiameter (2 * agentAvoidanceRadius) instead of agentAvoidanceRadius for hexagonal max packing density (~1.15 ped/m^2 at r=0.5, alpha=1).")]
    public bool useRingDiameterForPackingDensity = true;

    [Tooltip("Corridor width in meters used for initial feed-forward spawn rate estimation.")]
    [Min(0.1f)]
    public float estimatedCorridorWidth = 4.0f;

    [Tooltip("Expected mean walking speed in m/s used for initial feed-forward spawn rate estimation.")]
    [Min(0.1f)]
    public float estimatedWalkingSpeed = 1.5f;

    [Tooltip("Minimum simulation time (seconds) before closed-loop upward/integral control starts, allowing spawned agents to fill the measurement zone.")]
    [Min(0f)]
    public float controllerWarmupSeconds = 10.0f;

    [Tooltip("How often (in simulation seconds) the closed-loop controller updates spawn rates.")]
    [Min(0.05f)]
    public float controlInterval = 0.5f;

    [Tooltip("Exponential moving average smoothing factor for measured density (lower = smoother).")]
    [Range(0.05f, 1f)]
    public float densitySmoothing = 0.2f;

    [Tooltip("Proportional gain applied to normalized density error.")]
    [Min(0f)]
    public float proportionalGain = 0.6f;

    [Tooltip("Integral gain applied to normalized density error.")]
    [Min(0f)]
    public float integralGain = 0.08f;

    [Tooltip("Normalized error deadband around target density to prevent jitter.")]
    [Range(0f, 0.2f)]
    public float errorDeadband = 0.03f;

    [Tooltip("Maximum spawn rate change per second as a fraction of the feed-forward base multiplier (smooths ramping up and down).")]
    [Min(0.01f)]
    public float maxRampRateFractionPerSec = 0.35f;

    [Tooltip("Minimum floor as a fraction of the feed-forward base multiplier (prevents spawning from stopping completely and creating gaps).")]
    [Range(0f, 1f)]
    public float minSpawnFractionOfBase = 0.25f;

    [Tooltip("Maximum multiplier cap as a fraction of the feed-forward base multiplier (prevents runaway spawning when downstream is capped).")]
    [Min(1f)]
    public float maxMultiplierFractionOfBase = 1.6f;

    [Tooltip("Upstream congestion ratio (upstreamDensity / targetDensity) above which upstream jam backpressure throttles spawning.")]
    [Min(1f)]
    public float upstreamBackpressureRatio = 1.15f;

    [Tooltip("Corridor length (m) upstream of the measurement box monitored for spawner congestion.")]
    [Min(0f)]
    public float upstreamBufferMeters = 17f;

    [Tooltip("Absolute minimum spawn rate multiplier allowed for the closed-loop controller.")]
    [Min(0f)]
    public float minSpawnMultiplier = 0.0f;

    [Tooltip("Maximum spawn rate multiplier allowed for the closed-loop controller.")]
    [Min(0.1f)]
    public float maxSpawnMultiplier = 12.0f;

    [Header("Live Controller Status (Read-Only)")]
    [SerializeField] private float currentTargetDensity = 0f;
    [SerializeField] private float currentAppliedAlpha = 1f;
    [SerializeField] private float smoothedMeasuredDensity = 0f;
    [SerializeField] private float currentSpawnMultiplier = 1f;

    [Header("Sign Target (Optional)")]
    [Tooltip("Specific sign to configure. If null/empty, all signs in scene are configured.")]
    public VisibilityVolume targetSign;
    public string targetSignName = "";

    [Header("Data Collection")]
    private DataCollector dataCollector;

    private int currentRun = 0;
    private SignAreaDensityTracker densityTracker;
    private SpawnerManager activeSpawnerManager;
    private readonly Dictionary<NewSpawner, float> fallbackBaseSpawnRates = new Dictionary<NewSpawner, float>();
    private float baseSpawnMultiplier = 1f;
    private float controlTimer = 0f;
    private float integralNormError = 0f;
    private bool hasDensitySample = false;

    public int CurrentRunNumber => currentRun + 1;
    public int TotalRunsCount => runs != null ? runs.Count : 0;

    void Awake()
    {
        if (instance == null)
        {
            instance = this;
            currentRun = 0;
            DontDestroyOnLoad(gameObject);
        }
        else if (instance != this)
        {
            Destroy(gameObject);
            return;
        }
    }

    void Start()
    {
        if (instance != this) return;

        if (targetSign != null && string.IsNullOrEmpty(targetSignName))
        {
            targetSignName = targetSign.signName;
        }

        ExperimentHUD.RunInfoProvider = () =>
        {
            if (densityControlMode == DensityControlMode.LegacySpawnRate)
            {
                return string.Format("Run: {0}/{1}\nAlpha: {2:F2}\nTarget Sim Time: {3:F0}s\n",
                    CurrentRunNumber,
                    TotalRunsCount,
                    currentAppliedAlpha,
                    simulationTimePerRun);
            }

            return string.Format("Run: {0}/{1}\nAlpha: {2:F2} | Mult: {3:F2}x\nDensity: {4:F2}/{5:F2} ped/m²\nTarget Sim Time: {6:F0}s\n",
                CurrentRunNumber,
                TotalRunsCount,
                currentAppliedAlpha,
                currentSpawnMultiplier,
                smoothedMeasuredDensity,
                currentTargetDensity,
                simulationTimePerRun);
        };

        StartCoroutine(RunLoop());
    }

    IEnumerator RunLoop()
    {
        int total = TotalRunsCount;
        if (total == 0)
        {
            Debug.LogWarning("[RunManager] No runs configured in runs list. Exiting RunLoop.");
            yield break;
        }

        while (currentRun < total)
        {
            yield return new WaitUntil(() => FindObjectOfType<DataCollector>() != null);
            dataCollector = FindObjectOfType<DataCollector>();
            if (dataCollector != null)
                dataCollector.runIndex = currentRun + 1;

            RunParameters param = GetParametersForRun(currentRun);
            ApplyParameters(param);

            ExperimentHUD hud = FindObjectOfType<ExperimentHUD>();
            if (hud != null)
            {
                hud.ResetHUD();
            }

            Debug.Log($"[RunManager] Run {currentRun + 1}/{total} started — Mode: {densityControlMode}, Height: {param.signHeight}m, Tilt: {param.signTilt}°, Alpha: {currentAppliedAlpha:F2}, TargetDensity: {currentTargetDensity:F2} ped/m², InitialMult: {currentSpawnMultiplier:F2}x, SimTime: {simulationTimePerRun}s");

            // Wait until accumulated simulation time reaches simulationTimePerRun
            float simTimeElapsed = 0f;
            float prevSimTime = 0f;
            while (simTimeElapsed < simulationTimePerRun)
            {
                yield return null;
                if (hud == null)
                    hud = FindObjectOfType<ExperimentHUD>();

                float simDt;
                if (hud != null)
                {
                    simTimeElapsed = hud.SimulationTime;
                    simDt = Mathf.Max(0f, simTimeElapsed - prevSimTime);
                    prevSimTime = simTimeElapsed;
                }
                else
                {
                    simDt = (SimulationGrid.instance != null && SimulationGrid.instance.dt > 0f) ? SimulationGrid.instance.dt : Time.deltaTime;
                    simTimeElapsed += simDt;
                }

                if (densityControlMode != DensityControlMode.LegacySpawnRate)
                {
                    UpdateClosedLoopDensity(simDt, simTimeElapsed);
                }
            }

            dataCollector.SaveRun(currentRun + 1);
            currentRun++;

            if (currentRun >= total)
                break;

            dataCollector.ResetForNextRun();
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);

            yield return null;
        }

        Debug.Log($"[RunManager] Completed all {total} runs.");

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    RunParameters GetParametersForRun(int index)
    {
        if (runs != null && runs.Count > 0)
        {
            return runs[Mathf.Clamp(index, 0, runs.Count - 1)];
        }
        return new RunParameters();
    }

    void ApplyParameters(RunParameters param)
    {
        if (param == null) return;

        // Resolve target sign after scene reload if needed
        if (targetSign == null && !string.IsNullOrEmpty(targetSignName))
        {
            foreach (var s in FindObjectsOfType<VisibilityVolume>())
            {
                if (s != null && (s.signName == targetSignName || s.gameObject.name == targetSignName))
                {
                    targetSign = s;
                    break;
                }
            }
        }

        // Apply height and tilt to target or all signs
        VisibilityVolume[] signs = targetSign != null ? new[] { targetSign } : FindObjectsOfType<VisibilityVolume>();
        foreach (var sign in signs)
        {
            if (sign == null) continue;

            Vector3 pos = sign.transform.position;
            pos.y = param.signHeight;
            sign.transform.position = pos;

            sign.tiltAngle = param.signTilt;
            sign.ApplyTilt();

            if (sign.useDiscretization)
                sign.GenerateDiscreteNodes();
        }

        // Reset closed-loop controller state for this run
        densityTracker = FindObjectOfType<SignAreaDensityTracker>();
        activeSpawnerManager = FindObjectOfType<SpawnerManager>();
        fallbackBaseSpawnRates.Clear();
        controlTimer = 0f;
        integralNormError = 0f;
        smoothedMeasuredDensity = 0f;
        hasDensitySample = false;

        // Compute packing density and alpha / target density
        float avoidanceRadius = SimulationGrid.instance != null
            ? SimulationGrid.instance.agentAvoidanceRadius
            : (Main.instance != null ? Main.instance.agentAvoidanceRadius : 0.5f);

        if (SimulationGrid.instance != null)
        {
            SimulationGrid.instance.useDiameterForMaxDensity = useRingDiameterForPackingDensity;
        }

        float rhoMaxAtUnitAlpha = SimulationGrid.GetMaxPackingDensity(avoidanceRadius, useRingDiameterForPackingDensity);

        switch (densityControlMode)
        {
            case DensityControlMode.ClosedLoopAlpha:
                currentAppliedAlpha = Mathf.Max(0.01f, param.alpha);
                currentTargetDensity = currentAppliedAlpha * rhoMaxAtUnitAlpha;
                break;

            case DensityControlMode.ClosedLoopTargetDensity:
                currentTargetDensity = Mathf.Max(0f, param.targetDensity);
                currentAppliedAlpha = Mathf.Max(0.01f, currentTargetDensity / rhoMaxAtUnitAlpha);
                break;

            default:
                currentAppliedAlpha = applyAlphaInLegacyMode
                    ? Mathf.Max(0.01f, param.alpha)
                    : (SimulationGrid.instance != null ? SimulationGrid.instance.alpha : 1f);
                currentTargetDensity = currentAppliedAlpha * rhoMaxAtUnitAlpha;
                break;
        }

        if (SimulationGrid.instance != null)
        {
            SimulationGrid.instance.alpha = currentAppliedAlpha;
        }
        if (Main.instance != null)
        {
            Main.instance.alpha = currentAppliedAlpha;
        }

        // Apply initial crowd density / spawn rate to SpawnerManager and spawners
        if (activeSpawnerManager != null)
        {
            if (densityControlMode == DensityControlMode.LegacySpawnRate)
            {
                currentSpawnMultiplier = param.crowdDensity;
                baseSpawnMultiplier = param.crowdDensity;
                activeSpawnerManager.ApplyCrowdDensity(param.crowdDensity);
            }
            else
            {
                float baseRate = activeSpawnerManager.GetBaseTotalSpawnRate();
                float feedForwardRate = currentTargetDensity * estimatedCorridorWidth * estimatedWalkingSpeed;
                baseSpawnMultiplier = baseRate > 0.001f ? (feedForwardRate / baseRate) : Mathf.Max(0.01f, param.crowdDensity);
                baseSpawnMultiplier = Mathf.Clamp(baseSpawnMultiplier, minSpawnMultiplier, maxSpawnMultiplier);
                currentSpawnMultiplier = baseSpawnMultiplier;
                activeSpawnerManager.SetSpawnRateMultiplier(currentSpawnMultiplier, true);
            }
        }
        else
        {
            NewSpawner[] spawners = FindObjectsOfType<NewSpawner>();
            float totalBaseRate = 0f;
            foreach (NewSpawner spawner in spawners)
            {
                if (spawner == null) continue;
                float r = spawner.spawnRate > 0f ? spawner.spawnRate : 1f;
                fallbackBaseSpawnRates[spawner] = r;
                totalBaseRate += r;
            }

            if (densityControlMode == DensityControlMode.LegacySpawnRate)
            {
                currentSpawnMultiplier = param.crowdDensity;
                baseSpawnMultiplier = param.crowdDensity;
            }
            else
            {
                float feedForwardRate = currentTargetDensity * estimatedCorridorWidth * estimatedWalkingSpeed;
                baseSpawnMultiplier = totalBaseRate > 0.001f ? (feedForwardRate / totalBaseRate) : Mathf.Max(0.01f, param.crowdDensity);
                baseSpawnMultiplier = Mathf.Clamp(baseSpawnMultiplier, minSpawnMultiplier, maxSpawnMultiplier);
                currentSpawnMultiplier = baseSpawnMultiplier;
            }

            foreach (NewSpawner spawner in spawners)
            {
                if (spawner == null) continue;
                spawner.spawnRate = densityControlMode == DensityControlMode.LegacySpawnRate
                    ? param.crowdDensity
                    : fallbackBaseSpawnRates[spawner] * currentSpawnMultiplier;
                if (spawner.spawnMethod == NewSpawner.Method.continuousSpawn)
                {
                    spawner.StopAllCoroutines();
                    spawner.continousSpawn();
                }
            }
        }

        // Sync DataCollector global records
        if (dataCollector != null && dataCollector.dataRecord != null && dataCollector.dataRecord.global != null)
        {
            dataCollector.dataRecord.global.signHeight = param.signHeight;
            dataCollector.dataRecord.global.signTiltAngle = param.signTilt;
            dataCollector.dataRecord.global.crowdDensityAlpha = currentAppliedAlpha;
        }
    }

    void UpdateClosedLoopDensity(float simDt, float simTimeElapsed)
    {
        if (simDt <= 0f) return;

        if (densityTracker == null)
        {
            densityTracker = FindObjectOfType<SignAreaDensityTracker>();
            if (densityTracker == null) return;
        }

        controlTimer += simDt;
        if (controlTimer < controlInterval) return;

        float stepDt = controlTimer;
        controlTimer = 0f;

        float rawDensity = densityTracker.CurrentDensity;
        float upstreamDensity = densityTracker.MeasureBoxUpstreamDensity(upstreamBufferMeters);
        bool upstreamCongested = currentTargetDensity > 0.05f && upstreamDensity > currentTargetDensity * upstreamBackpressureRatio;

        if (!hasDensitySample)
        {
            smoothedMeasuredDensity = rawDensity;
            hasDensitySample = true;
        }
        else
        {
            smoothedMeasuredDensity = Mathf.Lerp(smoothedMeasuredDensity, rawDensity, densitySmoothing);
        }

        // During startup transit, wait for the corridor to fill before boosting upward, unless upstream is already jamming
        if (simTimeElapsed < controllerWarmupSeconds && smoothedMeasuredDensity <= currentTargetDensity && !upstreamCongested)
        {
            return;
        }

        float feedbackDensity = upstreamCongested
            ? Mathf.Max(smoothedMeasuredDensity, upstreamDensity)
            : smoothedMeasuredDensity;

        float denom = Mathf.Max(currentTargetDensity, 0.05f);
        float normError = (currentTargetDensity - feedbackDensity) / denom;
        if (Mathf.Abs(normError) < errorDeadband)
        {
            normError = 0f;
        }

        float refMultiplier = Mathf.Max(baseSpawnMultiplier, 0.1f);
        float effectiveMinMultiplier = Mathf.Clamp(Mathf.Max(minSpawnMultiplier, refMultiplier * minSpawnFractionOfBase), 0f, maxSpawnMultiplier);
        float effectiveMaxMultiplier = Mathf.Clamp(Mathf.Min(maxSpawnMultiplier, refMultiplier * maxMultiplierFractionOfBase), effectiveMinMultiplier, maxSpawnMultiplier);

        float candidateIntegral = simTimeElapsed >= controllerWarmupSeconds
            ? integralNormError + normError * stepDt
            : integralNormError;
        float unclampedTarget = refMultiplier * (1f + proportionalGain * normError + integralGain * candidateIntegral);
        float clampedTarget = Mathf.Clamp(unclampedTarget, effectiveMinMultiplier, effectiveMaxMultiplier);

        // Slew-rate limit so spawn rate ramps smoothly up and down without sudden stops or spikes
        float maxStep = refMultiplier * maxRampRateFractionPerSec * stepDt;
        float nextMultiplier = Mathf.MoveTowards(currentSpawnMultiplier, clampedTarget, maxStep);
        nextMultiplier = Mathf.Clamp(nextMultiplier, effectiveMinMultiplier, effectiveMaxMultiplier);

        // Anti-windup: only commit integral update if not saturated or if error is pulling away from saturation
        bool saturatedHigh = (clampedTarget >= effectiveMaxMultiplier || nextMultiplier >= effectiveMaxMultiplier) && normError > 0f;
        bool saturatedLow = (clampedTarget <= effectiveMinMultiplier || nextMultiplier <= effectiveMinMultiplier) && normError < 0f;
        if (simTimeElapsed >= controllerWarmupSeconds && !saturatedHigh && !saturatedLow)
        {
            integralNormError = candidateIntegral;
        }

        currentSpawnMultiplier = nextMultiplier;
        ApplySpawnMultiplier(currentSpawnMultiplier);
    }

    void ApplySpawnMultiplier(float multiplier)
    {
        if (activeSpawnerManager != null)
        {
            activeSpawnerManager.SetSpawnRateMultiplier(multiplier, false);
            return;
        }

        foreach (var kvp in fallbackBaseSpawnRates)
        {
            if (kvp.Key != null)
            {
                kvp.Key.spawnRate = Mathf.Max(0f, kvp.Value * multiplier);
            }
        }
    }

    void OnDestroy()
    {
        if (instance == this)
        {
            ExperimentHUD.RunInfoProvider = null;
        }
    }
}