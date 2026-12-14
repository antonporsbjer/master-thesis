# Scenario E Simulation Analysis Report: Controlled Corridor Factorial Experiment
**Run Identifier:** `Scenario_E_Combined` | **Generated on:** 2026-12-14 19:24:07

## 1. Experimental Overview & Methodology
Scenario E serves as the **controlled canonical benchmark** of the thesis. Pedestrians traverse a uniform straight 4 m-wide corridor under closed-loop continuum crowd density control, isolating the effects of crowd density, mounting height, and downward pitch tilt without wayfinding or architectural confounding:
1. **Factorial Design (`64` runs, 600 s simulation time each)**:
   - **Target Crowd Density (RQ1)**: 4 closed-loop regimes ($\rho \in \{1.0, 1.5, 2.0, 2.4\}\ \mathrm{ped/m^2}$, corresponding to $\alpha \in \{0.22, 0.32, 0.43, 0.52\}$).
   - **Sign Mounting Height (RQ2)**: $H_{\text{sign}} \in \{2.0, 2.5, 3.0, 3.5\}$ m.
   - **Downward Pitch Tilt (RQ2)**: $\theta_{\text{tilt}} \in \{0^\circ, 15^\circ, 30^\circ, 45^\circ\}$.
   - **Sign & Perception Model**: `Sign_Hotel` using ISO 3864-1 distance factors ($z_0 = 60$, $h = 0.5$ m $\Rightarrow D_{\max} = 30.0$ m, $d(\alpha) = D_{\max}\cos\alpha$), single-ray line-of-sight occlusion, and comprehension time $t_{\text{comp}} = 1.0$ s.
2. **Demographic Equity (RQ3)**: Equal 1/3 cohort mix across Adult Males ($h_{\text{eye}} = 1.58$ m), Adult Females ($h_{\text{eye}} = 1.45$ m), and Wheelchair Users ($h_{\text{eye}} = 1.17$ m).

### Sample Scope & Filtering Transparency
- **Total Raw Agent Records Across All Runs**: `255,501`
- **All In-VCA Target Audience Records**: `251,260` (Overall SawSign = `92.40%`)
- **Primary Evaluation Sample (Steady-State Completed Transits (post-10% warmup, Goal Reached))**: `206,547` (Overall SawSign = `94.84%`)
> *Methodological note:* Excluding the initial 10% corridor-fill transient and end-of-run incomplete transits (`TotalNodesNavigated < 2`) prevents right-censoring bias from agents still entering the 30 m VCA when the 600 s timer stops. Pooled marginal tables (Sections 6A, 7A–C) weight observations by completed agent count (higher density runs naturally yield more pedestrians over 600 s); density-stratified tables (Sections 5, 6B, 8) report unconfounded per-density performance.

## 2. Simulation Quality & Closed-Loop Density Verification
| Density Level       |   Runs |   Target (ped/m²) |   Measured Avg Mean (ped/m²) |   Measured Avg SD | Range (min - max)   |   Mean Peak / Avg |   Mean Spawned |   Mid-Run Misses (First 80%) |   Tail Miss Mean (%) |
|:--------------------|-------:|------------------:|-----------------------------:|------------------:|:--------------------|------------------:|---------------:|-----------------------------:|---------------------:|
| 1.0 ped/m² (α=0.22) |     16 |               1   |                        1.039 |             0.031 | 0.964 - 1.076       |              1.3  |           2354 |                            0 |                 1.57 |
| 1.5 ped/m² (α=0.32) |     16 |               1.5 |                        1.552 |             0.022 | 1.509 - 1.596       |              1.25 |           3487 |                            0 |                 1.65 |
| 2.0 ped/m² (α=0.43) |     16 |               2   |                        2.083 |             0.03  | 2.020 - 2.124       |              1.22 |           4618 |                            0 |                 1.65 |
| 2.4 ped/m² (α=0.52) |     16 |               2.4 |                        2.469 |             0.048 | 2.385 - 2.538       |              1.21 |           5509 |                            0 |                 1.71 |


