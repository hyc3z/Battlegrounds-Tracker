@echo off
rem Builds the Battlegrounds Tracker installer (setup.exe), portable ZIP, and SHA256SUMS.txt.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0package.ps1" %*
