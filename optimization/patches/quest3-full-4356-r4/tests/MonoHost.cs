using System;using System.Runtime.InteropServices;using System.IO;
class MonoHost{
 const string dll="mono.dll"; [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool SetDllDirectory(string path);
 [DllImport(dll,CallingConvention=CallingConvention.Cdecl)]static extern void mono_set_dirs(string assembly,string config);
 [DllImport(dll,CallingConvention=CallingConvention.Cdecl)]static extern void mono_set_assemblies_path(string path);
 [DllImport(dll,CallingConvention=CallingConvention.Cdecl)]static extern void mono_config_parse(string path);
 [DllImport(dll,CallingConvention=CallingConvention.Cdecl)]static extern IntPtr mono_jit_init_version(string domain,string runtime);
 [DllImport(dll,CallingConvention=CallingConvention.Cdecl)]static extern IntPtr mono_domain_assembly_open(IntPtr domain,string path);
 [DllImport(dll,CallingConvention=CallingConvention.Cdecl)]static extern int mono_jit_exec(IntPtr domain,IntPtr assembly,int argc,IntPtr argv);
 static int Main(string[] a){
  string d=Path.GetFullPath(a[0]); if(!SetDllDirectory(Path.Combine(d,@"Mono\EmbedRuntime")))return 4; mono_set_dirs(d+@"\VaM_Data\Managed",d+@"\Mono\etc");
  mono_set_assemblies_path(d+@"\VaM_Data\Managed;"+d+@"\BepInEx\core;"+Path.GetDirectoryName(a[1]));
  mono_config_parse(null);var domain=mono_jit_init_version("isolated_q3","v2.0.50727");if(domain==IntPtr.Zero)return 2;
  var asm=mono_domain_assembly_open(domain,a[1]);if(asm==IntPtr.Zero)return 3;
  var entry=Marshal.StringToHGlobalAnsi(a[1]);var argv=Marshal.AllocHGlobal(IntPtr.Size*2);Marshal.WriteIntPtr(argv,0,entry);Marshal.WriteIntPtr(argv,IntPtr.Size,IntPtr.Zero);
  int code=mono_jit_exec(domain,asm,1,argv);Console.WriteLine("MONO_EXIT="+code);return code;
 }}