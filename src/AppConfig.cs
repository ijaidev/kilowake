using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace PowerGuard
{
    [DataContract]
    public class AppConfig
    {
        [DataMember]
        public bool AutoSleepEnabled { get; set; }

        [DataMember]
        public int BatteryThresholdPercent { get; set; }

        [DataMember]
        public int GracePeriodSeconds { get; set; }

        [DataMember]
        public int PostWakeCooldownSeconds { get; set; }

        [DataMember]
        public bool AutoWakeEnabled { get; set; }

        [DataMember]
        public bool OnlyWakeIfSleptByScript { get; set; }

        [DataMember]
        public bool KeepAwakeOnAC { get; set; }

        [DataMember]
        public bool EnableLogging { get; set; }

        public AppConfig()
        {
            AutoSleepEnabled = true;
            BatteryThresholdPercent = 30;
            GracePeriodSeconds = 10;
            PostWakeCooldownSeconds = 60;
            AutoWakeEnabled = true;
            OnlyWakeIfSleptByScript = false;
            KeepAwakeOnAC = true;
            EnableLogging = true;
        }

        public static string BaseDir
        {
            get { return AppDomain.CurrentDomain.BaseDirectory; }
        }

        public static string ConfigPath
        {
            get { return Path.Combine(BaseDir, "config.json"); }
        }

        public static string LogPath
        {
            get { return Path.Combine(BaseDir, "powerguard.log"); }
        }

        public static string AutoSleepMarkerPath
        {
            get { return Path.Combine(BaseDir, "last-auto-sleep.txt"); }
        }

        public static AppConfig Load()
        {
            AppConfig defaults = new AppConfig();
            try
            {
                if (!File.Exists(ConfigPath))
                {
                    defaults.Save();
                    return defaults;
                }

                string json = File.ReadAllText(ConfigPath, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(json))
                {
                    return defaults;
                }

                DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(AppConfig));
                using (MemoryStream ms = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                {
                    AppConfig loaded = serializer.ReadObject(ms) as AppConfig;
                    if (loaded == null)
                    {
                        return defaults;
                    }

                    // Fill sensible defaults when migrating from older config.json files
                    if (json.IndexOf("AutoSleepEnabled", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        loaded.AutoSleepEnabled = true;
                    }
                    if (json.IndexOf("AutoWakeEnabled", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        loaded.AutoWakeEnabled = true;
                    }
                    if (json.IndexOf("KeepAwakeOnAC", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        loaded.KeepAwakeOnAC = true;
                    }
                    if (loaded.BatteryThresholdPercent < 5 || loaded.BatteryThresholdPercent > 95)
                    {
                        loaded.BatteryThresholdPercent = 30;
                    }
                    if (loaded.GracePeriodSeconds < 0 || loaded.GracePeriodSeconds > 120)
                    {
                        loaded.GracePeriodSeconds = 10;
                    }
                    if (loaded.PostWakeCooldownSeconds < 5 || loaded.PostWakeCooldownSeconds > 600)
                    {
                        loaded.PostWakeCooldownSeconds = 60;
                    }
                    return loaded;
                }
            }
            catch
            {
                return defaults;
            }
        }

        public void Save()
        {
            try
            {
                DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(AppConfig));
                using (MemoryStream ms = new MemoryStream())
                {
                    serializer.WriteObject(ms, this);
                    string raw = Encoding.UTF8.GetString(ms.ToArray());
                    string formatted = FormatSimpleJson(raw);
                    File.WriteAllText(ConfigPath, formatted, Encoding.UTF8);
                }
            }
            catch
            {
                // Ignore transient write errors
            }
        }

        private static string FormatSimpleJson(string raw)
        {
            StringBuilder sb = new StringBuilder();
            bool inQuotes = false;
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                if (c == '"' && (i == 0 || raw[i - 1] != '\\'))
                {
                    inQuotes = !inQuotes;
                    sb.Append(c);
                }
                else if (!inQuotes && c == '{')
                {
                    sb.Append("{\r\n  ");
                }
                else if (!inQuotes && c == '}')
                {
                    sb.Append("\r\n}");
                }
                else if (!inQuotes && c == ',')
                {
                    sb.Append(",\r\n  ");
                }
                else if (!inQuotes && c == ':')
                {
                    sb.Append(": ");
                }
                else
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }
    }

    public static class AppLogger
    {
        private static readonly object SyncLock = new object();

        public static void Log(string tag, string message, bool enabled)
        {
            if (!enabled)
            {
                return;
            }

            lock (SyncLock)
            {
                try
                {
                    string path = AppConfig.LogPath;
                    if (File.Exists(path))
                    {
                        FileInfo fi = new FileInfo(path);
                        if (fi.Length > 512 * 1024)
                        {
                            string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                            int skip = Math.Max(0, lines.Length - 200);
                            string[] keep = new string[lines.Length - skip];
                            Array.Copy(lines, skip, keep, 0, keep.Length);
                            File.WriteAllLines(path, keep, Encoding.UTF8);
                        }
                    }

                    string line = string.Format("[{0:yyyy-MM-dd HH:mm:ss}] [{1}] {2}", DateTime.Now, tag, message);
                    File.AppendAllText(path, line + Environment.NewLine, Encoding.UTF8);
                }
                catch
                {
                    // Never crash due to logging
                }
            }
        }

        public static string ReadRecent(int maxLines)
        {
            lock (SyncLock)
            {
                try
                {
                    string path = AppConfig.LogPath;
                    if (!File.Exists(path))
                    {
                        return "No activity logged yet.";
                    }
                    string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                    int start = Math.Max(0, lines.Length - maxLines);
                    StringBuilder sb = new StringBuilder();
                    for (int i = start; i < lines.Length; i++)
                    {
                        if (sb.Length > 0) sb.AppendLine();
                        sb.Append(lines[i]);
                    }
                    return sb.ToString();
                }
                catch
                {
                    return "Unable to read log file.";
                }
            }
        }

        public static void Clear()
        {
            lock (SyncLock)
            {
                try
                {
                    if (File.Exists(AppConfig.LogPath))
                    {
                        File.WriteAllText(AppConfig.LogPath, string.Empty, Encoding.UTF8);
                    }
                }
                catch
                {
                }
            }
        }
    }
}
