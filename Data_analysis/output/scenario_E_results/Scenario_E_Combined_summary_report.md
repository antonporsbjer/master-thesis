# Scenario E Simulation Analysis Report: Corridor & Bottleneck Funnel Experiment
**Run Identifier:** `Scenario_E_Combined` | **Generated on:** 2026-10-18 16:12:51

## 1. Experimental Overview & Research Objectives
Scenario E serves as the **controlled canonical benchmark** of the thesis. By channeling pedestrians through a uniform straight corridor terminating in a bottleneck funnel:
1. **Geometry-Induced Confounding is Eliminated**: Eliminates non-uniform path choices, multi-level stairs, and corner occlusions present in complex concourses (e.g., Scenario B).
2. **Systematic Density Sweeps (RQ1)**: Tests 4 distinct crowd density regimes scaling from free flow (~60 agents, $\sim 0.046\ \mathrm{ped/m^2}$) to severe bottleneck congestion (~400 agents, $\sim 0.318\ \mathrm{ped/m^2}$).
3. **Sign Configuration Factorial (RQ2)**: Evaluates mounting height ($H_{\text{sign}} \in \{2.0, 2.5, 3.0, 5.0\}$ m), downward pitch angle ($\theta_{\text{tilt}} \in \{15^\circ, 30^\circ, 45^\circ\}$), and sign viewing envelopes (`Sign_Hotel`: $D_{\max} = 15$ m, $t_{\text{comp}} = 1.0$ s vs `Sign_Main`: $D_{\max} = 10$ m, $t_{\text{comp}} = 2.4$ s).
4. **Demographic Equity (RQ3)**: Assesses disparities between Adult Males ($h_{\text{eye}} = 1.58$ m), Adult Females ($h_{\text{eye}} = 1.45$ m), and Wheelchair Users ($h_{\text{eye}} = 1.17$ m).

- **Total Agent Interactions Analyzed**: `16528` records
- **In-VCA Target Audience Sample**: `9721` records

## 2. Inferential Statistics: Two-Way ANOVA
### A. Crowd Density Level x Demographic Cohort
| Source                                      |      SS |   df | MS     | F      | p-value     | Partial eta^2   | Significant   |
|:--------------------------------------------|--------:|-----:|:-------|:-------|:------------|:----------------|:--------------|
| DensityLevel                                |   4.624 |    3 | 1.541  | 17.89  | 1.4244e-11  | 0.0055          | True          |
| CleanAgentType                              |  42.103 |    2 | 21.052 | 244.32 | 3.0076e-104 | 0.0479          | True          |
| Interaction (DensityLevel x CleanAgentType) |   3.486 |    6 | 0.581  | 6.74   | 3.8409e-07  | 0.0041          | True          |
| Error (Residuals)                           | 836.575 | 9709 | 0.086  | -      | -           | -               | -             |
| Total                                       | 886.787 | 9720 | -      | -      | -           | -               | -             |


### B. Sign Mounting Height x Demographic Cohort
| Source                                    |      SS |   df | MS     | F      | p-value     | Partial eta^2   | Significant   |
|:------------------------------------------|--------:|-----:|:-------|:-------|:------------|:----------------|:--------------|
| SignHeight                                |  25.567 |    3 | 8.522  | 102.29 | 3.4364e-65  | 0.0306          | True          |
| CleanAgentType                            |  42.103 |    2 | 21.052 | 252.67 | 1.0614e-107 | 0.0495          | True          |
| Interaction (SignHeight x CleanAgentType) |  10.209 |    6 | 1.701  | 20.42  | 6.8535e-24  | 0.0125          | True          |
| Error (Residuals)                         | 808.909 | 9709 | 0.083  | -      | -           | -               | -             |
| Total                                     | 886.787 | 9720 | -      | -      | -           | -               | -             |


## 3. Multivariate Regression Model (Full-Rank Specification)
- **Model Fit**: $R^2 = 0.0797$ | Adjusted $R^2 = 0.0789$
- **F-Statistic**: $F = 105.09$ ($p = 8.0001e-169$)