## 3. Inferential Statistics: Two-Way ANOVAs
### A. Crowd Density Level x Demographic Cohort
| Source                                      |        SS |     df | MS      | F       | p-value    | Partial eta^2   | Significant   |
|:--------------------------------------------|----------:|-------:|:--------|:--------|:-----------|:----------------|:--------------|
| DensityLevel                                |   204.142 |      3 | 68.047  | 1580.99 | 0.0000e+00 | 0.0224          | True          |
| CleanAgentType                              |   763.55  |      2 | 381.775 | 8870.02 | 0.0000e+00 | 0.0791          | True          |
| Interaction (DensityLevel x CleanAgentType) |   248.176 |      6 | 41.363  | 961.01  | 0.0000e+00 | 0.0272          | True          |
| Error (Residuals)                           |  8889.48  | 206535 | 0.043   | -       | -          | -               | -             |
| Total                                       | 10105.3   | 206546 | -       | -       | -          | -               | -             |


### B. Sign Mounting Height x Demographic Cohort
| Source                                    |        SS |     df | MS      | F       | p-value    | Partial eta^2   | Significant   |
|:------------------------------------------|----------:|-------:|:--------|:--------|:-----------|:----------------|:--------------|
| SignHeight                                |   422.182 |      3 | 140.727 | 3425.58 | 0.0000e+00 | 0.0474          | True          |
| CleanAgentType                            |   763.55  |      2 | 381.775 | 9293.16 | 0.0000e+00 | 0.0826          | True          |
| Interaction (SignHeight x CleanAgentType) |   434.897 |      6 | 72.483  | 1764.38 | 0.0000e+00 | 0.0488          | True          |
| Error (Residuals)                         |  8484.72  | 206535 | 0.041   | -       | -          | -               | -             |
| Total                                     | 10105.3   | 206546 | -       | -       | -          | -               | -             |


### C. Sign Downward Pitch Tilt x Demographic Cohort
| Source                                       |        SS |     df | MS      | F       | p-value     | Partial eta^2   | Significant   |
|:---------------------------------------------|----------:|-------:|:--------|:--------|:------------|:----------------|:--------------|
| SignTiltAngle                                |    50.691 |      3 | 16.897  | 379.24  | 1.1313e-245 | 0.0055          | True          |
| CleanAgentType                               |   763.55  |      2 | 381.775 | 8568.70 | 0.0000e+00  | 0.0766          | True          |
| Interaction (SignTiltAngle x CleanAgentType) |    89.029 |      6 | 14.838  | 333.03  | 0.0000e+00  | 0.0096          | True          |
| Error (Residuals)                            |  9202.08  | 206535 | 0.045   | -       | -           | -               | -             |
| Total                                        | 10105.3   | 206546 | -       | -       | -           | -               | -             |


### D. Sign Height x Downward Pitch Tilt (Wheelchair Cohort)
| Source                                   |       SS |    df | MS      | F       | p-value     | Partial eta^2   | Significant   |
|:-----------------------------------------|---------:|------:|:--------|:--------|:------------|:----------------|:--------------|
| SignHeight                               |  818.243 |     3 | 272.748 | 2613.80 | 0.0000e+00  | 0.1020          | True          |
| SignTiltAngle                            |  138.117 |     3 | 46.039  | 441.20  | 5.7686e-284 | 0.0188          | True          |
| Interaction (SignHeight x SignTiltAngle) |    3.02  |     9 | 0.336   | 3.22    | 6.6424e-04  | 0.0004          | True          |
| Error (Residuals)                        | 7206.56  | 69062 | 0.104   | -       | -           | -               | -             |
| Total                                    | 8165.94  | 69077 | -       | -       | -           | -               | -             |


## 4. Multivariate OLS Regression Model
- **Model Fit**: $R^2 = 0.1964$ | Adjusted $R^2 = 0.1963$
- **F-Statistic**: $F = 5046.75$ ($p = 0.0000e+00$)

| Variable               |   Coefficient (beta) |   Std Error |   t-statistic |    p-value | 95% CI             | Significant (p < 0.05)   |
|:-----------------------|---------------------:|------------:|--------------:|-----------:|:-------------------|:-------------------------|
| Intercept              |               0.9687 |      0.0036 |        271.8  | 0          | [0.9618, 0.9757]   | True                     |
| SignTiltAngle          |               0.0005 |      0.0001 |          4.38 | 1.2066e-05 | [0.0003, 0.0007]   | True                     |
| SignTiltAngle_sq       |              -0.0012 |      0.0002 |         -5.05 | 4.3978e-07 | [-0.0017, -0.0007] | True                     |
| Tilt_x_Wheelchair      |               0.0069 |      0.0002 |         35.7  | 0          | [0.0065, 0.0073]   | True                     |
| Tilt_sq_x_Wheelchair   |              -0.0104 |      0.0004 |        -25.28 | 0          | [-0.0112, -0.0096] | True                     |
| SignHeight             |               0.0191 |      0.001  |         19.98 | 0          | [0.0173, 0.0210]   | True                     |
| Height_x_Wheelchair    |               0.1504 |      0.0017 |         91.02 | 0          | [0.1472, 0.1537]   | True                     |
| MeasuredAverageDensity |              -0.0126 |      0.0011 |        -11.94 | 0          | [-0.0147, -0.0105] | True                     |
| Density_x_Wheelchair   |              -0.1418 |      0.0018 |        -77.7  | 0          | [-0.1454, -0.1382] | True                     |
| IsFemale               |              -0.014  |      0.0011 |        -13.09 | 0          | [-0.0161, -0.0119] | True                     |
| IsWheelchair           |              -0.346  |      0.0061 |        -56.67 | 0          | [-0.3580, -0.3340] | True                     |


