@echo off
setlocal
set BIN=%~dp0bin\Debug\
if exist "%~dp0bin\Release\ASCOM.ZWOEAF3.dll" set BIN=%~dp0bin\Release\
echo Registering %BIN%ASCOM.ZWOEAF3.dll ...
"%WINDIR%\Microsoft.NET\Framework\v4.0.30319\regasm.exe" "%BIN%ASCOM.ZWOEAF3.dll" /codebase /tlb /nologo
echo Done.