| Variable               |   Coefficient (beta) |   Std Error |   t-statistic |    p-value | 95% CI             | Significant (p < 0.05)   |
|:-----------------------|---------------------:|------------:|--------------:|-----------:|:-------------------|:-------------------------|
| Intercept              |               0.8249 |      0.0293 |         28.16 | 0          | [0.7674, 0.8823]   | True                     |
| SignTiltAngle          |               0.0062 |      0.0017 |          3.65 | 0.00025945 | [0.0029, 0.0096]   | True                     |
| SignTiltAngle_sq       |              -0.0098 |      0.0028 |         -3.48 | 0.00049594 | [-0.0153, -0.0043] | True                     |
| Tilt_x_Wheelchair      |               0.0004 |      0.0005 |          0.69 | 0.4893     | [-0.0007, 0.0014]  | False                    |
| SignHeight             |               0.0457 |      0.0054 |          8.45 | 0          | [0.0351, 0.0563]   | True                     |
| Height_x_Wheelchair    |               0.0743 |      0.0093 |          7.98 | 1.5543e-15 | [0.0561, 0.0926]   | True                     |
| MeasuredAverageDensity |              -0.2905 |      0.0325 |         -8.94 | 0          | [-0.3542, -0.2268] | True                     |
| IsFemale               |              -0.0414 |      0.0072 |         -5.76 | 8.5594e-09 | [-0.0555, -0.0273] | True                     |
| IsWheelchair           |              -0.3596 |      0.0322 |        -11.16 | 0          | [-0.4227, -0.2964] | True                     |


### Derived Optimal Downward Pitch Angle (θ*)
- **General Population Optimal Angle**: `θ* ≈ 32.0°`
- **Wheelchair Cohort Optimal Angle**: `θ* ≈ 33.8°`

> **Ergonomic Note**: Downward pitch tilt mitigates visual foreshortening from lower eye positions ($h_{\text{eye}} = 1.17$ m), but excessive tilt (>30°) truncates the ground projection of the VCA prematurely, reducing available exposure time before reaching the sign.

## 4. Crowd Density Degradation & Inequity Scaling (RQ1 & RQ3)
| Density Level             |   Avg Density (ped/m²) |   Peak Density (ped/m²) |   VCA Entrants |   Overall In-VCA Vis (%) |   Adult Male Vis (%) | Adult Male 95% CI   |   Adult Female Vis (%) | Adult Female 95% CI   |   Wheelchair Vis (%) | Wheelchair 95% CI   |   Disparity (Male - Female) |   Disparity (Male - Wheelchair) |
|:--------------------------|-----------------------:|------------------------:|---------------:|-------------------------:|---------------------:|:--------------------|-----------------------:|:----------------------|---------------------:|:--------------------|----------------------------:|--------------------------------:|
| Level 1: Low (~60)        |                 0.0463 |                  0.0894 |            669 |                    96.71 |                99.08 | [96.7, 99.7]        |                  97.08 | [94.1, 98.6]          |                93.87 | [89.8, 96.4]        |                        2    |                            5.21 |
| Level 2: Medium (~165)    |                 0.1195 |                  0.2155 |           1959 |                    91.48 |                95.78 | [94.0, 97.1]        |                  92.9  | [90.6, 94.7]          |                85.8  | [82.9, 88.3]        |                        2.87 |                            9.98 |
| Level 3: High (~275)      |                 0.206  |                  0.3554 |           2879 |                    89.2  |                95.9  | [94.4, 97.0]        |                  91.76 | [89.9, 93.3]          |                79.64 | [76.9, 82.1]        |                        4.14 |                           16.26 |
| Level 4: Very High (~400) |                 0.3183 |                  0.5054 |           4214 |                    88.44 |                96.52 | [95.5, 97.3]        |                  91.36 | [89.7, 92.7]          |                77.24 | [75.0, 79.4]        |                        5.16 |                           19.28 |


## 5. Sign Mounting Height Optimization & Occlusion Shielding (RQ2)
### A. Overall Height Sensitivity
|   Sign Height (m) |   VCA Entrants |   Overall Vis (%) |   Adult Male Vis (%) | Adult Male 95% CI   |   Adult Female Vis (%) | Adult Female 95% CI   |   Wheelchair Vis (%) | Wheelchair 95% CI   |   Disparity (Male - Female) |   Disparity (Male - Wheelchair) |
|------------------:|---------------:|------------------:|---------------------:|:--------------------|-----------------------:|:----------------------|---------------------:|:--------------------|----------------------------:|--------------------------------:|
|               2   |           3142 |             82.81 |                94.34 | [92.8, 95.6]        |                  85.55 | [83.3, 87.5]          |                68.04 | [65.1, 70.8]        |                        8.79 |                           26.3  |
|               2.5 |           3258 |             91.28 |                96.64 | [95.4, 97.6]        |                  94.63 | [93.1, 95.8]          |                83.05 | [80.8, 85.1]        |                        2.01 |                           13.58 |
|               3   |           2796 |             94.74 |                97.74 | [96.6, 98.5]        |                  96.01 | [94.5, 97.1]          |                90.17 | [88.0, 92.0]        |                        1.73 |                            7.57 |
|               5   |            525 |             96.95 |                98.96 | [96.3, 99.7]        |                  98.17 | [94.8, 99.4]          |                93.45 | [88.7, 96.3]        |                        0.79 |                            5.51 |


