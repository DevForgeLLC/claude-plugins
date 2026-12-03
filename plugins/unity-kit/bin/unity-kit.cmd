@echo off
rem unity-kit <command> [args]: runs bin\unity-kit with Git Bash (see that file for commands).
setlocal
set "B=%CLAUDE_CODE_GIT_BASH_PATH%"
if not defined B set "B=%ProgramFiles%\Git\bin\bash.exe"
"%B%" "%~dp0unity-kit" %*
