@echo off
rem Bumps the version in version.txt, which the app, build.bat and the installer all read.
rem   bump.bat          minor: 1.1.0 -> 1.2.0, and 1.9.x -> 2.0.0 (never 1.10.0)
rem   bump.bat patch    1.1.0 -> 1.1.1
rem   bump.bat major    1.1.0 -> 2.0.0
rem   bump.bat 1.5.0    set an exact version
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File tools\bump-version.ps1 %1
