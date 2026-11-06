@echo off
rem Lanzador de prueba del receptor AirPlay (UxPlay compilado con MSYS2)
rem Uso: doble clic. Cierra esta ventana o pulsa Ctrl+C para detenerlo.
title AirPlay-PC (receptor)
set "PATH=C:\msys64\ucrt64\bin;%PATH%"
cd /d "%~dp0third_party\UxPlay\build"
echo Receptor AirPlay "AirPlay-PC" en marcha. Conecta desde el iPhone...
echo (Ctrl+C o cerrar esta ventana para detenerlo)
echo.
uxplay.exe -n "AirPlay-PC" -nh -vd d3d11h264dec -vc d3d11convert -vs d3d11videosink
pause
