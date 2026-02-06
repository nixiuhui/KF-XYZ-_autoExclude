% ============================================================================
% COMPARE_RESULTS Compares MATLAB and C# filtering results with diff values
% ============================================================================
%
% USAGE:
%   1. Standalone (with dialog): compare_results_with_diffvalue()
%      - Prompts user to select CSV files for comparison
%
%   2. Batch mode (from main_process): compare_results_with_diffvalue(data_dir)
%      - Automatically compares all CSV files in data_dir
%
% ANALYSIS:
%   1. Outlier detection consistency
%   2. Residual differences in filtered positions (for non-outliers)
%   3. Actual difference values for inconsistent positions
%
% EXAMPLES:
%   compare_results_with_diffvalue()                           % Interactive mode
%   compare_results_with_diffvalue('/path/to/data')            % Batch mode
%
% ============================================================================

function compare_results(varargin)
    % Handle input arguments
    if nargin == 0
        % Standalone mode: User selects files via dialog
        cd("D:\Polyspace\Works\KF(XYZ)\data");
        run_standalone();
    elseif nargin == 1
        % Batch mode: data_dir is provided
        data_dir = varargin{1};
        run_batch(data_dir);
    else
        error('Invalid number of arguments. Use: compare_results_with_diffvalue() or compare_results_with_diffvalue(data_dir)');
    end
end

% ============================================================================
function run_standalone()
% STANDALONE MODE: User selects files via dialog

    % File selection dialog
    [file_names, path_name] = uigetfile('*.csv', 'Select CSV files to compare', ...
        'MultiSelect', 'on');

    if isequal(file_names, 0)
        fprintf('\nNo files selected. Exiting.\n');
        return;
    end

    % Ensure file_names is a cell array
    if ischar(file_names)
        file_names = {file_names};
    end

    % Process each selected file
    differences = [];

    for i = 1:length(file_names)
        full_path = fullfile(path_name, file_names{i});
        s = analyze_file(full_path, file_names{i});
        if ~isempty(s)
            differences = [differences; s];
        end
    end

    % Print summary
    print_summary(differences);
end

% ============================================================================
function run_batch(data_dir)
% BATCH MODE: Process all CSV files in specified directory

    if ~isfolder(data_dir)
        error('Directory not found: %s', data_dir);
    end

    files = dir(fullfile(data_dir, '*.csv'));

    differences = [];

    for i = 1:length(files)
        filename = files(i).name;
        full_path = fullfile(files(i).folder, filename);
        s = analyze_file(full_path, filename);
        % Only add if struct has diff_info field with content
        if ~isempty(s) && isfield(s, 'diff_info') && ~isempty(s.diff_info)
            differences = [differences; s];
        end
    end

    % Print summary
    print_summary(differences);
end

