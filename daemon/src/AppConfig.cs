using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;

namespace KiloWake.Daemon
{
    [DataContract]
    public class AppConfig
    {
        [DataMember] public bool AutoSleepEnabled { get; set; }
        [DataMember] public int BatteryThresholdPercent { get; set; }
        [DataMember] public int GracePeriodSeconds { get; set; }
        [DataMember] public int PostWakeCooldownSeconds { get; set; }
        [DataMember] public bool AutoWakeEnabled { get; set; }
        [DataMember] public bool OnlyWakeIfSleptByScript { get; set; }
        [DataMember] public bool KeepAwakeOnAC { get; set; }
        [DataMember] public bool KeepAwakeOnBattery { get; set; }
        [DataMember] public bool AutoDimKeyboardBacklight { get; set; }
        [DataMember] public string KeepAwakeMode { get; set; }
        [DataMember] public string BackdropStyle { get; set; }
        [DataMember] public bool NotifyBeforeSleep { get; set; }
        [DataMember] public string PostWakeCommand { get; set; }
        [DataMember] public bool EnableLogging { get; set; }

        public AppConfig()
        {
            AutoSleepEnabled = true;
            BatteryThresholdPercent = 30;
            GracePeriodSeconds = 10;
            PostWakeCooldownSeconds = 60;
            AutoWakeEnabled = true;
            OnlyWakeIfSleptByScript = true;
            KeepAwakeOnAC = true;
            KeepAwakeOnBattery = false;
            AutoDimKeyboardBacklight = true;
            KeepAwakeMode = "Display";
            BackdropStyle = "Acrylic";
            NotifyBeforeSleep = true;
            PostWakeCommand = string.Empty;
            EnableLogging = true;
        }

        public static string BaseDir { get { return AppDomain.CurrentDomain.BaseDirectory; } }

        private static string _resolvedDataDir;
        public static string DataDir
        {
            get
            {
                if (_resolvedDataDir != null) return _resolvedDataDir;
                if (File.Exists(Path.Combine(BaseDir, "portable.flag")))
                {
                    _resolvedDataDir = BaseDir;
                    return _resolvedDataDir;
                }
                string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string dir = Path.Combine(localAppData, "KiloWake");
                try { Directory.CreateDirectory(dir); } catch { }
                MigrateLegacyData(BaseDir, dir);
                _resolvedDataDir = dir;
                return _resolvedDataDir;
            }
        }

