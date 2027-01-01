@echo off
rem CutSmith.AI.dll 빌드. 인자: ncnn 설치 폴더 (Vulkan 켜고 정적 CRT 로 만든 것, 만드는 법은 docs\AI.md)
setlocal
set NC=%~1
if "%NC%"=="" set NC=%~dp0..\ncnn
for /f "usebackq delims=" %%i in (`"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set VS=%%i
call "%VS%\VC\Auxiliary\Build\vcvars64.bat" >nul 2>&1
cd /d "%~dp0"
if not exist build\ai mkdir build\ai
cl /nologo /std:c++17 /EHsc /O2 /MT /utf-8 /W3 /wd4244 /wd4267 /wd4251 /wd4305 /DNOMINMAX /D_CRT_SECURE_NO_WARNINGS /I"%NC%\include\ncnn" /Fobuild\ai\ /LD ai.cpp /Fe:build\CutSmith.AI.dll /link /OPT:REF /OPT:ICF /LIBPATH:"%NC%\lib" ncnn.lib glslang.lib glslang-default-resource-limits.lib advapi32.lib
exit /b %errorlevel%
