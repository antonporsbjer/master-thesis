using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Visibility Area (VCA)
public class VisibilityVolume : MonoBehaviour
{
    public static readonly List<VisibilityVolume> AllSigns = new List<VisibilityVolume>();

    private void OnEnable()
    {
        if (!AllSigns.Contains(this))
            AllSigns.Add(this);
    }

    private void OnDisable()
    {
        AllSigns.Remove(this);
    }
    [Header("Sign Identification")]
    public string signName = "Sign_Main";

    [Header("Visibility Parameters")]
    public float ThetaDegrees = 90f; // Angle in degrees
    public float ViewingDistance = 15.0f; // View distance (in meters)

    [Header("ISO 3864-1 Viewing Distance")]
    [Tooltip("If enabled, uses ISO 3864-1 distance factors (z0 * cos(alpha) * signHeight) instead of fixed ViewingDistance.")]
    public bool useIsoDistance = false;

    [Tooltip("ISO 3864-1 perpendicular observation distance factor z0 (default 60).")]
    [Min(0f)]
    public float isoDistanceFactorZ0 = 60f;

    [Tooltip("Physical height of the sign face in meters (h), used for ISO 3864-1 viewing distance (z0 * h).")]
    [Min(0f)]
    public float signHeight = 0.5f;

    /// <summary>
    /// Maximum viewing distance along the sign normal (alpha = 0): z0 * signHeight when ISO mode is enabled, otherwise ViewingDistance.
    /// </summary>
    public float MaxViewingDistance => useIsoDistance ? Mathf.Max(0f, isoDistanceFactorZ0 * signHeight) : ViewingDistance;

    /// <summary>
    /// Returns the ISO 3864-1 or fixed viewing distance for an observer at angle alpha from the given face normal.
    /// </summary>
    public float GetViewingDistanceForDirection(Vector3 faceNormal, Vector3 dirFromSign)
    {
        if (!useIsoDistance) return ViewingDistance;
        float cosAlpha = Vector3.Dot(faceNormal.normalized, dirFromSign.normalized);
        if (cosAlpha <= 0f) return 0f;
        return MaxViewingDistance * cosAlpha;
    }

    /// <summary>
    /// Checks whether a world-space offset from the sign (observerPos - signPos) is within the face's viewing distance.
    /// </summary>
    public bool IsWithinFaceDistance(Vector3 faceNormal, Vector3 offsetFromSign)
    {
        float sqrDist = offsetFromSign.sqrMagnitude;
        float maxDist = MaxViewingDistance;
        if (!useIsoDistance) return sqrDist <= maxDist * maxDist;
        if (sqrDist <= 1e-8f) return maxDist > 0f;

        float dot = Vector3.Dot(faceNormal.normalized, offsetFromSign);
        return dot > 0f && sqrDist <= maxDist * dot;
    }

    [Header("Target Audience Filtering")]
    [Tooltip("Allowed start nodes for target audience (e.g. 2, 4, 6 for Sign_Main). Leave empty if all agents are target audience.")]
    public List<int> targetStartNodes = new List<int>();

    [Header("Sign Tilt & Aperture Configuration")]
    [Tooltip("Downward pitch angle in degrees towards the crowd (positive tilts down).")]
    [Range(-45f, 45f)]
    public float tiltAngle = 0f;

    [Tooltip("Automatically apply tiltAngle to the GameObject's local rotation around X axis.")]
    public bool autoApplyTiltToTransform = true;

    [Tooltip("Optional vertical aperture angle in degrees. If 0, uses ThetaDegrees symmetrically (conical). If > 0, evaluates an elliptical/pyramidal viewing window.")]
    public float ThetaVerticalDegrees = 0f;

    [Tooltip("If false, only agents in front of the sign (oriented towards +Z) can see it. If true, both front and back directions are included.")]
    public bool isDoubleSided = false;

    [Header("Comprehension Parameters")]
    [Tooltip("Minimum required human comprehension time in seconds (t).")]
    public float comprehensionTime = 1.0f;

    private DataCollector dataCollector; // Reference to the DataCollector

    public bool IsTargetAudience(int startNode)
    {
        if (targetStartNodes == null || targetStartNodes.Count == 0) return true;
        return targetStartNodes.Contains(startNode);
    }

    public Vector3 GetFrontNormal()
    {
        return transform.forward.normalized;
    }

    public Vector3 GetFrontRight()
    {
        return transform.right.normalized;
    }

    public Vector3 GetFrontUp()
    {
        return transform.up.normalized;
    }

    public Vector3 GetBackNormal()
    {
        Vector3 nFront = transform.forward.normalized;
        Vector3 nHoriz = new Vector3(nFront.x, 0f, nFront.z);
        Vector3 nVert = new Vector3(0f, nFront.y, 0f);
        if (nHoriz.sqrMagnitude > 1e-5f)
        {
            return (-nHoriz + nVert).normalized;
        }
        return -nFront;
    }

    public Vector3 GetBackRight()
    {
        return -transform.right.normalized;
    }

    public Vector3 GetBackUp()
    {
        Vector3 vFront = transform.up.normalized;
        Vector3 vHoriz = new Vector3(vFront.x, 0f, vFront.z);
        Vector3 vVert = new Vector3(0f, vFront.y, 0f);
        if (vHoriz.sqrMagnitude > 1e-5f)
        {
            return (-vHoriz + vVert).normalized;
        }
        return transform.up.normalized;
    }

