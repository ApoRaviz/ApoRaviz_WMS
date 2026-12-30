@echo off
setlocal
cd /d "%~dp0backend-dotnet" || exit /b 1
if exist "..\.local\foundation.env" (
  for /f "usebackq tokens=1,* delims==" %%A in ("..\.local\foundation.env") do if "%%A"=="FOUNDATION_DB_PASSWORD" set "FOUNDATION_DB_PASSWORD=%%B"
)
if "%~1"=="" (
  dotnet run --project src/Wms.Api
) else (
  dotnet %*
)
exit /b %errorlevel%
