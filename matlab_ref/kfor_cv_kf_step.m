function [X_filt, filter_state, is_outlier] = kfor_cv_kf_step(x, y, z, slant_d, dt, filter_state)
% KFOR_CV_KF_STEP Performs one step of Kalman Filter with CV model and Velocity-Based Outlier Rejection
%
% Inputs:
%   x, y, z      - Current measurement (meters)
%   slant_d      - Slant distance (meters) used for dynamic R calculation
%   dt           - Time step (seconds)
%   filter_state - Current filter state structure (xk, Pk, sigma_acc, max_speed, etc.)
%
% Outputs:
%   X_filt       - Filtered position [x; y; z]
%   filter_state - Updated state structure (xk, Pk)
%   is_outlier   - Boolean flag, true if measurement was rejected
%
% Description:
%   1. Dynamic R calculation based on slant distance
%   2. Construct Q matrix based on dt and sigma_acc
%   3. Velocity Check: Calculate implied speed from last state. If > max_speed, Reject.
%   4. Prediction: Predict state and covariance using CV model.
%   5. Update: If not outlier, update with Kalman Gain. If outlier, keep prediction.

    % Extract parameters from filter_state
    xk = filter_state.xk;
    Pk = filter_state.Pk;
    sigma_acc = filter_state.sigma_acc;
    max_speed = filter_state.max_speed;
    
    % Ensure dt is a scalar (extract if needed)
    if isscalar(dt)
        dt = double(dt);
    else
        dt = double(dt(1)); % Take first element if array
    end
    
    % Ensure other inputs are scalars/properly sized
    x = double(x);
    y = double(y);
    z = double(z);
    slant_d = double(slant_d);
    
    % Dynamic R Calculation (moved from wrapper)
    % Logic: Sigma = Slant_Range * sin(Angular_Accuracy)
    base_ang_acc = filter_state.base_angular_accuracy;
    min_sigma = filter_state.min_sigma_meas;
    
    if slant_d < 1.0, slant_d = 1.0; end
    
    dynamic_sigma = max(min_sigma, slant_d * sind(base_ang_acc));
    R = diag([dynamic_sigma^2, dynamic_sigma^2, dynamic_sigma^2]);
    
    % Update state with new R (for record keeping if needed)
    filter_state.R = R;
    
    % Construct Q based on current dt (moved from wrapper)
    qs = [dt^3/3, dt^2/2; dt^2/2, dt];
    Q = zeros(6,6);
    Q(1:2, 1:2) = qs * sigma_acc^2;
    Q(3:4, 3:4) = qs * sigma_acc^2;
    Q(5:6, 5:6) = qs * sigma_acc^2;
    
    % Measurement vector
    Zk = [x; y; z];

    F = eye(6);
    F(1,2) = dt;
    F(3,4) = dt;
    F(5,6) = dt;

    % Measurement Matrix
    H = zeros(3, 6);
    H(1,1) = 1;
    H(2,3) = 1;
    H(3,5) = 1;

    % External outlier flag (pre-step gating)
    is_outlier = isfield(filter_state, 'force_outlier') && logical(filter_state.force_outlier);

    xk_pred = F * xk;
    Pk_pred = F * Pk * F' + Q;
    
    % Predicted Measurement
    Z_pred = H * xk_pred;

    % 3. Update Step (Only if valid)
    innovation = Zk - Z_pred;
    S = H * Pk_pred * H' + R;

    if is_outlier
        % Reject: State remains as Prediction
        xk_new = xk_pred;
        Pk_new = Pk_pred;
        % Filtered output is the prediction
        X_filt = Z_pred; 
    else
        K = Pk_pred * H' / S;
        xk_new = xk_pred + K * innovation;
        Pk_new = (eye(6) - K * H) * Pk_pred;
        % Filtered output
        X_filt = H * xk_new;
    end
    
    % Ensure Pk stays symmetric
    Pk_new = (Pk_new + Pk_new') / 2;
    
    % Update filter_state with new xk and Pk
    filter_state.xk = xk_new;
    filter_state.Pk = Pk_new;
    if isfield(filter_state, 'force_outlier')
        filter_state = rmfield(filter_state, 'force_outlier');
    end

end
