using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using SimpleJSON;
namespace Quest3TriggerUI {
    internal static class SuiteSceneSnapshot
    {
        private static readonly MethodInfo Store = typeof(MeshVR.PresetManager).GetMethod("StoreStorables", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo ManagerField = typeof(MeshVR.PresetManagerControl).GetField("pm", BindingFlags.Instance | BindingFlags.NonPublic);
        private static MeshVR.PresetManager Manager(MeshVR.PresetManagerControl c)
        { return c == null || ManagerField == null ? null : ManagerField.GetValue(c) as MeshVR.PresetManager; }
        internal static JSONClass Geometry(JSONClass source)
        { var rows=source==null?null:source["storables"] as JSONArray; if(rows!=null)foreach(JSONNode row in rows)if(row["id"].Value=="geometry")return row.AsObject; return null; }
        internal static Dictionary<string,string> AuditCombinedCapture(Atom target)
        {
            var selector=target.GetStorableByID("geometry") as DAZCharacterSelector;
            if(selector==null)throw new InvalidOperationException("人物尚未加载");
            return new Dictionary<string,string>{
                {"AppearancePresets", Encode(CaptureManager(target,"AppearancePresets"))},
                {"HairPresets", Encode(CaptureItems(selector,false))},
                {"ClothingPresets", Encode(CaptureItems(selector,true))},
                {"effects","[]"}, {"tracking","{}"}
            };
        }
        internal static void RestorePersistent(Atom target, Dictionary<string,string> data)
        {
            var selector=target.GetStorableByID("geometry") as DAZCharacterSelector;
            if(selector==null)throw new InvalidOperationException("人物尚未加载");
            var locks=target.presetManagerControls; bool[] previous=new bool[locks.Count];
            var combined=new JSONClass(); var combinedRows=new JSONArray(); combined["storables"]=combinedRows;
            var combinedById=new Dictionary<string,JSONClass>();
            // Validate all three independent sections before touching the character.
            foreach(string section in new[]{"AppearancePresets","HairPresets","ClothingPresets"})
                if(!data.ContainsKey(section)||Manager(target.GetStorableByID(section) as MeshVR.PresetManagerControl)==null||Geometry(JSON.Parse(data[section]).AsObject)==null)
                    throw new InvalidOperationException("还原入口或内容缺失："+section);
            try
            {
                for(int i=0;i<locks.Count;i++)if(locks[i]!=null){previous[i]=locks[i].lockParams;locks[i].lockParams=false;}
                foreach(string section in new[]{"AppearancePresets","HairPresets","ClothingPresets"})
                {
                    var json=JSON.Parse(data[section]).AsObject;
                    if(section=="ClothingPresets")AddDisabledItems(json,selector.clothingItems,"clothing");
                    if(section=="HairPresets")AddDisabledItems(json,selector.hairItems,"hair");
                    foreach(JSONClass row in json["storables"].AsArray)
                    {
                        string id=row["id"];JSONClass merged;
                        if(!combinedById.TryGetValue(id,out merged)){merged=new JSONClass();combinedById[id]=merged;combinedRows.Add(merged);}
                        foreach(var key in row.Keys)merged[key]=row[key];
                    }
                    LoadSnapshot(target,section,json);
                }
                if(combinedRows.Count!=0)target.SetLastRestoredData(combined,true,true);
            }
            finally {for(int i=0;i<locks.Count;i++)if(locks[i]!=null)locks[i].lockParams=previous[i];}
        }
        private static JSONClass CaptureManager(Atom target, string section)
        {
            var control = target.GetStorableByID(section) as MeshVR.PresetManagerControl;
            var pm = Manager(control);
            if (pm == null || Store == null) throw new InvalidOperationException("缺少撤销所需的预设管理器：" + section);
            bool physical = pm.includePhysical, appearance = pm.includeAppearance;
            var json = new JSONClass();
            try { pm.includePhysical = false; pm.includeAppearance = true; Store.Invoke(pm, new object[] { json, true }); }
            finally { pm.includePhysical = physical; pm.includeAppearance = appearance; if (physical || !appearance) pm.SyncParamsLocked(); }
            // Appearance undo must not reset clothing, animation or pose controls.
            if (section == "AppearancePresets")
            {
                var geo = Geometry(json);
                if (geo != null) { geo.Remove("clothing"); geo.Remove("hair"); }
                var filtered = new JSONArray();
                foreach (JSONNode st in json["storables"].AsArray)
                {
                    var live = target.GetStorableByID(st["id"]);
                    if (live != null && (live.GetComponentInParent<DAZClothingItem>() != null || live.GetComponentInParent<DAZHairGroup>() != null)) continue;
                    filtered.Add(st);
                }
                json["storables"] = filtered;
            }
            return json;
        }
        internal static JSONClass CaptureItems(DAZCharacterSelector selector, bool clothing)
        {
            var root = new JSONClass(); var storables = new JSONArray(); var geometry = new JSONClass(); var items = new JSONArray();
            geometry["id"] = "geometry"; geometry[clothing ? "clothing" : "hair"] = items; storables.Add(geometry);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            DAZDynamicItem[] all = clothing ? (DAZDynamicItem[])selector.clothingItems : (DAZDynamicItem[])selector.hairItems;
            foreach (var item in all)
            {
                if (item == null || !item.active) continue;
                var entry = new JSONClass(); entry["id"] = item.uid; entry["internalId"] = item.internalUid; entry["enabled"].AsBool = true; items.Add(entry);
                foreach (var st in item.GetComponentsInChildren<JSONStorable>(true))
                {
                    if (st == null || string.IsNullOrEmpty(st.storeId) || !seen.Add(st.storeId)) continue;
                    bool old = st.isPresetStore;
                    try { st.isPresetStore = true; var value = st.GetJSON(true, true, true); value["id"] = st.storeId; storables.Add(value); }
                    finally { st.isPresetStore = old; }
                }
            }
            root["storables"] = storables; root["setUnlistedParamsToDefault"].AsBool = false; return root;
        }
        internal static void AddDisabledItems(JSONClass saved, DAZDynamicItem[] current, string field)
        {
            var items = Geometry(saved)[field].AsArray;
            var keep = new HashSet<string>(StringComparer.Ordinal);
            foreach (JSONNode row in items) keep.Add(row["id"]);
            foreach (var item in current)
                if (item != null && item.active && !keep.Contains(item.uid))
                { var row = new JSONClass(); row["id"] = item.uid; row["internalId"] = item.internalUid; row["enabled"].AsBool = false; items.Add(row); }
        }
        internal static void LoadSnapshot(Atom target, string section, JSONClass json)
        {
            if (section == "eyes")
            {
                foreach (JSONClass st in json["storables"].AsArray)
                { var live = target.GetStorableByID(st["id"]); if (live == null) throw new InvalidOperationException("眼部参数已不可用"); live.RestoreFromJSON(st, false, true, null, false); live.LateRestoreFromJSON(st, false, true, false); }
                return;
            }
            var ctl = target.GetStorableByID(section) as MeshVR.PresetManagerControl;
            var pm = Manager(ctl);
            if (pm == null) throw new InvalidOperationException("还原入口不存在：" + section);
            bool physical = pm.includePhysical, appearance = pm.includeAppearance;
            var clothing = target.GetStorableByID("ClothingPresets") as MeshVR.PresetManagerControl;
            var hair = target.GetStorableByID("HairPresets") as MeshVR.PresetManagerControl;
            bool clothingLock = clothing != null && clothing.lockParams, hairLock = hair != null && hair.lockParams;
            string temp = null;
            try
            {
                if (section == "AppearancePresets") { if (clothing != null) clothing.lockParams = true; if (hair != null) hair.lockParams = true; }
                pm.includePhysical = section == "ClothingPresets" || section == "HairPresets";
                pm.includeAppearance = true;
                json["setUnlistedParamsToDefault"].AsBool = section == "AppearancePresets";
                // The native loaders consult this data again as asynchronous items register.
                target.SetLastRestoredData(json, true, pm.includePhysical);
                if (section == "HairPresets")
                {
                    string dir = pm.GetStoreFolderPath(false); Directory.CreateDirectory(dir);
                    temp = Path.Combine(dir, pm.storeName + "_Q3Undo_" + Guid.NewGuid().ToString("N") + ".vap");
                    File.WriteAllText(temp, Encode(json), new UTF8Encoding(false));
                    var url = ctl.GetUrlJSONParam("presetBrowsePath"); var auto = ctl.GetBoolJSONParam("loadPresetOnSelect");
                    string oldUrl = url.val; bool oldAuto = auto.val;
                    try { auto.val = false; url.val = SuperController.singleton.NormalizePath(temp); if (!pm.LoadPreset()) throw new InvalidOperationException("原生发型还原失败"); }
                    finally { url.val = oldUrl; auto.val = oldAuto; }
                }
                else pm.LoadPresetFromJSON(json, false);
            }
            finally
            {
                bool flagsChanged = pm.includePhysical != physical || pm.includeAppearance != appearance;
                pm.includePhysical = physical; pm.includeAppearance = appearance;
                if (clothing != null) clothing.lockParams = clothingLock; if (hair != null) hair.lockParams = hairLock;
                if (flagsChanged) pm.SyncParamsLocked();
                if (temp != null && File.Exists(temp)) File.Delete(temp);
            }
        }
        internal static string Encode(JSONNode value)
        { var text = new StringBuilder(); Write(text, value); return text.ToString(); }
        private static void Write(StringBuilder text, JSONNode value)
        {
            var obj = value as JSONClass; var array = value as JSONArray;
            if (obj != null)
            {
                text.Append('{'); var keys = new List<string>(obj.Keys); keys.Sort(StringComparer.Ordinal); bool comma = false;
                foreach (string key in keys) { if (comma) text.Append(','); comma = true; text.Append(new JSONData(key).ToString()).Append(':'); Write(text, obj[key]); } text.Append('}');
            }
            else if (array != null) { text.Append('['); for (int i = 0; i < array.Count; i++) { if (i != 0) text.Append(','); Write(text, array[i]); } text.Append(']'); }
            else text.Append(value == null ? "null" : value.ToString());
        }

    }
}
