@echo off
rem Clean Install audio generator launcher (Windows).
rem Compiles AudioGen.cs in memory with the C# compiler that ships with Windows (PowerShell Add-Type) and runs it.
rem Use it where Smart App Control blocks locally built .NET binaries ("dotnet run AudioGen.cs" then fails with 0x800711C7).
rem Arguments pass through, e.g.:   generate.cmd --verify      generate.cmd --only mus_home
setlocal
set "AUDIOGEN_SRC=%~dp0AudioGen.cs"
set "AUDIOGEN_ARGS=%*"
powershell -NoProfile -Command "$cp = New-Object System.CodeDom.Compiler.CompilerParameters; $cp.CompilerOptions = '/optimize+'; $cp.GenerateInMemory = $true; [void]$cp.ReferencedAssemblies.Add('System.dll'); [void]$cp.ReferencedAssemblies.Add('System.Core.dll'); Add-Type -Path $env:AUDIOGEN_SRC -CompilerParameters $cp; $a = @(); if ($env:AUDIOGEN_ARGS) { $a = @($env:AUDIOGEN_ARGS -split ' +' | Where-Object { $_ }) }; exit [AudioGen.G]::Main([string[]]$a)"
exit /b %ERRORLEVEL%