### Derived Quadratic Optimal Downward Pitch Angle ($\theta^*$)
- **Standing Reference Optimal Pitch**: $\theta^* \approx 20.4^\circ$
- **Wheelchair Cohort Optimal Pitch**: $\theta^* \approx 31.8^\circ$

## 5. Crowd Density Degradation & Demographic Inequity (RQ1 & RQ3)
| Density Level       |   Avg Density (ped/m²) |   Peak Density (ped/m²) |   Sample Size (N) |   Overall Vis (%) |   Adult Male Vis (%) | Adult Male 95% CI   |   Adult Female Vis (%) | Adult Female 95% CI   |   Wheelchair Vis (%) | Wheelchair 95% CI   |   Disparity (Male - Female) |   Disparity (Male - Wheelchair) |
|:--------------------|-----------------------:|------------------------:|------------------:|------------------:|---------------------:|:--------------------|-----------------------:|:----------------------|---------------------:|:--------------------|----------------------------:|--------------------------------:|
| 1.0 ped/m² (α=0.22) |                  1.039 |                   1.352 |             30523 |             99.17 |                99.94 | [99.87, 99.97]      |                  99.77 | [99.66, 99.85]        |                97.82 | [97.52, 98.09]      |                        0.17 |                            2.12 |
| 1.5 ped/m² (α=0.32) |                  1.552 |                   1.934 |             45128 |             98.06 |                99.97 | [99.93, 99.99]      |                  99.8  | [99.71, 99.86]        |                94.39 | [94.01, 94.75]      |                        0.17 |                            5.58 |
| 2.0 ped/m² (α=0.43) |                  2.083 |                   2.537 |             59728 |             94.66 |                99.95 | [99.91, 99.98]      |                  98.67 | [98.50, 98.82]        |                85.38 | [84.89, 85.87]      |                        1.28 |                           14.57 |
| 2.4 ped/m² (α=0.52) |                  2.469 |                   2.997 |             71168 |             91.09 |                99.6  | [99.51, 99.67]      |                  96.78 | [96.55, 97.00]        |                77.04 | [76.50, 77.57]      |                        2.82 |                           22.56 |


## 6. Sign Mounting Height Optimization & Occlusion Shielding (RQ2)
### A. Overall Height Sensitivity
|   Sign Height (m) |   Sample Size (N) |   Overall Vis (%) |   Adult Male Vis (%) | Adult Male 95% CI   |   Adult Female Vis (%) | Adult Female 95% CI   |   Wheelchair Vis (%) | Wheelchair 95% CI   |   Disparity (Male - Female) |   Disparity (Male - Wheelchair) |
|------------------:|------------------:|------------------:|---------------------:|:--------------------|-----------------------:|:----------------------|---------------------:|:--------------------|----------------------------:|--------------------------------:|
|               2   |             51810 |             87.16 |                99.34 | [99.20, 99.45]      |                  94.37 | [94.02, 94.71]        |                67.93 | [67.23, 68.62]      |                        4.96 |                           31.41 |
|               2.5 |             51718 |             96.11 |               100    | [99.98, 100.00]     |                  99.49 | [99.37, 99.58]        |                88.86 | [88.38, 89.32]      |                        0.51 |                           11.14 |
|               3   |             51473 |             97.81 |               100    | [99.98, 100.00]     |                  99.9  | [99.84, 99.94]        |                93.52 | [93.14, 93.88]      |                        0.1  |                            6.48 |
|               3.5 |             51546 |             98.32 |               100    | [99.98, 100.00]     |                  99.99 | [99.97, 100.00]       |                95.02 | [94.68, 95.33]      |                        0.01 |                            4.98 |


