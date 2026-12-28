using System;
using System.Reflection;
using MVR.FileManagement;
using SimpleJSON;

namespace Quest3TriggerUI.v1224EmbodyOwner
{
    internal static class PresetPathCompatibility
    {
        private static readonly MethodInfo Prepare = typeof(MeshVR.PresetManager)
            .GetMethod("LoadPresetPreFromJSON", BindingFlags.Instance | BindingFlags.NonPublic,
                null, new Type[] { typeof(JSONClass), typeof(bool) }, null);
        private static readonly FieldInfo Loading = typeof(MeshVR.PresetManagerControl)
            .GetField("isLoadingPreset", BindingFlags.Instance | BindingFlags.NonPublic);

        // Skin extracted from Appearance or VAR must retain the selected file's load directory,
        // not the SkinPresets manager's previously selected file or synthetic store path.
        internal static void LoadFilteredSkin(MeshVR.PresetManagerControl control,
            MeshVR.PresetManager manager, string path, JSONClass data)
        {
            if (control == null || manager == null || Prepare == null || Loading == null)
                throw new InvalidOperationException("Exact skin loader is unavailable.");
            if (data == null || string.IsNullOrEmpty(path) || FileManager.GetFileEntry(path, false) == null)
                throw new InvalidOperationException("Invalid skin preset source: " + path);
            bool previousLoading = (bool)Loading.GetValue(control);
            FileManager.PushLoadDirFromFilePath(path, false);
            try
            {
                Loading.SetValue(control, true);
                // Native PostLoadJSONRestore re-reads Atom.lastRestoredData when a new skin
                // base finishes loading. Resolve URL references within the source context first,
                // because that callback runs after the context is popped.
                NormalizeSkinTexturePaths(data);
                Prepare.Invoke(manager, new object[] { data, false });
                Atom target = control.containingAtom;
                if (target == null)
                    throw new InvalidOperationException("Skin preset target no longer exists.");
                target.SetLastRestoredData(manager.lastLoadedJSON,
                    manager.includeAppearance, manager.includePhysical);
                if (!manager.LoadPresetPost())
                    throw new InvalidOperationException("Selected skin preset failed to restore: " + path);
            }
            finally
            {
                Loading.SetValue(control, previousLoading);
                FileManager.PopLoadDir();
            }
        }
        internal static void NormalizeSkinTexturePaths(JSONClass data)
        {
            JSONArray rows = data == null ? null : data["storables"].AsArray;
            if (rows == null) return;
            foreach (JSONNode node in rows)
            {
                JSONClass row = node.AsObject;
                if (row == null) continue;
                string id = row["id"].Value;
                bool textures = id == "textures";
                bool material = id == "skin" || id == "teeth" || id == "tongue" || id == "mouth";
                if (!textures && !material) continue;
                foreach (string key in new System.Collections.Generic.List<string>(row.Keys))
                {
                    if (!(textures && key.EndsWith("Url", StringComparison.Ordinal)) &&
                        !(material && key.StartsWith("customTexture_", StringComparison.Ordinal))) continue;
                    string value = row[key].Value;
                    if (string.IsNullOrEmpty(value) || value == "NULL") continue;
                    string normalized = FileManager.NormalizeLoadPath(value);
                    if (normalized != value) row[key] = new JSONData(normalized);
                }
            }
        }
        // Legacy user-renamed files must keep their paths and favorites.
        // Run the native prepare/SetLastRestoredData/post sequence against the
        // selected file, without parsing its filename into a stale presetName.
        internal static bool TryLoad(Atom target, JSONStorable storable, string path)
        {
            if (!PresetFilenameRules.NeedsExactLoad(path)) return false;
            MeshVR.PresetManagerControl control = storable as MeshVR.PresetManagerControl;
            MeshVR.PresetManager manager = UiAssistHudLink.PresetManagerOf(control);
            if (manager == null || Prepare == null || Loading == null)
                throw new InvalidOperationException("Exact preset loader is unavailable: " + path);
            JSONClass json = JSON.Parse(FileManager.ReadAllText(path, false)).AsObject;
            if (json == null || json["storables"] == null)
                throw new InvalidOperationException("Invalid preset JSON: " + path);
            bool previousLoading = (bool)Loading.GetValue(control);
            FileManager.PushLoadDirFromFilePath(path, false);
            try
            {
                Loading.SetValue(control, true);
                Prepare.Invoke(manager, new object[] { json, false });
                target.SetLastRestoredData(manager.lastLoadedJSON,
                    manager.includeAppearance, manager.includePhysical);
                if (!manager.LoadPresetPost())
                    throw new InvalidOperationException("Selected preset failed to restore: " + path);
                return true;
            }
            finally
            {
                Loading.SetValue(control, previousLoading);
                FileManager.PopLoadDir();
            }
        }
    }
}
