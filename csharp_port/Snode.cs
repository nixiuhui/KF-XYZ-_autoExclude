using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace csharp_port
{
    public class Snode
    {
        private RealTimeTrajectoryProcessor _usblFilter;
        public DateTime kalmanFilterProcessItemTime = DateTime.MinValue;

        /// <summary>
        /// 1.每次新定位的开始都要执行复位
        /// 2.每次更新_itemBeaconInfo都有检查参数，有变化就复位
        /// </summary>
        public void ResetFilterByNewBeaconInfo(BeaconInfo value)
        {
            // 先取消旧订阅
            if (_usblFilter != null)
            {
                _usblFilter.OnLog -= OnUsblFilterLog;  
            }

            if (value != null && value.IsFilterOpen == "Yes")
            {
                double smoothness = 1.0;
                double sensitivity = 1.0;

                if (value != null && value.IsFilterOpen == "Yes")
                {
                    // Safe parsing with default fallbacks
                    if (!double.TryParse(value.SmoothnessFactor, out smoothness)) smoothness = 1.0;
                    if (!double.TryParse(value.OutlierSensitivity, out sensitivity)) sensitivity = 1.0;

                    // Clamp values to valid ranges (0.1 - 5.0) as per KforEkfFilter requirements
                    smoothness = Math.Max(0.1, Math.Min(5.0, smoothness));
                    sensitivity = Math.Max(0.1, Math.Min(5.0, sensitivity));
                }

                _usblFilter = new RealTimeTrajectoryProcessor(sensitivity, smoothness);
                _usblFilter.OnLog += OnUsblFilterLog;// 重新订阅

                _usblFilter.Reset();
                //LogHelper.WriteInfo($"{TypeSN}: Filter Initialized! Sensitivity:{sensitivity},Smoothness:{smoothness}.");
            }
            else
            {
                _usblFilter = null; // 关闭滤波
            }
        }

        /// <summary>
        /// </summary>
        /// <param name="itemClassURCWRangeInfo"></param>
        /// <returns></returns>
        public FilterResult? DoKalmanFilter(ClassURCWRangeInfo itemClassURCWRangeInfo)
        {
            // 先检查全局卡尔曼总开关，再检查单个信标的卡尔曼开关
            //if (!ClassCommonData.IsKalmanFilterPermissionEnabled())
            //    return null;

            //if (itemBeaconInfo.IsFilterOpen != "Yes")
            //    return null;

            if (_usblFilter != null)
            {
                try
                {
                    // 执行滤波
                    var filteredPos = _usblFilter.ProcessPoint(itemClassURCWRangeInfo.beaconEastUTM, itemClassURCWRangeInfo.beaconNorthUTM,
                        itemClassURCWRangeInfo.beaconDownUTM, itemClassURCWRangeInfo.dateTime);
                    return filteredPos;
                }
                catch (Exception)
                {
                    //LogHelper.WriteError($"滤波器处理异常: {ex.Message}", ex);
                    return null;
                }
            }
            else
            {
                //LogHelper.WriteError("滤波器为空", null);
                return null;
            }
        }

        private void OnUsblFilterLog(string msg)
        {
            //LogHelper.WriteInfo($"USBL Filter: {msg}");
        }
    }
}
