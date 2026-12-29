@echo off
setlocal
set "ROOT=%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    echo ERROR: No se encontro csc.exe de .NET Framework 4.x.
    exit /b 1
)
"%CSC%" /nologo /optimize+ /target:exe /platform:anycpu /out:"%ROOT%split-obb.exe" "%ROOT%src\split-obb.cs"
if errorlevel 1 exit /b 1
echo Compilado: %ROOT%split-obb.exe
endlocal
