@echo off
rem Compila Vexillum per Windows x64 come singolo eseguibile autonomo. Serve il .NET SDK 8.
cd /d "%~dp0Vexillum.Desktop"
if exist ..\dist\win-x64 rmdir /s /q ..\dist\win-x64
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false -o ..\dist\win-x64
if errorlevel 1 exit /b 1
echo Pronto: %~dp0dist\win-x64\Vexillum.exe
