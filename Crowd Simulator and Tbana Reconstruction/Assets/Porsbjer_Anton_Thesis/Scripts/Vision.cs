using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;

public class Vision : MonoBehaviour
{
    private static int nextAgentId = 0;
    private static int obstacleAgentMask = -1;
    private static int GetObstacleAgentMask()
    {
        if (obstacleAgentMask == -1)
            obstacleAgentMask = LayerMask.GetMask("Obstacle", "Agent");
        return obstacleAgentMask;
    }
    // Static counter for unique IDs
    private int agentId; // Unique identifier for the agent
    private string agentType; // Type of agent


    DataCollector dataCollector; // Reference to the DataCollector
    AgentData agentData; // Reference to the AgentData for this agent

    private float checkTimer = 0f;
    [Header("Evaluation Frequency")]
    [Tooltip("Time interval in seconds between raycast visibility checks. Lower values increase occlusion accuracy but require more CPU. Set to 0 for per-frame checks.")]
    public float checkInterval = 0.05f; // Default: 20 Hz (0.05s interval) for high occlusion accuracy

    private List<VisibilityVolume> activeVCAs = new List<VisibilityVolume>(); // Track which VCAs we are physically inside
    private Agent parentAgent;
    private int lastTrackedPathIndex = -1;

    void Awake()
    {
        agentId = nextAgentId++;
        dataCollector = FindObjectOfType<DataCollector>();
        
        if (dataCollector != null)
        {
            dataCollector.dataRecord.global.totalAgents++;
        }
    }

    void Start()
    {
        // Stagger the evaluation interval to prevent huge frame spikes
        checkTimer = Random.Range(0f, checkInterval);

        // Get the agent type from the GameObject's name
        agentType = transform.parent != null ? transform.parent.gameObject.name : gameObject.name;
        
        // Demographic specific eye level definitions
        float defaultEyeLevel = transform.localPosition.y;
        if (agentType.Contains("Male")) defaultEyeLevel = 1.58f;
        else if (agentType.Contains("Female")) defaultEyeLevel = 1.45f;
        else if (agentType.Contains("Wheelchair")) defaultEyeLevel = 1.17f;
        
        transform.localPosition = new Vector3(transform.localPosition.x, defaultEyeLevel, transform.localPosition.z);

        if (dataCollector != null)
        {
            parentAgent = transform.parent != null ? transform.parent.GetComponent<Agent>() : null;
            int startNode = (parentAgent != null && parentAgent.path != null && parentAgent.path.Count > 0) ? parentAgent.path[0] : 0;
            int audienceNode = (parentAgent != null && parentAgent.entranceId > 0) ? parentAgent.entranceId : startNode;
            int goalNode = (parentAgent != null && parentAgent.path != null && parentAgent.path.Count > 0) ? parentAgent.path[^1] : 0;
            float agentHeight = transform.parent != null && transform.parent.GetComponent<CapsuleCollider>() != null ? transform.parent.GetComponent<CapsuleCollider>().height : 1.8f;
            float agentEyeHeight = transform.position.y;
            
            agentData = new AgentData(agentId, agentType, startNode, goalNode, agentHeight, agentEyeHeight);
            
            // Initialize tracking for all active signs in the scene
            var targetSigns = VisibilityVolume.AllSigns.Count > 0
                ? (IEnumerable<VisibilityVolume>)VisibilityVolume.AllSigns
                : FindObjectsOfType<VisibilityVolume>();

            foreach (var signVca in targetSigns)
            {
                if (signVca == null) continue;
                agentData.signTracking[signVca] = new AgentSignData()
                {
                    signName = !string.IsNullOrEmpty(signVca.signName) ? signVca.signName : signVca.gameObject.name,
                    isTargetAudience = signVca.IsTargetAudience(audienceNode),
                    signPositionX = signVca.transform.position.x,
                    signPositionZ = signVca.transform.position.z,
                    timeInVCA = 0f,
                    timesInVCA = 0,
                    sawSign = false,
                    canSeeSign = false,
                    continuousExposureTime = 0f,
                    isInVCA = false,
                    timeStampEnteredVCA = 0f
                };
            }

            dataCollector.dataRecord.agents.Add(agentData);
        }
        else
        {
            Debug.LogWarning("DataCollector not found in the scene!");
        }

        if (transform.parent != null)
        {
            transform.parent.gameObject.name = agentType + "_" + agentId;
        }
    }

