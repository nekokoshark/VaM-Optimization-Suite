using System;
using SimpleJSON;

namespace Quest3TriggerUI.v03InputCandidate
{
    internal static class PresetHeadApply
    {
        internal static void Apply(Atom target, string path, SceneQuickActions quick)
        {
            if (!UiOnlyGuard.HeadAllowed) { if (Quest3TriggerUIPlugin.Log != null) Quest3TriggerUIPlugin.Log.LogWarning("Head compatibility contract differs. No head or hair changes applied."); return; }
            SuperController sc = SuperController.singleton;
            if (target == null || !SceneQuickActions.IsGender(target, "Female") ||
                sc == null || sc.isLoading || sc.GetAtomByUid(target.uid) != target) return;
            // Hair's native loader validates before invoking the face operation.
            // A failed face split exits before hair dispatch; no full-person load.
            quick.LoadExtractedPreset(target, path, "HairPresets", "换头",
                new Func<JSONClass, JSONClass>(ExtractHair), true,
                delegate { PresetMorphSections.Apply(target, path, true); });
        }

        private static JSONClass ExtractHair(JSONClass source)
        { return SceneQuickActions.ExtractSectionPreset(source, "hair"); }
    }
}
