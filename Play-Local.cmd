@echo off
setlocal
rem Newest versioned build (Builds\Dodgeball_x.y.z), else the old Builds\Dodgeball.
set "BUILD=%~dp0Builds\Dodgeball"
for /f "delims=" %%d in ('dir /b /ad /o:d "%~dp0Builds\Dodgeball_*" 2^>nul') do set "BUILD=%~dp0Builds\%%d"
"%BUILD%\Server\Dodgeball.Server.exe" --launch-local
if errorlevel 1 pause
