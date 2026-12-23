using System;
using System.Collections.Generic;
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

        /// <summary>"Display" (Screen + CPU) or "Execution" (Background only).</summary>
        [DataMember]
        public string KeepAwakeMode { get; set; }

        /// <summary>"Acrylic" (Liquid Glass Blur), "Mica", or "Solid".</summary>
        [DataMember]
        public string BackdropStyle { get; set; }

        [DataMember]
        public bool NotifyBeforeSleep { get; set; }

        [DataMember]
        public string PostWakeCommand { get; set; }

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
            KeepAwakeMode = "Display";
            BackdropStyle = "Acrylic";
            NotifyBeforeSleep = true;
            PostWakeCommand = string.Empty;
            EnableLogging = true;
        }

        public static string BaseDir { get { return AppDomain.CurrentDomain.BaseDirectory; } }
        public static string ConfigPath { get { return Path.Combine(BaseDir, "config.json"); } }
        public static string LogPath { get { return Path.Combine(BaseDir, "powerguard.log"); } }
        public static string SessionsPath { get { return Path.Combine(BaseDir, "sessions.json"); } }
        public static string AutoSleepMarkerPath { get { return Path.Combine(BaseDir, "last-auto-sleep.txt"); } }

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
                if (string.IsNullOrWhiteSpace(json)) return defaults;

                DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(AppConfig));
                using (MemoryStream ms = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                {
                    AppConfig loaded = serializer.ReadObject(ms) as AppConfig;
                    if (loaded == null) return defaults;

                    if (json.IndexOf("AutoSleepEnabled", StringComparison.OrdinalIgnoreCase) < 0) loaded.AutoSleepEnabled = true;
                    if (json.IndexOf("AutoWakeEnabled", StringComparison.OrdinalIgnoreCase) < 0) loaded.AutoWakeEnabled = true;
                    if (json.IndexOf("KeepAwakeOnAC", StringComparison.OrdinalIgnoreCase) < 0) loaded.KeepAwakeOnAC = true;
                    if (json.IndexOf("NotifyBeforeSleep", StringComparison.OrdinalIgnoreCase) < 0) loaded.NotifyBeforeSleep = true;
                    if (string.IsNullOrEmpty(loaded.KeepAwakeMode) || (loaded.KeepAwakeMode != "Display" && loaded.KeepAwakeMode != "Execution"))
                        loaded.KeepAwakeMode = "Display";
                    if (string.IsNullOrEmpty(loaded.BackdropStyle) || (loaded.BackdropStyle != "Acrylic" && loaded.BackdropStyle != "Mica" && loaded.BackdropStyle != "Solid"))
                        loaded.BackdropStyle = "Acrylic";
                    if (loaded.PostWakeCommand == null) loaded.PostWakeCommand = string.Empty;
                    if (loaded.BatteryThresholdPercent < 5 || loaded.BatteryThresholdPercent > 95) loaded.BatteryThresholdPercent = 30;
                    if (loaded.GracePeriodSeconds < 0 || loaded.GracePeriodSeconds > 120) loaded.GracePeriodSeconds = 10;
                    if (loaded.PostWakeCooldownSeconds < 5 || loaded.PostWakeCooldownSeconds > 600) loaded.PostWakeCooldownSeconds = 60;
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
                    File.WriteAllText(ConfigPath, FormatSimpleJson(raw), Encoding.UTF8);
                }
            }
            catch
            {
            }
        }

        internal static string FormatSimpleJson(string raw)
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
                else if (!inQuotes && c == '{') sb.Append("{\r\n  ");
                else if (!inQuotes && c == '}') sb.Append("\r\n}");
                else if (!inQuotes && c == ',') sb.Append(",\r\n  ");
                else if (!inQuotes && c == ':') sb.Append(": ");
                else sb.Append(c);
            }
            return sb.ToString();
        }
    }

    [DataContract]
    public class SleepSessionRecord
    {
        [DataMember] public string SleepTimeIso { get; set; }
        [DataMember] public string WakeTimeIso { get; set; }
        [DataMember] public int SleepBatteryPercent { get; set; }
        [DataMember] public int WakeBatteryPercent { get; set; }
        [DataMember] public double DurationSeconds { get; set; }
        [DataMember] public bool AutoWokeOnAC { get; set; }
    }

    [DataContract]
    public class SleepSessionStore
    {
        [DataMember]
        public List<SleepSessionRecord> Sessions { get; set; }

        public SleepSessionStore()
        {
            Sessions = new List<SleepSessionRecord>();
        }

        public static SleepSessionStore Load()
        {
            try
            {
                if (!File.Exists(AppConfig.SessionsPath)) return new SleepSessionStore();
                string json = File.ReadAllText(AppConfig.SessionsPath, Encoding.UTF8);
                DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(SleepSessionStore));
                using (MemoryStream ms = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                {
                    SleepSessionStore store = ser.ReadObject(ms) as SleepSessionStore;
                    if (store != null && store.Sessions != null) return store;
                }
            }
            catch
            {
            }
            return new SleepSessionStore();
        }

        public static void RecordCompletedSession(DateTime sleepTime, int sleepPct, DateTime wakeTime, int wakePct, bool autoWokeOnAC)
        {
            try
            {
                SleepSessionStore store = Load();
                SleepSessionRecord rec = new SleepSessionRecord();
                rec.SleepTimeIso = sleepTime.ToString("o");
                rec.WakeTimeIso = wakeTime.ToString("o");
                rec.SleepBatteryPercent = sleepPct;
                rec.WakeBatteryPercent = wakePct;
                rec.DurationSeconds = Math.Max(0, (wakeTime - sleepTime).TotalSeconds);
                rec.AutoWokeOnAC = autoWokeOnAC;

                store.Sessions.Add(rec);
                while (store.Sessions.Count > 100) store.Sessions.RemoveAt(0);

                DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(SleepSessionStore));
                using (MemoryStream ms = new MemoryStream())
                {
                    ser.WriteObject(ms, store);
                    File.WriteAllText(AppConfig.SessionsPath, Encoding.UTF8.GetString(ms.ToArray()), Encoding.UTF8);
                }
            }
            catch
            {
            }
        }

        public static void WriteSleepMarker(DateTime sleepTime, int batteryPct)
        {
            try { File.WriteAllText(AppConfig.AutoSleepMarkerPath, sleepTime.ToString("o") + "|" + batteryPct, Encoding.UTF8); }
            catch { }
        }

        public static bool TryReadSleepMarker(out DateTime sleepTime, out int batteryPct)
        {
            sleepTime = DateTime.Now;
            batteryPct = -1;
            try
            {
                if (!File.Exists(AppConfig.AutoSleepMarkerPath)) return false;
                string raw = File.ReadAllText(AppConfig.AutoSleepMarkerPath, Encoding.UTF8).Trim();
                string[] parts = raw.Split('|');
                if (parts.Length >= 1 && DateTime.TryParse(parts[0], null, System.Globalization.DateTimeStyles.RoundtripKind, out sleepTime))
                {
                    if (parts.Length >= 2) int.TryParse(parts[1], out batteryPct);
                    return true;
                }
            }
            catch
            {
            }
            return false;
        }

        public static void ClearSleepMarker()
        {
            try { if (File.Exists(AppConfig.AutoSleepMarkerPath)) File.Delete(AppConfig.AutoSleepMarkerPath); }
            catch { }
        }

        public static string FormatDuration(double totalSeconds)
        {
            if (totalSeconds < 60) return string.Format("{0}s", (int)Math.Round(totalSeconds));
            int mins = (int)(totalSeconds / 60);
            int secs = (int)(totalSeconds % 60);
            if (mins < 60) return string.Format("{0}m {1}s", mins, secs);
            int hrs = mins / 60;
            mins = mins % 60;
            return string.Format("{0}h {1}m", hrs, mins);
        }
    }

    public static class AppLogger
    {
        private static readonly object SyncLock = new object();

        public static void Log(string tag, string message, bool enabled)
        {
            if (!enabled) return;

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
                            int skip = Math.Max(0, lines.Length - 250);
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
                }
            }
        }

        public static string[] ReadRecentLines(int maxLines, string tagFilter)
        {
            lock (SyncLock)
            {
                try
                {
                    string path = AppConfig.LogPath;
                    if (!File.Exists(path)) return new string[0];
                    string[] all = File.ReadAllLines(path, Encoding.UTF8);
                    List<string> filtered = new List<string>();
                    for (int i = 0; i < all.Length; i++)
                    {
                        string l = all[i];
                        if (string.IsNullOrWhiteSpace(l)) continue;
                        if (string.IsNullOrEmpty(tagFilter) || tagFilter == "All")
                        {
                            filtered.Add(l);
                        }
                        else if (tagFilter == "Outages")
                        {
                            if (l.IndexOf("[Outage]", StringComparison.OrdinalIgnoreCase) >= 0
                                || l.IndexOf("[WakeOnAC]", StringComparison.OrdinalIgnoreCase) >= 0
                                || l.IndexOf("Entering Modern Standby", StringComparison.OrdinalIgnoreCase) >= 0
                                || l.IndexOf("Resumed", StringComparison.OrdinalIgnoreCase) >= 0)
                                filtered.Add(l);
                        }
                        else if (tagFilter == "Power")
                        {
                            if (l.IndexOf("[Power]", StringComparison.OrdinalIgnoreCase) >= 0
                                || l.IndexOf("[Monitor]", StringComparison.OrdinalIgnoreCase) >= 0
                                || l.IndexOf("[Windows]", StringComparison.OrdinalIgnoreCase) >= 0)
                                filtered.Add(l);
                        }
                        else if (tagFilter == "Config")
                        {
                            if (l.IndexOf("[Config]", StringComparison.OrdinalIgnoreCase) >= 0
                                || l.IndexOf("[Health]", StringComparison.OrdinalIgnoreCase) >= 0
                                || l.IndexOf("[App]", StringComparison.OrdinalIgnoreCase) >= 0)
                                filtered.Add(l);
                        }
                    }
                    int start = Math.Max(0, filtered.Count - maxLines);
                    string[] res = new string[filtered.Count - start];
                    filtered.CopyTo(start, res, 0, res.Length);
                    return res;
                }
                catch
                {
                    return new string[0];
                }
            }
        }

        public static void Clear()
        {
            lock (SyncLock)
            {
                try { if (File.Exists(AppConfig.LogPath)) File.WriteAllText(AppConfig.LogPath, string.Empty, Encoding.UTF8); }
                catch { }
            }
        }
    }
}
