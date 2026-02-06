using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace csharp_port
{
    class TestPrecision
    {
        static void Main(string[] args)
        {
            Console.WriteLine("测试UIKalmanPart与MATLAB的精度差异");

            // 读取一个测试行
            string testFile = @"D:\Polyspace\Works\KF(XYZ)\data\fieldtest2025727_14.csv";
            string[] lines = File.ReadAllLines(testFile);

            // 跳过标题行，取第36行（索引35）
            if (lines.Length > 35)
            {
                string line36 = lines[35];
                Console.WriteLine($"第36行原始数据: {line36}");

                string[] parts = line36.Split(',');

                // 检查关键列的值
                if (parts.Length >= 15)
                {
                    // MATLAB Y_filt (第6列)
                    string matlabY = parts[6];
                    // C# Y_filt (第11列)
                    string csharpY = parts[11];

                    Console.WriteLine($"MATLAB Y_filt: {matlabY}");
                    Console.WriteLine($"C# Y_filt: {csharpY}");

                    double matlabVal = double.Parse(matlabY);
                    double csharpVal = double.Parse(csharpY);

                    Console.WriteLine($"MATLAB 数值: {matlabVal}");
                    Console.WriteLine($"C# 数值: {csharpVal}");
                    Console.WriteLine($"绝对差异: {Math.Abs(matlabVal - csharpVal):E15}");
                }
            }

            // 测试相同的算法运行
            TestFilterAlgorithm();
        }

        static void TestFilterAlgorithm()
        {
            Console.WriteLine("\n=== 测试Filter算法 ===");

            // 使用与MATLAB相同的初始条件
            double initialX = 252915.262;
            double initialY = 3999984.548;
            double initialZ = 200;

            // 创建两个filter实例
            KFORFilter filter1 = new KFORFilter();
            KFORFilter filter2 = new KFORFilter();

            // 使用相同的参数初始化
            filter1.Init(initialX, initialY, initialZ, 5.0, 3.0);
            filter2.Init(initialX, initialY, initialZ, 5.0, 3.0);

            // 模拟一个测量值
            double zX = 252915.270550978;
            double zY = 3999984.49716294;
            double zZ = 200;

            // 运行一步滤波
            var result1 = filter1.Step(zX, zY, zZ, 12.0);  // dt = 12秒

            Console.WriteLine($"Filter结果 - Y: {result1.Y}");
            Console.WriteLine($"Filter结果 - Sigma: {result1.Sigma}");
        }
    }
}