# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Workflows

1. **Verify before output**: Must carefully verify correctness before producing any output
2. **Step-by-step improvement**: Make code improvements incrementally, one step at a time
3. **Reasoning before conclusion**: Self-reason the solution approach before reaching conclusions, and involve user in decision-making when appropriate
4. **Large array handling**: When copying/outputting large arrays that may be truncated by AI limitations, actively request human intervention

## Attentions

1. **Language**: Keep all conversation language in Chinese (保持对话语言为中文)
2. **Code comments**: All code comments must be in English (所有代码注释都为英文)
3. **Function documentation**: Add function-level comments when generating code (生成代码时添加函数级注释)
4. **File encoding**: All code files should be saved in UTF-8 format (代码文件保存为UTF-8格式)
5. **Directory structure**: Maintain clear directory structure:
   - `test/` - All test-related files (所有测试相关文件都放到 test 里)
   - `src/` - All C source code (所有C源代码都放到 src 里)
   - `matlab_ref/` - All MATLAB reference code (所有matlab代码都放到 matlab_ref 里)
6. **Development environment**:
   - System: Windows 11
   - Visual Studio 2022: `D:\Program Files\Microsoft Visual Studio\2022\Professional\Common7\IDE\devenv.exe`
   - MATLAB: `D:\Polyspace\R2024a\bin\matlab.exe`
   - CMake: `C:\Program Files\CMake\bin\cmake.exe`
7. **LaTeX formulas**: Use block-level formula format `$$ $$` when outputting LaTeX formulas in conversation (对话窗口中如果要输出latex公式，统一采用块级公式$$ $$)
8. **Web search**: Use web-search-prime MCP tools for web searches by default (默认使用 web-search-prime MCP 工具进行网络搜索)

## Project Overview

KF(XYZ) is a USBL (Ultra-Short Baseline) underwater acoustic positioning system implementing KFOR (Kalman Filter with Outlier Rejection) + CV (Constant Velocity) + KF (Kalman Filter) algorithms. The project provides implementations in MATLAB, C#, and Python for algorithm validation and production deployment.

## Development Environment Paths

- **MATLAB**: `D:\Program Files\MATLAB\R2024a\bin\matlab.exe`
- **Visual Studio 2022**: `D:\Program Files\Microsoft Visual Studio\2022\Professional\Common7\IDE\devenv.exe`
- **CMake**: `C:\Program Files\CMake\bin\cmake.exe`
- **System**: Windows 11

## Common Commands

### MATLAB Processing
```bash
# Run main processing script (processes all CSV files in data/ directory)
"D:\Program Files\MATLAB\R2024a\bin\matlab.exe" -batch "run('D:\Program Files\MATLAB\R2024a\works\KF(XYZ)\matlab_ref\main_process.m')"

# Compare MATLAB and C# results
"D:\Program Files\MATLAB\R2024a\bin\matlab.exe" -batch "run('D:\Program Files\MATLAB\R2024a\works\KF(XYZ)\matlab_ref\compare_results.m')"
```

### C# Processing
```bash
# Build and run C# implementation
cd "D:\Program Files\MATLAB\R2024a\works\KF(XYZ)\csharp_ref"
dotnet build USBLProcessing.csproj -c Release
dotnet run --project USBLProcessing.csproj -c Release
```

### Python (Paper Experiments)
```bash
# Run comprehensive experiments
cd "D:\Program Files\MATLAB\R2024a\works\KF(XYZ)\paper\WINHPR\usbl_UKF_matlab\Thesis\code"
python run_comprehensive_experiments.py
```

## Project Structure

```
KF(XYZ)/
├── matlab_ref/          # MATLAB reference implementation
│   ├── main_process.m           # Main entry: processes data/, calls C#, compares results
│   ├── kfor_cv_kf_init.m       # Filter initialization
│   ├── kfor_cv_kf_step.m       # Filter step processing
│   ├── compare_results.m       # MATLAB vs C# result comparison
│   └── plot_results_2d.m       # 2D trajectory visualization
│
├── csharp_ref/          # C# production implementation (.NET 6.0)
│   ├── Program.cs                # Main program: CSV processing loop
│   ├── KFORFilter.cs             # Core KFOR filter class
│   └── USBLProcessing.csproj     # .NET project file
│
├── data/               # Experimental data (CSV format)
│   ├── fieldtest2025727_*.csv   # Field test data
│   └── watertank_*.csv          # Water tank test data
│
├── paper/              # Academic research and Python simulations
│   └── WINHPR/usbl_UKF_matlab/
│       ├── kfor_ekf_init.m          # KFOR-EKF initialization (paper version)
│       ├── kfor_ekf_step.m          # KFOR-EKF step (paper version)
│       ├── Thesis/code/             # Python experiment framework
│       │   ├── usbl_positioning.py       # USBL positioning model
│       │   ├── error_analysis.py         # Error source quantification
│       │   ├── outlier_simulation.py     # Outlier generation simulation
│       │   ├── trajectory_simulator.py   # Underwater vehicle trajectory generation
│       │   └── performance_metrics.py    # RMSE, MAE evaluation metrics
│       └── report_chapter_draft.md       # Paper draft
│
├── algorithm_settings.txt  # Configuration file
└── CLAUDE.md               # This file
```

