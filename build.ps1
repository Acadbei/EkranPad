# EkranPad ni kompilyatsiya qilib, %LOCALAPPDATA%\Programs\EkranPad ga o'rnatadi, ish stoliga yorliq qo'yadi va ishga tushiradi.
$ErrorActionPreference = 'Stop'
$src = Join-Path $PSScriptRoot 'EkranPad.cs'
$exe = Join-Path $PSScriptRoot 'EkranPad.exe'
$ico = Join-Path $PSScriptRoot 'EkranPad.ico'
$fw  = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$gac = "$env:WINDIR\Microsoft.NET\assembly\GAC_MSIL"
$wm  = "$env:WINDIR\System32\WinMetadata"
$refs = @('/r:System.Windows.Forms.dll', '/r:System.Drawing.dll', '/r:System.Management.dll',
    "/r:$gac\System.Runtime\v4.0_4.0.0.0__b03f5f7f11d50a3a\System.Runtime.dll",
    "/r:$wm\Windows.Foundation.winmd", "/r:$wm\Windows.Media.winmd", "/r:$wm\Windows.Storage.winmd")
function Compile($extra) {
    & "$fw\csc.exe" /nologo /target:winexe /optimize+ /codepage:65001 "/out:$exe" @refs @extra $src
    if ($LASTEXITCODE -ne 0) { throw 'Kompilyatsiya xatosi' }
}
Get-Process EkranPad -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 400
Compile @()
& $exe --make-icon $ico | Out-Null
Start-Sleep -Milliseconds 500
Compile @("/win32icon:$ico")
$dst = "$env:LOCALAPPDATA\Programs\EkranPad"
New-Item -ItemType Directory -Force $dst | Out-Null
Copy-Item $exe, $ico $dst -Force
# Ish stoli yorlig'i
$desk = [Environment]::GetFolderPath('Desktop')
$ws = New-Object -ComObject WScript.Shell
$lnk = $ws.CreateShortcut((Join-Path $desk 'Klaviatura.lnk'))
$lnk.TargetPath = "$dst\EkranPad.exe"
$lnk.Arguments = '--toggle'
$lnk.IconLocation = "$dst\EkranPad.ico,0"
$lnk.Description = 'Pastki ekran klaviaturasini ochish / yopish (EkranPad)'
$lnk.WorkingDirectory = $dst
$lnk.Save()
# Sensor yorliqlari
Copy-Item (Join-Path $PSScriptRoot 'sensor-rejim.ps1') $dst -Force
function New-AdminLink($path, $args2, $desc) {
    $l = $ws.CreateShortcut($path)
    $l.TargetPath = "$env:WINDIR\System32\WindowsPowerShell\v1.0\powershell.exe"
    $l.Arguments = "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File `"$dst\sensor-rejim.ps1`" $args2"
    $l.IconLocation = "$env:WINDIR\System32\imageres.dll,73"
    $l.Description = $desc
    $l.Save()
    $b = [IO.File]::ReadAllBytes($path); $b[0x15] = $b[0x15] -bor 0x20; [IO.File]::WriteAllBytes($path, $b)  # "Administrator sifatida"
}
New-AdminLink (Join-Path $desk 'Sensorni asliga qaytarish.lnk') '-Mode off' 'Windows sensorini asl holatiga qaytaradi (TouchGate=1)'
$cal = $ws.CreateShortcut((Join-Path $desk 'Sensorni sozlash.lnk'))
$cal.TargetPath = "$dst\EkranPad.exe"; $cal.Arguments = '--touch-calibrate'
$cal.IconLocation = "$env:WINDIR\System32\imageres.dll,109"; $cal.Description = 'Ikkala sensorli ekranni 8 nuqtada sozlash'
$cal.WorkingDirectory = $dst; $cal.Save()
Start-Process "$dst\EkranPad.exe"
Write-Output "O'rnatildi: $dst\EkranPad.exe | Yorliq: $(Join-Path $desk 'Klaviatura.lnk')"
