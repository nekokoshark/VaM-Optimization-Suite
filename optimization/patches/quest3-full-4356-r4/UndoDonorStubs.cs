using System;
using System.Reflection;
namespace Quest3TriggerUI {
    internal static class AssemblyCatalog { internal static Assembly FindByType(string name){return null;} }
    internal static class PersonUndo {
        internal sealed class Edit : IDisposable { public void Dispose(){} }
        internal static Edit Begin(Atom target,string label){return null;}
        internal static void Capture(string section){}
    }
}