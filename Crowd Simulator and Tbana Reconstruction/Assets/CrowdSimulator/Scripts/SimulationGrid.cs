using UnityEngine;
using System.Collections.Generic;
using Unity.Jobs;
using Unity.Collections;
using Unity.Mathematics;

public class SimulationGrid : MonoBehaviour {

	public Cell cellPrefab;
	public VelocityNode velocityNodePrefab;

	internal static SimulationGrid instance; //Alive instance of this grid (should only be one)

	internal static float lastKnownSimTime = 0f;
	internal static bool hasSimClock = false;
	internal float elapsedSimulationTime = 0f;

	public static float CurrentSimDt =>
		(instance != null && instance.dt > 0f) ? instance.dt : Time.deltaTime;

	public static float CurrentSimTime =>
		instance != null ? instance.elapsedSimulationTime : (hasSimClock ? lastKnownSimTime : Time.time);

	internal void ResetSimTime()
	{
		elapsedSimulationTime = 0f;
		lastKnownSimTime = 0f;
		hasSimClock = true;
	}

	internal void AdvanceSimTime(float dtStep)
	{
		if (dtStep > 0f)
		{
			elapsedSimulationTime += dtStep;
		}
		lastKnownSimTime = elapsedSimulationTime;
		hasSimClock = true;
	}

	internal static float maxDensity; 
	internal float currentAlpha = 1f;
	public bool useDiameterForMaxDensity = false;

	public static float GetMaxPackingDensity(float avoidanceRadius, bool useDiameter = false)
	{
		float d = useDiameter ? (avoidanceRadius * 2f) : avoidanceRadius;
		if (d <= 0.001f) d = 1f;
		return 2f / (Mathf.Sqrt(3f) * d * d);
	}

	public float MaxPackingDensityAtUnitAlpha => GetMaxPackingDensity(agentAvoidanceRadius, useDiameterForMaxDensity);

	public float alpha {
		get { return currentAlpha; }
		set {
			currentAlpha = value;
			maxDensity = value * GetMaxPackingDensity(agentAvoidanceRadius, useDiameterForMaxDensity);
		}
	} 
	internal float cellSize;
	internal float agentMaxSpeed;
	internal float agentAvoidanceRadius;
	internal float dt;
	internal float ringDiameter;
	internal float[] groupDistances;
	internal bool usePresetGroupDistances;
	
    // Decoupled dimensions
	internal int nCellsX;
    internal int nCellsZ;

	internal Main.LCPSolutioner solver;
	internal int solverMaxIterations;
	internal double solverEpsilon;

	public Cell[,] cellMatrix;
	public VelocityNode[,] xEdgeVelocityNodeMatrix; //On vertical faces
	public VelocityNode[,] zEdgeVelocityNodeMatrix; //On horizontal faces
	internal float[,] density; //Per cell center 
	public float[,] xEdgeDensity;
	public float[,] zEdgeDensity;
	public float[,] xEdgeVelocity;
	public float[,] zEdgeVelocity;
	public float[,] xMeanVelocity;
	public float[,] zMeanVelocity;

	public double[] xArray, lArray; //LCP arrays
	internal List<int>[,] neighMatrix; //Neighbourhood grid for pair-wise collision
	internal int neighbourBins; //Length of neighMatrix
	internal float lenOfBin; //Length of each "bin" in neighMatrix


	internal MapGen mapGen; //Reference to mapgen in main

	//Flags
	internal bool showSplattedDensity;
	internal bool showSplattedVelocity;
	internal bool walkBack;
	internal bool skipNodeIfSeeNext;
	internal bool smoothTurns;
	internal bool colHandler;
	internal bool[,] check;

	//Preset group distance values
	internal float pair = 0.54f;
	internal float trio = 0.585f;
	internal float quad = 0.656f;

	public Vector3[,] cellCenters;


