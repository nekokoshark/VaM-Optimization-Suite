using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using MVR.FileManagement;
using SimpleJSON;

namespace Quest3TriggerUI
{
    internal static class PresetMorphSections
    {
        private sealed class BankPlan
        {
            internal DAZMorphBank Bank;
            internal bool Main;
            internal readonly Dictionary<DAZMorph, float> SplitDrivers = new Dictionary<DAZMorph, float>();
            internal readonly Dictionary<DAZMorph, float> Values = new Dictionary<DAZMorph, float>();
            internal readonly Dictionary<string, DAZMorph> Created = new Dictionary<string, DAZMorph>();
            internal readonly Dictionary<DAZMorph, PresetMorphSplit[]> Shapes = new Dictionary<DAZMorph, PresetMorphSplit[]>();

            internal PresetMorphSplit[] Shape(DAZMorph m)
            {
                PresetMorphSplit[] parts;
                if (Shapes.TryGetValue(m, out parts)) return parts;
                parts = new PresetMorphSplit[] { new PresetMorphSplit(), new PresetMorphSplit() };
                // Our body pieces intentionally include the head's height translation.
                // Keep that ownership on subsequent swaps rather than splitting it again.
                int generatedSide = GeneratedSide(m);
                if (generatedSide >= 0)
                {
                    parts[generatedSide].Add(m, 1f, false, false, ResolveChild, new HashSet<DAZMorph>());
                }
                else
                {
                    for (int i = 0; i < 2; i++) parts[i].Add(m, 1f, Main, i == 0, ResolveChild, new HashSet<DAZMorph>());
                    if (Main) PresetMorphSplit.BalanceHeight(parts[0], parts[1]);
                }
                Shapes.Add(m, parts);
                return parts;
            }

            private DAZMorph ResolveChild(string id)
            { return Bank.GetMorph(id); }

            internal DAZMorph Split(DAZMorph source, int side)
            {
                DAZMorph split = Shape(source)[side].MakeMorph();
                string digest;
                // Identity includes geometry, side, deltas and formulas, not display names.
                using (MemoryStream stream = new MemoryStream())
                using (BinaryWriter writer = new BinaryWriter(stream))
                {
                    writer.Write(Bank.geometryId ?? ""); writer.Write(side);
                    foreach (DAZMorphVertex d in split.deltas)
                    { writer.Write(d.vertex); writer.Write(d.delta.x); writer.Write(d.delta.y); writer.Write(d.delta.z); }
                    foreach (DAZMorphFormula f in split.formulas)
                    { writer.Write((int)f.targetType); writer.Write(f.target ?? ""); writer.Write(f.multiplier); }
                    writer.Flush();
                    using (SHA256 sha = SHA256.Create()) digest = BitConverter.ToString(sha.ComputeHash(stream.ToArray())).Replace("-", "").ToLowerInvariant();
                }
                string name = "Q3MD_" + (side == 0 ? "Face_" : "Body_") + digest;
                string path = Bank.autoImportFolder.TrimEnd('/', '\\') + "/Quest3MorphDock/" + name + ".vmi";
                string uid = FileManager.NormalizeID(path);
                DAZMorph existing = Bank.GetMorphByUid(uid);
                if (existing != null) return existing;
                if (Created.TryGetValue(uid, out existing)) return existing;
                split.morphName = name;
                split.displayName = (side == 0 ? "收藏面部 " : "收藏身体 ") + digest.Substring(0, 12);
                split.uid = uid; split.metaLoadPath = path;
                split.deltasLoadPath = Path.ChangeExtension(path, ".vmb").Replace('\\', '/');
                split.morphBank = Bank;
                Created.Add(uid, split);
                return split;
            }

            internal void AddValue(DAZMorph m, float value)
            {
                float old;
                if (!Values.TryGetValue(m, out old)) old = m.morphValue;
                PresetMorphSplit.Finite(old + value);
                Values[m] = old + value;
            }
        }

        internal static JSONArray Morphs(JSONNode root)
        {
            if (root == null) return null;
            if (root["storables"] == null) return null;
            JSONArray storables = root["storables"].AsArray;
            if (storables == null) return null;
            for (int i = 0; i < storables.Count; i++)
                if ((string)storables[i]["id"] == "geometry")
                    return storables[i]["morphs"] == null ? null : storables[i]["morphs"].AsArray;
            return null;
        }

        internal static bool Accepts(string path)
        {
            try { return Morphs(JSON.Parse(FileManager.ReadAllText(path, false))) != null; }
            catch (Exception) { return false; }
        }