## Algorithm Architecture

### Core Filter: KFOR + CV + KF

The filter combines three components:

1. **KFOR (Kalman Filter with Outlier Rejection)**: Rejects measurements that imply physically impossible motion
2. **CV (Constant Velocity Motion Model)**: Assumes target moves at constant velocity between measurements
3. **KF (Kalman Filter)**: Fuses predictions with valid measurements

### Filter State Structure

```
State vector (6x1): [x, vx, y, vy, z, vz]
Covariance matrix (6x6): P (position and velocity uncertainties)
```

### Key Algorithm Parameters

Located in `algorithm_settings.txt`:

| Parameter | Default | Range | Effect |
|-----------|---------|-------|--------|
| `smoothness_factor` | 3.0 | 0.5-3.0 | Controls process noise Q. Higher = more responsive, less smooth |
| `max_allowed_speed` | 5.0 | 0.1-10.0 | Velocity threshold for outlier rejection (m/s) |

### Processing Pipeline

1. **Initialization Phase** (first 20 samples): Disables outlier rejection to establish state
2. **Velocity Check**: If `||Zk - xk|| / dt > max_speed`, measurement is rejected
3. **Prediction Step**: Uses CV model: `x_pred = x + vx*dt`
4. **Dynamic R Calculation**: `sigma = max(0.1, slant_d * sin(0.25°))`
5. **Update Step**: Kalman gain applied if measurement valid, otherwise use prediction
6. **Track Loss Recovery**: Reset filter after 10 consecutive outliers

### Data Flow

```
CSV Input (time, X, Y, Z, SlantD)
    ↓
MATLAB main_process.m → Filters all files
    ↓
MATLAB writes: X_filt, Y_filt, Z_filt, Is_Outlier, sigma
    ↓
C# Program.cs → Reads same files, applies filter
    ↓
C# writes: C_X_filt, C_Y_filt, C_Z_filt, C_Is_Outlier, C_sigma
    ↓
compare_results.m → Validates MATLAB ≈ C# (tolerance: 1e-8)
```

## CSV Data Format

Input CSV format (first 4-5 columns):
```csv
time,X,Y,Z,SlantD
2025/07/27 14:23:15,100.5,200.3,-15.2,230.5
```

After processing, additional columns are appended:
```csv
...,X_filt,Y_filt,Z_filt,Is_Outlier,sigma,C_X_filt,C_Y_filt,C_Z_filt,C_Is_Outlier,C_sigma
```

## Implementation Parity

MATLAB and C# implementations must produce identical results:

- **MATLAB functions**: `kfor_cv_kf_init.m`, `kfor_cv_kf_step.m`
- **C# class**: `KFORFilter.cs` (Init, Step methods)

Key synchronization points:
- State vector initialization: `[initial_x; 0; initial_y; 0; initial_z; 0]`
- Initial covariance: `P = 100 * I`
- Process noise Q calculation: identical CV model coefficients
- Measurement noise R: dynamic based on slant distance and 0.25° angular accuracy
- Outlier check: velocity threshold from previous state

## Test Data Location

- Input: `D:\Program Files\MATLAB\R2024a\works\KF(XYZ)\data\*.csv`
- Test scripts should read from this directory
- Generated test files should go into `test/` subdirectory if creating new test infrastructure

## Code Standards

- **Comments**: English only
- **File encoding**: UTF-8
- **Directory structure**:
  - `test/` - All test-related files
  - `src/` - All C source code (if adding C implementation)
  - `matlab_ref/` - All MATLAB reference code
- **Large arrays**: When copying/outputting large arrays that may be truncated, request human intervention

## Development Workflow

When implementing algorithm changes:

1. First update MATLAB reference implementation in `matlab_ref/`
2. Run `main_process.m` to validate MATLAB behavior
3. Port changes to `csharp_ref/KFORFilter.cs`
4. Run `compare_results.m` to ensure MATLAB ≈ C#
5. If discrepancies exist, check:
   - Floating-point precision (use G15 format in C#)
   - Matrix operations (symmetry enforcement after updates)
   - Parameter mapping (smoothness_factor → Q, max_allowed_speed → outlier gate)
