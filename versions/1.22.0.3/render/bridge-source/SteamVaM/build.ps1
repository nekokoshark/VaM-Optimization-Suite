param([switch]$Test)
$ErrorActionPreference="Stop"
$m=(resolve-path ../../../VaM_Data/Managed).Path
$b=(resolve-path ../../../BepInEx/core).Path
$refs=@('mscorlib','System','System.Core','UnityEngine','UnityEngine.CoreModule','Assembly-CSharp','SteamVR','SteamVR_Actions','UnityEngine.UIModule','UnityEngine.UI'|%{"/r:$m\$_.dll"})
$refs+="/r:$b\BepInEx.dll","/r:$b\0Harmony.dll"
$opts=@('/target:library','/out:SteamVaM.dll')
if($Test){$opts=@('/target:exe','/out:Sim.exe','Sim.cs')}
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /noconfig /nostdlib+ /utf8output @refs @opts Bridge.cs Input.cs Signals.cs
exit $LASTEXITCODE


