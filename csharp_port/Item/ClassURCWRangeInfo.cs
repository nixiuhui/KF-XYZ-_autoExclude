using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace csharp_port
{

    public class ClassURCWRangeInfo
    {
        //========================原始数据===========================

        public string version;
        /// <summary>
        /// +URCW:range
        /// </summary>
        public string dateTimeStr;
        public DateTime dateTime;
        public string index = "0";
        public string itemType;
        public string itemSerialNumber;

        /// <summary>
        /// 测量得到的斜距
        /// </summary>
        public string slantRangeStr;
        public double slantRangeValue = double.NaN;

        /// <summary>
        /// 时间（往返）
        /// </summary>
        public string doubleEchoTimeMilliSecondStr;
        public double doubleEchoTimeSecondValue = double.NaN;



        /// <summary>
        /// 方位角  目标相对方位角，单位：度
        /// </summary>
        public string targetAzimuthStr;
        public double targetAzimuthValue = double.NaN;

        /// <summary>
        /// 目标俯仰角, 俯仰角 Elevation (deg),USBL输出
        /// </summary>
        public string targetElevationAngleStr;
        /// <summary>
        ///目标俯仰角,USBL输出
        /// </summary>
        public double targetElevationAngleValue = double.NaN;

        /// <summary>
        /// 自身姿态俯仰角
        /// </summary>
        public string selfPitchAngleStr;
        public double selfPitchAngleValue = double.NaN;

        /// <summary>
        /// 自身横滚角
        /// </summary>
        public string selfRollAngleStr;
        public double selfRollAngleValue = double.NaN;

        /// <summary>
        /// 自身Yaw
        /// </summary>
        public string selfYawAngleStr;
        public double selfYawAngleValue = double.NaN;


        /// <summary>
        /// 温度
        /// </summary>
        public string temperatureStr;
        public double temperatureValue = double.NaN;


        /// <summary>
        /// 本地深度传感器
        /// </summary>
        public string deepUSBLRawPressureStr;
        public double deepUSBLValue = double.NaN;

        /// <summary>
        /// 远程深度传感器
        /// </summary>
        public string deepTargetRawPressureStr;
        public double deepTargetValue = double.NaN;

        /// <summary>
        /// 速度 m/s
        /// </summary>
        public string speedStr;
        public double speedValue = double.NaN;


        /// <summary>
        /// 信噪比
        /// </summary>
        public string signalToNoiseRatioStr;
        public double signalToNoiseRatioValue = double.NaN;

        /// <summary>
        /// 整体原始协议帧
        /// </summary>
        public string rawURCWSourceStr;

        //========================声速剖面->得到水平距离===========================
        /// <summary>
        /// 计算得到的距离(姿态校准前)
        /// 1.来自声线校准
        /// 2.无声速剖面数据，来自斜距和深度
        /// 
        /// 数据为double.NAN则证明深度传感器有误，不可信
        /// </summary>
        public double distanceHorizontal = double.NaN;
        /// <summary>
        /// 深度是否可信（深度差<斜距）
        /// </summary>
        public bool isHorizontalAvalible = false;

        public string distanceHorizontalSoundCorrectionInfo;
        public bool isSoundCorrection = false;

        // ================== 姿态安装校准->UTM坐标 ==================
        /// <summary>
        /// 姿态校准后结合GPS的结果，绝对位置，滤波前
        /// </summary>
        public double beaconNorthUTM = double.NaN;
        public double beaconEastUTM = double.NaN;
        public double beaconDownUTM = double.NaN;
        public string calculatedNorthEastDownUTM = null;

        public string infoForCalculateTargetPositionInNed = null;
        public string infoForCalculateTargetPositionInNedSym = null;

        public double eastRelativeBeforeKalman = double.NaN;
        public double northRelativeBeforeKalman = double.NaN;

        // ================== 卡尔曼滤波 ==================

        public string xyzInCartesianCoordinatesRawForTest = null;//用于记录从数据得到的xyz,没有校准滤波
        /// <summary>
        /// 姿态校准转地理坐标系UTM并滤波后的结果，绝对值
        /// </summary>
        public double xNorthUTMFiltered = double.NaN;
        public double yEastUTMFiltered = double.NaN;
        public double zDownUTMFiltered = double.NaN;
        public double sigmaFromFilter = double.NaN;

        public string infoShowNorthEastUTMFiltered = null;

        /// <summary>
        /// 卡尔曼滤波后，得到的相对GPS坐标位置
        /// </summary>
        public double xRelativeInCartesianCoordinatesAfterKalman = double.NaN;
        public double yRelativeInCartesianCoordinatesAfterKalman = double.NaN;

        // ================== 计算经纬度坐标 ==================
        /// <summary>
        /// 根据水平距离/斜距计算的经纬度，用于显示在界面上，绘图还是使用XY
        /// 卡尔曼滤波生效的话，此处为滤波后的经纬度
        /// 无滤波，则是姿态校准后的数据得到的经纬度
        /// </summary>
        public double beaconLon = double.NaN;
        public double beaconLat = double.NaN;

        public string lonTransponderModemStringForShow;//带半球信息，用于显示
        public string latTransponderModemStringForShow;


        // ================== 补充：用于保存和重算的船舶GPS信息 ==================
        public DateTime gpsTimestamp;

        public double gpsLatitude = 0;
        public double gpsLongitude = 0;
        public string gpsPosQuality;
        public string gpsDirQuality;
        public double gpsHeading = 0;
        public string gpsSatellitesMainKSXT = null;
        public int zone;
        public bool northp;

        public string gpsRawStr;

        // ================== 补充：罗盘提供航向 ==================
        public double compassHeading = 0;
    }

}
