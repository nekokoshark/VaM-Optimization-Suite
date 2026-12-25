using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using SimpleJSON;
using UnityEngine;

namespace Quest3TriggerUI
{
    // No edit hooks, timer snapshots or idle person scans. Only explicit save/load/exit.
    internal static class SuiteSceneMemory
    {
        private static readonly HashSet<string> originalPersonIds = new HashSet<string>(StringComparer.Ordinal);
        private static BepInEx.Configuration.ConfigEntry<bool> savingEnabled;
        private static bool sawNativeLoad;
        private static BepInEx.BaseUnityPlugin host;
        internal static bool SavingEnabled { get { return savingEnabled == null || savingEnabled.Value; } }
        internal static void ToggleSaving()
        {
            if (savingEnabled == null) return;
            savingEnabled.Value = !savingEnabled.Value;
            Report(SavingEnabled ? "场景保存已开启" : "场景保存已关闭（停止记忆保存与回放）");
        }
        private static readonly Dictionary<string, string> resetStates = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly SuiteSceneStore disk = new SuiteSceneStore();
        private static JSONNode sceneToken;
        private static string scene, root;
        private static bool initialized, first = true, busy, replaying, stopped, loading, transitioning, attachedLive;
        private static float readyAt, transitionAt;
        private static int epoch;
        private static readonly System.Reflection.FieldInfo characterLoadFlag = typeof(DAZCharacterSelector).GetField("onCharacterLoadedFlag", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        internal static void Attach(BepInEx.BaseUnityPlugin plugin, HarmonyLib.Harmony harmony)
        {
            host = plugin;
            harmony.Patch(HarmonyLib.AccessTools.Method(typeof(SuperController), "Load", new[] { typeof(string) }), prefix: new HarmonyLib.HarmonyMethod(typeof(SuiteSceneMemory), "BeforeSceneLoad") { priority = HarmonyLib.Priority.First });
            savingEnabled = host.Config.Bind("SceneAppearance", "Enabled", true, "Save and replay scene appearance memory. Original reset is independent.");
            var sc = SuperController.singleton; attachedLive = sc != null && !sc.isLoading && sc.loadJson != null;
        }
        internal static string SceneKey(string path)
        {
            if (string.IsNullOrEmpty(path)) throw new InvalidDataException("场景路径为空");
            path = path.Replace('\\', '/');
            int marker = path.IndexOf(":/", StringComparison.Ordinal);
            if (marker < 0 || marker == 1)
                path = Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(BepInEx.Paths.GameRootPath, path)).Replace('\\', '/');
            return path.ToLowerInvariant();
        }
        private static bool Ready(Atom atom)
        {
            if (atom == null) return false;
            var selector = atom.GetStorableByID("geometry") as DAZCharacterSelector;
            if (selector == null || selector.selectedCharacter == null) return false;
            if (characterLoadFlag != null && characterLoadFlag.GetValue(selector) != null) return false;

            foreach (var item in selector.clothingItems)
                if (item != null && item.active && item.GetComponentInChildren<DAZSkinWrap>(true) == null) return false;
            foreach (var item in selector.hairItems)
                if (item != null && item.active && item.GetComponentsInChildren<JSONStorable>(true).Length == 0) return false;
            return true;
        }
        internal static void Tick()
        {
            if (stopped) return;
            var sc = SuperController.singleton;
            if (sc == null) return;
            if (sc.isLoading)
            {
                sawNativeLoad = true;
                if (!loading) { epoch++; busy = replaying = false; originalPersonIds.Clear(); resetStates.Clear(); initialized = false; }
                loading = true; readyAt = Time.realtimeSinceStartup + 1f; return;
            }
            if (sc.loadJson == null || string.IsNullOrEmpty(sc.LoadedSceneName)) return;
            if (transitioning && !loading && ReferenceEquals(sceneToken, sc.loadJson))
            {
                if (Time.realtimeSinceStartup - transitionAt < 15f) return;
                transitioning = false;
            }
            if (!loading && ReferenceEquals(sceneToken, sc.loadJson) && initialized) return;
            if (Time.realtimeSinceStartup < readyAt) return;
            loading = transitioning = false;
            BindScene(sc);
        }
        private static void BindScene(SuperController sc)
        {
            epoch++; initialized = false; originalPersonIds.Clear(); resetStates.Clear(); sceneToken = sc.loadJson;
            try
            {
                scene = SceneKey(sc.LoadedSceneName);
                root = Path.Combine(MVR.FileManagement.CacheManager.GetCacheDir(), "Quest3TriggerUI/SceneAppearance");
                var atoms = sc.loadJson["atoms"] as JSONArray;
                if (atoms == null) throw new InvalidDataException("场景没有 atoms 数据");
                foreach (JSONClass row in atoms) if (row["type"].Value == "Person") originalPersonIds.Add(row["id"]);
                initialized = true;
                bool enroll = first && attachedLive && !sawNativeLoad;
                first = false;
                Debug.Log("[SceneAppearance] bound scene=" + scene + " root=" + root + " save=manual-or-exit latestOnly=True");
                if (!enroll) host.StartCoroutine(PrepareOriginals());
            }
            catch (Exception e) { stopped = true; Report("初始化失败：" + e.Message); }
        }
        private static string OriginalPath(Atom atom)
        { return SuiteSceneStore.FilePath(Path.Combine(BepInEx.Paths.GameRootPath, "Saves/PluginData/Quest3TriggerUI/SceneOriginals-v2"), scene, atom.uid); }