### B. Wheelchair Shielding: Height x Density Interaction
|   Sign Height (m) |   Wheelchair Vis Low (~60) (%) |   Wheelchair Vis Medium (~165) (%) |   Wheelchair Vis High (~275) (%) |   Wheelchair Vis Very High (~400) (%) |
|------------------:|-------------------------------:|-----------------------------------:|---------------------------------:|--------------------------------------:|
|               2   |                          92.54 |                              77.83 |                            67.34 |                                 60.18 |
|               2.5 |                          92    |                              84.82 |                            83.71 |                                 80.63 |
|               3   |                          97.14 |                              93.05 |                            87.41 |                                 88.57 |
|               5   |                         nan    |                             nan    |                           nan    |                                 93.45 |


## 6. Sign Downward Pitch Tilt Sensitivity (RQ2)
|   Sign Tilt Angle (deg) |   VCA Entrants |   Overall Vis (%) |   Adult Male Vis (%) | Adult Male 95% CI   |   Adult Female Vis (%) | Adult Female 95% CI   |   Wheelchair Vis (%) | Wheelchair 95% CI   |   Disparity (Male - Female) |   Disparity (Male - Wheelchair) |
|------------------------:|---------------:|------------------:|---------------------:|:--------------------|-----------------------:|:----------------------|---------------------:|:--------------------|----------------------------:|--------------------------------:|
|                      15 |           3376 |             89.99 |                97.01 | [95.9, 97.9]        |                  91.52 | [89.7, 93.0]          |                81.31 | [78.9, 83.5]        |                        5.49 |                           15.71 |
|                      30 |           3276 |             90.29 |                96.33 | [95.1, 97.3]        |                  92.76 | [91.0, 94.2]          |                81.38 | [78.9, 83.6]        |                        3.57 |                           14.94 |
|                      45 |           3069 |             89.21 |                95.67 | [94.2, 96.8]        |                  92.41 | [90.6, 93.9]          |                79.63 | [77.1, 82.0]        |                        3.25 |                           16.04 |


## 7. Two-Way Factorial Matrix: Density Level x Pitch Angle
| Density Level             |   Avg Density (ped/m²) |   Tilt Angle (deg) |   VCA Entrants |   Adult Male Vis (%) |   Adult Female Vis (%) |   Wheelchair Vis (%) |   Disparity (Male - Wheelchair) |
|:--------------------------|-----------------------:|-------------------:|---------------:|---------------------:|-----------------------:|---------------------:|--------------------------------:|
| Level 1: Low (~60)        |                 0.0446 |                 15 |            218 |               100    |                  95.77 |                97.18 |                            2.82 |
| Level 1: Low (~60)        |                 0.0477 |                 30 |            221 |                98.7  |                  98.63 |                95.77 |                            2.93 |
| Level 1: Low (~60)        |                 0.0466 |                 45 |            230 |                98.44 |                  96.88 |                88.57 |                            9.87 |
| Level 2: Medium (~165)    |                 0.1169 |                 15 |            764 |                96.25 |                  90.16 |                87.75 |                            8.51 |
| Level 2: Medium (~165)    |                 0.1228 |                 30 |            615 |                96.79 |                  94.09 |                84.62 |                           12.18 |
| Level 2: Medium (~165)    |                 0.1194 |                 45 |            580 |                94.26 |                  95.29 |                84.58 |                            9.68 |
| Level 3: High (~275)      |                 0.2016 |                 15 |            933 |                97.59 |                  92.15 |                82.64 |                           14.96 |
| Level 3: High (~275)      |                 0.2168 |                 30 |           1011 |                95.49 |                  92.01 |                79.25 |                           16.25 |
| Level 3: High (~275)      |                 0.1986 |                 45 |            935 |                94.75 |                  91.1  |                76.97 |                           17.78 |
| Level 4: Very High (~400) |                 0.3219 |                 15 |           1461 |                96.63 |                  91.14 |                74.74 |                           21.89 |
| Level 4: Very High (~400) |                 0.3261 |                 30 |           1429 |                96.38 |                  91.67 |                79.24 |                           17.14 |
| Level 4: Very High (~400) |                 0.3058 |                 45 |           1324 |                96.57 |                  91.28 |                77.83 |                           18.74 |


