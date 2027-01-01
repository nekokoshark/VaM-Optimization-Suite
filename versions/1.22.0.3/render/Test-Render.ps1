param()
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'Render-Common.ps1')
function Expect($actual,$expected){if($actual -ne $expected){throw "Expected $expected; got $actual"}}
Expect (Get-EyeMode 'PSP-SteamVR' $false $true $true $true $true) 'FIXED: no recent PICO gaze pair'
Expect (Get-EyeMode 'PSP-SteamVR' $true $true $false $true $true) 'CALIBRATION_REQUIRED'
Expect (Get-EyeMode 'PSP-SteamVR' $true $true $true $true $true) 'EYE_CANDIDATE'
Expect (Get-EyeMode 'PICOXR' $true $true $true $true $true) 'FIXED: OpenVR tracker not verified on direct OpenXR runtimes'
Expect (Get-EyeMode 'VDXR' $true $true $true $true $true) 'FIXED: OpenVR tracker not verified on direct OpenXR runtimes'
Expect (Get-EyeMode 'PSP-SteamVR' $true $true $true $true $false) 'FIXED: upstream VRS only'
Expect (Get-EyeMode 'PSP-SteamVR' $true $false $true $true $true) 'FIXED: tracker component unavailable'
Expect (Get-EyeMode 'PSP-SteamVR' $true $true $true $false $true) 'FIXED: SteamVR not running'
$dir=Join-Path ([IO.Path]::GetTempPath()) ('VaM-suite-eye-test-'+[guid]::NewGuid().ToString('N'));New-Item -ItemType Directory -Path $dir | Out-Null
$f=Join-Path $dir 'synthetic.log';Expect (Test-PicoGaze @($f)) $false
Set-Content -LiteralPath $f 'unrelated message';Expect (Test-PicoGaze @($f)) $false
Set-Content -LiteralPath $f @('left_gaze_point_2d= 0.12, 0.34','right_gaze_point_2d= 0.56, 0.78');Expect (Test-PicoGaze @($f)) $true
(Get-Item -LiteralPath $f).LastWriteTimeUtc=[datetime]::UtcNow.AddMinutes(-5);Expect (Test-PicoGaze @($f)) $false
Remove-Item -LiteralPath $f;Remove-Item -LiteralPath $dir
Write-Host 'PASS: 8 eye-routing decisions; 4 synthetic log cases. No headset or VaM launched.'
