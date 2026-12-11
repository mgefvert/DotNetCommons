@echo off

rem Builds commons and publishes it as a single-file, framework-dependent executable to dist\.
rem The .NET runtime must be installed on the target machine; no other DLLs are needed.

setlocal
pushd "%~dp0"

if exist dist rmdir /s /q dist

dotnet publish commons.csproj -c Release -o dist ^
    --self-contained false ^
    -p:PublishSingleFile=true ^
    -p:IncludeNativeLibrariesForSelfExtract=true ^
    -p:DebugType=None ^
    -p:DebugSymbols=false
set RESULT=%ERRORLEVEL%

popd
if %RESULT% neq 0 (
    echo Build failed.
    exit /b %RESULT%
)

echo Published to %~dp0dist
exit /b 0