        private static void MigrateLegacyData(string legacyDir, string targetDir)
        {
            try
            {
                if (string.Equals(legacyDir.TrimEnd('\\'), targetDir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return;
                string[] files = new string[] { "config.json", "sessions.json", "kilowake.log" };
                for (int i = 0; i < files.Length; i++)
                {
                    string src = Path.Combine(legacyDir, files[i]);
                    string dst = Path.Combine(targetDir, files[i]);
                    if (File.Exists(src) && !File.Exists(dst))
                    {
                        try { File.Copy(src, dst, false); } catch { }
                    }
                }
            }
            catch { }
        }

        public static string ConfigPath { get { return Path.Combine(DataDir, "config.json"); } }
        public static string LogPath { get { return Path.Combine(DataDir, "kilowake.log"); } }
        public static string SessionsPath { get { return Path.Combine(DataDir, "sessions.json"); } }
        public static string AutoSleepMarkerPath { get { return Path.Combine(DataDir, "last-auto-sleep.txt"); } }
        public static string EndpointPath { get { return Path.Combine(DataDir, "daemon-endpoint.json"); } }

        public static AppConfig Load()
        {
            AppConfig defaults = new AppConfig();
            try
            {
                if (!File.Exists(ConfigPath)) { defaults.Save(); return defaults; }
                string json = File.ReadAllText(ConfigPath, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(json)) return defaults;

                DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(AppConfig));
                using (MemoryStream ms = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                {
                    AppConfig loaded = ser.ReadObject(ms) as AppConfig;
                    if (loaded == null) return defaults;

                    if (json.IndexOf("AutoSleepEnabled", StringComparison.OrdinalIgnoreCase) < 0) loaded.AutoSleepEnabled = true;
                    if (json.IndexOf("AutoWakeEnabled", StringComparison.OrdinalIgnoreCase) < 0) loaded.AutoWakeEnabled = true;
                    if (json.IndexOf("OnlyWakeIfSleptByScript", StringComparison.OrdinalIgnoreCase) < 0) loaded.OnlyWakeIfSleptByScript = true;
                    if (json.IndexOf("KeepAwakeOnAC", StringComparison.OrdinalIgnoreCase) < 0) loaded.KeepAwakeOnAC = true;
                    if (json.IndexOf("AutoDimKeyboardBacklight", StringComparison.OrdinalIgnoreCase) < 0) loaded.AutoDimKeyboardBacklight = true;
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
            catch { return defaults; }
        }

        public void Save()
        {
            try
            {
                string raw = JsonHelper.Serialize(this);
                File.WriteAllText(ConfigPath, FormatSimpleJson(raw), Encoding.UTF8);
            }
            catch { }
        }

        private static string FormatSimpleJson(string raw)
        {
            StringBuilder sb = new StringBuilder();
            bool inQuotes = false;
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                if (c == '"' && (i == 0 || raw[i - 1] != '\\')) { inQuotes = !inQuotes; sb.Append(c); }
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
    public class DaemonEndpointInfo
    {
        [DataMember] public string url { get; set; }
        [DataMember] public string token { get; set; }
        [DataMember] public int pid { get; set; }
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
        [DataMember] public List<SleepSessionRecord> Sessions { get; set; }
        public SleepSessionStore() { Sessions = new List<SleepSessionRecord>(); }

        public static SleepSessionStore Load()
        {
            try
            {
                if (!File.Exists(AppConfig.SessionsPath)) return new SleepSessionStore();
                string json = File.ReadAllText(AppConfig.SessionsPath, Encoding.UTF8);
                SleepSessionStore s = JsonHelper.Deserialize<SleepSessionStore>(json);
                if (s != null && s.Sessions != null) return s;
            }
            catch { }
            return new SleepSessionStore();
        }

        public static void RecordCompletedSession(DateTime sleepTime, int sleepPct, DateTime wakeTime, int wakePct, bool autoWokeOnAC)
        {
            try
            {
                SleepSessionStore store = Load();
                SleepSessionRecord rec = new SleepSessionRecord
                {
                    SleepTimeIso = sleepTime.ToString("o"),
                    WakeTimeIso = wakeTime.ToString("o"),
                    SleepBatteryPercent = sleepPct,
                    WakeBatteryPercent = wakePct,
                    DurationSeconds = Math.Max(0, (wakeTime - sleepTime).TotalSeconds),
                    AutoWokeOnAC = autoWokeOnAC
                };
                store.Sessions.Add(rec);
                while (store.Sessions.Count > 100) store.Sessions.RemoveAt(0);
                File.WriteAllText(AppConfig.SessionsPath, JsonHelper.Serialize(store), Encoding.UTF8);
            }
            catch { }
        }

        private const string MarkerMutexName = "Local\\KiloWake_SleepMarker_Mutex";

        public static bool HasSleepMarker()
        {
            try { return File.Exists(AppConfig.AutoSleepMarkerPath); }
            catch { return false; }
        }

        public static void WriteSleepMarker(DateTime sleepTime, int batteryPct)
        {
            WithMarkerLock(delegate
            {
                File.WriteAllText(AppConfig.AutoSleepMarkerPath, sleepTime.ToString("o") + "|" + batteryPct, Encoding.UTF8);
            });
        }

        public static bool TryReadSleepMarker(out DateTime sleepTime, out int batteryPct)
        {
            DateTime st = DateTime.Now;
            int bp = -1;
            bool ok = false;
            WithMarkerLock(delegate
            {
                ok = TryReadSleepMarkerUnlocked(out st, out bp);
            });
            sleepTime = st;
            batteryPct = bp;
            return ok;
        }

        public static bool TryConsumeSleepMarker(out DateTime sleepTime, out int batteryPct)
        {
            DateTime st = DateTime.Now;
            int bp = -1;
            bool ok = false;
            WithMarkerLock(delegate
            {
                if (TryReadSleepMarkerUnlocked(out st, out bp))
                {
                    if (File.Exists(AppConfig.AutoSleepMarkerPath)) File.Delete(AppConfig.AutoSleepMarkerPath);
                    ok = true;
                }
            });
            sleepTime = st;
            batteryPct = bp;
            return ok;
        }

        public static void ClearSleepMarker()
        {
            WithMarkerLock(delegate
            {
                if (File.Exists(AppConfig.AutoSleepMarkerPath)) File.Delete(AppConfig.AutoSleepMarkerPath);
            });
        }

        private static bool TryReadSleepMarkerUnlocked(out DateTime sleepTime, out int batteryPct)
        {
            sleepTime = DateTime.Now; batteryPct = -1;
            if (!File.Exists(AppConfig.AutoSleepMarkerPath)) return false;
            string[] parts = File.ReadAllText(AppConfig.AutoSleepMarkerPath, Encoding.UTF8).Trim().Split('|');
            if (parts.Length >= 1 && DateTime.TryParse(parts[0], null, System.Globalization.DateTimeStyles.RoundtripKind, out sleepTime))
            {
                if (parts.Length >= 2) int.TryParse(parts[1], out batteryPct);
                return true;
            }
            return false;
        }

        private static void WithMarkerLock(Action action)
        {
            try
            {
                using (Mutex m = new Mutex(false, MarkerMutexName))
                {
                    bool acquired = false;
                    try
                    {
                        try { acquired = m.WaitOne(1500); }
                        catch (AbandonedMutexException) { acquired = true; }
                        action();
                    }
                    finally
                    {
                        if (acquired) { try { m.ReleaseMutex(); } catch { } }
                    }
                }
            }
            catch { }
        }

        public static string FormatDuration(double totalSeconds)
        {
            if (totalSeconds < 60) return string.Format("{0}s", (int)Math.Round(totalSeconds));
            int mins = (int)(totalSeconds / 60);
            int secs = (int)(totalSeconds % 60);
            if (mins < 60) return string.Format("{0}m {1}s", mins, secs);
            return string.Format("{0}h {1}m", mins / 60, mins % 60);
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
                    if (File.Exists(path) && new FileInfo(path).Length > 512 * 1024)
                    {
                        string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                        int skip = Math.Max(0, lines.Length - 250);
                        string[] keep = new string[lines.Length - skip];
                        Array.Copy(lines, skip, keep, 0, keep.Length);
                        File.WriteAllLines(path, keep, Encoding.UTF8);
                    }
                    File.AppendAllText(path, string.Format("[{0:yyyy-MM-dd HH:mm:ss}] [{1}] {2}{3}", DateTime.Now, tag, message, Environment.NewLine), Encoding.UTF8);
                }
                catch { }
            }
        }

        public static string[] ReadRecentLines(int maxLines, string tagFilter)
        {
            lock (SyncLock)
            {
                try
                {
                    if (!File.Exists(AppConfig.LogPath)) return new string[0];
                    string[] all = File.ReadAllLines(AppConfig.LogPath, Encoding.UTF8);
                    List<string> filtered = new List<string>();
                    for (int i = 0; i < all.Length; i++)
                    {
                        string l = all[i];
                        if (string.IsNullOrWhiteSpace(l)) continue;
                        if (string.IsNullOrEmpty(tagFilter) || tagFilter == "All") filtered.Add(l);
                        else if (tagFilter == "Outages" && (l.IndexOf("[Outage]", StringComparison.OrdinalIgnoreCase) >= 0 || l.IndexOf("[WakeOnAC]", StringComparison.OrdinalIgnoreCase) >= 0 || l.IndexOf("Modern Standby", StringComparison.OrdinalIgnoreCase) >= 0 || l.IndexOf("Resumed", StringComparison.OrdinalIgnoreCase) >= 0))
                            filtered.Add(l);
                        else if (tagFilter == "Power" && (l.IndexOf("[Power]", StringComparison.OrdinalIgnoreCase) >= 0 || l.IndexOf("[Monitor]", StringComparison.OrdinalIgnoreCase) >= 0 || l.IndexOf("[Windows]", StringComparison.OrdinalIgnoreCase) >= 0))
                            filtered.Add(l);
                        else if (tagFilter == "Config" && (l.IndexOf("[Config]", StringComparison.OrdinalIgnoreCase) >= 0 || l.IndexOf("[Health]", StringComparison.OrdinalIgnoreCase) >= 0 || l.IndexOf("[Daemon]", StringComparison.OrdinalIgnoreCase) >= 0 || l.IndexOf("[App]", StringComparison.OrdinalIgnoreCase) >= 0))
                            filtered.Add(l);
                    }
                    int start = Math.Max(0, filtered.Count - maxLines);
                    string[] res = new string[filtered.Count - start];
                    filtered.CopyTo(start, res, 0, res.Length);
                    return res;
                }
                catch { return new string[0]; }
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

    public static class JsonHelper
    {
        public static string Serialize<T>(T obj)
        {
            DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(T));
            using (MemoryStream ms = new MemoryStream())
            {
                ser.WriteObject(ms, obj);
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }

        public static T Deserialize<T>(string json) where T : class
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(T));
            using (MemoryStream ms = new MemoryStream(Encoding.UTF8.GetBytes(json)))
            {
                return ser.ReadObject(ms) as T;
            }
        }
    }
}
