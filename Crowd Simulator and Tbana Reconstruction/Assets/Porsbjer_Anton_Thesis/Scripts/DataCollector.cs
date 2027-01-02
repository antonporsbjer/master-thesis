using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

[Serializable]
public class GlobalData
{
    public readonly DateTime timestamp;
    public int totalAgents;
    public string scenarioId;
    public float crowdDensityAlpha;
    public int inVcaCount;
    public int visibleSignCount;
    public float signHeight;
    public float signPositionX;
    public float signPositionZ;
    public float signOrientation;
    public float vcaAngle;
    public float vcaDistance;
    public float signComprehensionTime;
    public float measuredAverageDensity;
    public float measuredPeakDensity;
    public float signTiltAngle;

    public GlobalData()
    {
        timestamp = DateTime.Now;
        totalAgents = 0;
        scenarioId = "default_scenario";
        crowdDensityAlpha = 1.0f;
        measuredAverageDensity = 0f;
        measuredPeakDensity = 0f;
        signTiltAngle = 0f;
    }
}

public class AgentSignData
{
    public string signName = "Sign";
    public bool isTargetAudience = true;
    public float signPositionX;
    public float signPositionZ;
    public float timeInVCA;
    public int timesInVCA;
    public bool sawSign;
    public bool canSeeSign;
    public float continuousExposureTime;
    public bool isInVCA;
    public float timeStampEnteredVCA;
}

[Serializable]
public class AgentData
{
    public int agentId;
    public string type;
    public int startNode;
    public int goalNode;
    public float height;
    public float eyeHeight;
    public int totalNodesNavigated;
    public int nodesWithDetection;
    public float rdEffective => totalNodesNavigated > 0 ? (float)nodesWithDetection / totalNodesNavigated : 0f;

    public Dictionary<VisibilityVolume, AgentSignData> signTracking = new Dictionary<VisibilityVolume, AgentSignData>();

    public AgentData(int id, string agentType, int start, int goal, float agentHeight, float agentEyeHeight)
    {
        agentId = id;
        type = agentType;
        startNode = start;
        goalNode = goal;
        height = agentHeight;
        eyeHeight = agentEyeHeight;
        totalNodesNavigated = 0;
        nodesWithDetection = 0;
    }
}

[Serializable]
public class DataRecord
{
    public GlobalData global;
    public List<AgentData> agents = new();
}

public class DataCollector : MonoBehaviour
{
    public DataRecord dataRecord;

    [Header("Save Settings")]
    [Tooltip("The run index recorded in the CSV. Defaults to 1 and is automatically synchronized with RunManager if present.")]
    public int runIndex = 1;

    [Tooltip("If true, automatically saves the collected run data when stopping play mode / quitting the application.")]
    public bool autoSaveOnStop = true;

    [Tooltip("If true (and RunManager is not active), automatically saves and exits Play mode once all finite spawners (maxTotalSpawns > 0) finish spawning and all active agents have exited.")]
    public bool autoStopWhenSpawnersFinished = false;

    [Tooltip("Optional custom directory path. Leave empty to use Application.persistentDataPath.")]
    public string customOutputDirectory = "";

    private bool hasSavedCurrentRun = false;
    private float completionCheckTimer = 0f;

    public string GetOutputDirectory()
    {
        if (!string.IsNullOrEmpty(customOutputDirectory))
        {
            try
            {
                string resolved = Path.IsPathRooted(customOutputDirectory)
                    ? customOutputDirectory
                    : Path.GetFullPath(Path.Combine(Application.dataPath, "..", customOutputDirectory));
                if (!Directory.Exists(resolved))
                    Directory.CreateDirectory(resolved);
                return resolved;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[DataCollector] Custom output directory '{customOutputDirectory}' error: {ex.Message}. Using persistentDataPath.");
            }
        }

        // Auto-route to master-thesis/Data_analysis/data/<scenario>
        try
        {
            string projectDataDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Data_analysis/data"));
            if (Directory.Exists(projectDataDir))
            {
                string scenarioName = (dataRecord != null && dataRecord.global != null && !string.IsNullOrWhiteSpace(dataRecord.global.scenarioId))
                    ? dataRecord.global.scenarioId.Trim()
                    : UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
                
                if (scenarioName.EndsWith("_scenario", StringComparison.OrdinalIgnoreCase))
                    scenarioName = scenarioName.Substring(0, scenarioName.Length - 9);

                scenarioName = scenarioName.Replace('_', '-');

                string scenarioFolder = Path.Combine(projectDataDir, scenarioName);
                if (!Directory.Exists(scenarioFolder))
                    Directory.CreateDirectory(scenarioFolder);
                return scenarioFolder;
            }
        }
        catch { }

        return Application.persistentDataPath;
    }

