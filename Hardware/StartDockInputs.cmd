@echo off
pwsh.exe -NoLogo -NoProfile -NonInteractive -File "%~dp0HeadPose\start_dock_inputs.ps1"
if errorlevel 1 pause