    void Update()
    {        
        if (agentData == null || agentData.signTracking == null || agentData.signTracking.Count == 0) return;

        // Trace Path Analytics: Nodes Navigated
        if (parentAgent != null && parentAgent.path != null)
        {
            int currentIdx = parentAgent.pathIndex;
            if (currentIdx > lastTrackedPathIndex)
            {
                lastTrackedPathIndex = currentIdx;
                agentData.totalNodesNavigated = Mathf.Min(currentIdx, parentAgent.path.Count);

                bool detectedAtNode = false;
                foreach (var st in agentData.signTracking.Values)
                {
                    if (st.isInVCA && (st.canSeeSign || st.sawSign))
                    {
                        detectedAtNode = true;
                        break;
                    }
                }
                if (detectedAtNode)
                {
                    agentData.nodesWithDetection++;
                }
            }
        }

        float simDt = SimulationGrid.CurrentSimDt;
        checkTimer += simDt;
        if (checkTimer >= checkInterval)
        {
            if (checkInterval > 0f) checkTimer -= checkInterval;
            else checkTimer = 0f;

            // Evaluate all active signs (handles enter, visibility check, and exit in one pass)
            foreach (var kvp in agentData.signTracking)
            {
                VisibilityVolume vca = kvp.Key;
                if (vca != null)
                    EvaluateSignVisibility(vca);
            }
        }

        // 3. EVERY FRAME: Apply continuous exposure smoothly ONLY for the signs the agent is currently inside
        foreach (var vca in activeVCAs)
        {
            if (vca != null && agentData.signTracking.TryGetValue(vca, out AgentSignData signData))
            {
                if (signData.isInVCA && !signData.sawSign)
                {
                    if (signData.canSeeSign)
                    {
                        signData.continuousExposureTime += simDt;
                    }
                    else
                    {
                        signData.continuousExposureTime = 0f;
                    }

                    if (signData.continuousExposureTime >= vca.comprehensionTime)
                    {
                        signData.sawSign = true;
                    }
                }
            }
        }
    }

    private void EvaluateSignVisibility(VisibilityVolume vca)
    {
        if (vca == null || !agentData.signTracking.TryGetValue(vca, out AgentSignData signData)) return;

        bool currentlyInVCA = IsWithinVolume(transform.position, vca);

        if (currentlyInVCA)
        {
            if (!signData.isInVCA)
            {
                signData.timeStampEnteredVCA = SimulationGrid.CurrentSimTime;
                signData.isInVCA = true;
                if (!activeVCAs.Contains(vca))
                    activeVCAs.Add(vca);
            }

            if (!signData.sawSign)
            {
                signData.canSeeSign = HasLineOfSightToSign(transform.position, vca, signData);
            }
        }
        else if (signData.isInVCA)
        {
            // Agent exited this VCA
            signData.isInVCA = false;
            signData.timeInVCA += (SimulationGrid.CurrentSimTime - signData.timeStampEnteredVCA);
            signData.continuousExposureTime = 0f;
            signData.canSeeSign = false;
            signData.timesInVCA++;
            activeVCAs.Remove(vca);
        }
    }

    private void OnDestroy()
    {
        FinalizeActiveVCAs();
    }

    private void OnDisable()
    {
        FinalizeActiveVCAs();
    }

    private void FinalizeActiveVCAs()
    {
        if (agentData != null && activeVCAs != null)
        {
            float exitTime = SimulationGrid.CurrentSimTime;
            foreach (var vca in activeVCAs)
            {
                if (vca != null && agentData.signTracking.TryGetValue(vca, out AgentSignData signData))
                {
                    if (signData.isInVCA)
                    {
                        signData.timeInVCA += (exitTime - signData.timeStampEnteredVCA);
                        signData.isInVCA = false;
                        signData.timesInVCA++;
                    }
                }
            }
            activeVCAs.Clear();
        }
    }

