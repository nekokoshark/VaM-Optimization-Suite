using System;
using System.Reflection;
using HarmonyLib;

namespace Quest3TriggerUI {
    // Keep stock undo on explicit editor actions while supporting Harmony 2.0,
    // which accepts indexed parameters (__0, __1...) but not __args.
    internal static class PersonUndoHooks
    {
        private const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        internal static void Install(Assembly assembly, Harmony harmony)
        {
            foreach (string typeName in new[] { "JayJayWon.ActiveClothingEditorDisplay", "JayJayWon.ACEPlusDisplay", "JayJayWon.ClothingItemPreset" })
            {
                Type type = assembly.GetType(typeName); if (type == null) continue;
                foreach (MethodInfo method in type.GetMethods(Flags | BindingFlags.DeclaredOnly))
                    if (method.Name == "RemoveSelectedButtonActivated" || method.Name == "UndressSelectedButtonActivated" ||
                        method.Name == "RemoveButtonActivated" || method.Name == "UndressButtonActivated" ||
                        typeName == "JayJayWon.ClothingItemPreset" && method.Name == "LoadPreset")
                        PatchOne(method, harmony);
            }
            var aui = AssemblyCatalog.FindByType("AUI.ClothingUI.ClothingPanel");
            var panel = aui == null ? null : aui.GetType("AUI.ClothingUI.ClothingPanel");
            if (panel != null)
                foreach (MethodInfo method in panel.GetMethods(Flags | BindingFlags.DeclaredOnly))
                    if (method.Name == "ToggleActive") PatchOne(method, harmony);
        }
        private static void PatchOne(MethodInfo method, Harmony harmony)
        {
            if (method.IsAbstract || method.ContainsGenericParameters) return;
            ParameterInfo[] args = method.GetParameters();
            int best = -1;
            // Inspect the actual method signature, prefer a typed clothing item
            // over a string argument (which can also be a path).
            for (int i=0; i<args.Length && i<4; i++)
                if (typeof(DAZClothingItem).IsAssignableFrom(args[i].ParameterType)) {best=i;break;}
            if(best < 0) for(int i=0;i<args.Length && i<4;i++)
                if(args[i].ParameterType==typeof(string)) {best=i;break;}
            if(method.IsStatic && best<0) return;
            string prefix = method.IsStatic ? "BeforeStatic" : "BeforeInstance";
            if(best>=0) prefix += best.ToString(System.Globalization.CultureInfo.InvariantCulture);
            try {
                harmony.Patch(method, prefix: new HarmonyMethod(typeof(PersonUndoHooks), prefix),
                    finalizer: new HarmonyMethod(typeof(PersonUndoHooks), "After"));
            } catch(Exception e) {
                UnityEngine.Debug.LogWarning("Quest3TriggerUI clothing undo hook failed: "+method.DeclaringType.FullName+"."+method.Name+": "+e.Message);
            }
        }
        private static object Field(object instance, string name)
        {
            for (Type type = instance == null ? null : instance.GetType(); type != null; type = type.BaseType)
            { var field = type.GetField(name, Flags | BindingFlags.DeclaredOnly); if (field != null) return field.GetValue(instance); }
            return null;
        }
        private static void BeginEdit(object instance, object argument, ref PersonUndo.Edit state)
        {
            Atom target = null;
            var item = argument as DAZClothingItem;
            if (item != null) target=item.containingAtom;
            var uid = argument as string;
            if(target==null && uid!=null && SuperController.singleton!=null) target=SuperController.singleton.GetAtomByUid(uid);
            if (target == null)
            {
                item = Field(instance, "ci_") as DAZClothingItem;
                if(item!=null) target=item.containingAtom;
                uid = Field(instance, "_currentACEAtomName") as string;
                if (target == null && uid != null && SuperController.singleton != null) target = SuperController.singleton.GetAtomByUid(uid);
            }
            state = PersonUndo.Begin(target, "服装编辑器操作");
            PersonUndo.Capture("ClothingPresets");
        }
        private static void BeforeInstance(object __instance, ref PersonUndo.Edit __state) { BeginEdit(__instance,null,ref __state); }
        private static void BeforeInstance0(object __instance,object __0,ref PersonUndo.Edit __state){BeginEdit(__instance,__0,ref __state);}
        private static void BeforeInstance1(object __instance,object __1,ref PersonUndo.Edit __state){BeginEdit(__instance,__1,ref __state);}
        private static void BeforeInstance2(object __instance,object __2,ref PersonUndo.Edit __state){BeginEdit(__instance,__2,ref __state);}
        private static void BeforeInstance3(object __instance,object __3,ref PersonUndo.Edit __state){BeginEdit(__instance,__3,ref __state);}
        private static void BeforeStatic0(object __0,ref PersonUndo.Edit __state){BeginEdit(null,__0,ref __state);}
        private static void BeforeStatic1(object __1,ref PersonUndo.Edit __state){BeginEdit(null,__1,ref __state);}
        private static void BeforeStatic2(object __2,ref PersonUndo.Edit __state){BeginEdit(null,__2,ref __state);}
        private static void BeforeStatic3(object __3,ref PersonUndo.Edit __state){BeginEdit(null,__3,ref __state);}
        private static Exception After(Exception __exception, PersonUndo.Edit __state)
        { if (__state != null) __state.Dispose(); return __exception; }
    }
}