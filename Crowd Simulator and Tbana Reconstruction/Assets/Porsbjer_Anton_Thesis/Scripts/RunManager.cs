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
    public float estimatedWalkingSpeed = 0.91f;

    [Header("Phase Durations (Simulation Seconds)")]
    [Tooltip("Phase 1 duration (s): Holds initial feed-forward spawn rate while agents fill the corridor.")]
    [Min(0f)]
    public float controllerWarmupSeconds = 36.0f;

    [Tooltip("Phase 2 duration (s) after warmup: Allows larger, faster adjustments to settle onto the target density before switching to Phase 3 steady hold.")]
    [Min(0f)]
    public float coarseAdjustmentDurationSeconds = 30.0f;

    [Tooltip("How often (in simulation seconds) the closed-loop controller updates spawn rates.")]
    [Min(0.05f)]
    public float controlInterval = 1.0f;

    [Tooltip("Exponential moving average smoothing factor for measured density (lower = smoother).")]
    [Range(0.05f, 1f)]
    public float densitySmoothing = 0.1f;

    [Header("Phase 2: Coarse Adjustment")]
    [Tooltip("Proportional gain during Phase 2 coarse settling.")]
    [Min(0f)]
    public float proportionalGain = 0.45f;

    [Tooltip("Integral gain during Phase 2 coarse settling.")]
    [Min(0f)]
    public float integralGain = 0.05f;

    [Tooltip("Normalized error deadband during Phase 2 coarse settling.")]
    [Range(0f, 0.2f)]
    public float errorDeadband = 0.03f;

    [Tooltip("Maximum spawn rate change per second (fraction of base multiplier) during Phase 2.")]
    [Min(0.01f)]
    public float maxRampRateFractionPerSec = 0.20f;

    [Tooltip("Minimum floor as a fraction of the feed-forward base multiplier (prevents spawning from stopping completely and creating gaps).")]
    [Range(0f, 1f)]
    public float minSpawnFractionOfBase = 0.50f;

    [Tooltip("Maximum multiplier cap as a fraction of the feed-forward base multiplier (prevents runaway spawning when downstream is capped).")]
    [Min(1f)]
    public float maxMultiplierFractionOfBase = 1.20f;

    [Header("Phase 3: Steady-State Hold")]
    [Tooltip("Reduced proportional gain during Phase 3 steady-state hold (after warmup + coarse duration).")]
    [Min(0f)]
    public float steadyProportionalGain = 0.20f;

    [Tooltip("Reduced integral gain during Phase 3 steady-state hold.")]
    [Min(0f)]
    public float steadyIntegralGain = 0.02f;

    [Tooltip("Normalized error deadband during Phase 3 steady-state hold to ignore Poisson noise while still correcting drift.")]
    [Range(0f, 0.2f)]
    public float steadyErrorDeadband = 0.03f;

    [Tooltip("Maximum spawn rate change per second (fraction of base multiplier) during Phase 3 steady-state hold.")]
    [Min(0.005f)]
    public float steadyMaxRampRateFractionPerSec = 0.05f;

    [Tooltip("Allowed upward fractional headroom above the multiplier settled at the end of Phase 2 during Phase 3 (downward throttling remains unconstrained down to minSpawnFractionOfBase).")]
    [Range(0f, 0.5f)]
    public float steadyAllowedBandFraction = 0.15f;

    [Header("Warmup Safety & Bounds")]
    [Tooltip("Safety ratio (smoothedControlDensity / targetDensity) above which warmup yields early to prevent jam growth.")]
    [Min(1f)]
    public float upstreamBackpressureRatio = 1.25f;

    [Tooltip("Corridor length (m) upstream of the measurement box included in smooth full-corridor control feedback.")]
    [Min(0f)]
    public float upstreamBufferMeters = 21f;

    [Tooltip("Local spawn-zone density cap as a multiple of targetDensity (0 disables local spawn gating). Prevents spawn-area pileups when inflow exceeds corridor capacity.")]
    [Min(0f)]
    public float spawnAreaCapRatio = 1.20f;

    [Tooltip("Absolute minimum spawn rate multiplier allowed for the closed-loop controller.")]
    [Min(0f)]
    public float minSpawnMultiplier = 0.0f;

    [Tooltip("Maximum spawn rate multiplier allowed for the closed-loop controller.")]
    [Min(0.1f)]
    public float maxSpawnMultiplier = 12.0f;

    [Header("Live Controller Status (Read-Only)")]
    [SerializeField] private string activeControlPhase = "Warmup";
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
    private float integralContribution = 0f;
    private float smoothedControlDensity = 0f;
    private bool hasDensitySample = false;
    private bool hasLockedSteadyBaseline = false;
    private float steadyBaselineMultiplier = 1f;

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

            return string.Format("Run: {0}/{1}\nAlpha: {2:F2} | Mult: {3:F2}x ({4})\nDensity: {5:F2}/{6:F2} ped/m²\nTarget Sim Time: {7:F0}s\n",
                CurrentRunNumber,
                TotalRunsCount,
                currentAppliedAlpha,
                currentSpawnMultiplier,
                activeControlPhase,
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


        }

        // Reset closed-loop controller state for this run
        densityTracker = FindObjectOfType<SignAreaDensityTracker>();
        activeSpawnerManager = FindObjectOfType<SpawnerManager>();
        fallbackBaseSpawnRates.Clear();
        controlTimer = 0f;
        integralContribution = 0f;
        smoothedMeasuredDensity = 0f;
        smoothedControlDensity = 0f;
        hasDensitySample = false;
        hasLockedSteadyBaseline = false;
        activeControlPhase = controllerWarmupSeconds > 0f
            ? "Warmup"
            : (coarseAdjustmentDurationSeconds > 0f ? "Coarse" : "Steady");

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

        steadyBaselineMultiplier = currentSpawnMultiplier;

        // Configure local spawn-area congestion gate so spawners never pile up jammed agents
        NewSpawner[] allSceneSpawners = FindObjectsOfType<NewSpawner>();
        bool enableCap = densityControlMode != DensityControlMode.LegacySpawnRate && spawnAreaCapRatio > 0f && currentTargetDensity > 0f;
        float capLimit = enableCap ? Mathf.Max(1.2f, currentTargetDensity * spawnAreaCapRatio) : 0f;
        foreach (NewSpawner spawner in allSceneSpawners)
        {
            if (spawner == null) continue;
            spawner.maxLocalSpawnDensity = capLimit;
            if (enableCap)
            {
                spawner.spawnDensityCheckHalfExtent = 4.0f;
                float checkWidth = Mathf.Min(2f * spawner.spawnDensityCheckHalfExtent, estimatedCorridorWidth);
                spawner.spawnDensityCheckArea = 2f * spawner.spawnDensityCheckHalfExtent * checkWidth;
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
        float extendedDensity = densityTracker.MeasureExtendedBoxDensity(upstreamBufferMeters);
        float upstreamDensity = densityTracker.MeasureBoxUpstreamDensity(upstreamBufferMeters);
        float controlRawDensity = Mathf.Max(extendedDensity, upstreamDensity);

        if (!hasDensitySample)
        {
            smoothedMeasuredDensity = rawDensity;
            smoothedControlDensity = controlRawDensity;
            hasDensitySample = true;
        }
        else
        {
            smoothedMeasuredDensity = Mathf.Lerp(smoothedMeasuredDensity, rawDensity, densitySmoothing);
            smoothedControlDensity = Mathf.Lerp(smoothedControlDensity, controlRawDensity, densitySmoothing);
        }

        float phase2EndTime = controllerWarmupSeconds + Mathf.Max(0f, coarseAdjustmentDurationSeconds);
        bool inWarmup = simTimeElapsed < controllerWarmupSeconds;
        bool inSteadyHold = !inWarmup && simTimeElapsed >= phase2EndTime;

        float refMultiplier = Mathf.Max(baseSpawnMultiplier, 0.1f);
        float effectiveMinMultiplier = Mathf.Clamp(Mathf.Max(minSpawnMultiplier, refMultiplier * minSpawnFractionOfBase), 0f, maxSpawnMultiplier);
        float effectiveMaxMultiplier = Mathf.Clamp(Mathf.Min(maxSpawnMultiplier, refMultiplier * maxMultiplierFractionOfBase), effectiveMinMultiplier, maxSpawnMultiplier);

        if (inWarmup)
        {
            activeControlPhase = "Warmup";
            bool overfilledDuringWarmup = currentTargetDensity > 0.05f && smoothedControlDensity > currentTargetDensity * upstreamBackpressureRatio;
            if (smoothedMeasuredDensity <= currentTargetDensity && !overfilledDuringWarmup)
            {
                return;
            }
        }
        else if (inSteadyHold)
        {
            activeControlPhase = "Steady";
            if (!hasLockedSteadyBaseline)
            {
                steadyBaselineMultiplier = Mathf.Clamp(currentSpawnMultiplier, effectiveMinMultiplier, refMultiplier * 1.15f);
                hasLockedSteadyBaseline = true;
            }
        }
        else
        {
            activeControlPhase = "Coarse";
        }

        float activeKp = inSteadyHold ? steadyProportionalGain : proportionalGain;
        float activeKi = inSteadyHold ? steadyIntegralGain : integralGain;
        float activeDeadband = inSteadyHold ? steadyErrorDeadband : errorDeadband;
        float activeRampFraction = inSteadyHold ? steadyMaxRampRateFractionPerSec : maxRampRateFractionPerSec;

        float denom = Mathf.Max(currentTargetDensity, 0.05f);
        float normError = (currentTargetDensity - smoothedControlDensity) / denom;
        if (Mathf.Abs(normError) < activeDeadband)
        {
            normError = 0f;
        }

        if (inSteadyHold)
        {
            // Cap upward headroom in steady phase, but NEVER raise the floor above effectiveMinMultiplier so congestion can always be throttled down
            float steadyMax = Mathf.Min(effectiveMaxMultiplier, steadyBaselineMultiplier * (1f + steadyAllowedBandFraction));
            if (steadyMax >= effectiveMinMultiplier)
            {
                effectiveMaxMultiplier = steadyMax;
            }

            // If upstream congestion is actively building during steady hold, allow faster downward throttling
            if (normError < -0.08f || (currentTargetDensity > 0.05f && upstreamDensity > currentTargetDensity * 1.15f))
            {
                activeRampFraction = Mathf.Max(activeRampFraction, maxRampRateFractionPerSec);
            }
        }

        // Accumulate scaled integral increments incrementally for bumpless transitions when Ki changes between phases
        float candidateIntegral = !inWarmup
            ? integralContribution + activeKi * normError * stepDt
            : integralContribution;
        float unclampedTarget = refMultiplier * (1f + activeKp * normError + candidateIntegral);
        float clampedTarget = Mathf.Clamp(unclampedTarget, effectiveMinMultiplier, effectiveMaxMultiplier);

        // Slew-rate limit so spawn rate ramps smoothly without sudden drops or gaps
        float maxStep = refMultiplier * activeRampFraction * stepDt;
        float nextMultiplier = Mathf.MoveTowards(currentSpawnMultiplier, clampedTarget, maxStep);
        nextMultiplier = Mathf.Clamp(nextMultiplier, effectiveMinMultiplier, effectiveMaxMultiplier);

        // Anti-windup: only commit integral update if not saturated or if error is pulling away from saturation
        bool saturatedHigh = (clampedTarget >= effectiveMaxMultiplier || nextMultiplier >= effectiveMaxMultiplier) && normError > 0f;
        bool saturatedLow = (clampedTarget <= effectiveMinMultiplier || nextMultiplier <= effectiveMinMultiplier) && normError < 0f;
        if (!inWarmup && !saturatedHigh && !saturatedLow)
        {
            integralContribution = candidateIntegral;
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