        private static string EncodeRecord(Atom atom, Dictionary<string,string> snapshot)
        {
            var record = new JSONClass(); record["schema"].AsInt = 1; record["scene"] = scene;
            record["person"] = atom.uid; record["type"] = atom.type;
            var sections = new JSONClass(); record["sections"] = sections;
            foreach (var pair in snapshot) sections[pair.Key] = pair.Value;
            return SuiteSceneSnapshot.Encode(record);
        }

        // Capture pristine native-loaded state before replaying separate mutable memory.
        // Never enroll already-edited live state on a hot attach; never rewrite originals.
        private static IEnumerator PrepareOriginals()
        {
            busy = true; int generation = epoch;
            var sc = SuperController.singleton;
            try
            {
                foreach (Atom atom in new List<Atom>(sc.GetAtoms()))
                {
                    if (generation != epoch || sc.isLoading) yield break;
                    if (atom == null || atom.type != "Person" || !originalPersonIds.Contains(atom.uid) || File.Exists(OriginalPath(atom))) continue;
                    float deadline = Time.realtimeSinceStartup + 90f;
                    while (generation == epoch && !sc.isLoading && !Ready(atom) && Time.realtimeSinceStartup < deadline)
                        yield return new WaitForSecondsRealtime(.1f);
                    if (generation != epoch || sc.isLoading) yield break;
                    if (!Ready(atom)) { Report(atom.uid + " 原始资源未就绪，暂不回放记忆"); continue; }
                    try { SuiteSceneStore.WriteOriginal(OriginalPath(atom), EncodeRecord(atom, SuiteSceneSnapshot.AuditCombinedCapture(atom))); }
                    catch (Exception e) { Report(atom.uid + " 原始状态记录失败：" + e.Message); }
                    yield return null;
                }
                if (generation != epoch || sc.isLoading) yield break;
                if (SavingEnabled) yield return Replay(false);
            }
            finally { if (generation == epoch) busy = false; }
        }
        private static string StateKey(Dictionary<string,string> snapshot)
        {
            var data = new JSONClass(); foreach (var pair in snapshot) data[pair.Key] = pair.Value;
            return SuiteSceneStore.Key(SuiteSceneSnapshot.Encode(data));
        }
        private static bool Save(Atom atom, bool automatic)
        {
            try
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                var snapshot = SuiteSceneSnapshot.AuditCombinedCapture(atom);
                string resetState;
                if (automatic && resetStates.TryGetValue(atom.uid, out resetState) && StateKey(snapshot) == resetState) return false;
                if (!SavingEnabled) return false;
                disk.Put(SuiteSceneStore.FilePath(root, scene, atom.uid), EncodeRecord(atom, snapshot));
                resetStates.Remove(atom.uid);
                Debug.Log("[SceneAppearance] queued person=" + atom.uid + " captureMs=" + clock.ElapsedMilliseconds + " automatic=" + automatic);
                return true;
            }
            catch (Exception e) { Report(atom.uid + " 保存失败，保留上次完整记忆：" + e.Message); return false; }
        }
        internal static void BeforeSceneLoad()
        {
            if (transitioning) return;
            SaveBoundary(); epoch++; busy = replaying = false;
            transitioning = true; transitionAt = Time.realtimeSinceStartup;
        }
        internal static void SaveBoundary()
        {
            var sc = SuperController.singleton;
            if (SavingEnabled && !stopped && initialized && !busy && !replaying && sc != null && !sc.isLoading && ReferenceEquals(sceneToken, sc.loadJson))
                foreach (Atom atom in sc.GetAtoms()) if (atom != null && atom.type == "Person")
                {
                    if (Ready(atom)) Save(atom, true);
                    else Report(atom.uid + " 资源未就绪，退出时保留上次完整记忆");
                }
            disk.Drain(); ReportDiskError();
        }
        internal static void Shutdown()
        {
            // UI hot reload is not a game-exit save trigger.
            disk.Drain(); stopped = true; epoch++; busy = replaying = false;
            originalPersonIds.Clear(); resetStates.Clear(); sceneToken = null; scene = root = null;
        }
        internal static void SaveCurrent()
        {
            if (!SavingEnabled) { Report("场景保存已关闭"); return; }
            if (!Available()) return;
            host.StartCoroutine(SavePeople());
        }
        private static IEnumerator SavePeople()
        {
            busy = true; int generation = epoch, count = 0;
            var sc = SuperController.singleton;
            try
            {
                foreach (Atom atom in new List<Atom>(sc.GetAtoms()))
                {
                    if (atom == null || atom.type != "Person") continue;
                    float deadline = Time.realtimeSinceStartup + 90f;
                    while (generation == epoch && !sc.isLoading && !Ready(atom) && Time.realtimeSinceStartup < deadline)
                        yield return new WaitForSecondsRealtime(.1f);
                    if (generation != epoch || sc.isLoading || !SavingEnabled) yield break;
                    if (Ready(atom)) { if (Save(atom, false)) count++; }
                    else Report(atom.uid + " 资源尚未就绪，保留上次完整记忆");
                    yield return null;
                }
                // Disk IO runs off the Unity thread; wait without blocking frames.
                while (disk.Running) yield return null;
                if (generation != epoch) yield break;
                if (!ReportDiskError()) { Report("已保存当前场景 " + count + " 个角色"); }
            }
            finally { if (generation == epoch) busy = false; }
        }
        private static bool Available()
        {
            if (!initialized || stopped || busy || transitioning || SuperController.singleton == null || SuperController.singleton.isLoading)
            { Report("请等人物加载或当前操作完成"); return false; }
            return true;
        }
        internal static void ResetCurrent()
        { if (Available()) host.StartCoroutine(Replay(true)); }
        private static bool ReportDiskError()
        { string error = disk.TakeError(); if (error == null) return false; Report("写入失败，原有记忆保留：" + error); return true; }
        private static Dictionary<string, string> ReadRecord(Atom atom, bool original)
        {
            string path = original ? OriginalPath(atom) : SuiteSceneStore.FilePath(root, scene, atom.uid);
            if (!File.Exists(path)) return null;
            var record = JSON.Parse(File.ReadAllText(path)).AsObject;
            if (record == null || record["schema"].AsInt != 1 || record["scene"].Value != scene ||
                record["person"].Value != atom.uid || record["type"].Value != "Person")
                throw new InvalidDataException("记忆身份或格式不匹配");
            var sections = record["sections"] as JSONClass;
            if (sections == null) throw new InvalidDataException("记忆内容为空");
            var result = new Dictionary<string, string>();
            foreach (string key in new[] { "AppearancePresets", "HairPresets", "ClothingPresets", "effects", "tracking" })
            {
                if (!sections.HasKey(key)) throw new InvalidDataException("记忆缺少 " + key);
                result[key] = sections[key];
            }
            return result;
        }
        private static bool ItemsMatch(Atom atom, Dictionary<string,string> saved)
        {
            var selector = atom.GetStorableByID("geometry") as DAZCharacterSelector;
            if (selector == null) return false;
            foreach (bool clothing in new[] { true, false })
            {
                string field = clothing ? "clothing" : "hair";
                string section = clothing ? "ClothingPresets" : "HairPresets";
                var geometry = SuiteSceneSnapshot.Geometry(JSON.Parse(saved[section]).AsObject);
                var expected = new HashSet<string>(StringComparer.Ordinal);
                foreach (JSONNode row in geometry[field].AsArray) if (row["enabled"].AsBool) expected.Add(row["id"].Value);
                var actual = new HashSet<string>(StringComparer.Ordinal);
                DAZDynamicItem[] items = clothing ? (DAZDynamicItem[])selector.clothingItems : (DAZDynamicItem[])selector.hairItems;
                foreach (var item in items) if (item != null && item.active) actual.Add(item.uid);
                if (!expected.SetEquals(actual)) return false;
            }
            return true;
        }
        private static IEnumerator Replay(bool reset)
        {
            busy = replaying = true; int generation = epoch;
            int restored = 0; var sc = SuperController.singleton;
            try
            {
                foreach (Atom atom in new List<Atom>(sc.GetAtoms()))
                {
                    if (generation != epoch || sc.isLoading || (!reset && !SavingEnabled)) yield break;
                    if (atom == null || atom.type != "Person") continue;
                    Dictionary<string, string> saved = null;
                    Exception failure = null;
                    try
                    {
                        var original = ReadRecord(atom, true);
                        if (original == null) { if (reset) Report(atom.uid + " 尚无原始状态，请重新加载原始场景后再重置"); continue; }
                        saved = reset ? original : ReadRecord(atom, false);
                    }
                    catch (Exception e) { failure = e; }
                    if (saved == null) { if (failure != null) Report(atom.uid + "：" + failure.Message); continue; }
                    try { SuiteSceneSnapshot.RestorePersistent(atom, saved); }
                    catch (Exception e) { failure = e; }
                    float deadline = Time.realtimeSinceStartup + 90f;
                    yield return null;
                    while (failure == null && generation == epoch && !sc.isLoading &&
                        (!Ready(atom) || !ItemsMatch(atom, saved)))
                    {
                        if (Time.realtimeSinceStartup >= deadline) { failure = new TimeoutException("人物资源未加载完成"); break; }
                        yield return new WaitForSecondsRealtime(.1f);
                    }
                    if (generation != epoch || sc.isLoading) yield break;
                    try
                    {
                        if (failure == null) { restored++; }
                        if (reset && failure == null) resetStates[atom.uid] = StateKey(SuiteSceneSnapshot.AuditCombinedCapture(atom));
                    }
                    catch (Exception e) { failure = e; }
                    if (failure != null) Report(atom.uid + " 还原未完成：" + failure.Message);
                    yield return null;
                }
                Report((reset ? "已恢复场景默认，硬盘记忆未改：" : "已恢复场景记忆：") + restored + " 个角色");
            }
            finally { if (generation == epoch) busy = replaying = false; }
        }
        private static void Report(string message)
        { Debug.Log("[SceneAppearance] " + message); if (SuperController.singleton != null) SuperController.LogMessage("场景外观记忆：" + message); }
    }
}
