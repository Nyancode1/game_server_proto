@echo off
"%~dp0Builds\Dodgeball\Server\Dodgeball.Server.exe" --launch-local
if errorlevel 1 pause