	public void initGrid(Vector2 xMinMax, Vector2 zMinMax, float alpha, float agentAvoidanceRadius) {
		ResetSimTime();
		
        nCellsX = Mathf.CeilToInt((xMinMax.y - xMinMax.x) / cellSize);
        nCellsZ = Mathf.CeilToInt((zMinMax.y - zMinMax.x) / cellSize);
        int totalCells = nCellsX * nCellsZ;
		this.agentAvoidanceRadius = agentAvoidanceRadius;
		this.alpha = alpha;
	
		float cellScale = showSplattedDensity ? cellSize : 0f;

		cellMatrix = new Cell[nCellsZ, nCellsX]; 
		xEdgeVelocityNodeMatrix = new VelocityNode[nCellsZ, nCellsX + 1];
		zEdgeVelocityNodeMatrix = new VelocityNode[nCellsZ + 1, nCellsX];
		
        density = new float[nCellsZ, nCellsX]; 
		xEdgeDensity = new float[nCellsZ, nCellsX + 1];
		zEdgeDensity = new float[nCellsZ + 1, nCellsX];
		xEdgeVelocity = new float[nCellsZ, nCellsX + 1];
		zEdgeVelocity = new float[nCellsZ + 1, nCellsX];
		xMeanVelocity = new float[nCellsZ, nCellsX];
		zMeanVelocity = new float[nCellsZ, nCellsX];

		xArray = new double[totalCells];
		lArray = new double[totalCells];

		Vector3 startPos = new Vector3(xMinMax.x + 0.5f*cellSize, 0.01f, zMinMax.x + 0.5f*cellSize);
		for (int i = 0; i < nCellsZ; ++i) {
			for (int j = 0; j < nCellsX; ++j) {
				Cell cell = Instantiate (cellPrefab) as Cell;
				cell.transform.position = new Vector3 (startPos.x + j * cellSize, startPos.y, startPos.z + i * cellSize);
				cell.transform.parent = transform;
				cell.transform.localScale = new Vector3(cellScale, 0.01f, cellScale);
				cell.setProperties (i, j, cellSize);
				cell.setVelocityNodes();
				cell.calculateAvailableArea ();
				cellMatrix [i, j] = cell;
			}
		}

		//Create neighmatrix
		neighMatrix = new List<int>[neighbourBins, neighbourBins];
		for (int i = 0; i < neighbourBins; ++i)
		{
			for (int j = 0; j < neighbourBins; ++j)
			{
				neighMatrix[i, j] = new List<int>();
				lenOfBin = Mathf.Max((xMinMax.y - xMinMax.x), (zMinMax.y - zMinMax.x)) / neighbourBins;
			}
				
		}


		cellCenters = new Vector3[nCellsZ, nCellsX];
		for (int z = 0; z < nCellsZ; z++)
		{
			for (int x = 0; x < nCellsX; x++)
			{
				cellCenters[z, x] = cellMatrix[z, x].transform.position;
			}
        		
		}	


		GridParallelBridge.Instance.InitializeGridData(nCellsX, nCellsZ);
		GridParallelBridge.Instance.CopyAvailableAreaToNative(this);
		GridParallelBridge.Instance.SetupSpatialGrid(7000, neighbourBins);
	}
		
	/**
	 * Make each cell accumelate the density from agents and convert them to a continous form
	 **/ 
	internal void updateCellDensity () {
		for (int i = 0; i < nCellsZ; ++i) {
			for (int j = 0; j < nCellsX; ++j) {
				cellMatrix [i, j].splatDensity ();
				if (showSplattedDensity) {
					cellMatrix [i, j].renderer.enabled = true;
					cellMatrix[i, j].setColor ();
				} else if(cellMatrix[i, j].renderer.enabled) {
					cellMatrix [i, j].renderer.enabled = false;
				}
			}
		}
	}

