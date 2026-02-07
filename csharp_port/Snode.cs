using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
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
                string configPath = "algorithm_settings.txt";
                string checkDir = Directory.GetCurrentDirectory();
                for (int i = 0; i < 5; i++)
                {
                    string potential = Path.Combine(checkDir, "algorithm_settings.txt");
                    if (File.Exists(potential)) { configPath = potential; break; }
                    DirectoryInfo parent = Directory.GetParent(checkDir);
                    if (parent == null) break;
                    checkDir = parent.FullName;
                }
                var cfg = AlgorithmConfig.Load(configPath);
                _usblFilter = new RealTimeTrajectoryProcessor(cfg.max_allowed_speed, cfg.smoothness_factor, false, cfg.dt_cap_seconds, cfg.max_consecutive_outliers);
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
                    double s = itemClassURCWRangeInfo.slantRangeValue;
                    FilterResult filteredPos;
                    if (!double.IsNaN(s) && s > 0)
                    {
                        filteredPos = _usblFilter.ProcessPoint(
                            itemClassURCWRangeInfo.beaconEastUTM,
                            itemClassURCWRangeInfo.beaconNorthUTM,
                            itemClassURCWRangeInfo.beaconDownUTM,
                            s,
                            itemClassURCWRangeInfo.dateTime
                        );
                    }
                    else
                    {
                        filteredPos = _usblFilter.ProcessPoint(
                            itemClassURCWRangeInfo.beaconEastUTM,
                            itemClassURCWRangeInfo.beaconNorthUTM,
                            itemClassURCWRangeInfo.beaconDownUTM,
                            itemClassURCWRangeInfo.dateTime
                        );
                    }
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
