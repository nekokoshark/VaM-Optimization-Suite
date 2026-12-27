using System;
using System.Collections;
using System.Reflection;

namespace Quest3TriggerUI
{
    // Resolve a single, live UI Assist instance by capability rather than a
    // menu preset or numeric operation id. Never enable a disabled edition.
    internal sealed class UiAssistAceBinding
    {
        private const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic |
            BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;
        internal readonly Type Globals, Control;
        internal readonly object Editor, Display;
        private readonly int _aceMode, _enhancedMode;
        private readonly Func<object, bool> _isLive;
        private readonly object _oldMode, _oldActive, _oldHide;
        private bool _changed, _rebuild;

        private UiAssistAceBinding(Type globals, Type control, object editor, object display,
            int aceMode, int enhancedMode, Func<object, bool> isLive)
        {
            Globals=globals; Control=control; Editor=editor; Display=display;
            _aceMode=aceMode; _enhancedMode=enhancedMode; _isLive=isLive;
            _oldMode=Read(control,null,"gameControlDisplayMode");
            _oldActive=Read(control,null,"gridsActivated");
            _oldHide=Read(globals,null,"hideGameControlUI");
        }

        private static bool IsLiveUnityObject(object value) { return (value as UnityEngine.Object) != null; }
        private static readonly Func<object,bool> UnityOwnerAlive = new Func<object,bool>(IsLiveUnityObject);
        internal static UiAssistAceBinding FindActive(out string reason)
        { return Find(AppDomain.CurrentDomain.GetAssemblies(), UnityOwnerAlive, out reason); }

        internal static UiAssistAceBinding Find(Assembly[] assemblies, Func<object,bool> isLive, out string reason)
        {
            reason="No active, supported UI Assist clothing editor";
            for(int i=assemblies.Length-1;i>=0;i--)
            {
                Assembly a=assemblies[i];
                Type g=a.GetType("JayJayWon.UIAGlobals",false);
                if(g==null)continue;
                try
                {
                    if(!object.Equals(Read(g,null,"isActivePlugin"),true) || !isLive(Read(g,null,"mvrScript"))) continue;
                    Type entitlement=a.GetType("JayJayWon.PatreonFeatures",false);
                    if(entitlement==null || !object.Equals(Read(entitlement,null,"patreonContentEnabled"),true))
                    { reason="This UI Assist edition does not expose its clothing editor"; continue; }
                    Type c=a.GetType("JayJayWon.GameControlUI",false);
                    Type d=a.GetType("JayJayWon.GridsDisplay",false);
                    Type modes=a.GetType("JayJayWon.GameControlDisplayModes",false);
                    Type aceModes=a.GetType("JayJayWon.ACEMode",false);
                    if(c==null||d==null||modes==null||aceModes==null)
                    { reason="UI Assist editor API is not supported by this integration"; continue; }
                    object display=Read(c,null,"gridsDisplay"), editor=Read(d,null,"_uiActiveClothingEditor");
                    if(display==null||editor==null){reason="UI Assist editor is not initialized";continue;}
                    object mode=Read(modes,null,"ace"), enhanced=Read(aceModes,null,"enhanced");
                    if(mode==null||enhanced==null){reason="UI Assist editor mode unavailable";continue;}
                    Type e=editor.GetType(),dt=display.GetType();
                    // Check the known signatures before touching any fields.
                    if(!Writable(e,"aceMode")||!Writable(e,"isGazeSelectedMode")||
                       !Writable(c,"gameControlDisplayMode")||!Writable(c,"gridsActivated")||
                       Method(e,"RefreshPersonAtomNames",Type.EmptyTypes)==null||
                       Method(e,"RefreshClothing",new Type[]{typeof(string)})==null||
                       Method(dt,"CreateUIButtons",Type.EmptyTypes)==null||
                       Method(dt,"DestroyUIButtons",Type.EmptyTypes)==null||
                       Method(c,"OnEnable",Type.EmptyTypes)==null)
                    { reason="UI Assist clothing editor API has changed";continue; }
                    return new UiAssistAceBinding(g,c,editor,display,Convert.ToInt32(mode),Convert.ToInt32(enhanced),isLive);
                }
                catch(Exception ex){reason="UI Assist capability check failed: "+ex.GetBaseException().Message;}
            }
            return null;
        }

