using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;


namespace csharp_port
{
    public class RealTimeTrajectoryProcessor
    {
        /// <summary>
        /// 卡尔曼滤波器实例，用于执行轨迹的状态估计（位置与速度）。
        /// </summary>
        private KFORFilter _filter;

        /// <summary>
        /// 用户指定的灵敏度参数，影响过程噪声协方差（Q 矩阵）。
        /// 值越大，滤波器对新测量值响应越快，但输出可能更抖动。
        /// </summary>
        private readonly double _sensitivity;

        /// <summary>
        /// 用户指定的平滑度参数，影响观测噪声协方差（R 矩阵）。
        /// 值越大，滤波器越信任模型预测，输出更平滑但可能滞后。
        /// </summary>
        private readonly double _smoothness;
        private readonly double _gateDtCapSeconds;

        /// <summary>
        /// 默认时间步长（单位：秒），在无法计算有效时间间隔时使用。
        /// 例如当时间戳无效或启用固定时间步长模式时。
        /// </summary>
        private readonly double _defaultDt = 10.0;

        /// <summary>
        /// 指示是否使用固定时间步长（<see cref="_defaultDt"/>）而非从时间戳计算 dt。
        /// 当输入时间戳分辨率不足（如全为整数）时应设为 <see langword="true"/>。
        /// </summary>
        private bool _useFixedDt;

        /// <summary>
        /// 上一帧数据的时间戳，用于计算当前帧与上一帧之间的真实时间间隔（dt）。
        /// 仅在 <see cref="_useFixedDt"/> 为 <see langword="false"/> 时使用。
        /// </summary>
        private DateTime _lastTime = DateTime.MinValue;

        /// <summary>
        /// 已处理的数据帧计数器，从 0 开始递增。
        /// </summary>
        private int _frameCount = 0;

        /// <summary>
        /// 当前连续被判定为异常点（outlier）的帧数。
        /// 当该值超过 <see cref="_maxConsecutiveOutliers"/> 时，触发滤波器重置。
        /// </summary>
        private int _consecutiveOutliers = 0;

        /// <summary>
        /// 允许的最大连续异常点数量（默认为 5 帧）。
        /// 超过后认为目标跟踪丢失，将使用当前测量值重新初始化滤波器。
        /// </summary>
        private readonly int _maxConsecutiveOutliers;

        /// <summary>
        /// 速度门限（m/s），用于计算动态Dmax
        /// </summary>
        private double _maxSpeed;

        /// <summary>
        /// 上一有效测量的时间与坐标（用于XY距离与dt_to_last）
        /// </summary>
        private DateTime _lastValidTime = DateTime.MinValue;
        private double[] _lastValidMeas = new double[3];


        // 可选：事件回调（用于推送结果）
        public event Action<string> OnLog;

        /// <summary>
        /// 初始化实时处理器
        /// </summary>
        /// <param name="sensitivity">灵敏度</param>
        /// <param name="smoothness">平滑度</param>
        /// <param name="useFixedDt">是否使用固定时间步长</param>
        public RealTimeTrajectoryProcessor(double sensitivity, double smoothness, bool useFixedDt = false, double gateDtCapSeconds = 30.0, int maxConsecutiveOutliers = 5)
        {
            _sensitivity = sensitivity;
            _smoothness = smoothness;
            _useFixedDt = useFixedDt;
            _gateDtCapSeconds = gateDtCapSeconds;
            _maxConsecutiveOutliers = maxConsecutiveOutliers;
            _filter = new KFORFilter();
        }

