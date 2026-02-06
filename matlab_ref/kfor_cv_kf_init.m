 function filter_state = kfor_cv_kf_init(initial_x, initial_y, initial_z, max_allowed_speed, smoothness_factor)
% KFOR_CV_KF_INIT Initializes the KFOR Filter State
%
% Inputs:
%   initial_x          - Initial x position (meters)
%   initial_y          - Initial y position (meters)
%   initial_z          - Initial z position (meters)
%   max_allowed_speed  - Renamed from outlier_sensitivity (0.1-10.0, default=1.0)
%   smoothness_factor  - Filter smoothness factor (0.1-10.0, default=1.0)
%
% Outputs:
%   filter_state - Initialized filter state structure

    % Create State Structure
    filter_state = struct();
    
    % Initial State Vector [x; vx; y; vy; z; vz]
    filter_state.xk = [initial_x; 0; initial_y; 0; initial_z; 0];
    
    % Initial Covariance
    filter_state.Pk = eye(6) * 100.0;
    
    % Configuration
    filter_state.sigma_acc = 0.05 * smoothness_factor;;
    filter_state.max_speed = max_allowed_speed;
    
    % Store Base Angular Accuracy for Dynamic R calculation
    filter_state.base_angular_accuracy = 0.25; % Kongsberg uPAP default (degrees)
    filter_state.min_sigma_meas = 0.1;         % Minimum noise floor (meters)
    
    % Initial R (Measurement Noise) - will be updated dynamically
    initial_slant_range = norm([initial_x; initial_y; initial_z]);
    if initial_slant_range < 1.0, initial_slant_range = 1.0; end
    
    initial_sigma = max(filter_state.min_sigma_meas, ...
                        initial_slant_range * sind(filter_state.base_angular_accuracy));
                        
    filter_state.R = diag([initial_sigma^2, initial_sigma^2, initial_sigma^2]);

end