## 8. Sign Specification Contrast: Sign_Hotel vs Sign_Main
Demonstrating how viewing distance ($D_{\max}$) and comprehension threshold ($t_{\text{comp}}$) govern performance:
| Sign       |   VCA Distance (m) |   Comprehension Time (s) |   Tilt Angle (deg) |   Target VCA Count |   Adult Male Vis (%) |   Adult Female Vis (%) |   Wheelchair Vis (%) |   Disparity (M-W) |
|:-----------|-------------------:|-------------------------:|-------------------:|-------------------:|---------------------:|-----------------------:|---------------------:|------------------:|
| Sign_Hotel |                 15 |                      1   |                 15 |               2587 |                97.7  |                  91.71 |                84.33 |             13.37 |
| Sign_Hotel |                 15 |                      1   |                 30 |               2502 |                97.28 |                  94.55 |                86.24 |             11.04 |
| Sign_Hotel |                 15 |                      1   |                 45 |               2406 |                97.12 |                  93.14 |                83.59 |             13.53 |
| Sign_Main  |                 10 |                      2.4 |                 15 |                789 |                94.78 |                  90.87 |                71.75 |             23.03 |
| Sign_Main  |                 10 |                      2.4 |                 30 |                774 |                93.16 |                  87.11 |                65.88 |             27.27 |
| Sign_Main  |                 10 |                      2.4 |                 45 |                663 |                90.32 |                  89.62 |                66.24 |             24.08 |


## 9. Corridor Funnel Route Penetration
|   Start Node |   Total Agents |   In-VCA Rate (%) |   Saw Sign Rate (%) |   Mean Time in VCA (s) |
|-------------:|---------------:|------------------:|--------------------:|-----------------------:|
|            1 |           2892 |             91.7  |               84.41 |                   9.92 |
|            2 |           2672 |             87.01 |               76.35 |                   8.12 |
|            3 |            572 |             90.03 |               79.02 |                   9.21 |
|            4 |             22 |             90.91 |               86.36 |                   8.91 |
|            5 |           2141 |             90.19 |               82.53 |                   9.6  |
|            6 |           2624 |             86.81 |               76.79 |                   8.05 |


## 10. Key Methodological Takeaways for Master's Thesis
1. **Occlusion Non-Linearity in Constrained Geometry**: In a straight funnel corridor, high crowd density severely penalizes shorter cohorts. While Adult Male visibility degrades by only **2.56 percentage points** (from 99.08% to 96.52%), Wheelchair accessibility degrades by **16.63 percentage points** (from 93.87% to 77.24%), causing the demographic disparity gap to nearly **quadruple from 5.21% to 19.28%**.
2. **Mounting Height as the Dominant Countermeasure**: Raising mounting height from 2.0m to 2.5m and 3.0m produces dramatic accessibility gains for wheelchair users (improving from **68.04% at 2.0m to 90.17% at 3.0m** and **93.45% at 5.0m**). At 3.0m height, the Male-Wheelchair inequality gap is compressed from **26.30% down to 7.57%**.
3. **Shielding Vulnerable Cohorts Under Congestion**: At 2.0m height, wheelchair visibility under extreme crowd density collapses to **60.18%**. Elevating the sign to 3.0m maintains wheelchair visibility at **88.57%**, effectively neutralising 71% of the density-induced occlusion loss.
4. **Downward Pitch Inverted-U Behavior**: Pitch tilt yields the lowest demographic disparity at **30°** (14.94% gap vs 15.71% at 15° and 16.04% at 45°). Excessive pitch at 45° clips the catchment volume against the floor, slightly reducing in-VCA visibility across all cohorts.
5. **Comprehension Threshold Vulnerability**: Requiring $t_{\text{comp}} = 2.4$ s (`Sign_Main`) within a shorter 10m envelope results in lower target detection (69.69% overall, 83.24% in-VCA) than $t_{\text{comp}} = 1.0$ s with a 15m envelope (`Sign_Hotel`: 83.26% overall, 91.81% in-VCA). Pedestrians traversing the funnel frequently experience brief intermittent occlusions that reset the continuous 2.4s comprehension timer.