        /// <summary>
        /// 处理一个新的3D点（实时入口）
        /// </summary>
        /// <param name="east">X坐标 East</param>
        /// <param name="north">Y坐标 North</param>
        /// <param name="z">Z坐标</param>
        /// <param name="currentTime">当前时间戳（若 useFixedDt=true，可传任意值）</param>
        /// <returns>滤波结果</returns>
        public FilterResult ProcessPoint(double east, double north, double z, DateTime currentTime)
        {
            // Backward-compatible path: slantD derived from coordinates
            // 首帧：初始化滤波器
            if (_frameCount == 0)
            {
                _filter.Init(east, north, z, _sensitivity, _smoothness);
            _maxSpeed = _filter.MaxSpeedThreshold;
                _lastTime = currentTime;
            _lastValidTime = currentTime;
            _lastValidMeas[0] = east; _lastValidMeas[1] = north; _lastValidMeas[2] = z;
            }

            // 计算 dt
            double dt = _defaultDt;
            if (!_useFixedDt && _frameCount > 0)
            {
                var diff = (currentTime - _lastTime).TotalSeconds;
                dt = diff > 0 ? diff : _defaultDt;
                _lastTime = currentTime;
            }

        // 预步距门限：与上一有效点的XY距离，Dmax=maxSpeed*min(dt_to_last,30s)
        double dxLast = east - _lastValidMeas[0];
        double dyLast = north - _lastValidMeas[1];
        double distToLast = Math.Sqrt(dxLast * dxLast + dyLast * dyLast);
        double dtToLast = (_frameCount == 0) ? _defaultDt : (currentTime - _lastValidTime).TotalSeconds;
        if (dtToLast <= 0) dtToLast = _defaultDt;
        if (dtToLast > _gateDtCapSeconds) dtToLast = _gateDtCapSeconds;
        double dynamicLimit = _maxSpeed * dtToLast;
        bool forceOutlier = distToLast > dynamicLimit;
        _filter.SetForceOutlier(forceOutlier);

            // 执行滤波
        var res = _filter.Step(east, north, z, dt);

            // 异常与重置逻辑
            if (res.IsOutlier)
            {
                _consecutiveOutliers++;
                if (_consecutiveOutliers >= _maxConsecutiveOutliers)
                {
                    OnLog?.Invoke($"Frame {_frameCount + 1}: Track lost. Resetting filter.");

                    // 重置滤波器
                    _filter.Init(east, north, z, _sensitivity, _smoothness);
                    _maxSpeed = _filter.MaxSpeedThreshold;

                    // 强制输出为当前测量
                    res.XEast = east;
                    res.YNorth = north;
                    res.ZDeep = z;
                    res.IsOutlier = false;
                    res.Sigma = Math.Sqrt(300.0); // 对应 P = 100*I

                    _consecutiveOutliers = 0;
                    _lastValidMeas[0] = east; _lastValidMeas[1] = north; _lastValidMeas[2] = z;
                    _lastValidTime = currentTime;
                }
            }
            else
            {
                _consecutiveOutliers = 0;
                _lastValidMeas[0] = east; _lastValidMeas[1] = north; _lastValidMeas[2] = z;
                _lastValidTime = currentTime;
            }

            _frameCount++;

            return res;
        }

        /// <summary>
        /// Process one 3D point with external slant range input
        /// </summary>
        /// <param name="east">X coordinate (East)</param>
        /// <param name="north">Y coordinate (North)</param>
        /// <param name="z">Z coordinate</param>
        /// <param name="slantD">External slant range (meters)</param>
        /// <param name="currentTime">Current timestamp</param>
        /// <returns>Filter result</returns>
        public FilterResult ProcessPoint(double east, double north, double z, double slantD, DateTime currentTime)
        {
            // First frame init
            if (_frameCount == 0)
            {
                _filter.Init(east, north, z, _sensitivity, _smoothness);
                _maxSpeed = _filter.MaxSpeedThreshold;
                _lastTime = currentTime;
                _lastValidTime = currentTime;
                _lastValidMeas[0] = east; _lastValidMeas[1] = north; _lastValidMeas[2] = z;
            }

            // Compute dt
            double dt = _defaultDt;
            if (!_useFixedDt && _frameCount > 0)
            {
                var diff = (currentTime - _lastTime).TotalSeconds;
                dt = diff > 0 ? diff : _defaultDt;
                _lastTime = currentTime;
            }

            // Pre-step distance gate
            double dxLast = east - _lastValidMeas[0];
            double dyLast = north - _lastValidMeas[1];
            double distToLast = Math.Sqrt(dxLast * dxLast + dyLast * dyLast);
            double dtToLast = (_frameCount == 0) ? _defaultDt : (currentTime - _lastValidTime).TotalSeconds;
            if (dtToLast <= 0) dtToLast = _defaultDt;
            if (dtToLast > _gateDtCapSeconds) dtToLast = _gateDtCapSeconds;
            double dynamicLimit = _maxSpeed * dtToLast;
            bool forceOutlier = distToLast > dynamicLimit;
            _filter.SetForceOutlier(forceOutlier);

            // Filter step using external slantD
            var res = _filter.Step(east, north, z, slantD, dt);

            // Outlier and reset logic
            if (res.IsOutlier)
            {
                _consecutiveOutliers++;
                if (_consecutiveOutliers >= _maxConsecutiveOutliers)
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
                    _lastValidMeas[0] = east; _lastValidMeas[1] = north; _lastValidMeas[2] = z;
                    _lastValidTime = currentTime;
                }
            }
            else
            {
                _consecutiveOutliers = 0;
                _lastValidMeas[0] = east; _lastValidMeas[1] = north; _lastValidMeas[2] = z;
                _lastValidTime = currentTime;
            }

            _frameCount++;

            return res;
        }

        /// <summary>
        /// 重置整个处理器（如切换新轨迹）
        /// </summary>
        public void Reset()
        {
            _frameCount = 0;              // 下一帧将进入"预热阶段"
            _consecutiveOutliers = 0;     // 清除异常计数
            _lastTime = DateTime.MinValue; // 下一帧将视为"第一帧"（dt 从零开始）
                                           // 注意：_filter 未重建，但下次 ProcessPoint 会自动 Init()
        }
    }
}
