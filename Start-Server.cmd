@echo off
"%~dp0Builds\Dodgeball\Server\Dodgeball.Server.exe" --port 7777
if errorlevel 1 pause
