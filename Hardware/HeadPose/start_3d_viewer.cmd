@echo off
cd /d "%~dp0"
"%~dp0.venv\Scripts\python.exe" "%~dp0viewer_3d.py" %*
if errorlevel 1 pause
