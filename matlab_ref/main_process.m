% Main processing script for USBL data
% Scans for CSV files, applies KFOR + CV + KF, and saves results.

clear; clc; close all;rehash toolboxcache;

addpath(genpath('D:\Program Files\MATLAB\R2024a\works\KF(XYZ)_autoExclude'));
cd("D:\Program Files\MATLAB\R2024a\works\KF(XYZ)_autoExclude\matlab_ref\");

% Configuration
% Data directory is sibling to matlab_ref, i.e., ../data
input_dir = fullfile(fileparts(pwd), 'data'); 
if ~exist(input_dir, 'dir')
    error('Data directory not found: %s', input_dir);
end
files = dir(fullfile(input_dir, '*.csv'));
% Pre-close any opened CSV in Excel to avoid write conflicts
close_excel_csvs();

% Abstract Parameters (User Controls)
% Loaded from external file
config_file = fullfile(fileparts(pwd), 'algorithm_settings.txt');
try
    config = read_algo_settings(config_file);
    smoothness_factor = config.smoothness_factor;
    max_allowed_speed = config.max_allowed_speed;
    dt_cap_seconds = config.dt_cap_seconds;
catch ME
    error('Failed to load configuration: %s', ME.message);
end



% Mapped Effective Parameters
% Smoothness: Controls process noise Q. Higher Q = More responsive.
% sigma_acc = base_sigma_acc * smoothness_factor; % Handled in init function now

% Default dt if timestamp resolution is insufficient
default_dt = 10;

for i = 1:length(files)
    filename = files(i).name;
    full_path = fullfile(files(i).folder, filename);
    
    % Read data
    % Assuming format: time, X, Y, Z
    opts = detectImportOptions(full_path);
    opts.VariableNamingRule = 'preserve';
    data = readtable(full_path, opts);
    
    % Extract columns (assuming headers are time, X, Y, Z, SlantD)
    % Adjust variable names if necessary based on actual CSV headers
    try
        raw_time = data{:, 1}; % Time column
        raw_X = data.X;
        raw_Y = data.Y;
        raw_Z = data.Z;
        raw_SlantD = data.SlantD;       
    catch
        warning('Could not parse columns for %s. Checking headers...', filename);
        disp(data.Properties.VariableNames);
        continue;
    end
    
    num_samples = height(data);
    
    % Output arrays
    X_filt = zeros(num_samples, 1);
    Y_filt = zeros(num_samples, 1);
    Z_filt = zeros(num_samples, 1);
    Is_Outlier_Flag = false(num_samples, 1); % Boolean flag for outliers
    Sigma_Pos = zeros(num_samples, 1); % 3D Position Sigma (RMSE)
    trace_id = zeros(num_samples, 1);
    current_trace_id = 0;
    last_valid_meas = [raw_X(1); raw_Y(1); raw_Z(1)];
    last_valid_idx_current = 1;
    % Removed reacquisition mode

    % KF Initialization
    
    % Time parsing
    % Try to convert to datetime to check resolution
    try
        % Try format with seconds first
        time_vals = datetime(raw_time, 'InputFormat', 'yyyy/MM/dd HH:mm:ss');
    catch
        try
             % Try format without seconds
             time_vals = datetime(raw_time, 'InputFormat', 'yyyy/MM/dd HH:mm');
        catch
             % Fallback to auto-detection
             time_vals = datetime(raw_time);
        end
    end
    
    % Heuristic for dt:
    % If time resolution is low (e.g. minutes only), calculated dt will be 0 or 60.
    % This causes massive prediction errors at minute boundaries.
    % We check if we should use fixed dt.
    %
    % UPDATE: If user has fixed timestamps to include seconds, raw_diffs should be small (e.g. 12s).
    % The heuristic "any(raw_diffs >= 59)" might still trigger if there is a gap.
    % We should only trigger fixed dt if we see MANY zeros (indicating minute resolution).
    
    raw_diffs = seconds(diff(time_vals));
    zero_diff_ratio = sum(raw_diffs == 0) / length(raw_diffs);
    
    if zero_diff_ratio > 0.5 % If more than 50% of steps are 0s, assume low resolution
        use_fixed_dt = true;
    else
        use_fixed_dt = false;
    end

    % Pre-allocate distance to last valid measurement and dynamic limit
    Dist = zeros(num_samples, 1);
    Dmax = zeros(num_samples, 1);
    last_idx = zeros(num_samples, 1);

    % Outlier recovery logic
    consecutive_outliers = 0;
    max_consecutive_outliers = config.max_consecutive_outliers;
    
    % Initialize Filter using new API
    % Note: x_state and P are now inside filter_state
    filter_state = kfor_cv_kf_init(raw_X(1), raw_Y(1), raw_Z(1), max_allowed_speed, smoothness_factor);
    fprintf('Filter Initialized [%s]: MaxSpeed=%.2f m/s, SigmaAcc=%.2f\n', ...
        filename, filter_state.max_speed, filter_state.sigma_acc);

    % Initialization phase speed gate removed

    for k = 1:num_samples
        % Calculate dt
        if k == 1
            dt = default_dt; 
        elseif use_fixed_dt
            dt = default_dt;
        else
            dt = seconds(time_vals(k) - time_vals(k-1));
            dt = double(dt);
            if dt <= 0, dt = default_dt; end
        end
        % No timeout reset
        
        % Pre-step gating via helper (distance to last valid, dynamic limit, force flag)
        [dist_to_last, dynamic_limit, ~, filter_state] = pre_gate(raw_X(k), raw_Y(k), time_vals, k, last_valid_meas, last_valid_idx_current, max_allowed_speed, default_dt, dt_cap_seconds, filter_state);
        Dist(k) = dist_to_last;
        Dmax(k) = dynamic_limit;
        last_idx(k) = last_valid_idx_current;
        
        [filt_pos, filter_state, is_outlier] = kfor_cv_kf_step(raw_X(k), raw_Y(k), raw_Z(k), raw_SlantD(k), dt, filter_state);
        fx = filt_pos(1);
        fy = filt_pos(2);
        fz = filt_pos(3);
        if is_outlier
            consecutive_outliers = consecutive_outliers + 1;
            if consecutive_outliers >= max_consecutive_outliers
                filter_state = kfor_cv_kf_init(raw_X(k), raw_Y(k), raw_Z(k), max_allowed_speed, smoothness_factor);
                fx = raw_X(k); fy = raw_Y(k); fz = raw_Z(k);
                is_outlier = false;
                consecutive_outliers = 0;
                current_trace_id = current_trace_id + 1;
                last_valid_meas = [raw_X(k); raw_Y(k); raw_Z(k)];
                last_valid_idx_current = k;
            end
        else
            consecutive_outliers = 0;
            last_valid_meas = [raw_X(k); raw_Y(k); raw_Z(k)];
            last_valid_idx_current = k;
        end
        trace_id(k) = current_trace_id;
        
        % Store
        X_filt(k) = fx;
        Y_filt(k) = fy;
        Z_filt(k) = fz;
        Is_Outlier_Flag(k) = is_outlier;
        
        % Calculate 3D Position Sigma (RMSE of X, Y, Z)
        % Pk is in filter_state.Pk. Diagonal elements are Variances.
        % Indices: 1(x), 3(y), 5(z)
        Pk = filter_state.Pk;
        var_pos = Pk(1,1) + Pk(3,3) + Pk(5,5);
        Sigma_Pos(k) = sqrt(var_pos);
    end
    
    % Append to table
    data = clean_result_columns(data);
    data.dist = round(Dist, 0);
    data.Dmax = round(Dmax, 0);
    data.lastIdx = last_idx + 1;
    data = movevars(data, {'dist','Dmax','lastIdx'}, 'After', 'SlantD');
    data.X_filt = round(X_filt, 1);
    data.Y_filt = round(Y_filt, 1);
    data.Z_filt = round(Z_filt, 1);
    data.Is_Outlier = Is_Outlier_Flag; % New column
    data.traceId = trace_id;
    data = movevars(data, 'traceId', 'After', 'Is_Outlier');
    data.sigma = round(Sigma_Pos, 1); % New column (singular name as requested)
    
    % Write back
    writetable(data, full_path);
    
    % Auto-plot results
    try
        plot_results(full_path);
        drawnow; % Ensure plot renders before continuing
    catch ME
        warning('Error plotting %s: %s', filename, ME.message);
    end
end

function data = clean_result_columns(data)
% CLEAN_RESULT_COLUMNS Remove previous result columns to avoid duplication
    prefixes = {'dist','Dmax','lastIdx','X_filt','Y_filt','Z_filt','Is_Outlier','traceId','sigma','speed','C_','last_idx','trace_id'};
    varNames = data.Properties.VariableNames;
    rmMask = false(size(varNames));
    for p = 1:numel(prefixes)
        rmMask = rmMask | startsWith(varNames, prefixes{p}, 'IgnoreCase', true);
    end
    if any(rmMask)
        data = removevars(data, varNames(rmMask));
    end
end
function [dist_to_last, dynamic_limit, dt_to_last, filter_state] = pre_gate(xk, yk, time_vals, k, last_valid_meas, last_valid_idx_current, max_allowed_speed, default_dt, dt_cap_seconds, filter_state)
% PRE_GATE Compute distance to last valid measurement and set force_outlier flag
% Inputs:
%   xk, yk                  - Current measurement XY
%   time_vals               - Datetime array of timestamps
%   k                       - Current index
%   last_valid_meas         - [x;y;z] of last accepted measurement
%   last_valid_idx_current  - Index of last accepted measurement
%   max_allowed_speed       - Max allowed speed (m/s)
%   default_dt              - Default dt if computed dt <= 0
%   dt_cap_seconds          - Time cap used for dynamic limit
%   filter_state            - Filter state to set/clear force_outlier
% Outputs:
%   dist_to_last            - XY distance to last valid measurement
%   dynamic_limit           - Dmax = max_allowed_speed * min(dt_to_last, dt_cap_seconds)
%   dt_to_last              - Time difference to last valid (seconds, clipped)
    dist_to_last = hypot(xk - last_valid_meas(1), yk - last_valid_meas(2));
    dt_to_last = double(seconds(time_vals(k) - time_vals(last_valid_idx_current)));
    if dt_to_last <= 0, dt_to_last = default_dt; end
    if dt_to_last > dt_cap_seconds, dt_to_last = dt_cap_seconds; end
    dynamic_limit = max_allowed_speed * dt_to_last;
    if dist_to_last > dynamic_limit
        filter_state.force_outlier = true;
    else
        if isfield(filter_state, 'force_outlier')
            filter_state = rmfield(filter_state, 'force_outlier');
        end
    end
end



























% Invoke C# implementation (csharp_port)
csharp_project_dir = fullfile(fileparts(pwd), 'csharp_port');
if isfolder(csharp_project_dir)
    try
        cd_backup = pwd;
        cd(csharp_project_dir);
        [status, ~] = system('dotnet build csharp_port.sln -c Release');
        if status == 0
            system('bin\Release\csharp_port.exe');
        else
            warning('C# build failed (csharp_port.sln).');
        end
        cd(cd_backup);
    catch ME
        warning('C# execution error: %s', ME.message);
        cd(cd_backup);
    end
end

% Comparison analysis
compare_results(input_dir);




























function config = read_algo_settings(file_path)
% READ_ALGO_SETTINGS Reads algorithm configuration from a text file
%
% Input:
%   file_path: Path to the configuration file
%
% Output:
%   config: Structure with fields 'smoothness_factor' and 'max_allowed_speed'
%
% Format Expected:
%   key: value
%   Comments start with %

    config = struct();
    % Default values
    config.smoothness_factor = 1.0;
    config.max_allowed_speed = 1.0;
    config.max_consecutive_outliers = 5;
    config.dt_cap_seconds = 30;
    
    if ~isfile(file_path)
        error('Configuration file not found: %s', file_path);
    end
    
    fid = fopen(file_path, 'r');
    if fid == -1
        error('Could not open file: %s', file_path);
    end
    
    try
        while ~feof(fid)
            line = fgetl(fid);
            if ischar(line)
                line = strtrim(line);
                % Skip comments and empty lines
                if isempty(line) || startsWith(line, '%')
                    continue;
                end
                
                % Split by colon
                parts = strsplit(line, ':');
                if length(parts) >= 2
                    key = strtrim(parts{1});
                    val_str = strtrim(parts{2});
                    val = str2double(val_str);
                    
                    if ~isnan(val)
                        switch key
                            case 'smoothness_factor'
                                config.smoothness_factor = val;
                            case 'max_allowed_speed'
                                config.max_allowed_speed = val;
                            case 'outlier_sensitivity' % Backward compatibility
                                config.max_allowed_speed = val;
                            case 'max_consecutive_outliers'
                                config.max_consecutive_outliers = max(1, round(val));
                            case 'dt_cap_seconds'
                                config.dt_cap_seconds = max(1, round(val));
                            otherwise
                                warning('Unknown parameter in config: %s', key);
                        end
                    end
                end
            end
        end
    catch ME
        fclose(fid);
        rethrow(ME);
    end
    
    fclose(fid);
    
    % Validation
    if config.smoothness_factor < 0.1 || config.smoothness_factor > 10.0
        warning('Smoothness factor %.2f out of typical range (0.5-3.0).', config.smoothness_factor);
    end
    
    if config.max_allowed_speed < 0.1 || config.max_allowed_speed > 10.0
        warning('Max Allowed Speed %.2f out of typical range (0.5-2.0).', config.max_allowed_speed);
    end

    if config.max_consecutive_outliers < 1
        warning('max_consecutive_outliers %d is invalid. Using 5.', config.max_consecutive_outliers);
        config.max_consecutive_outliers = 5;
    end

end

function close_excel_csvs()
% CLOSE_EXCEL_CSVS Close CSV workbooks opened in Excel to avoid file locking
    try
        try
            excel = actxGetRunningServer('Excel.Application');
        catch
            excel = [];
        end
        if ~isempty(excel)
            try
                books = excel.Workbooks;
                n = books.Count;
                for k = n:-1:1
                    wb = books.Item(k);
                    fn = char(wb.FullName);
                    if endsWith(lower(fn), '.csv')
                        wb.Close(false);
                    end
                end
            catch
            end
        end
    catch
    end
end



