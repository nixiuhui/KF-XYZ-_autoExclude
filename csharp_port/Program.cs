using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace csharp_port
{
    class AlgorithmConfig
    {
        public double smoothness_factor { get; set; } = 1.0;
        public double max_allowed_speed { get; set; } = 1.0;
        public int max_consecutive_outliers { get; set; } = 5;
        public double dt_cap_seconds { get; set; } = 30.0;

        public static AlgorithmConfig Load(string filePath)
        {
            var config = new AlgorithmConfig();
            if (!File.Exists(filePath))
            {
                Console.WriteLine($"Config file not found: {filePath}. Using defaults.");
                return config;
            }

            try
            {
                foreach (var line in File.ReadAllLines(filePath))
                {
                    string l = line.Trim();
                    if (string.IsNullOrEmpty(l) || l.StartsWith("%")) continue;

                    var parts = l.Split(':');
                    if (parts.Length >= 2)
                    {
                        string key = parts[0].Trim();
                        string valStr = parts[1].Trim();
                        if (double.TryParse(valStr, NumberStyles.Any, CultureInfo.InvariantCulture, out double val))
                        {
                            if (key == "smoothness_factor") config.smoothness_factor = val;
                            else if (key == "max_allowed_speed") config.max_allowed_speed = val;
                            else if (key == "max_consecutive_outliers") config.max_consecutive_outliers = Math.Max(1, (int)Math.Round(val));
                            else if (key == "dt_cap_seconds") config.dt_cap_seconds = val;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error reading config: {ex.Message}. Using defaults.");
            }

            // Validate
            if (config.smoothness_factor < 0.1 || config.smoothness_factor > 10.0)
                Console.WriteLine($"Warning: SmoothnessFactor {config.smoothness_factor:F2} out of typical range.");
            if (config.max_allowed_speed < 0.1 || config.max_allowed_speed > 10.0)
                Console.WriteLine($"Warning: MaxAllowedSpeed {config.max_allowed_speed:F2} out of typical range.");

            return config;
        }
    }

    internal class Program
    {
        static void Main(string[] args)
        {
            Console.WriteLine("=== USBL Data Processing - C# Port ===");
            Console.WriteLine();

            try
            {
                // Locate Data Directory
            string currentDir = Directory.GetCurrentDirectory();
            string dataDir = null;
            string checkDir = currentDir;

            // Try up to 5 levels up
            for (int i = 0; i < 5; i++)
            {
                string potentialData = Path.Combine(checkDir, "data");
                if (Directory.Exists(potentialData))
                {
                    dataDir = potentialData;
                    break;
                }

                DirectoryInfo parent = Directory.GetParent(checkDir);
                if (parent == null) break;
                checkDir = parent.FullName;
            }

            // Load Configuration
            string configPath = "algorithm_settings.txt";
            if (dataDir != null)
            {
                configPath = Path.Combine(Directory.GetParent(dataDir).FullName, "algorithm_settings.txt");
            }
            else
            {
                checkDir = currentDir;
                for (int i = 0; i < 5; i++)
                {
                    string potentialConfig = Path.Combine(checkDir, "algorithm_settings.txt");
                    if (File.Exists(potentialConfig))
                    {
                        configPath = potentialConfig;
                        break;
                    }
                    DirectoryInfo parent = Directory.GetParent(checkDir);
                    if (parent == null) break;
                    checkDir = parent.FullName;
                }
            }

            AlgorithmConfig config = AlgorithmConfig.Load(configPath);

            List<string> files = new List<string>();
            if (dataDir != null && Directory.Exists(dataDir))
            {
                files.AddRange(Directory.GetFiles(dataDir, "*.csv"));
            }
            else
            {
                Console.WriteLine("Warning: 'data' directory not found via relative search.");
            }
            files = files.Distinct().ToList();

            if (files.Count == 0)
            {
                Console.WriteLine("No *.csv files found in data directory.");
                return;
            }

            double maxAllowedSpeed = config.max_allowed_speed;
            double smoothnessFactor = config.smoothness_factor;
            int maxConsecutiveOutliers = config.max_consecutive_outliers;
            double dtGateCapSeconds = config.dt_cap_seconds;

            Console.WriteLine($"Processing {files.Count} CSV file(s)...");
            Console.WriteLine();

            int successCount = 0;
            int errorCount = 0;

            foreach (var file in files)
            {
                string fileName = Path.GetFileName(file);
                try
                {
                    ProcessFile(file, maxAllowedSpeed, smoothnessFactor, maxConsecutiveOutliers, dtGateCapSeconds);
                    successCount++;
                    Console.WriteLine($"[OK] Processed: {fileName}");
                }
                catch (Exception ex)
                {
                    errorCount++;
                    Console.WriteLine($"[ERROR] Failed to process: {fileName}");
                    Console.WriteLine($"[ERROR] {ex.GetType().Name}: {ex.Message}");
                }
            }

            Console.WriteLine();
            Console.WriteLine("=== Processing Complete ===");
            Console.WriteLine($"Total files: {files.Count}");
            Console.WriteLine($"Success: {successCount}");
            Console.WriteLine($"Errors: {errorCount}");
            Console.WriteLine();
            if (Environment.UserInteractive && !Console.IsInputRedirected)
            {
                Console.WriteLine("Press any key to exit...");
                Console.ReadKey();
            }
        }
            catch (Exception ex)
            {
                Console.WriteLine();
                Console.WriteLine($"[ERROR] Fatal error in main process: {ex.Message}");
                if (Environment.UserInteractive && !Console.IsInputRedirected)
                {
                    Console.WriteLine("[ERROR] Press any key to exit...");
                    Console.ReadKey();
                }
            }
        }

        static void ProcessFile(string filePath, double maxAllowedSpeed, double smoothness, int maxConsecutiveOutliers, double dtGateCapSeconds)
        {
            string fileName = Path.GetFileName(filePath);

            // Read all lines
                string[] lines = File.ReadAllLines(filePath);
                if (lines.Length < 2)
                {
                    throw new Exception($"File has insufficient data lines ({lines.Length})");
                }

                // Parse Header
                string header = lines[0];
                string[] headers = header.Split(',');

            // Identify columns
            int timeIdx = -1, xIdx = -1, yIdx = -1, zIdx = -1, slantIdx = -1;

            for (int i = 0; i < headers.Length; i++)
            {
                string h = headers[i].Trim().ToLower();
                if (h.Contains("time")) timeIdx = i;
                else if (h == "x") xIdx = i;
                else if (h == "y") yIdx = i;
                else if (h == "z") zIdx = i;
                else if (h.Contains("slant") || h.Contains("range")) slantIdx = i;
            }

            // Fallback indices if not found
            if (timeIdx == -1) timeIdx = 0;
            if (xIdx == -1) xIdx = 1;
            if (yIdx == -1) yIdx = 2;
            if (zIdx == -1) zIdx = 3;

            // Parse Data
            List<DataPoint> data = new List<DataPoint>();
            List<DateTime> timeVals = new List<DateTime>();

            for (int i = 1; i < lines.Length; i++)
            {
                string line = lines[i];
                if (string.IsNullOrWhiteSpace(line)) continue;

                string[] parts = line.Split(',');
                if (parts.Length <= Math.Max(xIdx, Math.Max(yIdx, zIdx))) continue;

                // Parse Time
                DateTime t;
                string tStr = parts[timeIdx].Trim();

                if (!ParseTime(tStr, out t))
                {
                    Console.WriteLine($"Warning: Failed to parse time on line {i + 1}: {tStr}");
                    t = DateTime.MinValue;
                }
                timeVals.Add(t);

                // Parse Coordinates - CRITICAL: Use InvariantCulture to match original
                double x, y, z;
                double.TryParse(parts[xIdx], NumberStyles.Any, CultureInfo.InvariantCulture, out x);
                double.TryParse(parts[yIdx], NumberStyles.Any, CultureInfo.InvariantCulture, out y);
                double.TryParse(parts[zIdx], NumberStyles.Any, CultureInfo.InvariantCulture, out z);

                // Parse SlantD
                double s = 0;
                if (slantIdx != -1 && slantIdx < parts.Length)
                {
                    double.TryParse(parts[slantIdx], NumberStyles.Any, CultureInfo.InvariantCulture, out s);
                }

                // Fallback SlantD
                if (s <= 0) s = Math.Sqrt(x * x + y * y + z * z);

                data.Add(new DataPoint { Time = t, X = x, Y = y, Z = z, SlantD = s, OriginalLine = line });
            }

            if (data.Count == 0) return;

            // DT Heuristic
            bool useFixedDt = false;
            double defaultDt = 10.0;

            int zeroDiffCount = 0;
            for (int i = 1; i < timeVals.Count; i++)
            {
                if ((timeVals[i] - timeVals[i - 1]).TotalSeconds == 0)
                    zeroDiffCount++;
            }

            double zeroDiffRatio = (double)zeroDiffCount / (timeVals.Count - 1);
            if (zeroDiffRatio > 0.5)
            {
                Console.WriteLine("Warning: Timestamp resolution appears low (mostly 0s). Using fixed dt = 1.0s.");
                useFixedDt = true;
            }

            // Processing Loop
            List<double> outX = new List<double>();
            List<double> outY = new List<double>();
            List<double> outZ = new List<double>();
            List<bool> outIsOutlier = new List<bool>();
            List<double> outSigma = new List<double>();
            List<double> distArr = new List<double>();
            List<double> dmaxArr = new List<double>();
            List<int> lastIdxArr = new List<int>();
            List<int> traceIdArr = new List<int>();

            // Initialize Filter
            KFORFilter filter = new KFORFilter();
            filter.Init(data[0].X, data[0].Y, data[0].Z, maxAllowedSpeed, smoothness);

            int consecutiveOutliers = 0;
            int currentTraceId = 0;
            double[] lastValidMeas = new double[] { data[0].X, data[0].Y, data[0].Z };
            int lastValidIdxCurrent = 0;

            for (int k = 0; k < data.Count; k++)
            {
                // Calculate DT
                double dt = defaultDt;
                if (k > 0 && !useFixedDt)
                {
                    dt = (data[k].Time - data[k - 1].Time).TotalSeconds;
                    if (dt <= 0) dt = defaultDt;
                }

                // Pre-step gating: distance to last valid, dynamic limit with dt_to_last capped
                double dxLast = data[k].X - lastValidMeas[0];
                double dyLast = data[k].Y - lastValidMeas[1];
                double distToLast = Math.Sqrt(dxLast * dxLast + dyLast * dyLast);
                double dtToLast = (data[k].Time - data[lastValidIdxCurrent].Time).TotalSeconds;
                if (dtToLast <= 0) dtToLast = defaultDt;
                if (dtToLast > dtGateCapSeconds) dtToLast = dtGateCapSeconds;
                double dynamicLimit = maxAllowedSpeed * dtToLast;
                distArr.Add(distToLast);
                dmaxArr.Add(dynamicLimit);
                lastIdxArr.Add(lastValidIdxCurrent + 1);
                bool forceOutlier = distToLast > dynamicLimit;
                filter.SetForceOutlier(forceOutlier);

                // Step
                FilterResult res = filter.Step(data[k].X, data[k].Y, data[k].Z, data[k].SlantD, dt);

                // Track Loss / Reset Logic
                if (res.IsOutlier)
                {
                    consecutiveOutliers++;
                    if (consecutiveOutliers >= maxConsecutiveOutliers)
                    {
                        // Reset
                        filter.Init(data[k].X, data[k].Y, data[k].Z, maxAllowedSpeed, smoothness);

                        // Output is measurement
                        res.X = data[k].X;
                        res.Y = data[k].Y;
                        res.Z = data[k].Z;
                        res.IsOutlier = false;
                        res.Sigma = Math.Sqrt(300.0);

                        consecutiveOutliers = 0;
                        currentTraceId++;
                        lastValidMeas[0] = data[k].X; lastValidMeas[1] = data[k].Y; lastValidMeas[2] = data[k].Z;
                        lastValidIdxCurrent = k;
                    }
                }
                else
                {
                    consecutiveOutliers = 0;
                    lastValidMeas[0] = data[k].X; lastValidMeas[1] = data[k].Y; lastValidMeas[2] = data[k].Z;
                    lastValidIdxCurrent = k;
                }

                outX.Add(res.X);
                outY.Add(res.Y);
                outZ.Add(res.Z);
                outIsOutlier.Add(res.IsOutlier);
                outSigma.Add(res.Sigma);
                traceIdArr.Add(currentTraceId);
            }

            // Write Output
            List<string> outLines = new List<string>();

            // Header Cleaning: remove only previous C_* columns and underscore legacy fields
            List<int> indicesToKeep = new List<int>();
            List<string> cleanHeaders = new List<string>();
            string[] prefixes = new string[] { "C_" };
            for (int i = 0; i < headers.Length; i++)
            {
                string h = headers[i].Trim();
                bool isResult = false;
                foreach (var pref in prefixes)
                {
                    if (h.StartsWith(pref, StringComparison.OrdinalIgnoreCase)) { isResult = true; break; }
                }
                if (isResult) continue;
                indicesToKeep.Add(i);
                cleanHeaders.Add(h);
            }
            // Find insert index: right after MATLAB's sigma column if present; else after SlantD; else at end
            int insertIdx = cleanHeaders.FindIndex(x => string.Equals(x.Trim(), "sigma", StringComparison.OrdinalIgnoreCase));
            if (insertIdx != -1) insertIdx += 1;
            if (insertIdx == -1 && slantIdx != -1 && slantIdx < headers.Length)
            {
                string slantName = headers[slantIdx].Trim();
                insertIdx = cleanHeaders.FindIndex(x => string.Equals(x.Trim(), slantName, StringComparison.OrdinalIgnoreCase));
                if (insertIdx != -1) insertIdx += 1;
            }
            if (insertIdx == -1) insertIdx = cleanHeaders.Count;
            string[] insertedCols = new string[] { "C_X_filt", "C_Y_filt", "C_Z_filt", "C_Is_Outlier", "C_sigma" };
            List<string> newHeaders = new List<string>(cleanHeaders);
            newHeaders.InsertRange(insertIdx, insertedCols);
            outLines.Add(string.Join(",", newHeaders));

            for (int i = 0; i < data.Count; i++)
            {
                // Reconstruct base parts (cleaned) and insert results
                string[] origParts = data[i].OriginalLine.Split(',');
                List<string> baseParts = new List<string>();
                foreach (int idx in indicesToKeep)
                {
                    baseParts.Add(idx < origParts.Length ? origParts[idx] : "");
                }
                string xfStr = Math.Round(outX[i], 1).ToString("F1", CultureInfo.InvariantCulture);
                string yfStr = Math.Round(outY[i], 1).ToString("F1", CultureInfo.InvariantCulture);
                string zfStr = Math.Round(outZ[i], 1).ToString("F1", CultureInfo.InvariantCulture);
                string outlierStr = outIsOutlier[i] ? "1" : "0";
                string sigmaStr = Math.Round(outSigma[i], 1).ToString("F1", CultureInfo.InvariantCulture);
                var insertVals = new List<string> { xfStr, yfStr, zfStr, outlierStr, sigmaStr };
                int insertIdxLine = insertIdx;
                if (insertIdxLine > baseParts.Count) insertIdxLine = baseParts.Count;
                baseParts.InsertRange(insertIdxLine, insertVals);
                outLines.Add(string.Join(",", baseParts));
            }
            
            File.WriteAllLines(filePath, outLines);
        }

        static bool ParseTime(string tStr, out DateTime t)
        {
            // Try formats with seconds first
            string[] formats = {
                "yyyy/MM/dd HH:mm:ss",
                "yyyy-MM-dd HH:mm:ss",
                "dd/MM/yyyy HH:mm:ss",
                "yyyy/MM/dd HH:mm",
                "yyyy-MM-dd HH:mm"
            };

            if (DateTime.TryParseExact(tStr, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out t))
                return true;

            // Fallback
            return DateTime.TryParse(tStr, out t);
        }

        struct DataPoint
        {
            public DateTime Time;
            public double X, Y, Z;
            public double SlantD;
            public string OriginalLine;
        }
    }
}