        internal static string PresetUid(string uid, string path)
        {
            uid = uid.Replace('\\', '/');
            if (uid.StartsWith("SELF:/", StringComparison.OrdinalIgnoreCase))
            {
                int colon = path.IndexOf(":/", StringComparison.Ordinal);
                // A drive-letter path is not a VAR package identifier.
                if (colon <= 1) throw new InvalidOperationException("SELF 变形缺少资源包上下文: " + uid);
                uid = path.Substring(0, colon) + uid.Substring(4);
            }
            return FileManager.NormalizeID(uid);
        }

        private static bool Appearance(DAZMorph m)
        { return m != null && !m.disable && !m.isPoseControl && !m.isDriven && !m.hasMCMFormulas; }

        private static DAZMorph Resolve(JSONNode entry, string path, List<BankPlan> banks, out string skipped)
        {
            string uid = entry["uid"], name = entry["name"];
            skipped = null;
            if (!string.IsNullOrEmpty(uid))
            {
                try { uid = PresetUid(uid, path); }
                catch (InvalidOperationException e) { skipped = e.Message; return null; }
                foreach (BankPlan b in banks)
                {
                    DAZMorph m = b.Bank.GetMorphByUid(uid);
                    if (m != null) return m;
                }
                // Do not substitute a different package/version just because its label matches.
                skipped = "预设缺少变形: " + uid; return null;
            }
            DAZMorph found = null;
            foreach (BankPlan b in banks) foreach (DAZMorph m in b.Bank.morphs)
            {
                if (m.resolvedDisplayName != name) continue;
                if (found != null && found != m) { skipped = "预设变形重名，请使用带 UID 的预设: " + name; return null; }
                found = m;
            }
            if (found == null) skipped = "预设缺少变形: " + name;
            return found;
        }

        internal static void Apply(Atom target, string path, bool face)
        {
            DAZCharacterSelector selector;
            List<string> skipped;
            List<BankPlan> banks = Prepare(target, path, face, out selector, out skipped);
            if (banks.Count == 0) return;
            // Immutable native VMI/VMB assets make split morphs survive ordinary scene saves/reloads.
            // The dock's 保存/读取 buttons remain disabled; these are internal split resources.
            foreach (BankPlan b in banks) foreach (DAZMorph m in b.Created.Values) Persist(m);
            foreach (BankPlan b in banks)
            {
                RegisterGeneratedMorphs(b.Bank, b.Created.Values);
                foreach (KeyValuePair<DAZMorph, float> p in b.Values)
                    if (p.Value != 0f && (!b.Bank.morphs.Contains(p.Key) ||
                        !object.ReferenceEquals(b.Bank.GetMorphByUid(p.Key.uid), p.Key)))
                        throw new InvalidOperationException("拆分变形尚未进入运行列表，原外观保持不变: " + p.Key.uid);
            }
            Dictionary<DAZMorph, float[]> previous = new Dictionary<DAZMorph, float[]>();
            foreach (BankPlan b in banks) foreach (DAZMorph m in b.Values.Keys)
                previous[m] = new float[] { m.morphValue, m.min, m.max };
            try
            {
                // Remove old full/pure contributions first, then apply the selected/preserved parts.
                foreach (BankPlan b in banks) foreach (KeyValuePair<DAZMorph, float> p in b.Values)
                    if (p.Value == 0f) p.Key.morphValueAdjustLimits = 0f;
                foreach (BankPlan b in banks) foreach (KeyValuePair<DAZMorph, float> p in b.Values)
                    if (p.Value != 0f) p.Key.morphValueAdjustLimits = p.Value;
                RefreshSelector(selector);
                if (skipped.Count != 0 && Quest3TriggerUIPlugin.Log != null)
                    Quest3TriggerUIPlugin.Log.LogWarning("变形预设部分应用（跳过不可用项 " + skipped.Count + "）： " + path + "\n" + string.Join("\n", skipped.ToArray()));
            }
            catch
            {
                foreach (KeyValuePair<DAZMorph, float[]> p in previous)
                { p.Key.morphValueAdjustLimits = p.Value[0]; p.Key.min = p.Value[1]; p.Key.max = p.Value[2]; }
                throw;
            }
        }

