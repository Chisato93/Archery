@echo off
setlocal
pushd "%~dp0.." || exit /b 1
set "runner=docker"
where docker.exe >nul 2>&1
if not errorlevel 1 goto run
where wsl.exe >nul 2>&1
if errorlevel 1 goto missing
set "runner=wsl.exe --exec docker"
:run
%runner% compose -f compose.yaml run --rm --no-deps --build -T docs %*
set "RC=%errorlevel%"
popd
exit /b %RC%
:missing
echo Docker Compose is required on Windows or in the default WSL distribution. 1>&2
popd
exit /b 1
