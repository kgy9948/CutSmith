@echo off
rem CutSmith 엔진(CutSmith.Engine.dll) 빌드. 인자: FFmpeg 폴더(include, lib) - 기본 ..\ffmpeg
setlocal
set FF=%~1
if "%FF%"=="" set FF=%~dp0..\ffmpeg
for /f "usebackq delims=" %%i in (`"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set VS=%%i
call "%VS%\VC\Auxiliary\Build\vcvars64.bat" >nul 2>&1
cd /d "%~dp0"
if not exist build mkdir build
cl /nologo /MP /std:c++17 /EHsc /O2 /Oi /GL /MT /utf-8 /W3 /wd4244 /wd4267 /wd4305 /wd4390 /DUNICODE /D_UNICODE /D_CRT_SECURE_NO_WARNINGS /I"%FF%\include" /Fobuild\ /LD util.cpp gpu.cpp reader.cpp audio.cpp comp.cpp text.cpp tools.cpp export.cpp bake.cpp scrub.cpp lossless.cpp rec.cpp api.cpp /Fe:build\CutSmith.Engine.dll /link /LTCG /OPT:REF /OPT:ICF /LIBPATH:"%FF%\lib" user32.lib ole32.lib windowsapp.lib mfplat.lib mfreadwrite.lib mf.lib mfuuid.lib dwmapi.lib delayimp.lib /DELAYLOAD:mfplat.dll /DELAYLOAD:mfreadwrite.dll /DELAYLOAD:mf.dll
exit /b %errorlevel%
