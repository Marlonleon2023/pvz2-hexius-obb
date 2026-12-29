@echo off
setlocal
set "JAVA=java"
if defined JAVA_HOME set "JAVA=%JAVA_HOME%\bin\java.exe"

set "KS=%~1"
if "%KS%"=="" set "KS=..\..\PVZ2_Herramientas\keys\hexius-release.jks"
set "ALIAS=%~2"
if "%ALIAS%"=="" set "ALIAS=hexius"
set "IN=%~3"
if "%IN%"=="" set "IN=latest.json"
set "OUT=%~4"
if "%OUT%"=="" set "OUT=latest.json.sig"

if not defined HEXIUS_KEY_PASS (
    echo Falta la variable HEXIUS_KEY_PASS con la contrasena del keystore.
    echo Ejemplo en cmd: set HEXIUS_KEY_PASS=tu_contrasena
    exit /b 1
)

"%JAVA%" "%~dp0tools\SignManifest.java" "%KS%" "%ALIAS%" "%IN%" "%OUT%"
if errorlevel 1 exit /b 1
