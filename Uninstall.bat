@echo off
taskkill /im DeskMixer.exe /f >nul 2>&1
reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v DeskMixer /f >nul 2>&1
powershell -NoProfile -Command "foreach($d in [Environment]::GetFolderPath('Programs'),[Environment]::GetFolderPath('Desktop')){Remove-Item (Join-Path $d 'Desk Mixer.lnk') -ErrorAction SilentlyContinue}"
ping -n 2 127.0.0.1 >nul
rmdir /s /q "%LOCALAPPDATA%\DeskMixer"
echo Desk Mixer is removed.
pause
