using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class NewSpawner : MonoBehaviour {

	public enum Method {
		uniformSpawn,
		circleSpawn,
		discSpawn,
		continuousSpawn,
		areaSpawn
	}

	public Method spawnMethod = Method.continuousSpawn;
	public int numberOfAgents = 10;

	// Continuous spawn & Grouping
	public bool useGroupedAgents = false;
	public float individualAgents = 0.5f;
	public float percentOfTwoInGroup = 0.3f;
	public float percentOfThreeInGroup = 0.15f;
	public float percentOfFourInGroup = 0.05f;
	public bool useSimpleAgents = false;

	// Circle and disc spawn
	public float circleRadius = 5f;
	public int numberOfDiscRows = 3;

	// Area spawn
	public int rows = 5;
	public int rowLength = 5;

	// Common items
	internal int node;	// The node for this spawner
	protected Main mainScript;

	internal List<Agent> agentList; // Reference to global agentlist
	internal MapGen.map map; // Map of available spawns / goals
	Vector2 X, Z; // Information about plane sizes
	internal float agentAvoidanceRadius;

	public GameObject subgroupModels = null;
	internal List<int> subgroupModelsParentIndex;
	internal int subgroupTag = 0;

	public GameObject agentEditorContainer = null;
	public CustomNode customGoal = null;
	internal int goal;

	public float spawnRate = 1.0f;
	public bool usePoisson = false;
    public GameObject agentPrefab;

	[Header("Spawn Area Congestion Control")]
	[Tooltip("When > 0, defers spawning while local pedestrian density around this spawner exceeds this limit (ped/m^2). Set automatically by RunManager in closed-loop mode.")]
	[Min(0f)]
	public float maxLocalSpawnDensity = 0f;

	[Tooltip("Half-extent (m) around the spawner used to check local spawn-zone density.")]
	[Min(1f)]
	public float spawnDensityCheckHalfExtent = 4.0f;

	[Tooltip("Effective walkable area (m^2) of the local spawn-zone check region (if <= 0, uses (2 * halfExtent)^2).")]
	[Min(0f)]
	public float spawnDensityCheckArea = 0f;

	[Header("Finite Spawn Limit")]
	[Tooltip("If > 0, continuousSpawn stops automatically once this many total agents have been spawned by this spawner (0 = unlimited).")]
	[Min(0)]
	public int maxTotalSpawns = 0;

	private int totalSpawnedCount = 0;
	public int TotalSpawnedCount => totalSpawnedCount;
	public bool HasCompletedFiniteSpawns => maxTotalSpawns > 0 && totalSpawnedCount >= maxTotalSpawns;

	[Header("Entrance / Zone Identification")]
	[Tooltip("Logical station entrance / zone ID (e.g., 1, 2, 4, 5, 6). If <= 0, auto-parsed from parent zone or spawner name.")]
	public int entranceId = -1;

	[Header("Demographic Distribution Ratios")]
	[Tooltip("Optional custom weighting across agentPrefab children (e.g. for Scenario A-2: 0.25 wheelchair, 0.375 female, 0.375 male)")]
	public bool useCustomDemographics = false;
	public float[] demographicWeights;

	// Set the node index for this spawner's node
	public void SetNode(int node)
	{
		this.node = node;
	}

	/**
	* Set the goal for the agents of this spawner.
	* If there is no custom goal set in the editor, the goal will be the goal node with index 0.
	*/
	private void SetGoal()
	{
		if (map.goals != null && map.goals.Count > 0)
		{
			goal = map.goals[0];
		}
		if (customGoal != null && map.allNodes != null) {
			for(int i = 0; i < map.allNodes.Count; ++i) {
				if (map.allNodes[i].transform.position == customGoal.transform.position) {
					goal = i;
					break;
				}
			}
		}
	}

	public void InitializeSpawner(ref MapGen.map map, ref List<Agent> agentList, Vector2 X, Vector2 Z, float agentAvoidanceRadius) {
		this.map = map;
		this.X = X; this.Z = Z;
		this.agentAvoidanceRadius = agentAvoidanceRadius;
		this.agentList = agentList;
		SetupSubgroupIndices();
		SetGoal();
	}

	public void InitializeSpawner(ref GameObject subgroupModels, ref MapGen.map map, ref List<Agent> agentList, Vector2 X, Vector2 Z, float agentAvoidanceRadius) {
		this.subgroupModels = subgroupModels;
		this.map = map;
		this.X = X; this.Z = Z;
		this.agentAvoidanceRadius = agentAvoidanceRadius;
		this.agentList = agentList;
		SetupSubgroupIndices();
		SetGoal();
	}

	private void SetupSubgroupIndices()
	{
		if (subgroupModels != null) {
			subgroupModelsParentIndex = new List<int>();
			for (int i = 0; i < subgroupModels.transform.childCount; ++i) {
				string childTag = subgroupModels.transform.GetChild(i).tag;
				if (childTag == "female" || childTag == "male") {
					subgroupModelsParentIndex.Add(i);
				}
			}
		}
	}

	void Awake()
	{
		entranceId = ResolveEntranceId();
	}

	private int ResolveEntranceId()
	{
		if (entranceId > 0) return entranceId;

		if (transform.parent != null)
		{
			int fromParent = ExtractLeadingPositiveInt(transform.parent.name);
			if (fromParent > 0) return fromParent;
		}

		int fromName = ExtractLeadingPositiveInt(gameObject.name);
		if (fromName > 0) return fromName;

		return -1;
	}

	private static int ExtractLeadingPositiveInt(string text)
	{
		if (string.IsNullOrEmpty(text)) return -1;
		int start = -1;
		for (int i = 0; i < text.Length; i++)
		{
			if (char.IsDigit(text[i]))
			{
				if (start == -1) start = i;
			}
			else if (start != -1)
			{
				if (int.TryParse(text.Substring(start, i - start), out int val) && val > 0)
					return val;
				start = -1;
			}
		}
		if (start != -1 && int.TryParse(text.Substring(start), out int tailVal) && tailVal > 0)
			return tailVal;
		return -1;
	}

	void Start()
	{
		if (entranceId <= 0)
			entranceId = ResolveEntranceId();
		mainScript = FindObjectOfType<Main>();
		if (agentList == null && mainScript != null)
		{
			if (mainScript.agentList == null)
				mainScript.agentList = new List<Agent>();
			agentList = mainScript.agentList;
		}
		if (agentList == null)
		{
			agentList = new List<Agent>();
		}
		if (agentAvoidanceRadius <= 0f)
		{
			if (mainScript != null) agentAvoidanceRadius = mainScript.agentAvoidanceRadius;
			else if (SimulationGrid.instance != null) agentAvoidanceRadius = SimulationGrid.instance.agentAvoidanceRadius;
			else agentAvoidanceRadius = 1f;
		}

		switch (spawnMethod) {
		case Method.uniformSpawn:
			if (agentList != null)
				agentList.AddRange(spawnRandomAgents(numberOfAgents));
			break;
		case Method.areaSpawn:
			spawnAreaAgents(rows, rowLength, node);
			break;
		case Method.circleSpawn:
			if (agentList != null && mainScript != null)
				agentList.AddRange(circleSpawn(numberOfAgents, circleRadius, mainScript.planeSizeX, mainScript.planeSizeZ));
			break;
		case Method.discSpawn:
			if (agentList != null && mainScript != null)
				agentList.AddRange(discSpawn(mainScript.planeSizeX, mainScript.planeSizeZ, circleRadius, numberOfDiscRows));
			break;
		case Method.continuousSpawn:
			continousSpawn(); 
			break;
		default:
			break;
		}
	}

	// UNIFORM SPAWN
	public List<Agent> spawnRandomAgents(int numberOfAgents) {
		List<Agent> agents = new List<Agent>();
		if (map.allNodes == null || map.allNodes.Count == 0) return agents;

		SetGoal();

		for (int i = 0; i < numberOfAgents; ++i) {
			Vector3 pos = new Vector3(Random.Range(X.x, X.y), 2.5f, Random.Range(Z.x, Z.y));
			int maxTries = 50;
			int tries = 0;
			while (Physics.Raycast(pos, Vector3.down, 3.0f) && tries < maxTries) {
				pos.x = Random.Range(X.x, X.y);
				pos.z = Random.Range(Z.x, Z.y);
				tries++;
			}
			pos.y = 0.0f;

			Agent a = null;
			if (agentPrefab != null)
			{
				if (agentPrefab.transform.childCount > 0)
					a = Instantiate(agentPrefab.transform.GetChild(GetSelectedAgentChildIndex()).GetComponent<Agent>());
				else
					a = Instantiate(agentPrefab.GetComponent<Agent>());
			}
			if (a == null) continue;

			a.transform.position = pos;
			float closest = -1;
			int start = -1;
			bool init = false;
			for (int j = 0; j < map.allNodes.Count; ++j) {
				if (!Physics.Raycast(pos, (map.allNodes[j].transform.position - pos).normalized, (map.allNodes[j].transform.position - pos).magnitude)) {
					if (map.allNodes[j].transform.position != transform.position && (!init || (map.allNodes[j].transform.position - pos).magnitude < closest)) {
						closest = (map.allNodes[j].transform.position - pos).magnitude;
						start = j;
						init = true;
					} 
				}
			}
			if (start < 0 || goal < 0) {
				Debug.LogWarning("Insufficient goal or start nodes for agent at " + a.transform.position);
				Destroy(a.gameObject);
				continue;
			}

			a.entranceId = entranceId;
			a.InitializeAgent(pos, start, goal, map);
			if (agentEditorContainer != null)
				a.transform.parent = agentEditorContainer.transform;

			agents.Add(a);
		}
		return agents;
	}

	// AREA SPAWN
	public void AreaSpawn()
	{
		spawnAreaAgents(rows, rowLength, node);
	}

	void spawnAreaAgents(int rows, int rowLength, int startNode) {
		Vector3 startPos = transform.position - (transform.right * rowLength / 2);
		
		for (int i = 0; i < rows; ++i) {
			for (int j = 0; j < rowLength; ++j) {
				Vector3 posVector = startPos + (transform.right * j) + (transform.right * i);
				posVector.x += 1.5f * j; posVector.z += 1.5f * i; posVector.y = 0.0f;
				spawnOneAgent(posVector);
			}
		}
	}

	// CIRCLE SPAWN
	internal List<Agent> circleSpawn(int numberOfAgents, float r, float planeScaleX, float planeScaleZ){
		Vector3 agentPos = new Vector3(0f, 0f, 0f);
		float planeScale = Mathf.Min(planeScaleX, planeScaleZ);
		if (planeScale <= 0f) planeScale = 20f;
		if (r > planeScale * 5 - agentAvoidanceRadius) 
		{
			r = planeScale * 5 - agentAvoidanceRadius;
		}

		agentPos.Set(r, 0.0f, 0f);
		float phi = 360f / (float)numberOfAgents;
		List<Agent> li = new List<Agent>();
		for (int n = 0; n < numberOfAgents; n++) {
			Agent a = null;
			if (agentPrefab != null)
			{
				if (agentPrefab.transform.childCount > 0)
					a = Instantiate(agentPrefab.transform.GetChild(GetSelectedAgentChildIndex()).GetComponent<Agent>());
				else
					a = Instantiate(agentPrefab.GetComponent<Agent>());
			}
			if (a == null) continue;

			a.entranceId = entranceId;
			a.transform.position = agentPos;
			a.transform.RotateAround(new Vector3(0f, 0f, 0f), new Vector3(0f, 1f, 0f), n * phi);
			a.noMap = true;
			a.noMapGoal = new Vector3(-a.transform.position.x, 0.0f, -a.transform.position.z);
			Vector3 dirToGoal = (a.noMapGoal - a.transform.position).normalized;
			a.transform.forward = dirToGoal;
			if (mainScript != null)
				a.walkingSpeed = Random.Range(mainScript.agentMinSpeed, mainScript.agentMaxSpeed);
			else
				a.walkingSpeed = 1.3f;
			a.preferredVelocity = dirToGoal * a.walkingSpeed;

			if (agentEditorContainer != null)
				a.transform.parent = agentEditorContainer.transform;

			li.Add(a);
		}
		return li;
	}

	// DISC SPAWN
	internal List<Agent> discSpawn(float planeScaleX, float planeScaleZ, float startRadius, int numberOfRows) {
		float r;
		int numberOfAgentsInRing;
		float d = 0.4f + agentAvoidanceRadius * 2f;
		List<Agent> li = new List<Agent>();
		for (int n = 0; n < numberOfRows; n++) {
			r = startRadius + n * agentAvoidanceRadius * 2f;
			numberOfAgentsInRing = (int)((2 * Mathf.PI * r) / d);
			if (numberOfAgentsInRing > 0)
			{
				li.AddRange(circleSpawn(numberOfAgentsInRing, r, planeScaleX, planeScaleZ));
			}
		}
		return li;
	}

	// CONTINUOUS SPAWN
	public void continousSpawn() {
		if (maxTotalSpawns > 0 && totalSpawnedCount >= maxTotalSpawns)
		{
			return;
		}

		StartCoroutine(spawnContinously(spawnRate));
	}

	internal IEnumerator spawnContinously(float continousSpawnRate) {
		if (maxTotalSpawns > 0 && totalSpawnedCount >= maxTotalSpawns)
		{
			yield break;
		}

		Transform spawnerNode = transform.childCount > 0 ? transform.GetChild(0) : transform;

		while (!enabled || spawnRate <= 0f) {
			yield return null;
		}

		float currentRate = spawnRate > 0f ? spawnRate : continousSpawnRate;
		float timeBetweenSpawn = usePoisson ? CalculateTimeBetweenSpawns() : (currentRate > 0f ? 1f / currentRate : 1f);
		
		float waitTimer = timeBetweenSpawn;
		float trackedRate = currentRate;
		while (waitTimer > 0f) {
			if (!enabled || spawnRate <= 0f) {
				yield return null;
				continue;
			}
			if (!Mathf.Approximately(spawnRate, trackedRate) && trackedRate > 0f) {
				waitTimer *= trackedRate / spawnRate;
				trackedRate = spawnRate;
			}
			waitTimer -= SimulationGrid.instance != null ? SimulationGrid.instance.dt : Time.deltaTime;
			yield return null;
		}
		while (enabled && spawnRate > 0f && IsSpawnAreaCongested(spawnerNode)) {
			yield return null;
		}
		
		if (agentList != null && mainScript != null && agentList.Count < mainScript.maxNumberOfAgents && enabled && spawnRate > 0f) 
		{
			Vector3 startPos = PickSeparatedSpawnPosition(spawnerNode);

			float randomRange = Random.Range(0.0f, 1.0f);
			if (!useGroupedAgents || randomRange < individualAgents) {
				spawnOneAgent(startPos);
			} else {
				int groupSize;
				if (randomRange - individualAgents < percentOfTwoInGroup) {
					groupSize = 2;
				} else if (randomRange - individualAgents - percentOfTwoInGroup < percentOfThreeInGroup) {
					groupSize = 3;
				} else {
					groupSize = 4;
				}
				List<SubgroupAgent> liA = InitGroupAgent(groupSize, startPos, node, goal);
				for (int i = 0; i < liA.Count; ++i) {
					agentList.Add((Agent)liA[i]);
				}
			}
		}
		
		if (maxTotalSpawns > 0 && totalSpawnedCount >= maxTotalSpawns)
		{
			yield break;
		}

		StartCoroutine(spawnContinously(spawnRate));
	}

	// BURST SPAWN
	public IEnumerator BurstSpawn(int nAgents, float burstRate)
	{
		for (int i = 0; i < nAgents; ++i) {
			Vector3 startPos = new Vector3(transform.position.x + Random.Range(-1.5f, 1.5f), transform.position.y, transform.position.z + Random.Range(-1.5f, 1.5f));
			spawnOneAgent(startPos);
			yield return new WaitForSeconds(burstRate);
		}
	}

	public void spawnOneAgent(Vector3 startPosition)
	{
		Agent agent = null;
		if (agentPrefab != null) 
		{
			if (agentPrefab.transform.childCount > 0)
			{
				int selectedChild = GetSelectedAgentChildIndex();
				agent = Instantiate(agentPrefab.transform.GetChild(selectedChild).GetComponent<Agent>());
			}
			else
			{
				agent = Instantiate(agentPrefab.GetComponent<Agent>());
			}
		}

		if (agent == null)
		{
			Debug.LogWarning("Could not instantiate agent at " + startPosition + " - missing agentPrefab");
			return;
		}

		agent.entranceId = entranceId;
		agent.InitializeAgent(startPosition, node, goal, map);

		if (agentEditorContainer != null)
			agent.transform.parent = agentEditorContainer.transform;

		if (agentList != null)
			agentList.Add(agent);

		totalSpawnedCount++;
	}

	private int GetSelectedAgentChildIndex()
	{
		int count = agentPrefab.transform.childCount;
		if (count <= 1) return 0;
		if (useCustomDemographics && demographicWeights != null && demographicWeights.Length == count)
		{
			float totalWeight = 0f;
			foreach (float w in demographicWeights) totalWeight += Mathf.Max(0f, w);
			if (totalWeight > 0f)
			{
				float r = Random.value * totalWeight;
				float cumulative = 0f;
				for (int i = 0; i < count; i++)
				{
					cumulative += Mathf.Max(0f, demographicWeights[i]);
					if (r <= cumulative) return i;
				}
			}
		}
		return Random.Range(0, count);
	}

	// GROUPS
	private SubgroupAgent getGroupModel(bool fixedParent, bool leader) {
		SubgroupAgent model = null;
		if (subgroupModels != null && subgroupModels.transform.childCount > 0) {
			if (subgroupModelsParentIndex != null && subgroupModelsParentIndex.Count > 0 && fixedParent && leader) {
				model = subgroupModels.transform.GetChild(subgroupModelsParentIndex[Random.Range(0, subgroupModelsParentIndex.Count)]).GetComponent<SubgroupAgent>();
			} else {
				model = subgroupModels.transform.GetChild(Random.Range(0, subgroupModels.transform.childCount)).GetComponent<SubgroupAgent>();
			}
		}
		else if (agentPrefab != null) {
			model = agentPrefab.GetComponent<SubgroupAgent>();
		}
		return model;
	}

	private List<SubgroupAgent> InitGroupAgent(int groupSize, Vector3 pos, int start, int goal) {
		bool fixedParent = true;
		List<SubgroupAgent> gr = new List<SubgroupAgent>();

		SubgroupAgent groupModel = getGroupModel(fixedParent, true);
		if (groupModel == null)
		{
			Debug.LogWarning("SubgroupAgent model not found. Spawning single agent instead.");
			spawnOneAgent(pos);
			return gr;
		}

		SubgroupAgent leader = Instantiate(groupModel);
		leader.isLeader = true; 
		leader.transform.position = pos;
		List<Vector3> followerPositions = new List<Vector3>(3); 
		followerPositions.Add(pos);
		float usedValue = agentAvoidanceRadius > 0f ? agentAvoidanceRadius * 2f : 0.6f;
		followerPositions.Add(leader.transform.TransformPoint(0.0f, 0.0f, usedValue));
		followerPositions.Add(leader.transform.TransformPoint(0.0f, 0.0f, -usedValue));	
		followerPositions.Add(leader.transform.TransformPoint(0.0f, 0.0f, 2 * usedValue));
		followerPositions.Add(leader.transform.TransformPoint(0.0f, 0.0f, -2 * usedValue));
		gr.Add(leader);

		for (int i = 0; i < groupSize - 1; ++i) {
			SubgroupAgent followerModel = getGroupModel(fixedParent, false);
			if (followerModel != null)
			{
				SubgroupAgent follower = Instantiate(followerModel);
				gr.Add(follower);
			}
		}

		SubgroupAgent.companions comp = new SubgroupAgent.companions(gr, 0, transform.gameObject.name + subgroupTag.ToString());
		subgroupTag++;
		for (int i = 0; i < gr.Count; ++i) {
			gr[i].groupMemberNumber = i;
			gr[i].number = i;
			gr[i].c = comp;
			Agent sa = gr[i];
			sa.entranceId = entranceId;
			sa.InitializeAgent(followerPositions[i], start, goal, map);
			if (agentEditorContainer != null)
				sa.transform.parent = agentEditorContainer.transform;
		}
		totalSpawnedCount += gr.Count;
		return gr;
	}

	Vector3 PickSeparatedSpawnPosition(Transform spawnerNode)
	{
		const int candidateCount = 6;
		float desiredSep = agentAvoidanceRadius > 0f ? agentAvoidanceRadius * 2f : 1.0f;
		float desiredSepSq = desiredSep * desiredSep;

		Vector3 bestPos = spawnerNode.TransformPoint(new Vector3(Random.Range(-1.0f, 1.0f), 0f, Random.Range(-1.0f, 1.0f)));
		if (agentList == null || agentList.Count == 0)
		{
			return bestPos;
		}

		float bestMinDistSq = -1f;
		int checkStart = Mathf.Max(0, agentList.Count - 120);

		for (int c = 0; c < candidateCount; c++)
		{
			Vector3 candidate = c == 0
				? bestPos
				: spawnerNode.TransformPoint(new Vector3(Random.Range(-1.0f, 1.0f), 0f, Random.Range(-1.0f, 1.0f)));

			float minDistSq = float.MaxValue;
			for (int i = agentList.Count - 1; i >= checkStart; i--)
			{
				Agent a = agentList[i];
				if (a == null) continue;
				Vector3 ap = a.tr != null ? a.tr.position : a.transform.position;
				float dx = ap.x - candidate.x;
				if (dx > desiredSep || dx < -desiredSep) continue;
				float dz = ap.z - candidate.z;
				float dSq = dx * dx + dz * dz;
				if (dSq < minDistSq)
				{
					minDistSq = dSq;
				}
			}

			if (minDistSq >= desiredSepSq)
			{
				return candidate;
			}
			if (minDistSq > bestMinDistSq)
			{
				bestMinDistSq = minDistSq;
				bestPos = candidate;
			}
		}

		return bestPos;
	}

	bool IsSpawnAreaCongested(Transform spawnerNode)
	{
		if (maxLocalSpawnDensity <= 0f || agentList == null || agentList.Count == 0)
		{
			return false;
		}

		Vector3 center = spawnerNode != null ? spawnerNode.position : transform.position;
		float halfExtent = Mathf.Max(1f, spawnDensityCheckHalfExtent);
		float area = spawnDensityCheckArea > 0.01f ? spawnDensityCheckArea : (4f * halfExtent * halfExtent);

		int localCount = 0;
		for (int i = 0; i < agentList.Count; i++)
		{
			Agent a = agentList[i];
			if (a == null) continue;
			Vector3 ap = a.tr != null ? a.tr.position : a.transform.position;
			if (Mathf.Abs(ap.x - center.x) <= halfExtent && Mathf.Abs(ap.z - center.z) <= halfExtent)
			{
				localCount++;
			}
		}

		return (localCount / area) >= maxLocalSpawnDensity;
	}

	float CalculateTimeBetweenSpawns()
    {
        float u = Random.value;
        // -ln(1-u)/λ
        return -Mathf.Log(1 - u) / (spawnRate > 0f ? spawnRate : 1f);
    }
}
