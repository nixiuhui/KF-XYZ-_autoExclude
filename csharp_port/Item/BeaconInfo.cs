namespace csharp_port
{
    public class BeaconInfo
    {
        /// <summary>
        /// 应答器类型
        /// </summary>
        public string Type
        {
            get;
            set;
        }

        /// <summary>
        /// 序列号
        /// </summary>
        public string SerialNumber
        {
            get;
            set;
        }





        /// <summary>
        ///名称
        /// </summary>
        public string Name
        {
            get;
            set;
        }



        /// <summary>
        ///工作模式，eg simulated
        /// </summary>
        public string Mode
        {
            get;
            set;
        }

        /// <summary>
        ///最大通信距离
        /// </summary>
        public string MaxDistance
        {
            get;
            set;
        }

        public string CommandType
        {
            get;
            set;
        } = "ATR";

        /// <summary>
        /// 设置询问间隔=WantedIntRate*100ms
        /// </summary>
        public string WantedIntRate
        {
            get;
            set;
        } = "10";

        /// <summary>
        /// 警告阈值：预期等待时间（例如 5s）
        /// </summary>
        public string WarningSeconds
        {
            get;
            set;
        } = "10";

        /// <summary>
        /// 报警阈值：2倍预期时间（例如 10s）
        /// </summary>
        public string AlarmSeconds
        {
            get;
            set;
        } = "20";


        /// <summary>
        ///状态： 是否在使用中（toolstrip列表显示）
        /// </summary>
        public string InUse
        {
            get;
            set;
        }

        /// <summary>
        ///是否激活，激活则工具栏中显示按下，地图和详细信息panel 中显示
        /// </summary>
        public string IsActivated
        {
            get;
            set;
        }
        //===========通讯=============


        /// <summary>
        ///电量
        /// </summary>
        public string Power
        {
            get;
            set;
        }

        /// <summary>
        ///深度
        /// </summary>
        public string DeepFromSensor
        {
            get;
            set;
        }


        /// <summary>
        ///信道
        /// </summary>
        public string Channel
        {
            get;
            set;
        }


        //===========卡尔曼滤波 =============

        /// <summary>
        /// 是否开启卡尔曼滤波 (Yes/No)
        /// </summary>
        public string IsFilterOpen
        {
            get;
            set;
        } = "No";

        /// <summary>
        /// 平滑因子
        /// </summary>
        public string SmoothnessFactor
        {
            get;
            set;
        }

        /// <summary>
        /// 野值灵敏度
        /// </summary>
        public string OutlierSensitivity
        {
            get;
            set;
        }

        //===========历史数据显示 =============

        /// <summary>
        /// 是否显示原始数据
        /// </summary>
        public string IsShowRawData
        {
            get;
            set;
        } = "Yes";

        /// <summary>
        /// 是否显示滤波后数据
        /// </summary>
        public string IsShowFilteredData
        {
            get;
            set;
        } = "Yes";

        /// <summary>
        /// 是否显示历史轨迹
        /// </summary>
        public string IsShowTrackHistory
        {
            get;
            set;
        } = "Yes";

        //=========================颜色形状=========================


        //===========地理坐标显示(LatLon) =============

        /// <summary>
        /// 地理坐标原始点颜色
        /// </summary>
        public string LatLonRawColor
        {
            get;
            set;
        } = "DarkGreen";


        /// <summary>
        /// 地理坐标原始点形状
        /// ScottPlot Marker Shape (e.g., FilledCircle, FilledSquare)
        /// </summary>
        public string LatLonRawShape
        {
            get;
            set;
        } = "Cross";


        /// <summary>
        /// 滤波后点颜色
        /// </summary>
        public string LatLonFilteredColor
        {
            get;
            set;
        } = "Blue";

        /// <summary>
        /// 滤波后点形状
        /// </summary>
        public string LatLonFilteredShape
        {
            get;
            set;
        } = "Cross";

        //===========斜距数据显示(SDA) =============
        /// <summary>
        /// 原始点颜色
        /// </summary>
        public string SDARawColor
        {
            get;
            set;
        } = "Orange";

        /// <summary>
        /// 原始点形状
        /// </summary>
        public string SDARawShape
        {
            get;
            set;
        } = "Cross";

        /// <summary>
        /// 滤波后点颜色
        /// </summary>
        public string SDAFilteredColor
        {
            get;
            set;
        } = "Red";

        /// <summary>
        /// 滤波后点形状
        /// </summary>
        public string SDAFilteredShape
        {
            get;
            set;
        } = "Cross";


    }
}