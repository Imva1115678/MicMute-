@echo off
cd /d "%~dp0.."
dotnet run --project tests/MicMute.Tests -c Release -- --preview-emotions
if errorlevel 1 pause