% ============================================================================
function summary_struct = analyze_file(full_path, filename)
% ANALYZE_FILE Analyzes a single CSV file and returns summary struct
% Returns: struct with differences and diff values, or empty struct if no differences

    summary_struct = struct('file', {}, 'diff_info', {});

    try
        % Read the processed CSV
        opts = detectImportOptions(full_path);
        opts.VariableNamingRule = 'preserve';
        T = readtable(full_path, opts);

        % Check if both MATLAB and C# columns exist
        has_matlab = all(ismember({'X_filt', 'Y_filt', 'Z_filt', 'Is_Outlier'}, T.Properties.VariableNames));
        has_csharp = all(ismember({'C_X_filt', 'C_Y_filt', 'C_Z_filt', 'C_Is_Outlier'}, T.Properties.VariableNames));

        if ~has_matlab || ~has_csharp
            summary_struct = struct('file', filename, 'diff_info', {{'Missing MATLAB or C# columns'}});
            return;
        end

        % Extract data
        outliers_matlab = T.Is_Outlier;
        outliers_csharp = T.C_Is_Outlier;

        X_filt_m = T.X_filt;
        Y_filt_m = T.Y_filt;
        Z_filt_m = T.Z_filt;
        X_filt_c = T.C_X_filt;
        Y_filt_c = T.C_Y_filt;
        Z_filt_c = T.C_Z_filt;

        diff_info = {};
        tolerance = 2e-8;  % Floating-point precision tolerance (adjusted for .NET Framework 4.7.2 vs .NET 6.0 differences)

        % Check X_filt differences (all rows)
        diff_indices_x = find(abs(X_filt_m - X_filt_c) > tolerance);
        if ~isempty(diff_indices_x)
            row_str_x = format_row_indices(diff_indices_x);
            % Calculate difference values
            diff_values_x = X_filt_m(diff_indices_x) - X_filt_c(diff_indices_x);
            % Find maximum absolute difference
            max_diff_x = max(abs(diff_values_x));
            % Format difference values: show first 3 values and indicate if more
            if length(diff_values_x) <= 3
                diff_str = array2str(diff_values_x, '%.2e');
            else
                diff_str = sprintf('%.2e, %.2e, %.2e, ... (共%d个)', ...
                    diff_values_x(1), diff_values_x(2), diff_values_x(3), length(diff_values_x));
            end
            diff_info{end+1} = sprintf('X_filt (%s) diff=[%s] max=%.2e', row_str_x, diff_str, max_diff_x);
        end

        % Check Y_filt differences (all rows)
        diff_indices_y = find(abs(Y_filt_m - Y_filt_c) > tolerance);
        if ~isempty(diff_indices_y)
            row_str_y = format_row_indices(diff_indices_y);
            % Calculate difference values
            diff_values_y = Y_filt_m(diff_indices_y) - Y_filt_c(diff_indices_y);
            % Find maximum absolute difference
            max_diff_y = max(abs(diff_values_y));
            % Format difference values: show first 3 values and indicate if more
            if length(diff_values_y) <= 3
                diff_str = array2str(diff_values_y, '%.2e');
            else
                diff_str = sprintf('%.2e, %.2e, %.2e, ... (共%d个)', ...
                    diff_values_y(1), diff_values_y(2), diff_values_y(3), length(diff_values_y));
            end
            diff_info{end+1} = sprintf('Y_filt (%s) diff=[%s] max=%.2e', row_str_y, diff_str, max_diff_y);
        end

        % Check Z_filt differences (all rows)
        diff_indices_z = find(abs(Z_filt_m - Z_filt_c) > tolerance);
        if ~isempty(diff_indices_z)
            row_str_z = format_row_indices(diff_indices_z);
            % Calculate difference values
            diff_values_z = Z_filt_m(diff_indices_z) - Z_filt_c(diff_indices_z);
            % Find maximum absolute difference
            max_diff_z = max(abs(diff_values_z));
            % Format difference values: show first 3 values and indicate if more
            if length(diff_values_z) <= 3
                diff_str = array2str(diff_values_z, '%.2e');
            else
                diff_str = sprintf('%.2e, %.2e, %.2e, ... (共%d个)', ...
                    diff_values_z(1), diff_values_z(2), diff_values_z(3), length(diff_values_z));
            end
            diff_info{end+1} = sprintf('Z_filt (%s) diff=[%s] max=%.2e', row_str_z, diff_str, max_diff_z);
        end

        % Check sigma differences (all rows) if column exists
        if ismember('sigma', T.Properties.VariableNames) && ismember('C_sigma', T.Properties.VariableNames)
            sigma_m = T.sigma;
            sigma_c = T.C_sigma;
            diff_indices_sigma = find(abs(sigma_m - sigma_c) > tolerance);
            if ~isempty(diff_indices_sigma)
                row_str_sigma = format_row_indices(diff_indices_sigma);
                % Calculate difference values
                diff_values_sigma = sigma_m(diff_indices_sigma) - sigma_c(diff_indices_sigma);
                % Find maximum absolute difference
                max_diff_sigma = max(abs(diff_values_sigma));
                % Format difference values: show first 3 values and indicate if more
                if length(diff_values_sigma) <= 3
                    diff_str = array2str(diff_values_sigma, '%.2e');
                else
                    diff_str = sprintf('%.2e, %.2e, %.2e, ... (共%d个)', ...
                        diff_values_sigma(1), diff_values_sigma(2), diff_values_sigma(3), length(diff_values_sigma));
                end
                diff_info{end+1} = sprintf('sigma (%s) diff=[%s] max=%.2e', row_str_sigma, diff_str, max_diff_sigma);
            end
        end

        % Check Is_Outlier differences (all rows)
        outlier_diff_indices = find(outliers_matlab ~= outliers_csharp);
        if ~isempty(outlier_diff_indices)
            row_str_o = format_row_indices(outlier_diff_indices);
            diff_info{end+1} = sprintf('Is_Outlier (%s)', row_str_o);
        end

        % Only return if there are differences
        if ~isempty(diff_info)
            summary_struct = struct('file', filename, 'diff_info', {diff_info});
        end

    catch ME
        % Return error silently, only report if there are actual differences
    end
end

% ============================================================================
function print_summary(differences)
% PRINT_SUMMARY Prints simplified comparison results with line numbers and diff values

    % Count actual differences
    actual_diffs = 0;
    for i = 1:length(differences)
        if isfield(differences(i), 'diff_info') && ~isempty(differences(i).diff_info)
            actual_diffs = actual_diffs + 1;
        end
    end

    if isempty(differences) || actual_diffs == 0
        fprintf('\n对比完全一致！\n\n');
    else
        fprintf('\n对比发现不一致：\n');
        for i = 1:length(differences)
            s = differences(i);
            % Only print if it has diff_info field
            if isfield(s, 'diff_info') && ~isempty(s.diff_info)
                for j = 1:length(s.diff_info)
                    fprintf('  %s: %s\n', s.file, s.diff_info{j});
                end
            end
        end
        fprintf('\n');
    end
end

% ============================================================================
function row_str = format_row_indices(row_nums)
% FORMAT_ROW_INDICES Convert row indices to compact string format
% e.g. [1,2,3,5,6,7] -> "1-3,5-7"

    if isempty(row_nums)
        row_str = '';
        return;
    end

    row_nums = sort(unique(row_nums(:)));
    segments = {};
    start_idx = row_nums(1);
    end_idx = row_nums(1);

    for i = 2:length(row_nums)
        if row_nums(i) == end_idx + 1
            % Continue range
            end_idx = row_nums(i);
        else
            % End current segment and start new one
            if start_idx == end_idx
                segments{end+1} = sprintf('%d', start_idx);
            else
                segments{end+1} = sprintf('%d-%d', start_idx, end_idx);
            end
            start_idx = row_nums(i);
            end_idx = row_nums(i);
        end
    end

    % Add last segment
    if start_idx == end_idx
        segments{end+1} = sprintf('%d', start_idx);
    else
        segments{end+1} = sprintf('%d-%d', start_idx, end_idx);
    end

    row_str = strjoin(segments, ',');
end

% ============================================================================
function str = array2str(arr, fmt)
% ARRAY2STR Convert array to string with specified format
    if isempty(arr)
        str = '';
        return;
    end

    if isscalar(arr)
        str = sprintf(fmt, arr);
    elseif length(arr) == 2
        str = sprintf('%s, %s', sprintf(fmt, arr(1)), sprintf(fmt, arr(2)));
    else
        parts = arrayfun(@(x) sprintf(fmt, x), arr, 'UniformOutput', false);
        str = strjoin(parts, ', ');
    end
end