    [ContextMenu("Save Run Now")]
    public void SaveRunMenu()
    {
        SaveRun();
    }

    [ContextMenu("Open Save Directory")]
    public void OpenSaveDirectory()
    {
        string path = GetOutputDirectory();
        if (!Directory.Exists(path))
            Directory.CreateDirectory(path);

#if UNITY_EDITOR
        UnityEditor.EditorUtility.RevealInFinder(path);
#else
        System.Diagnostics.Process.Start(path);
#endif
    }

    public void SaveRun(int runIndex = -1)
    {
        try
        {
            if (dataRecord == null)
            {
                Debug.LogWarning("[DataCollector] No dataRecord to save.");
                return;
            }

            if (runIndex <= 0)
            {
                if (RunManager.instance != null)
                    runIndex = RunManager.instance.CurrentRunNumber;
                else
                {
                    RunManager rm = FindObjectOfType<RunManager>();
                    runIndex = rm != null ? rm.CurrentRunNumber : this.runIndex;
                }
            }
            if (runIndex <= 0) runIndex = 1;
            this.runIndex = runIndex;

            // Ensure global counters and sign properties reflect current state
            if (dataRecord.global != null)
            {
                dataRecord.global.totalAgents = dataRecord.agents != null ? dataRecord.agents.Count : 0;

                // Query SignAreaDensityTracker if present in the scene
                SignAreaDensityTracker densityTracker = FindObjectOfType<SignAreaDensityTracker>();
                if (densityTracker != null)
                {
                    dataRecord.global.measuredAverageDensity = densityTracker.AverageDensity;
                    dataRecord.global.measuredPeakDensity = densityTracker.PeakDensity;
                }
                if (SimulationGrid.instance != null)
                {
                    dataRecord.global.crowdDensityAlpha = SimulationGrid.instance.alpha;
                }

                // Compute aggregate metrics for unique agents
                int vcaCount = 0;
                int sawCount = 0;
                if (dataRecord.agents != null)
                {
                    foreach (var ag in dataRecord.agents)
                    {
                        if (ag.signTracking != null)
                        {
                            bool agentInVca = false;
                            bool agentSawSign = false;
                            foreach (var st in ag.signTracking.Values)
                            {
                                if (st.timeInVCA > 0f || st.timesInVCA > 0 || st.isInVCA) agentInVca = true;
                                if (st.sawSign) agentSawSign = true;
                            }
                            if (agentInVca) vcaCount++;
                            if (agentSawSign) sawCount++;
                        }
                    }
                }
                dataRecord.global.inVcaCount = vcaCount;
                dataRecord.global.visibleSignCount = sawCount;

                // If global sign properties are not set, pull from scene's VisibilityVolume if single sign
                VisibilityVolume[] allSigns = FindObjectsOfType<VisibilityVolume>();
                if (allSigns != null && allSigns.Length == 1)
                {
                    VisibilityVolume singleSign = allSigns[0];
                    if (dataRecord.global.signHeight == 0f) dataRecord.global.signHeight = singleSign.transform.position.y;
                    if (dataRecord.global.signPositionX == 0f) dataRecord.global.signPositionX = singleSign.transform.position.x;
                    if (dataRecord.global.signPositionZ == 0f) dataRecord.global.signPositionZ = singleSign.transform.position.z;
                    if (dataRecord.global.signOrientation == 0f) dataRecord.global.signOrientation = singleSign.transform.rotation.eulerAngles.y;
                    if (dataRecord.global.vcaDistance == 0f) dataRecord.global.vcaDistance = singleSign.MaxViewingDistance;
                    if (dataRecord.global.vcaAngle == 0f) dataRecord.global.vcaAngle = singleSign.ThetaDegrees;
                    if (dataRecord.global.signComprehensionTime == 0f) dataRecord.global.signComprehensionTime = singleSign.comprehensionTime;
                }
            }

            // Finalize any in-progress VCA exposure if simulation is ending
            float stopTime = SimulationGrid.CurrentSimTime;
            if (dataRecord.agents != null)
            {
                foreach (var agent in dataRecord.agents)
                {
                    if (agent.signTracking != null)
                    {
                        foreach (var signEntry in agent.signTracking)
                        {
                            var sData = signEntry.Value;
                            if (sData.isInVCA)
                            {
                                sData.timeInVCA += (stopTime - sData.timeStampEnteredVCA);
                                sData.isInVCA = false;
                                sData.timesInVCA++;
                            }
                        }
                    }
                }
            }

            string folderPath = GetOutputDirectory();
            string scenarioPart = (dataRecord.global != null && !string.IsNullOrWhiteSpace(dataRecord.global.scenarioId))
                ? dataRecord.global.scenarioId.Trim()
                : "default_scenario";
            foreach (char c in Path.GetInvalidFileNameChars())
            {
                scenarioPart = scenarioPart.Replace(c, '_');
            }
            string timePart = dataRecord.global != null ? dataRecord.global.timestamp.ToString("yyyy-MM-dd_HH.mm.ss") : DateTime.Now.ToString("yyyy-MM-dd_HH.mm.ss");
            string runPart = $"run{runIndex}";
            
            // File names
            string csvFileName  = $"visibility_data_{timePart}_{scenarioPart}_{runPart}.csv";
            string csvFilePath  = Path.Combine(folderPath, csvFileName);

            if (!Directory.Exists(folderPath))
                Directory.CreateDirectory(folderPath);

            using (StreamWriter writer = new StreamWriter(csvFilePath))
            {
                // Header
                writer.WriteLine("Timestamp,RunIndex,ScenarioID,CrowdDensityAlpha,TotalAgents,SignName,IsTargetAudience,SignHeight,SignPositionX,SignPositionZ,SignOrientation,VcaAngle,VcaDistance,SignComprehensionTime,AgentID,AgentType,StartNode,GoalNode,Height,EyeHeight,TimeInVCA,TimesInVCA,SawSign,TotalNodesNavigated,NodesWithDetection,RDEffective,MeasuredAverageDensity,MeasuredPeakDensity,SignTiltAngle");
                
                if (dataRecord.agents != null)
                {
                    foreach (var agent in dataRecord.agents)
                    {
                        if (agent.signTracking != null && agent.signTracking.Count > 0)
                        {
                            foreach (var signEntry in agent.signTracking)
                            {
                                var sData = signEntry.Value;
                                var signVca = signEntry.Key;

                                string sName = !string.IsNullOrEmpty(sData.signName) 
                                    ? sData.signName 
                                    : (signVca != null ? signVca.signName : "Sign");
                                float sHeight = signVca != null ? signVca.transform.position.y : (dataRecord.global != null ? dataRecord.global.signHeight : 0f);
                                float sRotY = signVca != null ? signVca.transform.rotation.eulerAngles.y : (dataRecord.global != null ? dataRecord.global.signOrientation : 0f);
                                float sTilt = signVca != null ? signVca.tiltAngle : (dataRecord.global != null ? dataRecord.global.signTiltAngle : 0f);
                                float sAngle = signVca != null ? signVca.ThetaDegrees : (dataRecord.global != null ? dataRecord.global.vcaAngle : 90f);
                                float sDist = signVca != null ? signVca.MaxViewingDistance : (dataRecord.global != null ? dataRecord.global.vcaDistance : 15f);
                                float sComp = signVca != null ? signVca.comprehensionTime : (dataRecord.global != null ? dataRecord.global.signComprehensionTime : 1f);

                                writer.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                                    "{0},{1},{2},{3},{4},{5},{6},{7},{8},{9},{10},{11},{12},{13},{14},{15},{16},{17},{18},{19},{20},{21},{22},{23},{24},{25},{26},{27},{28}",
                                    timePart,
                                    runIndex.ToString(),
                                    dataRecord.global != null ? dataRecord.global.scenarioId : "default_scenario",
                                    dataRecord.global != null ? dataRecord.global.crowdDensityAlpha : 1.0f,
                                    dataRecord.global != null ? dataRecord.global.totalAgents : dataRecord.agents.Count,
                                    sName,
                                    sData.isTargetAudience,
                                    sHeight,
                                    sData.signPositionX,
                                    sData.signPositionZ,
                                    sRotY,
                                    sAngle,
                                    sDist,
                                    sComp,
                                    agent.agentId,
                                    agent.type,
                                    agent.startNode,
                                    agent.goalNode,
                                    agent.height,
                                    agent.eyeHeight,
                                    sData.timeInVCA,
                                    sData.timesInVCA,
                                    sData.sawSign,
                                    agent.totalNodesNavigated,
                                    agent.nodesWithDetection,
                                    agent.rdEffective,
                                    dataRecord.global != null ? dataRecord.global.measuredAverageDensity : 0f,
                                    dataRecord.global != null ? dataRecord.global.measuredPeakDensity : 0f,
                                    sTilt
                                ));
                            }
                        }
                    }
                }
            }