	/**
	 * Make each velocity contribute their density / velocity values to the continous form
	 **/ 
	internal void updateVelocityNodes() {
		for (int i = 0; i < nCellsZ; ++i) {
			for (int j = 0; j < nCellsX; ++j) {
				xEdgeVelocityNodeMatrix [i, j].updateValues ();
				zEdgeVelocityNodeMatrix [i, j].updateValues ();

				if(i == nCellsZ - 1)
					zEdgeVelocityNodeMatrix [i+1, j].updateValues ();
				if(j == nCellsX - 1)
					xEdgeVelocityNodeMatrix [i, j+1].updateValues ();
			}
		}
		if (showSplattedVelocity) {
			for (int i = 0; i < nCellsZ; ++i) {
				for (int j = 0; j < nCellsX; ++j) {
					cellMatrix[i, j].drawVelocityField ();
				}
			}
		}
	}


	/**
	 * Set the mean velocity for each cell
	 **/ 
	internal void setMeanVelocities() {
		for (int i = 0; i < nCellsZ; ++i) {
			for (int j = 0; j < nCellsX; ++j) {
				cellMatrix [i, j].setMeanVelocity ();
			}
		}
	}

	/**
	 * Solve the linear constraint problem, with an option "clamped" if b-values should be clamped to non-negatives
	 **/ 
	public void solveLCP(bool clamped) {
		var bridge = GridParallelBridge.Instance;
		int totalCells = nCellsX * nCellsZ;

		// Copy density, velocities, and initial values from managed structures to unmanaged NativeArrays
		bridge.CopyManagedGridsToNative(this);

		// 1. Matrix and B vector construction Job
		LcpMatrixAssemblyJob assemblyJob = new LcpMatrixAssemblyJob
		{
			nCellsX = nCellsX,
			nCellsZ = nCellsZ,
			dt = dt,
			cellSize = cellSize,
			maxDensity = maxDensity,
			clamped = clamped,
			density = bridge.nativeDensity,
			availableArea = bridge.nativeAvailableArea,
			xEdgeDensity = bridge.nativeXEdgeDensity,
			zEdgeDensity = bridge.nativeZEdgeDensity,
			xEdgeVelocity = bridge.nativeXEdgeVelocity,
			zEdgeVelocity = bridge.nativeZEdgeVelocity,
			outCoeffs = bridge.nativeCoeffs,
			outB = bridge.nativeBArray
		};

		JobHandle assemblyHandle = assemblyJob.Schedule(totalCells, 64);
		assemblyHandle.Complete();

		// 2. Solve LCP Job
		if (solver == Main.LCPSolutioner.mprgp || solver == Main.LCPSolutioner.mprgpmic0)
		{
			MPRGPSolverJob solverJob = new MPRGPSolverJob
			{
				nCellsX = nCellsX,
				nCellsZ = nCellsZ,
				maxIterations = solverMaxIterations,
				solverEpsilon = solverEpsilon,
				coeffs = bridge.nativeCoeffs,
				b = bridge.nativeBArray,
				l = bridge.nativeLArray,
				x = bridge.nativeXArray
			};

			JobHandle solverHandle = solverJob.Schedule();
			solverHandle.Complete();
		}
		else if (solver == Main.LCPSolutioner.psor)
		{
			PSORSolverJob solverJob = new PSORSolverJob
			{
				nCellsX = nCellsX,
				nCellsZ = nCellsZ,
				maxIterations = solverMaxIterations,
				solverEpsilon = solverEpsilon,
				coeffs = bridge.nativeCoeffs,
				b = bridge.nativeBArray,
				l = bridge.nativeLArray,
				x = bridge.nativeXArray
			};

			JobHandle solverHandle = solverJob.Schedule();
			solverHandle.Complete();
		}
		else
		{
			Debug.LogError("Error: Invalid solver selected");
		}

		// Copy solution from native back to managed structures
		bridge.CopyNativeSolutionToManaged(this);
	}