        private static List<BankPlan> Prepare(Atom target, string path, bool face, out DAZCharacterSelector selector, out List<string> skipped)
        {
            selector = null;
            skipped = new List<string>();
            if (target == null || !SceneQuickActions.IsGender(target, "Female")) return new List<BankPlan>();
            SuperController sc = SuperController.singleton;
            if (sc == null || sc.isLoading || sc.GetAtomByUid(target.uid) != target) return new List<BankPlan>();
            selector = target.GetStorableByID("geometry") as DAZCharacterSelector;
            if (selector == null || selector.morphBank1 == null) throw new InvalidOperationException("女角色变形库尚未就绪");
            if (selector.morphBank1.connectedMesh == null || selector.morphBank1.connectedMesh.numBaseVertices != 21556)
                throw new InvalidOperationException("变形收藏需要 Genesis 2 人物网格");
            JSONArray entries = Morphs(JSON.Parse(FileManager.ReadAllText(path, false)));
            if (entries == null) throw new InvalidOperationException("人物预设没有 geometry.morphs");
            List<BankPlan> banks = new List<BankPlan>();
            foreach (DAZMorphBank bank in new DAZMorphBank[] { selector.morphBank1, selector.morphBank2, selector.morphBank3 })
            {
                if (bank == null) continue;
                bool duplicate = false;
                foreach (BankPlan b in banks) if (b.Bank == bank) duplicate = true;
                if (!duplicate) banks.Add(new BankPlan { Bank = bank, Main = bank == selector.morphBank1 });
            }
            // Native legacy presets may keep transient VMI files next to the VAP.
            int slash = path.Replace('\\', '/').LastIndexOf('/');
            if (slash >= 0) foreach (BankPlan b in banks)
                if (b.Bank.LoadTransientMorphs(path.Substring(0, slash))) b.Bank.RebuildAllLookups();
            Dictionary<DAZMorph, float> wanted = new Dictionary<DAZMorph, float>();
            for (int i = 0; i < entries.Count; i++)
            {
                float value;
                if (!float.TryParse((string)entries[i]["value"], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out value))
                    throw new InvalidOperationException("预设变形数值无效");
                PresetMorphSplit.Finite(value);
                // Zero-valued missing optional dependencies do not contribute to either part.
                if (value == 0f) continue;
                string unavailable;
                DAZMorph m = Resolve(entries[i], path, banks, out unavailable);
                if (m == null) { skipped.Add(unavailable); continue; }
                if (m.disable) { skipped.Add("预设变形已被禁用: " + m.uid); continue; }
                // isDriven describes the current character, not the incoming preset.
                if (m.isPoseControl || m.hasMCMFormulas) continue;
                if (wanted.ContainsKey(m)) throw new InvalidOperationException("预设重复变形: " + m.uid);
                wanted.Add(m, value);
            }
            HashSet<DAZMorph> drivenSource = new HashSet<DAZMorph>();
            foreach (DAZMorph m in wanted.Keys) CollectDriven(m, drivenSource, new HashSet<DAZMorph>());
            foreach (DAZMorph child in drivenSource) wanted.Remove(child);
            int chosen = face ? 0 : 1;
            // Missing references (including stale pose controls) must not block the
            // usable appearance. Never guess a different UID. If no requested-side
            // contribution survived in a partial preset, preserve the current side.
            if (skipped.Count != 0)
            {
                bool hasChosen = false;
                foreach (BankPlan b in banks) foreach (DAZMorph m in wanted.Keys)
                    if (m.morphBank == b.Bank && b.Shape(m)[chosen].HasData) hasChosen = true;
                if (!hasChosen) throw new InvalidOperationException("预设缺少可用的" + (face ? "面部" : "身体") + "变形，原外观保持不变： " + string.Join("; ", skipped.ToArray()));
            }
            // Prepare every delta, dependency and assignment before touching appearance values.
            foreach (BankPlan b in banks)
            {
                foreach (DAZMorph m in b.Bank.morphs)
                {
                    if (!Appearance(m) || m.morphValue == 0f) continue;
                    PresetMorphSplit[] parts = b.Shape(m);
                    if (!parts[chosen].HasData) continue;
                    b.Values[m] = 0f;
                    if (parts[1 - chosen].HasData)
                    {
                        b.AddValue(b.Split(m, 1 - chosen), m.morphValue);
                        b.SplitDrivers[m] = m.morphValue;
                    }
                }
                HashSet<DAZMorph> clearedChildren = new HashSet<DAZMorph>();
                foreach (DAZMorph old in b.Values.Keys)
                    if (b.Values[old] == 0f) CollectDriven(old, clearedChildren, new HashSet<DAZMorph>());
                foreach (KeyValuePair<DAZMorph, float> pair in wanted)
                {
                    DAZMorph m = pair.Key;
                    if (m.morphBank != b.Bank) continue;
                    PresetMorphSplit[] parts = b.Shape(m);
                    if (!parts[chosen].HasData) continue;
                    // Independent split data also avoids an old zeroing driver wiping a
                    // newly selected child morph on the native morph update next frame.
                    bool drivesChild = false;
                    if (m.formulas != null) foreach (DAZMorphFormula f in m.formulas)
                        if (f.targetType == DAZMorphFormulaTargetType.MorphValue) drivesChild = true;
                    if (!parts[1 - chosen].HasData && !drivesChild && !clearedChildren.Contains(m))
                        b.Values[m] = pair.Value; // Pure section: retain native identity and MCM links.
                    else
                    {
                        b.AddValue(b.Split(m, chosen), pair.Value);
                        b.SplitDrivers[m] = pair.Value;
                    }
                }
            }
            foreach (BankPlan b in banks) CheckDynamicDependencies(b, wanted);
            return banks;
        }

