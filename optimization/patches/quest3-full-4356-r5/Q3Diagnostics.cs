using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using BepInEx.Configuration;
using BepInEx.Logging;

namespace Quest3TriggerUI
{
    // Standalone clock/CPU classification. Never interprets a quiet CPU as
    // proof of standby: only an explicit main-thread standby transition can
    // suppress the watchdog. One report at each threshold per freeze.
    internal sealed class FreezeWatchState
    {
        private long peakMs, cpuMs;
        private int samples, known, next;
        private string bracket = "", panel = "";
        internal void Reset()
        { peakMs = 0; cpuMs = 0; samples = known = next = 0; bracket = panel = ""; }
        private string Classification()
        {
            if (known == 0 || known * 2 < samples) return "unknown";
            return cpuMs * 20L < peakMs ? "low_cpu_wait" : "busy";
        }
        private string Details()
        {
            return " processCpu=" + (cpuMs / 1000.0).ToString("F2", CultureInfo.InvariantCulture) +
                "s classification=" + Classification() + " inner=" +
                (string.IsNullOrEmpty(bracket) ? "-" : bracket) + " panel=" +
                (string.IsNullOrEmpty(panel) ? "-" : panel);
        }
        internal void Observe(long gapMs, long cpuDeltaMs, bool cpuKnown,
            string currentBracket, string currentPanel, Action<string> emit)
        {
            if (gapMs >= 800)
            {
                if (gapMs > peakMs) peakMs = gapMs;
                ++samples;
                if (cpuKnown) { ++known; cpuMs += Math.Max(0L, cpuDeltaMs); }
                if (!string.IsNullOrEmpty(currentBracket)) bracket = currentBracket;
                if (!string.IsNullOrEmpty(currentPanel)) panel = currentPanel;
                while (next < 3)
                {
                    int threshold = next == 0 ? 5 : next == 1 ? 15 : 30;
                    if (peakMs < threshold * 1000L) break;
                    ++next;
                    emit("[watchdog-live] elapsed=" + threshold.ToString(CultureInfo.InvariantCulture) +
                        "s observedMs=" + peakMs.ToString(CultureInfo.InvariantCulture) + Details());
                }
                return;
            }
            if (peakMs >= 1000)
                emit("[watchdog-recovered] freeze=" + (peakMs / 1000.0).ToString("F1", CultureInfo.InvariantCulture) +
                    "s" + Details());
            if (peakMs != 0) Reset();
        }
    }

    internal static class Q3Watchdog
    {
        private static Thread worker;
        private static volatile bool stopping;
        private static long heartbeat, suppressionEpoch;
        private static int suppressed;
        private static string logPath; private static volatile string bracketSnapshot, panelSnapshot;
        private static int reports;
        private const int ReportCap = 400;