    public bool HasLineOfSightToSign(Vector3 origin, VisibilityVolume vca, AgentSignData signData)
    {
        if (vca == null) return false;

        Vector3 toSign = vca.transform.position - origin;
        float distToSign = toSign.magnitude;
        if (distToSign <= 0.001f) return false;

        Vector3 directionToSign = toSign / distToSign;

        // Field of View check (120 degrees horizontal cone: half angle 60 deg -> cos(60) = 0.5)
        const float minCosFov = 0.5f;

        if (Vector3.Dot(transform.forward, directionToSign) < minCosFov) return false;

        int mask = GetObstacleAgentMask();

        if (Physics.Raycast(origin, directionToSign, out RaycastHit hit, distToSign + 0.05f, mask))
        {
            if (hit.collider.gameObject == vca.gameObject || hit.distance >= distToSign - 0.05f)
            {
                Color rayColor = signData.sawSign ? Color.green : Color.yellow;
                Debug.DrawRay(origin, directionToSign * hit.distance, rayColor);
                return true;
            }
            else
            {
                Debug.DrawRay(origin, directionToSign * hit.distance, Color.red);
            }
        }
        return false;
    }

    private bool IsWithinVolume(Vector3 origin, VisibilityVolume vca)
    {
        if (vca == null) return false;

        Vector3 diff = origin - vca.transform.position;
        float sqrDist = diff.sqrMagnitude;
        float maxDist = vca.MaxViewingDistance;
        if (sqrDist > maxDist * maxDist) return false;

        Vector3 dir = diff.normalized;

        if (vca.ThetaVerticalDegrees > 0f)
        {
            float halfHorizRad = vca.ThetaDegrees * 0.5f * Mathf.Deg2Rad;
            float halfVertRad = vca.ThetaVerticalDegrees * 0.5f * Mathf.Deg2Rad;

            // 1. Check front VCA aperture
            Vector3 nFront = vca.GetFrontNormal();
            Vector3 uFront = vca.GetFrontRight();
            Vector3 vFront = vca.GetFrontUp();

            float zFront = Vector3.Dot(nFront, dir);
            if (zFront > 0.0001f)
            {
                float xFront = Vector3.Dot(uFront, dir);
                float yFront = Vector3.Dot(vFront, dir);
                float horizAngle = Mathf.Atan2(Mathf.Abs(xFront), zFront);
                float vertAngle = Mathf.Atan2(Mathf.Abs(yFront), zFront);
                if (horizAngle <= halfHorizRad && vertAngle <= halfVertRad && vca.IsWithinFaceDistance(nFront, diff))
                    return true;
            }

            // 2. If double sided, check reflected back VCA aperture (also tilts down towards crowd)
            if (vca.isDoubleSided)
            {
                Vector3 nBack = vca.GetBackNormal();
                Vector3 uBack = vca.GetBackRight();
                Vector3 vBack = vca.GetBackUp();

                float zBack = Vector3.Dot(nBack, dir);
                if (zBack > 0.0001f)
                {
                    float xBack = Vector3.Dot(uBack, dir);
                    float yBack = Vector3.Dot(vBack, dir);
                    float horizAngle = Mathf.Atan2(Mathf.Abs(xBack), zBack);
                    float vertAngle = Mathf.Atan2(Mathf.Abs(yBack), zBack);
                    if (horizAngle <= halfHorizRad && vertAngle <= halfVertRad && vca.IsWithinFaceDistance(nBack, diff))
                        return true;
                }
            }

            return false;
        }
        else
        {
            // Standard conical VCA
            float halfThetaRad = vca.ThetaDegrees * Mathf.Deg2Rad * 0.5f;
            float minCosTheta = Mathf.Cos(halfThetaRad);

            // Front cone (tilts down towards oncoming crowd)
            Vector3 nFront = vca.GetFrontNormal();
            float dotFront = Vector3.Dot(nFront, dir);
            if (dotFront >= minCosTheta && vca.IsWithinFaceDistance(nFront, diff)) return true;

            // Reflected back cone if double-sided (also tilts down towards oncoming crowd)
            if (vca.isDoubleSided)
            {
                Vector3 nBack = vca.GetBackNormal();
                float dotBack = Vector3.Dot(nBack, dir);
                if (dotBack >= minCosTheta && vca.IsWithinFaceDistance(nBack, diff)) return true;
            }

            return false;
        }
    }
}