### B. Wheelchair Shielding: Height x Density Interaction
|   Sign Height (m) |   WC @ 1.0 ped/m² (%) |   WC @ 1.5 ped/m² (%) |   WC @ 2.0 ped/m² (%) |   WC @ 2.4 ped/m² (%) |
|------------------:|----------------------:|----------------------:|----------------------:|----------------------:|
|               2   |                 92.79 |                 81.83 |                 63.97 |                 51.55 |
|               2.5 |                 98.91 |                 97.55 |                 88.37 |                 79.72 |
|               3   |                 99.76 |                 98.99 |                 93.75 |                 87.18 |
|               3.5 |                 99.92 |                 99.36 |                 95.64 |                 89.65 |


## 7. Sign Downward Pitch Tilt Sensitivity & Height x Tilt Design Maps (RQ2)
### A. Overall Pitch Tilt Sensitivity
|   Sign Tilt Angle (deg) |   Sample Size (N) |   Mean TimeInVCA (s) |   Overall Vis (%) |   Adult Male Vis (%) | Adult Male 95% CI   |   Adult Female Vis (%) | Adult Female 95% CI   |   Wheelchair Vis (%) | Wheelchair 95% CI   |   Disparity (Male - Female) |   Disparity (Male - Wheelchair) |
|------------------------:|------------------:|---------------------:|------------------:|---------------------:|:--------------------|-----------------------:|:----------------------|---------------------:|:--------------------|----------------------------:|--------------------------------:|
|                       0 |             51513 |                32.74 |             92.16 |                99.87 | [99.80, 99.91]      |                  98.17 | [97.95, 98.36]        |                78.6  | [77.98, 79.21]      |                        1.7  |                           21.26 |
|                      15 |             51773 |                32.8  |             95.67 |                99.92 | [99.87, 99.96]      |                  98.77 | [98.60, 98.93]        |                88.33 | [87.84, 88.80]      |                        1.15 |                           11.6  |
|                      30 |             51564 |                29.8  |             96.11 |                99.92 | [99.87, 99.96]      |                  98.97 | [98.81, 99.11]        |                89.44 | [88.98, 89.89]      |                        0.95 |                           10.48 |
|                      45 |             51697 |                25.16 |             95.42 |                99.62 | [99.52, 99.70]      |                  97.81 | [97.58, 98.01]        |                88.87 | [88.39, 89.33]      |                        1.82 |                           10.75 |


### B. Wheelchair Visibility (%) by Height x Pitch Tilt
|   Sign Height (m) |    0° |   15° |   30° |   45° |
|------------------:|------:|------:|------:|------:|
|               2   | 60.44 | 69.89 | 71.49 | 69.86 |
|               2.5 | 81.1  | 90.14 | 91.98 | 92.31 |
|               3   | 85.17 | 96.1  | 96.91 | 95.92 |
|               3.5 | 87.63 | 97.34 | 97.37 | 97.77 |


### C. Overall Visibility (%) by Height x Pitch Tilt
|   Sign Height (m) |    0° |   15° |   30° |   45° |
|------------------:|------:|------:|------:|------:|
|               2   | 84.63 | 88.35 | 89.12 | 86.51 |
|               2.5 | 93.24 | 96.56 | 97.29 | 97.35 |
|               3   | 94.96 | 98.7  | 98.97 | 98.66 |
|               3.5 | 95.8  | 99.1  | 99.12 | 99.25 |


