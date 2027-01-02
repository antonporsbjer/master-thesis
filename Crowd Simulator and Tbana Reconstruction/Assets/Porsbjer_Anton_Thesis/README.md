# Master's Thesis: Visual Perception & Signage Accessibility Module

This directory contains the experimental framework, visual perception engine, and scenario testbeds developed for the Master's Thesis:
**"Evaluating Signage Visual Accessibility in Crowded Transit Environments through Microscopic Pedestrian Simulation."**

All thesis-specific research logic is encapsulated here and extends the core simulator in `Assets/CrowdSimulator`.

---

## 1. Perception Model Architecture

### Visual Catchment Area (VCA) & Sightline Occlusion (`Sign.cs`, `Vision.cs`)
- **Geometric Catchment**: Signs project a 3D Visual Catchment Area (VCA) defined by maximum viewing distance ($D_{\text{max}}$), horizontal aperture angle ($\theta_{\text{vca}}$), and height boundaries.
- **Raycast Line-of-Sight Sampling**: Agents cast multiple sightline raycasts from their empirical eye height ($H_{\text{eye}}$) to discretized points across the sign face.
- **Dynamic Human Occlusion**: Surrounding pedestrians act as dynamic physical colliders. A sightline is obstructed if another pedestrian's body or head intersects the ray.
- **Comprehension Threshold**: Detection requires continuous, unobstructed line-of-sight exceeding a designated comprehension duration ($T_{\text{comp}}$), typically $1.0\text{--}2.4\,\text{s}$.

### Target Audience Filtering (`Sign.cs`)
- Signs can specify `targetStartNodes` corresponding to particular concourse entry gates or platform corridors.
- `IsTargetAudience(startNode)` flags whether each passing pedestrian is part of the designated audience cohort, enabling precise evaluation of wayfinding utility.

### Experiment Data Collection (`DataCollector.cs`)
- Automatically logs agent perception outcomes upon reaching destination nodes.
- **Logged Columns**:
  - `AgentID`, `AgentType`, `Height`, `EyeHeight`
  - `StartNode`, `GoalNode`, `Route`
  - `TimeInVCA` (dwell time), `SawSign` (comprehension success)
  - `CrowdDensityAlpha` ($\alpha$ continuum congestion parameter)
  - `SignName`, `IsTargetAudience`
  - `ScenarioID`, `SignHeight`, `SignPositionX`, `SignPositionZ`, `SignComprehensionTime`
- Automatically writes timestamped CSV files to `Data_analysis/data/<ScenarioID>/`.

---

## 2. Demographic Cohorts

| Cohort | Eye Height ($H_{\text{eye}}$) | Stature ($H$) | Description |
| :--- | :--- | :--- | :--- |
| **Adult Male** | $1.58\,\text{m}$ | $1.71\,\text{m}$ | Upper percentile standing eye height (MEXT / Motamedi et al.) |
| **Adult Female** | $1.45\,\text{m}$ | $1.58\,\text{m}$ | Lower percentile standing eye height (MEXT / Motamedi et al.) |
| **Wheelchair** | $1.17\,\text{m}$ | $1.30\,\text{m}$ | Seated perspective; maximum occlusion vulnerability |

---

## 3. Pre-Baked Standalone Scenario Scenes

Located in `Assets/Porsbjer_Anton_Thesis/Scenes/Scenarios/`:

### `Scenario-A1.unity` & `Scenario-A2.unity` (Framework Validation)
- **Environment**: Generic T-junction subway corridor ($\sim 440\,\text{m}^2$) replicating Motamedi et al. (2017) Case Study 1 under Shabo's UIC high-density crowd simulator (`PSOR`, `epsilon = 0.1`, `walkBack = false`, `alpha = 1.0`, `agentAvoidanceRadius = 0.5`).
- **Pedestrian Flow**: Two continuous Poisson side-corridor spawners (`Spawner_Left` and `Spawner_Right`, `1.5 agents/s` each, `maxTotalSpawns = 800` each $\Rightarrow$ exact **1,600 agents** entering the main corridor from the side corridors at mean speed $1.4\,\text{m/s}$, auto-saving and stopping once all agents exit).
- **Demographics**:
  - `Scenario-A1`: 50% Adult Male, 50% Adult Female (`MaleFemale-eye.prefab`).
  - `Scenario-A2`: 75% standing adults (37.5% Male, 37.5% Female), 25% seated wheelchair users (`AllModels-eye.prefab`).
