using System;
using System.Collections;
using System.Reflection;
using UnityEngine;
namespace Quest3TriggerUI
{
    // Donor boundary stubs are resolved to exact existing methods by MergeAceFull.
    // These placeholders are never transplanted.
    internal static class UiAssistHudLink
    {
        internal static void CancelPending() {}
        internal static Atom ClothingEditorTarget() { return null; }
        internal static void RefreshClothingEditorCaches() {}
        internal static void RememberClothingEditor(Assembly a) {}
    }
    internal sealed class SceneQuickActions
    {
        private enum PersonGenderFilter { Any, Male, Female }
        private readonly MonoBehaviour _host;
        private static Atom FindClosestPerson(bool male) { return null; }
        private static Atom FindClosestPerson(PersonGenderFilter gender, bool fallback) { return null; }
        private static void LogError(string s) {}
        private static void LogInfo(string s) {}
        private static void ForcePersonEditorOpen(Atom a) {}
        private IEnumerator OpenPersonPanel(Atom a, string tab) { return null; }
        private void OpenUiAssistClothingEditor(bool refresh)
        {
            UiAssistHudLink.CancelPending();
            Atom target = refresh ? UiAssistHudLink.ClothingEditorTarget() : null;
            if (target == null) target = FindClosestPerson(false);
            if (target == null) target = FindClosestPerson(PersonGenderFilter.Any, true);
            if (target == null) { LogError("UIAssist clothing editor: no Person atom exists in the scene."); return; }
            UiAssistAceBinding binding = null;
            try {
                string reason;
                binding = UiAssistAceBinding.FindActive(out reason);
                if (binding == null || !binding.Configure(target.name)) {
                    LogInfo("UIAssist clothing editor unavailable; opening native clothing tab: " + reason);
                    _host.StartCoroutine(OpenPersonPanel(target, "Clothing"));
                    return;
                }
                if (refresh) {
                    UiAssistHudLink.RefreshClothingEditorCaches();
                    binding.RefreshIfReused(target.name);
                }
                ForcePersonEditorOpen(target);
                binding.Activate();
                SuperController.singleton.activeUI = SuperController.ActiveUI.None;
                SuperController.singleton.ShowMainHUD(true, false);
                binding.BuildAndShow(target.name);
                UiAssistHudLink.RememberClothingEditor(binding.Editor.GetType().Assembly);
            }
            catch(Exception exception) {
                if(binding != null) try { binding.Restore(); }
                    catch(Exception restore){LogError("UIAssist restore failed: " + restore.Message);}
                LogError("UIAssist clothing editor open failed; using native clothing tab: " + exception.Message);
                _host.StartCoroutine(OpenPersonPanel(target, "Clothing"));
            }
        }
    }
}
