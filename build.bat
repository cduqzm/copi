@echo off
cd /d "%~dp0"
taskkill /f /im copi.exe >nul 2>&1
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /optimize /out:copi.exe /win32icon:icons\app.ico /win32manifest:app.manifest /resource:icons\app.ico,app.ico copi.cs
if errorlevel 1 (
  pause
  exit /b 1
)
powershell -NoProfile -Command "$w = New-Object -ComObject WScript.Shell; foreach ($f in 'Desktop', 'Startup') { $s = $w.CreateShortcut([Environment]::GetFolderPath($f) + '\copi.lnk'); $s.TargetPath = '%~dp0copi.exe'; if ($f -eq 'Startup') { $s.Arguments = '/background' }; $s.Save() }"
start "" copi.exe /background
