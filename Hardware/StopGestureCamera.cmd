@echo off
pwsh.exe -NoLogo -NoProfile -NonInteractive -File "%~dp0HeadPose\stop_gesture_camera.ps1"
if errorlevel 1 pause