        internal bool Configure(string target)
        {
            Type t=Editor.GetType();
            bool reuse=_isLive(Read(t,Editor,"aceScrollListGO")) &&
                object.Equals(Read(t,Editor,"_currentACEAtomName"),target) &&
                Convert.ToInt32(Read(t,Editor,"aceMode"))==_enhancedMode &&
                object.Equals(Read(t,Editor,"isGazeSelectedMode"),false);
            // Fixed target & enhanced mode; independent of any user's UIAP.
            Write(t,Editor,"aceMode",_enhancedMode);
            Write(t,Editor,"isGazeSelectedMode",false);
            _rebuild=!reuse;
            if(!reuse && Writable(t,"aceRealClothingFilterActive"))
                Write(t,Editor,"aceRealClothingFilterActive",true);
            Call(t,Editor,"RefreshPersonAtomNames",Type.EmptyTypes,new object[0]);
            object chooser=Read(t,Editor,"personAtomNamesJSSC");
            if(chooser==null)return false;
            IEnumerable choices=Read(chooser.GetType(),chooser,"choices") as IEnumerable;
            bool found=false;
            if(choices!=null)foreach(object value in choices)if(object.Equals(value,target)){found=true;break;}
            if(!found)return false;
            Write(chooser.GetType(),chooser,"val",target);
            if(!object.Equals(Read(chooser.GetType(),chooser,"val"),target))return false;
            if(!reuse)Call(t,Editor,"RefreshClothing",new Type[]{typeof(string)},new object[]{target});
            return true;
        }
        // Refresh the already live selected clothing list, without discarding its dock.
        internal void RefreshIfReused(string target)
        {
            if (!_rebuild) Call(Editor.GetType(), Editor, "RefreshClothing", new Type[]{typeof(string)}, new object[]{target});
        }
        internal void Activate()
        {
            _changed=true;
            if(Writable(Globals,"hideGameControlUI"))Write(Globals,null,"hideGameControlUI",false);
            Write(Control,null,"gameControlDisplayMode",_aceMode);
            Write(Control,null,"gridsActivated",true);
        }
        internal void BuildAndShow(string target)
        {
            if(_rebuild || !_isLive(Read(Editor.GetType(),Editor,"aceScrollListGO")) ||
              !object.Equals(Read(Editor.GetType(),Editor,"_currentACEAtomName"),target))
            {
                Call(Display.GetType(),Display,"DestroyUIButtons",Type.EmptyTypes,new object[0]);
                Call(Display.GetType(),Display,"CreateUIButtons",Type.EmptyTypes,new object[0]);
            }
            Call(Control,null,"OnEnable",Type.EmptyTypes,new object[0]);
        }
        internal void Restore()
        {
            if(!_changed)return;
            Write(Control,null,"gameControlDisplayMode",_oldMode);
            Write(Control,null,"gridsActivated",_oldActive);
            if(_oldHide!=null&&Writable(Globals,"hideGameControlUI"))Write(Globals,null,"hideGameControlUI",_oldHide);
        }

        private static MemberInfo Member(Type t,string name)
        {
            for(;t!=null;t=t.BaseType)
            {
                var p=t.GetProperty(name,Flags);
                if(p!=null&&p.GetIndexParameters().Length==0)return p;
                var f=t.GetField(name,Flags);if(f!=null)return f;
            }
            return null;
        }
        private static object Read(Type t,object o,string name)
        {
            MemberInfo m=Member(t,name);
            PropertyInfo p=m as PropertyInfo;if(p!=null)return p.CanRead?p.GetValue(o,null):null;
            FieldInfo f=m as FieldInfo;return f==null?null:f.GetValue(o);
        }
        private static bool Writable(Type t,string name)
        {
            MemberInfo m=Member(t,name);PropertyInfo p=m as PropertyInfo;if(p!=null)return p.CanWrite;
            FieldInfo f=m as FieldInfo;return f!=null&&!f.IsLiteral&&!f.IsInitOnly;
        }
        private static void Write(Type t,object o,string name,object value)
        {
            MemberInfo m=Member(t,name);
            if(!Writable(t,name))throw new MissingMemberException(t.FullName,name);
            PropertyInfo p=m as PropertyInfo;
            Type type=p!=null?p.PropertyType:((FieldInfo)m).FieldType;
            if(value!=null&&type.IsEnum)value=Enum.ToObject(type,value);
            if(p!=null)p.SetValue(o,value,null);else((FieldInfo)m).SetValue(o,value);
        }
        private static MethodInfo Method(Type t,string n,Type[] args)
        {
            for(;t!=null;t=t.BaseType)
            { MethodInfo m=t.GetMethod(n,Flags,null,args,null);if(m!=null)return m; }
            return null;
        }
        private static void Call(Type t,object o,string n,Type[] args,object[] values)
        {
            MethodInfo m=Method(t,n,args);
            if(m==null)throw new MissingMethodException(t.FullName,n);
            m.Invoke(o,values);
        }
    }
}
