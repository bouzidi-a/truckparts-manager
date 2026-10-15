@echo off
rem Double-clic : met a jour TruckParts Manager puis le lance.
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0MettreAJour.ps1" %*
