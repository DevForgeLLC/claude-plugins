@echo off
rem dotnet-kit <command> [args]: the kit's helper commands (see kit\kit.cs).
dotnet run --file "%~dp0..\kit\kit.cs" -- %*