        internal static JSONClass Validate(Atom target, string path, bool face)
        {
            DAZCharacterSelector selector;
            List<string> skipped;
            List<BankPlan> banks = Prepare(target, path, face, out selector, out skipped);
            if (banks.Count == 0) throw new InvalidOperationException("验证目标未就绪");
            int native = 0, split = 0;
            foreach (BankPlan b in banks) foreach (var p in b.Values)
                if (p.Value != 0f) { if (GeneratedSide(p.Key) >= 0) split++; else native++; }
            var row = new JSONClass(); row["path"] = path; row["side"] = face ? "face" : "body";
            row["nativeAssignments"].AsInt = native; row["splitAssignments"].AsInt = split;
            row["appearanceWrites"].AsInt = 0; row["status"] = "PASS";
            row["skippedMorphs"].AsInt = skipped.Count;
            var warnings = new JSONArray(); foreach (string warning in skipped) warnings.Add(warning); row["warnings"] = warnings;
            return row;
        }

        internal static void RegisterGeneratedMorphs(DAZMorphBank bank, IEnumerable<DAZMorph> created)
        {
            // v4.6.333/334 put runtime morphs in a sub-bank's pending list,
            // then rebuilt only the parent lookup. Those invisible values must
            // not suddenly activate (or win a duplicate UID) on the next click.
            HashSet<DAZMorph> activeList = new HashSet<DAZMorph>(bank.morphs);
            HashSet<DAZMorphSubBank> touched = new HashSet<DAZMorphSubBank>();
            foreach (DAZMorphSubBank sub in bank.GetComponentsInChildren<DAZMorphSubBank>(true))
            {
                List<DAZMorph> runtime = sub.runtimeMorphs;
                if (runtime == null) continue;
                for (int i = runtime.Count - 1; i >= 0; i--)
                    if (GeneratedSide(runtime[i]) >= 0 && !activeList.Contains(runtime[i]) &&
                        !sub.combinedMorphs.Contains(runtime[i]))
                    { runtime.RemoveAt(i); touched.Add(sub); }
            }
            foreach (DAZMorph m in created)
            {
                if (!bank.AddMorphUsingSubBanks(m) || m.morphSubBank == null)
                    throw new InvalidOperationException("注册拆分变形失败: " + m.uid);
                touched.Add(m.morphSubBank);
            }
            // Complete the actual native runtime-add transaction BEFORE
            // rebuilding the bank and BEFORE zeroing any old appearance.
            foreach (DAZMorphSubBank sub in touched)
                sub.CompleteRuntimeMorphAdd();
            bank.RebuildAllLookups();
            foreach (DAZMorph m in created)
                if (!bank.morphs.Contains(m) || !object.ReferenceEquals(bank.GetMorphByUid(m.uid), m))
                    throw new InvalidOperationException("拆分变形运行注册失败: " + m.uid);
        }

