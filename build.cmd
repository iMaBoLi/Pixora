@echo off
rem Opens the Pixora builder window.
start "" powershell.exe -NoProfile -ExecutionPolicy Bypass -STA -WindowStyle Hidden -File "%~dp0tools\build-gui.ps1"