        internal static void Start()
        {
            if (worker != null && worker.IsAlive) return;
            try
            {
                stopping = false; reports = 0;
                logPath = Path.Combine(BepInEx.Paths.ConfigPath, "Quest3TriggerUI.longframe-watch.log");
                Interlocked.Exchange(ref heartbeat, Stopwatch.GetTimestamp());
                worker = new Thread(Loop);
                worker.IsBackground = true;
                worker.Name = "Quest3TriggerUI.watchdog-independent";
                worker.Start();
            }
            catch { worker = null; }
        }
        internal static void Stop() { stopping = true; }
        internal static void Standby(bool value)
        {
            int next = value ? 1 : 0;
            if (Interlocked.Exchange(ref suppressed, next) != next)
            {
                Interlocked.Exchange(ref heartbeat, Stopwatch.GetTimestamp());
                Interlocked.Increment(ref suppressionEpoch);
            }
        }
        internal static void Tick() { Interlocked.Exchange(ref heartbeat, Stopwatch.GetTimestamp()); }
        internal static void PublishBracket(string value) { bracketSnapshot = value; }
        internal static void PublishPanel(string value) { panelSnapshot = value; }
        private static string Clean(string value)
        {
            if (String.IsNullOrEmpty(value)) return "";
            value = value.Replace('\r', ' ').Replace('\n', ' ');
            return value.Length > 160 ? value.Substring(0, 160) : value;
        }
        // Independent writer: no BepInEx logger/listener locks, Unity API,
        // or main-thread locks. No worker termination or game mutation.
        private static void Write(string message)
        {
            if (reports >= ReportCap) return;
            ++reports;
            try
            {
                using (var stream = new FileStream(logPath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite))
                using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
                    writer.WriteLine(DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) +
                        " [帧看门狗] " + message);
            }
            catch { }
        }
        private static void Loop()
        {
            var state = new FreezeWatchState();
            Process proc = null; try { proc = Process.GetCurrentProcess(); } catch { }
            long lastTicks = -1, epoch = Interlocked.Read(ref suppressionEpoch);
            Write("[watchdog-start] thresholds=5/15/30s monotonic=true");
            while (!stopping)
            {
                try { Thread.Sleep(200); } catch { }
                if (stopping) break;
                try
                {
                    long now = Stopwatch.GetTimestamp();
                    long tick = Interlocked.Read(ref heartbeat);
                    long gap = tick == 0 ? 0 : Math.Max(0L, (long)((now - tick) * 1000.0 / Stopwatch.Frequency));
                    long delta = 0; bool known = false;
                    try
                    {
                        if (proc == null) throw new InvalidOperationException("CPU unavailable"); long ticks = proc.TotalProcessorTime.Ticks;
                        if (lastTicks >= 0 && ticks >= lastTicks)
                        { delta = (ticks - lastTicks) / TimeSpan.TicksPerMillisecond; known = true; }
                        lastTicks = ticks;
                    }
                    catch { lastTicks = -1; }
                    long changed = Interlocked.Read(ref suppressionEpoch);
                    if (changed != epoch || Interlocked.CompareExchange(ref suppressed, 0, 0) != 0)
                    {
                        epoch = changed; state.Reset(); continue;
                    }
                    state.Observe(gap, delta, known,
                        Clean(bracketSnapshot),
                        Clean(panelSnapshot), Write);
                }
                catch { }
            }
            if (proc != null) proc.Dispose();
        }
    }

    internal static class Q3Diagnostics
    {
        private static ConfigEntry<string> level;
        private static volatile int mode = 1; // Normal
        private static long panelSequence, panelId;
        private static string panelName, panelContext;
        internal static string PanelContext { get { return panelContext; } }
        internal static bool Verbose { get { return mode == 2; } }
        internal static bool ItemTraceAllowed { get { return Verbose && (ItemBuildProbe.Enabled == null || ItemBuildProbe.Enabled.Value); } }
        internal static int ParseMode(string text)
        {
            if (String.Equals(text, "Off", StringComparison.OrdinalIgnoreCase)) return 0;
            if (String.Equals(text, "Verbose", StringComparison.OrdinalIgnoreCase)) return 2;
            return 1;
        }
        // Injected at the very first instruction of the actual Awake body.
        internal static void Initialize(Quest3TriggerUIPlugin plugin)
        {
            Q3Watchdog.Start();
            try
            {
                level = plugin.Config.Bind("Diagnostics", "DiagnosticLevel", "Normal",
                    "Off: quiet optional logs; Normal: normal diagnostics; Verbose: character/item traces and Q3FavDiag. Warnings/errors, watchdog and installer/check operations are never silenced.");
                mode = ParseMode(level.Value);
            }
            catch { mode = 1; }
        }
        internal static void Frame(Quest3TriggerUIPlugin plugin)
        {
            // First instruction of actual Update, ahead of any potentially
            // blocking plugin load/texture work.
            Q3Watchdog.Standby(plugin.StandbyActiveNow);
            Q3Watchdog.Tick();
            int next = level == null ? 1 : ParseMode(level.Value);
            if (mode != next)
            {
                mode = next;
                if (next == 2) CharacterLoadTrace.Install();
                else CharacterLoadTrace.Shutdown();
            }
        }
        internal static void PeriodicMemorySnapshot(string label)
        { if (mode != 0) MemoryProbe.Snapshot(label); }
        internal static void FineLog(ManualLogSource logger, object message)
        { if (Verbose) logger.LogInfo(message); }
        internal static void PanelEnter(string name)
        {
            panelId = Interlocked.Increment(ref panelSequence);
            panelName = name;
            panelContext = panelId.ToString(CultureInfo.InvariantCulture) + ":" + name;
            Q3Watchdog.PublishPanel(panelContext); PanelLog("open");
        }
        internal static void PanelReady(string name)
        {
            if (panelName != name) return;
            PanelLog("ready"); panelName = panelContext = null; Q3Watchdog.PublishPanel(null);
        }
        internal static void PanelFailed(string name)
        {
            if (panelName != name) return;
            PanelLog("failed"); panelName = panelContext = null; Q3Watchdog.PublishPanel(null);
        }
        private static void PanelLog(string phase)
        {
            if (mode == 0) return;
            try
            {
                if (Quest3TriggerUIPlugin.Log != null)
                    Quest3TriggerUIPlugin.Log.LogInfo("[panel-request] id=" + panelId.ToString(CultureInfo.InvariantCulture) +
                        " phase=" + phase + " panel=" + panelName);
            }
            catch { }
        }
    }
}