            hasSavedCurrentRun = true;
            Debug.Log($"[DataCollector] Run saved successfully to: {csvFilePath}");
        }
        catch (Exception ex)
        {
            Debug.LogError($"[DataCollector] Failed to save CSV: {ex.Message}");
        }
    }

    // prepare a fresh record for the next run (keeps scenarioId if present)
    public void ResetForNextRun()
    {
        hasSavedCurrentRun = false;
        runIndex++;

        // keep the same DataRecord instance so other scripts don't see a suddenly different object reference
        if (dataRecord == null)
            dataRecord = new DataRecord();

        string scenario = dataRecord.global != null ? dataRecord.global.scenarioId : SceneManager.GetActiveScene().name + "_scenario";

        // clear agent list and reset globals
        dataRecord.agents.Clear();
        dataRecord.global = new GlobalData { scenarioId = scenario };

        // Reset density tracker if present
        SignAreaDensityTracker tracker = FindObjectOfType<SignAreaDensityTracker>();
        if (tracker != null)
        {
            tracker.ResetMetrics();
        }
    }
    
    private void Awake()
    {
        if (dataRecord == null)
            dataRecord = new DataRecord();
        if (dataRecord.global == null)
            dataRecord.global = new GlobalData();

        dataRecord.global.scenarioId = SceneManager.GetActiveScene().name;
    }

    private void Start()
    {
        // Auto-ensure a SignAreaDensityTracker is active in the scene if none exists
        if (FindObjectOfType<SignAreaDensityTracker>() == null)
        {
            GameObject trackerGo = new GameObject("Auto_SignAreaDensityTracker");
            trackerGo.AddComponent<SignAreaDensityTracker>();
            Debug.Log("[DataCollector] Automatically initialized SignAreaDensityTracker for continuous crowd density tracking.");
        }
    }

    private void Update()
    {
        if (!autoStopWhenSpawnersFinished || hasSavedCurrentRun || RunManager.instance != null)
            return;

        completionCheckTimer += Time.deltaTime;
        if (completionCheckTimer < 0.5f)
            return;
        completionCheckTimer = 0f;

        NewSpawner[] spawners = FindObjectsOfType<NewSpawner>();
        if (spawners == null || spawners.Length == 0)
            return;

        bool hasFiniteSpawner = false;
        foreach (var sp in spawners)
        {
            if (sp == null || !sp.isActiveAndEnabled) continue;
            if (sp.maxTotalSpawns > 0)
            {
                hasFiniteSpawner = true;
                if (!sp.HasCompletedFiniteSpawns)
                    return;
            }
        }

        if (!hasFiniteSpawner)
            return;

        int activeAgents = (Main.instance != null && Main.instance.agentList != null) ? Main.instance.agentList.Count : 0;
        if (activeAgents == 0 && dataRecord != null && dataRecord.agents != null && dataRecord.agents.Count > 0)
        {
            Debug.Log($"[DataCollector] All finite spawners finished and all {dataRecord.agents.Count} agents exited. Saving run and stopping.");
            SaveRun();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }

    private void OnApplicationQuit()
    {
        if (autoSaveOnStop && !hasSavedCurrentRun && dataRecord != null && dataRecord.agents != null && dataRecord.agents.Count > 0)
        {
            Debug.Log("[DataCollector] Auto-saving run data on application quit/stop.");
            SaveRun();
        }
    }

    private void OnDestroy()
    {
        if (autoSaveOnStop && !hasSavedCurrentRun && dataRecord != null && dataRecord.agents != null && dataRecord.agents.Count > 0)
        {
            Debug.Log("[DataCollector] Auto-saving run data on destroy.");
            SaveRun();
        }
    }
}
