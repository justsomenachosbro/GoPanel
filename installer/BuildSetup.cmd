@echo off
setlocal
cd /d "%~dp0"
set "ISCC=%~1"
if not defined ISCC if exist "%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe"
if not defined ISCC if exist "%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe" set "ISCC=%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe"
if not defined ISCC for %%I in (ISCC.exe) do set "ISCC=%%~$PATH:I"
if not defined ISCC (
    echo Inno Setup 6 is required. Pass the full path to ISCC.exe as the first argument.
    exit /b 1
)
if not exist "%ISCC%" (
    echo ISCC.exe could not be found at the supplied location.
    exit /b 1
)
for %%I in ("%ISCC%") do set "ISCC=%%~fI"
call "%~dp0..\build.cmd"
if errorlevel 1 exit /b 1
cd /d "%~dp0"
"%ISCC%" /Qp "GoPanel.iss"
if errorlevel 1 exit /b 1
echo Built build\GoPanel-Setup-2.7-Nachoguy.exe
exit /b 0

