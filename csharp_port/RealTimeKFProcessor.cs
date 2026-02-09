using System;

namespace csharp_port
{
    public class RealTimeTrajectoryProcessor
    {
        private KFORFilter _filter;
        private readonly double _sensitivity;
        private readonly double _smoothness;
        private readonly double _gateDtCapSeconds;
        private readonly double _defaultDt = 10.0;
        private bool _useFixedDt;
        private DateTime _lastTime = DateTime.MinValue;
        private int _frameCount = 0;
        private int _consecutiveOutliers = 0;
        private readonly int _maxConsecutiveOutliers;
        private double _maxSpeed;
        private DateTime _lastValidTime = DateTime.MinValue;
        private double[] _lastValidMeas = new double[3];

        public event Action<string> OnLog;

        public RealTimeTrajectoryProcessor(double sensitivity, double smoothness, bool useFixedDt = false, double gateDtCapSeconds = 30.0, int maxConsecutiveOutliers = 5)
        {
            _sensitivity = sensitivity;
            _smoothness = smoothness;
            _useFixedDt = useFixedDt;
            _gateDtCapSeconds = gateDtCapSeconds;
            _maxConsecutiveOutliers = maxConsecutiveOutliers;
            _filter = new KFORFilter();
        }

        public FilterResult ProcessPoint(double east, double north, double z, DateTime currentTime)
        {
            InitializeIfNeeded(east, north, z, currentTime);
            
            double dt = CalculateTimeStep(currentTime);
            bool forceOutlier = CalculateDistanceGate(east, north, currentTime);
            _filter.SetForceOutlier(forceOutlier);

            var res = _filter.Step(east, north, z, dt);
            HandleOutlierAndReset(res, east, north, z, currentTime);

            _frameCount++;
            return res;
        }

        public FilterResult ProcessPoint(double east, double north, double z, double slantD, DateTime currentTime)
        {
            InitializeIfNeeded(east, north, z, currentTime);
            
            double dt = CalculateTimeStep(currentTime);
            bool forceOutlier = CalculateDistanceGate(east, north, currentTime);
            _filter.SetForceOutlier(forceOutlier);

            var res = _filter.Step(east, north, z, slantD, dt);
            HandleOutlierAndReset(res, east, north, z, currentTime);

            _frameCount++;
            return res;
        }

        private void InitializeIfNeeded(double east, double north, double z, DateTime currentTime)
        {
            if (_frameCount == 0)
            {
                _filter.Init(east, north, z, _sensitivity, _smoothness);
                _maxSpeed = _filter.MaxSpeedThreshold;
                _lastTime = currentTime;
                _lastValidTime = currentTime;
                _lastValidMeas[0] = east;
                _lastValidMeas[1] = north;
                _lastValidMeas[2] = z;
            }
        }

        private double CalculateTimeStep(DateTime currentTime)
        {
            double dt = _defaultDt;
            if (!_useFixedDt && _frameCount > 0)
            {
                var diff = (currentTime - _lastTime).TotalSeconds;
                dt = diff > 0 ? diff : _defaultDt;
                _lastTime = currentTime;
            }
            return dt;
        }

        private bool CalculateDistanceGate(double east, double north, DateTime currentTime)
        {
            double dxLast = east - _lastValidMeas[0];
            double dyLast = north - _lastValidMeas[1];
            double distToLast = Math.Sqrt(dxLast * dxLast + dyLast * dyLast);
            
            double dtToLast = (_frameCount == 0) ? _defaultDt : (currentTime - _lastValidTime).TotalSeconds;
            if (dtToLast <= 0) dtToLast = _defaultDt;
            if (dtToLast > _gateDtCapSeconds) dtToLast = _gateDtCapSeconds;
            
            double dynamicLimit = _maxSpeed * dtToLast;
            return distToLast > dynamicLimit;
        }

        private void HandleOutlierAndReset(FilterResult res, double east, double north, double z, DateTime currentTime)
        {
            if (res.IsOutlier)
            {
                _consecutiveOutliers++;
                if (_consecutiveOutliers >= _maxConsecutiveOutliers)
                {
                    ResetFilter(res, east, north, z, currentTime);
                }
            }
            else
            {
                _consecutiveOutliers = 0;
                UpdateValidMeasurement(east, north, z, currentTime);
            }
        }

        private void ResetFilter(FilterResult res, double east, double north, double z, DateTime currentTime)
        {
            OnLog?.Invoke($"Frame {_frameCount + 1}: Track lost. Resetting filter.");

            _filter.Init(east, north, z, _sensitivity, _smoothness);
            _maxSpeed = _filter.MaxSpeedThreshold;

            res.XEast = east;
            res.YNorth = north;
            res.ZDeep = z;
            res.IsOutlier = false;
            res.Sigma = Math.Sqrt(300.0);

            _consecutiveOutliers = 0;
            UpdateValidMeasurement(east, north, z, currentTime);
        }

        private void UpdateValidMeasurement(double east, double north, double z, DateTime currentTime)
        {
            _lastValidMeas[0] = east;
            _lastValidMeas[1] = north;
            _lastValidMeas[2] = z;
            _lastValidTime = currentTime;
        }

        public void Reset()
        {
            _frameCount = 0;
            _consecutiveOutliers = 0;
            _lastTime = DateTime.MinValue;
        }
    }
}