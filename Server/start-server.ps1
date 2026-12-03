param([int]$Port = 7777)
$ErrorActionPreference = 'Stop'
$taskProject = Join-Path $PSScriptRoot 'Dodgeball.Server.csproj'
dotnet build $taskProject -c Release --nologo
if ($LASTEXITCODE -ne 0) { throw 'Server build failed.' }
dotnet (Join-Path $PSScriptRoot 'bin\Release\net10.0\Dodgeball.Server.dll') --port $Port