        private static void CheckDynamicDependencies(BankPlan plan, Dictionary<DAZMorph, float> wanted)
        {
            // Only split-away identities can lose native correction links. Pure sections
            // retain their original IDs; ignored incoming body/face entries are not changes.
            HashSet<string> affected = new HashSet<string>();
            foreach (DAZMorph source in plan.SplitDrivers.Keys)
            {
                if (GeneratedSide(source) >= 0) continue;
                affected.Add(source.morphName);
                HashSet<DAZMorph> descendants = new HashSet<DAZMorph>();
                CollectDriven(source, descendants, new HashSet<DAZMorph>());
                foreach (DAZMorph child in descendants) affected.Add(child.morphName);
            }
            if (affected.Count == 0) return;
            foreach (DAZMorph m in plan.Bank.morphs)
            {
                if (m.formulas == null) continue;
                bool linked = false, dormant = false;
                foreach (DAZMorphFormula f in m.formulas)
                {
                    if (f.targetType != DAZMorphFormulaTargetType.MCM && f.targetType != DAZMorphFormulaTargetType.MCMMult) continue;
                    DAZMorph input = plan.Bank.GetMorph(f.target);
                    float after;
                    // An unchanged zero appearance multiplier disables the correction,
                    // but an expression/pose input may change next frame and is not inert.
                    bool zero = input != null &&
                        !input.isPoseControl && !input.isDriven && !input.hasMCMFormulas &&
                        !affected.Contains(input.morphName) && input.morphValue == 0f &&
                        (!plan.Values.TryGetValue(input, out after) || after == 0f);
                    // Native MCM assigns, MCMMult multiplies; a later assignment
                    // replaces both earlier dependencies and any earlier zero product.
                    if (f.targetType == DAZMorphFormulaTargetType.MCM)
                    {
                        linked = affected.Contains(f.target);
                        dormant = input == null || zero || f.multiplier == 0f;
                    }
                    else
                    {
                        linked |= affected.Contains(f.target);
                        dormant |= zero;
                    }
                }
                if (linked && !dormant)
                    throw new InvalidOperationException("拆分涉及动态校正联动，当前外观保持不变: " + m.uid);
            }
        }

        private static void CollectDriven(DAZMorph m, HashSet<DAZMorph> children, HashSet<DAZMorph> stack)
        {
            if (!stack.Add(m)) throw new InvalidOperationException("变形联动循环: " + m.uid);
            if (m.formulas != null) foreach (DAZMorphFormula f in m.formulas)
            {
                if (f.targetType != DAZMorphFormulaTargetType.MorphValue) continue;
                DAZMorph child = m.morphBank.GetMorph(f.target);
                // Native DAZMorphBank ignores unresolved MorphValue targets.
                // An orphan formula is not a missing preset morph/asset.
                if (child == null) continue;
                children.Add(child);
                CollectDriven(child, children, stack);
            }
            stack.Remove(m);
        }

        private static int GeneratedSide(DAZMorph m)
        {
            string path = (m.metaLoadPath ?? "").Replace('\\', '/');
            if (path.IndexOf("/Quest3MorphDock/Q3MD_", StringComparison.Ordinal) < 0) return -1;
            if ((m.morphName ?? "").StartsWith("Q3MD_Face_", StringComparison.Ordinal)) return 0;
            if ((m.morphName ?? "").StartsWith("Q3MD_Body_", StringComparison.Ordinal)) return 1;
            return -1;
        }

        private static void RefreshSelector(DAZCharacterSelector selector)
        {
            if (selector.morphsControlUI != null)
            { selector.morphsControlUI.ResyncMorphs(); selector.morphsControlUI.ForceCategoryRefresh(); }
            if (selector.morphsControlUIAlt != null)
            { selector.morphsControlUIAlt.ResyncMorphs(); selector.morphsControlUIAlt.ForceCategoryRefresh(); }
            System.Reflection.MethodInfo registry = typeof(DAZCharacterSelector).GetMethod("ResyncMorphRegistry",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (registry == null) throw new MissingMethodException("DAZCharacterSelector.ResyncMorphRegistry");
            registry.Invoke(selector, null);
        }

        private static void Persist(DAZMorph morph)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(morph.metaLoadPath));
            JSONClass meta = morph.GetMetaJSON();
            if (meta == null) throw new InvalidOperationException("拆分变形元数据无效");
            // Write only new content-addressed files; never overwrite a user morph.
            byte[] bytes;
            using (MemoryStream stream = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(stream))
            {
                writer.Write(morph.deltas.Length);
                foreach (DAZMorphVertex d in morph.deltas)
                { writer.Write(d.vertex); writer.Write(d.delta.x); writer.Write(d.delta.y); writer.Write(d.delta.z); }
                writer.Flush(); bytes = stream.ToArray();
            }
            WriteSameOrNew(morph.deltasLoadPath, bytes);
            WriteSameOrNew(morph.metaLoadPath, Encoding.UTF8.GetBytes(meta.ToString("  ")));
        }

        private static void WriteSameOrNew(string path, byte[] bytes)
        {
            if (File.Exists(path))
            {
                byte[] old = File.ReadAllBytes(path);
                if (old.Length != bytes.Length) throw new IOException("拆分变形资源已变更: " + path);
                for (int i = 0; i < old.Length; i++) if (old[i] != bytes[i]) throw new IOException("拆分变形资源已变更: " + path);
                return;
            }
            using (FileStream stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                stream.Write(bytes, 0, bytes.Length);
        }
    }
}