## 8. Two-Way Factorial Matrix: Density Level x Pitch Angle
| Density Level       |   Avg Density (ped/m²) |   Tilt Angle (deg) |   Sample Size (N) |   Adult Male Vis (%) |   Adult Female Vis (%) |   Wheelchair Vis (%) |   Disparity (Male - Wheelchair) |
|:--------------------|-----------------------:|-------------------:|------------------:|---------------------:|-----------------------:|---------------------:|--------------------------------:|
| 1.0 ped/m² (α=0.22) |                  1.02  |                  0 |              7580 |               100    |                  99.72 |                96.32 |                            3.68 |
| 1.0 ped/m² (α=0.22) |                  1.039 |                 15 |              7668 |                99.96 |                  99.84 |                97.93 |                            2.03 |
| 1.0 ped/m² (α=0.22) |                  1.035 |                 30 |              7610 |                99.96 |                  99.84 |                98.42 |                            1.54 |
| 1.0 ped/m² (α=0.22) |                  1.062 |                 45 |              7665 |                99.84 |                  99.68 |                98.62 |                            1.22 |
| 1.5 ped/m² (α=0.32) |                  1.555 |                  0 |             11287 |                99.97 |                  99.87 |                89.62 |                           10.36 |
| 1.5 ped/m² (α=0.32) |                  1.551 |                 15 |             11283 |               100    |                  99.95 |                96.02 |                            3.98 |
| 1.5 ped/m² (α=0.32) |                  1.55  |                 30 |             11282 |                99.95 |                  99.87 |                96.35 |                            3.6  |
| 1.5 ped/m² (α=0.32) |                  1.552 |                 45 |             11276 |                99.97 |                  99.53 |                95.62 |                            4.35 |
| 2.0 ped/m² (α=0.43) |                  2.077 |                  0 |             14906 |                99.94 |                  98.29 |                76.06 |                           23.88 |
| 2.0 ped/m² (α=0.43) |                  2.091 |                 15 |             14944 |               100    |                  98.73 |                88.15 |                           11.85 |
| 2.0 ped/m² (α=0.43) |                  2.061 |                 30 |             14909 |               100    |                  99.41 |                89.43 |                           10.57 |
| 2.0 ped/m² (α=0.43) |                  2.103 |                 45 |             14969 |                99.88 |                  98.24 |                87.96 |                           11.92 |
| 2.4 ped/m² (α=0.52) |                  2.447 |                  0 |             17740 |                99.68 |                  96.31 |                66.23 |                           33.45 |
| 2.4 ped/m² (α=0.52) |                  2.509 |                 15 |             17878 |                99.8  |                  97.61 |                79.49 |                           20.31 |
| 2.4 ped/m² (α=0.52) |                  2.457 |                 30 |             17763 |                99.83 |                  97.65 |                81.38 |                           18.45 |
| 2.4 ped/m² (α=0.52) |                  2.464 |                 45 |             17787 |                99.08 |                  95.53 |                81.08 |                           18    |


## 9. Corridor Route Penetration
|   Start Node |   Total Spawned |   In-VCA Rate (%) |   Steady Completed (N) |   Steady Saw Sign Rate (%) |   Mean Time in VCA (s) |
|-------------:|----------------:|------------------:|-----------------------:|---------------------------:|-----------------------:|
|            0 |            2375 |             98.74 |                   1907 |                      96.01 |                  32.17 |
|            1 |          253126 |             98.34 |                 204640 |                      94.83 |                  30.11 |


## 10. Key Methodological & Design Takeaways for Master's Thesis
1. **Severe Non-Linear Occlusion for Lower Eye Heights (RQ1 & RQ3)**: Increasing corridor density from `1.04` to `2.47` ped/m² reduces Adult Male visibility by only **0.34 pp** (99.94% → 99.60%) and Adult Female visibility by **2.99 pp** (99.77% → 96.78%), whereas Wheelchair visibility drops by **20.78 pp** (97.82% → 77.04%), expanding the Male–Wheelchair disparity gap from **2.12 pp** to **22.56 pp**.
2. **Mounting Height Is the Dominant Equity Countermeasure (RQ2)**: Raising sign height from `2.0 m` to `3.5 m` boosts Wheelchair visibility from **67.93%** to **95.02%** and compresses the Male–Wheelchair disparity gap from **31.41 pp** down to **4.98 pp**.
3. **Shielding Under Peak Congestion (`WC @ 2.4 ped/m² (%)`)**: At the lowest mounting height (`2.0 m`), Wheelchair visibility under peak density drops to **51.55%**; elevating the sign to `3.5 m` restores Wheelchair visibility to **89.65%** (+38.10 pp).
4. **Downward Pitch Tilt & ISO 3864-1 Foreshortening Trade-Off (RQ2)**: Adding downward pitch improves Wheelchair visibility from **78.60%** at `0°` to a peak of **89.44%** at `30°` (reducing the Male–Wheelchair gap from 21.26 pp to 10.48 pp). At steep `45°` tilt, ISO $\cos(\alpha)$ foreshortening shortens mean VCA dwell time from **32.74 s** down to **25.16 s**, penalizing low-mounted signs (`2.0 m`).
5. **Recommended Engineering Envelope**: Across the 4×4 height–tilt grid, Wheelchair visibility spans from **60.44%** (`2.0 m`, `0°`) up to **97.77%** (`3.5 m`, `45°`). Mounting at **3.0–3.5 m with 15°–30° downward tilt** captures nearly all achievable equity (~97–98% Wheelchair, ~100% standing) while avoiding the steep-tilt ISO range penalty.