function plot_results(file_path_arg)
% PLOT_RESULTS Interactive tool to visualize USBL trajectory data (XY Plane)
%
% Usage:
%   plot_results_2d()          -> Opens file dialog
%   plot_results_2d(file_path) -> Plots specific file directly

    % 1. Determine File Path
    if nargin > 0 && ischar(file_path_arg)
        full_path = file_path_arg;
        [~, name, ext] = fileparts(full_path);
        filename = [name, ext];
    else
        current_path = "D:\Program Files\MATLAB\R2024a\works\KF(XYZ)_autoExclude\data";
        
        [filename, pathname] = uigetfile({'*.csv', 'CSV Data Files (*.csv)'; '*.*', 'All Files'}, ...
                                         'Select USBL Data CSV', ...
                                         current_path);
                                     
        if isequal(filename, 0)
            return;
        end
        full_path = fullfile(pathname, filename);
    end
    
    % 2. Read Data
    try
        opts = detectImportOptions(full_path);
        opts.VariableNamingRule = 'preserve';
        data_tbl = readtable(full_path, opts);
    catch ME
        errordlg(sprintf('Error reading file:\n%s', ME.message), 'File Error');
        return;
    end
    
    % 3. Validate Columns
    required_cols = {'X', 'Y'};
    missing_cols = setdiff(required_cols, data_tbl.Properties.VariableNames);
    
    if ~isempty(missing_cols)
        errordlg(['Missing required columns: ', strjoin(missing_cols, ', ')], 'Data Error');
        return;
    end
       
    % 4. Plotting
    h_fig = figure('Name', ['2D Trajectory Analysis: ', filename], ...
                   'NumberTitle', 'off', ...
                   'Color', 'w');
    ax = axes('Parent', h_fig);
    hold(ax, 'on');
    grid(ax, 'on');
    axis(ax, 'equal');
    
    % Set labels
    xlabel(ax, 'East (X) [m]');
    ylabel(ax, 'North (Y) [m]');
    title(ax, ['Trajectory: ', filename], 'Interpreter', 'none');
    
    % Plot raw and outliers using MATLAB Is_Outlier only
    has_is = ismember('Is_Outlier', data_tbl.Properties.VariableNames);
    is_outlier = false(height(data_tbl), 1);
    if has_is
        try
            is_outlier = logical(data_tbl.Is_Outlier);
        catch
            is_outlier = (data_tbl.Is_Outlier ~= 0);
        end
    end
    x_valid = data_tbl.X(~is_outlier);
    y_valid = data_tbl.Y(~is_outlier);
    x_out = data_tbl.X(is_outlier);
    y_out = data_tbl.Y(is_outlier);
    h_valid = plot(ax, x_valid, y_valid, 'k.', ...
        'MarkerSize', 20, 'LineStyle', 'none', 'DisplayName', 'Raw Meas (Valid)');
    legend_items = h_valid;
    if ~isempty(x_out)
        h_out = plot(ax, x_out, y_out, 'rx', ...
            'MarkerSize',4, 'LineStyle', 'none', 'DisplayName', 'Raw Meas (Outlier)');
        legend_items = [legend_items, h_out];
    end
    
    % Plot KF filtered as green solid dots and stack on top
    if ismember('X_filt', data_tbl.Properties.VariableNames) && ismember('Y_filt', data_tbl.Properties.VariableNames)
        h_kf = plot(ax, data_tbl.X_filt, data_tbl.Y_filt, 'g.', ...
            'MarkerSize', 4, 'LineStyle', 'none', 'DisplayName', 'KF Filtered');
        legend_items(end+1) = h_kf;
        try
            uistack(h_kf, 'top');
        catch
        end
    else
        h_kf = [];
    end
    
    % Align variable names used in data tip callback
    h_raw = h_valid;
    h_filt = h_kf;
    
    % Add Legend
    legend(ax, legend_items, 'Location', 'best');
    
    % Enable data tips (original style)
    raw_idx = [];
    out_idx = [];
    if has_is
        raw_idx = find(~is_outlier);
        out_idx = find(is_outlier);
    end
    time_col = data_tbl{:,1};
    try
        if isdatetime(time_col)
            dt = time_col;
            dt.Format = 'MM-dd HH:mm:ss';
            time_str = string(dt);
        else
            tmp = string(time_col);
            try
                dt = datetime(tmp, 'InputFormat','yyyy/M/d H:mm:ss');
            catch
                try
                    dt = datetime(tmp);
                catch
                    dt = [];
                end
            end
            if ~isempty(dt)
                dt.Format = 'MM-dd HH:mm:ss';
                time_str = string(dt);
            else
                time_str = tmp;
            end
        end
    catch
        time_str = repmat("", height(data_tbl), 1);
    end
    has_dist = ismember('dist', data_tbl.Properties.VariableNames);
    has_dmax = ismember('Dmax', data_tbl.Properties.VariableNames);
    has_slantd = ismember('SlantD', data_tbl.Properties.VariableNames);
    has_traceId = ismember('traceId', data_tbl.Properties.VariableNames);
    has_sigma = ismember('sigma', data_tbl.Properties.VariableNames);
    has_outcol = ismember('Is_Outlier', data_tbl.Properties.VariableNames);
    dcm = datacursormode(h_fig);
    set(dcm, 'Enable', 'on', 'SnapToDataVertex', 'on', 'DisplayStyle', 'datatip', 'UpdateFcn', @tipFcn);
    
    function txt = tipFcn(~, event_obj)
        target = event_obj.Target;
        di = event_obj.DataIndex;
        idx_in_table = di;
        if exist('h_raw','var') && ~isempty(raw_idx) && isequal(target, h_raw) && di <= numel(raw_idx)
            idx_in_table = raw_idx(di);
        elseif exist('h_out','var') && ~isempty(out_idx) && isequal(target, h_out) && di <= numel(out_idx)
            idx_in_table = out_idx(di);
        elseif exist('h_filt','var') && isequal(target, h_filt)
            idx_in_table = di;
        end
        ts = "";
        if idx_in_table >= 1 && idx_in_table <= height(data_tbl)
            ts = time_str(idx_in_table);
        end
        dval = NaN; mval = NaN; sld = NaN;
        outv = NaN; sigv = NaN;
        is_new_trace = false;
        if idx_in_table >= 1 && idx_in_table <= height(data_tbl)
            if has_dist, dval = data_tbl.dist(idx_in_table); end
            if has_dmax, mval = data_tbl.Dmax(idx_in_table); end
            if has_slantd, sld = data_tbl.SlantD(idx_in_table); end
            if has_outcol, outv = double(data_tbl.Is_Outlier(idx_in_table)); end
            if has_sigma, sigv = data_tbl.sigma(idx_in_table); end
            if has_traceId
                if idx_in_table == 1
                    is_new_trace = true;
                else
                    try
                        prev_id = data_tbl.traceId(idx_in_table - 1);
                        curr_id = data_tbl.traceId(idx_in_table);
                        is_new_trace = (curr_id > prev_id);
                    catch
                        is_new_trace = false;
                    end
                end
            end
        end
        out_cn = "否";
        if ~isnan(outv) && outv ~= 0
            out_cn = "是";
        end
        trace_cn = string(is_new_trace);
        trace_cn = trace_cn == "true";
        if trace_cn
            trace_cn = "是";
        else
            trace_cn = "否";
        end
        if strlength(ts) > 0
            if ~isnan(dval) && ~isnan(mval)
                txt = {sprintf('Row: %d', idx_in_table + 1), sprintf('Time: %s', ts), ...
                       sprintf('SlantD: %.2f m', sld), sprintf('dist: %.2f m', dval), ...
                       sprintf('Dmax: %.2f m', mval), sprintf('IsOutlier: %s', out_cn), ...
                       sprintf('traceStart: %s', trace_cn), sprintf('sigma: %.1f', sigv)};
            else
                txt = {sprintf('Row: %d', idx_in_table + 1), sprintf('Time: %s', ts), ...
                       sprintf('IsOutlier: %s', out_cn), sprintf('traceStart: %s', trace_cn), ...
                       sprintf('sigma: %.1f', sigv)};
            end
        else
            if ~isnan(dval) && ~isnan(mval)
                txt = {sprintf('Row: %d', idx_in_table + 1), ...
                       sprintf('SlantD: %.2f m', sld), sprintf('dist: %.2f m', dval), ...
                       sprintf('Dmax: %.2f m', mval), sprintf('IsOutlier: %s', out_cn), ...
                       sprintf('traceStart: %s', trace_cn), sprintf('sigma: %.1f', sigv)};
            else
                txt = {sprintf('Row: %d', idx_in_table + 1), ...
                       sprintf('IsOutlier: %s', out_cn), ...
                       sprintf('traceStart: %s', trace_cn), sprintf('sigma: %.1f', sigv)};
            end
        end
    end

end
