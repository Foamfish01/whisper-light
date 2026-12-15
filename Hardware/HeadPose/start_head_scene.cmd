@echo off
cd /d "%~dp0"
"%~dp0.venv\Scripts\python.exe" "%~dp0head_scene.py" %*
if errorlevel 1 pause