    public void ApplyTilt()
    {
        Vector3 euler = transform.localEulerAngles;
        euler.x = tiltAngle;
        transform.localEulerAngles = euler;
    }

    public void SyncTiltFromTransform()
    {
        float pitch = transform.localEulerAngles.x;
        if (pitch > 180f) pitch -= 360f;
        tiltAngle = pitch;
    }

    private void OnValidate()
    {
        if (autoApplyTiltToTransform)
        {
            ApplyTilt();
        }
        else
        {
            SyncTiltFromTransform();
        }
    }

    void Awake()
    {
        if (string.IsNullOrEmpty(signName))
        {
            signName = gameObject.name;
        }

        // Find the DataCollector in the scene
        dataCollector = FindObjectOfType<DataCollector>();
    }

    // Start is called before the first frame update
    void Start()
    {
        if (autoApplyTiltToTransform)
        {
            ApplyTilt();
        }
        else
        {
            SyncTiltFromTransform();
        }

        if (dataCollector == null)
            dataCollector = FindObjectOfType<DataCollector>();

        if (dataCollector != null && dataCollector.dataRecord != null && dataCollector.dataRecord.global != null)
        {
            VisibilityVolume[] allSigns = FindObjectsOfType<VisibilityVolume>();
            if (allSigns.Length <= 1 || dataCollector.dataRecord.global.signHeight == 0f)
            {
                dataCollector.dataRecord.global.signHeight = transform.position.y;
                dataCollector.dataRecord.global.signPositionX = transform.position.x;
                dataCollector.dataRecord.global.signPositionZ = transform.position.z;
                dataCollector.dataRecord.global.signOrientation = transform.rotation.eulerAngles.y;
                dataCollector.dataRecord.global.signTiltAngle = tiltAngle;
                dataCollector.dataRecord.global.vcaDistance = MaxViewingDistance;
                dataCollector.dataRecord.global.vcaAngle = ThetaDegrees;
                dataCollector.dataRecord.global.signComprehensionTime = comprehensionTime;
            }
        }
    }

    // Update is called once per frame
    void Update()
    {
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.cyan;
        Vector3 origin = transform.position;

        Vector3 nFront = GetFrontNormal();
        Vector3 uFront = GetFrontRight();
        Vector3 vFront = GetFrontUp();

        float halfHorizRad = Mathf.Deg2Rad * ThetaDegrees * 0.5f;
        float halfVertRad = (ThetaVerticalDegrees > 0f ? ThetaVerticalDegrees : ThetaDegrees) * Mathf.Deg2Rad * 0.5f;

        float maxDist = MaxViewingDistance;

        if (useIsoDistance)
        {
            Gizmos.DrawWireSphere(origin + nFront * (maxDist * 0.5f), maxDist * 0.5f);
        }
        else
        {
            Gizmos.DrawWireSphere(origin, maxDist);
        }

        // Draw front cone (tilts down towards crowd in front)
        DrawConeGizmo(maxDist, halfHorizRad, halfVertRad, origin, nFront, uFront, vFront);

        if (isDoubleSided)
        {
            // Draw back cone (reflected so it ALSO tilts down towards crowd in back)
            Vector3 nBack = GetBackNormal();
            Vector3 uBack = GetBackRight();
            Vector3 vBack = GetBackUp();
            if (useIsoDistance)
            {
                Gizmos.DrawWireSphere(origin + nBack * (maxDist * 0.5f), maxDist * 0.5f);
            }
            DrawConeGizmo(maxDist, halfHorizRad, halfVertRad, origin, nBack, uBack, vBack);
        }
    }

    void DrawConeGizmo(float radius, float halfHorizRad, float halfVertRad, Vector3 p, Vector3 n, Vector3 u, Vector3 v)
    {
        int circleSteps = 36;
        Vector3 prev = Vector3.zero;

        for (int i = 0; i <= circleSteps; i++)
        {
            float theta = i / (float)circleSteps * Mathf.PI * 2f;
            Vector3 pointDir;
            if (Mathf.Abs(halfHorizRad - halfVertRad) < 1e-4f)
            {
                float cosHalf = Mathf.Cos(halfHorizRad);
                float sinHalf = Mathf.Sin(halfHorizRad);
                pointDir = cosHalf * n + sinHalf * (Mathf.Cos(theta) * u + Mathf.Sin(theta) * v);
            }
            else
            {
                pointDir = n + Mathf.Tan(halfHorizRad) * Mathf.Cos(theta) * u + Mathf.Tan(halfVertRad) * Mathf.Sin(theta) * v;
                pointDir.Normalize();
            }

            float pointDist = useIsoDistance ? radius * Mathf.Max(0f, Vector3.Dot(n, pointDir)) : radius;
            Vector3 rim = p + pointDir * pointDist;
            if (i > 0)
                Gizmos.DrawLine(prev, rim);
            prev = rim;

            // draw lines from apex to rim (sparse)
            if (i % (circleSteps / 8 == 0 ? 1 : circleSteps / 8) == 0)
                Gizmos.DrawLine(p, rim);
        }
    }
}