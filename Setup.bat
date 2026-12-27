@echo off
setlocal
title Desk Mixer setup
rem /update is how Desk Mixer updates itself: no questions and no new browser tab
set "UPDATE="
if /i "%~1"=="/update" set "UPDATE=1"
set "SRC=%~dp0files"
set "DEST=%LOCALAPPDATA%\DeskMixer"
set "NEW=%DEST%\DeskMixer.new.exe"
if exist "%SRC%\DeskMixer.exe" goto copy
if exist "%SRC%\DeskMixer.cs" goto build
echo Desk Mixer's app file is missing.
echo If you opened Setup inside the zip, right-click the zip, choose "Extract All" and run Setup from the new folder.
echo If your antivirus removed the file, leave it that way and report it at https://github.com/xlshot/DeskMixer/issues
if not defined UPDATE pause
exit /b 1

:copy
rem The release has the finished app, built once on GitHub, so everyone gets the same file.
echo Installing Desk Mixer...
if not exist "%DEST%" mkdir "%DEST%"
copy /y "%SRC%\DeskMixer.exe" "%NEW%" >nul
if errorlevel 1 (
  echo Desk Mixer could not be copied to "%DEST%".
  if not defined UPDATE pause
  exit /b 1
)
goto ready

:build
rem Only the source code is here, so build the app from it.
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo This PC is missing .NET Framework 4, which Windows 10 and 11 normally include.
  if not defined UPDATE pause
  exit /b 1
)
echo Building Desk Mixer...
if not exist "%DEST%" mkdir "%DEST%"
"%CSC%" /nologo /target:winexe /optimize+ /codepage:65001 /out:"%NEW%" /win32icon:"%SRC%\mixer.ico" /resource:"%SRC%\mixer.html",mixer.html /r:System.dll /r:System.Core.dll /r:System.Security.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll "%SRC%\DeskMixer.cs" > "%DEST%\build.txt" 2>&1
if errorlevel 1 (
  type "%DEST%\build.txt"
  echo.
  echo The build failed. Send the text above to whoever gave you Desk Mixer.
  if not defined UPDATE pause
  exit /b 1
)

:ready
rem Antivirus looks at new files for a moment. If it takes this one away, the old version stays as it is.
ping -n 3 127.0.0.1 >nul
if not exist "%NEW%" goto removed
rem The new version is ready, so only now is the old version closed and replaced.
taskkill /im DeskMixer.exe /f >nul 2>&1
set "TRIES=0"
:swap
ping -n 2 127.0.0.1 >nul
move /y "%NEW%" "%DEST%\DeskMixer.exe" >nul 2>&1
if not exist "%NEW%" goto swapped
set /a TRIES+=1
if %TRIES% lss 10 goto swap
echo Desk Mixer is still open and could not be replaced. Quit it from its icon by the clock, then run Setup again.
if defined UPDATE powershell -NoProfile -Command "Start-Process -FilePath ($env:LOCALAPPDATA+'\DeskMixer\DeskMixer.exe') -ArgumentList '/quiet','/wait'" || start "" "%DEST%\DeskMixer.exe" /quiet /wait
if not defined UPDATE pause
exit /b 1
:swapped
if not exist "%DEST%\DeskMixer.exe" goto removed
if defined UPDATE goto quiet
powershell -NoProfile -Command "$s=New-Object -ComObject WScript.Shell; foreach($d in [Environment]::GetFolderPath('Programs'),[Environment]::GetFolderPath('Desktop')){$l=$s.CreateShortcut((Join-Path $d 'Desk Mixer.lnk')); $l.TargetPath=$env:LOCALAPPDATA+'\DeskMixer\DeskMixer.exe'; $l.Save()}"
start "" "%DEST%\DeskMixer.exe"
exit /b 0
:removed
echo The new app file disappeared before it could be installed. Your antivirus probably removed it.
echo Leave it that way and report it at https://github.com/xlshot/DeskMixer/issues
if not defined UPDATE pause
exit /b 1
:quiet
rem Not with "start": that hands on the ports of the version that began the update, and phones and iPads would lose their link.
powershell -NoProfile -Command "Start-Process -FilePath ($env:LOCALAPPDATA+'\DeskMixer\DeskMixer.exe') -ArgumentList '/quiet','/wait'" || start "" "%DEST%\DeskMixer.exe" /quiet /wait
exit /b 0