- **Signage**: 5 spatial alternatives (`Sign_0`, `Sign_A`–`Sign_D`), single-sided facing approaching corridor flow, $H_{\text{sign}} = 3.0\,\text{m}$, $D_{\max} = 15.0\,\text{m}$ (Motamedi volumetric cone), $\theta = 90^\circ$, $t_{\text{comp}} = 1.0\,\text{s}$.
- **Objective**: Validates that the Unity + UIC + raycast pipeline reproduces the directional demographic visibility disparities reported by Motamedi et al. (2017).

### `Scenario-B.unity` (Controlled Baseline Experiment — Primary Study)
- **Environment**: Controlled straight corridor ($4\,\text{m} \times 20\,\text{m}$ measurement box via `CorridorDensityTracker`).
- **Experiment Matrix (`RunManager`, 64 runs, $600\,\text{s}$ each)**:
  - **Mode**: `ClosedLoopTargetDensity`
  - **Mounting Heights**: $\{2.0, 2.5, 3.0, 3.5\}\,\text{m}$
  - **Downward Pitch Tilts**: $\{0^\circ, 15^\circ, 30^\circ, 45^\circ\}$
  - **Target Densities**: $\{1.0, 1.5, 2.0, 2.4\}\,\text{ped/m}^2$ ($\alpha \in \{0.22, 0.32, 0.43, 0.52\}$)
- **Signage**: `Sign_Hotel` with ISO 3864-1 cosine viewing distance ($z_0 = 60$, $h = 0.5\,\text{m} \Rightarrow D_{\max} = 30.0\,\text{m}$), $\theta = 90^\circ$, $t_{\text{comp}} = 1.0\,\text{s}$.
- **Objective**: Primary controlled factorial baseline answering **RQ1, RQ2, and RQ3** without multi-corridor routing confounds.

### `Scenario-C.unity` (Complex Station Case Study — Senri-Chuo Station)
- **Environment**: Reconstructed Central Hall of Senri-Chuo Station ($\sim 230\,\text{m}^2$, Motamedi et al. Case Study 2).
- **Pedestrian Flow**: Fixed to Motamedi et al. (2017) Table 4 × Table 5 measured traffic rates across 25 active OD spawners ($112.8\,\text{ped/min} = 1.88\,\text{ped/s} \approx 1{,}128$ agents per $600\,\text{s}$ run; mean speed $1.4\,\text{m/s}$).
- **Signage** (ISO 3864-1 cosine viewing distance $d(\alpha) = D_{\max}\cos\alpha$ preserving Motamedi Table 3 assumptions):
  - `Sign_Main`: $h_1 = 40\,\text{mm}$ ($z_0 = 250 \Rightarrow D_{\max} = 10.0\,\text{m}$), $\theta = 90^\circ$, $t_{\text{comp}} = 2.4\,\text{s}$, double-sided, targeting Entrances `2, 4, 6` (tracked via `Agent.entranceId`).
  - `Sign_Hotel`: $h_1 = 60\,\text{mm}$ ($z_0 = 250 \Rightarrow D_{\max} = 15.0\,\text{m}$), $\theta = 90^\circ$, $t_{\text{comp}} = 1.0\,\text{s}$, double-sided, universal concourse audience.
- **Experiment Matrix (`RunManager`, 16 runs, $600\,\text{s}$ each)**:
  - **Mode**: `LegacySpawnRate` (`crowdDensity = 1.0`, `spawnRateMultiplier = 1.0`)
  - **Mounting Heights**: $\{2.0, 2.5, 3.0, 3.5\}\,\text{m}$
  - **Downward Pitch Tilts**: $\{0^\circ, 15^\circ, 30^\circ, 45^\circ\}$
- **Objective**: Tests how the geometric placement findings from Scenario B generalize to a realistic multi-directional transit concourse under measured passenger flow.

---

## 4. Running Experiments & Data Export

### Running Simulations in Unity
1. Open any scene in `Assets/Porsbjer_Anton_Thesis/Scenes/Scenarios/`.
2. Press **Play** in the Unity Editor (or execute via Unity Standalone/Batchmode).
3. `DataCollector` automatically routes CSV logs by active scene name to `Data_analysis/data/<SceneName>/` (`Scenario-A1`, `Scenario-A2`, `Scenario-B`, `Scenario-C`).