	/**
	 * Perform solution of LCP.
	 **/ 
	internal void PsolveRenormPsolve() {
		var bridge = GridParallelBridge.Instance;
		int totalXEdges = nCellsZ * (nCellsX + 1);
		int totalZEdges = (nCellsZ + 1) * nCellsX;

		// 1. Solve LCP (clamped = true)
		solveLCP(true);

		// 2. Solve X & Z edge velocity gradients from pressure field (Job)
		SolveXEdgesJob solveXJob1 = new SolveXEdgesJob
		{
			nCellsX = nCellsX,
			nCellsZ = nCellsZ,
			cellSize = cellSize,
			xArray = bridge.nativeXArray,
			xEdgeVelocity = bridge.nativeXEdgeVelocity
		};
		SolveZEdgesJob solveZJob1 = new SolveZEdgesJob
		{
			nCellsX = nCellsX,
			nCellsZ = nCellsZ,
			cellSize = cellSize,
			xArray = bridge.nativeXArray,
			zEdgeVelocity = bridge.nativeZEdgeVelocity
		};

		JobHandle handleX1 = solveXJob1.Schedule(totalXEdges, 64);
		JobHandle handleZ1 = solveZJob1.Schedule(totalZEdges, 64);
		JobHandle.CompleteAll(ref handleX1, ref handleZ1);

		// 3. Renormalize velocities (Job)
		bridge.CopyManagedEdgeVelocityVectorsToNative(this);

		RenormalizeXEdgesJob renormXJob = new RenormalizeXEdgesJob
		{
			agentMaxSpeed = agentMaxSpeed,
			xEdgeVelocityVectors = bridge.nativeXEdgeVelocityVectors,
			xEdgeVelocity = bridge.nativeXEdgeVelocity
		};
		RenormalizeZEdgesJob renormZJob = new RenormalizeZEdgesJob
		{
			agentMaxSpeed = agentMaxSpeed,
			zEdgeVelocityVectors = bridge.nativeZEdgeVelocityVectors,
			zEdgeVelocity = bridge.nativeZEdgeVelocity
		};

		JobHandle handleRenormX = renormXJob.Schedule(totalXEdges, 64);
		JobHandle handleRenormZ = renormZJob.Schedule(totalZEdges, 64);
		JobHandle.CompleteAll(ref handleRenormX, ref handleRenormZ);

		bridge.CopyNativeEdgeVelocityVectorsToManaged(this);

		// 4. Solve LCP (clamped = false)
		solveLCP(false);

		// 5. Solve X & Z edge velocity gradients again (Job)
		SolveXEdgesJob solveXJob2 = new SolveXEdgesJob
		{
			nCellsX = nCellsX,
			nCellsZ = nCellsZ,
			cellSize = cellSize,
			xArray = bridge.nativeXArray,
			xEdgeVelocity = bridge.nativeXEdgeVelocity
		};
		SolveZEdgesJob solveZJob2 = new SolveZEdgesJob
		{
			nCellsX = nCellsX,
			nCellsZ = nCellsZ,
			cellSize = cellSize,
			xArray = bridge.nativeXArray,
			zEdgeVelocity = bridge.nativeZEdgeVelocity
		};

		JobHandle handleX2 = solveXJob2.Schedule(totalXEdges, 64);
		JobHandle handleZ2 = solveZJob2.Schedule(totalZEdges, 64);
		JobHandle.CompleteAll(ref handleX2, ref handleZ2);

		bridge.CopyNativeVelocitiesToManaged(this);
	}


	/**
	 * For each agent, calculate its position in a neighborhood bin.
	 **/ 
	internal void calculateNeighborList(List<Agent> agents) {
		for (int i = 0; i < neighMatrix.GetLength(0); ++i) {
			for (int j = 0; j < neighMatrix.GetLength(1); ++j) {
				neighMatrix [i, j].Clear ();
			}
		}

		for (int i = 0; i < agents.Count; ++i) {
			int row = (int)((agents[i].tr.position.z - Main.zMinMax.x)/lenOfBin); 
			int column = (int)((agents[i].tr.position.x - Main.xMinMax.x)/lenOfBin); 
			row = Mathf.Clamp(row, 0, neighbourBins - 1);
			column = Mathf.Clamp(column, 0, neighbourBins - 1);
			neighMatrix [row,column].Add (i);
		}
	}
}
