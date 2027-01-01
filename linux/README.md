# CutSmith — 리눅스

Windows 판과 같은 편집기입니다. 화면 · 편집 · 프로젝트 파일 · 내보내기의 코드가 한 벌이고(`../src`, `../engine`) 버전도 같습니다. 관리자 권한은 쓰지 않습니다.

| 받는 파일 | 누구에게 |
|---|---|
| `CutSmith-<버전>-linux-x64.AppImage` · `arm64` | 대부분. 실행 권한을 주고 더블 클릭 |
| `.deb` · `.rpm` · `.pkg.tar.zst` | 시스템 꾸러미로 쓰고 싶을 때 |
| `.tar.gz` | 풀어서 바로 (`./cutsmith`) 또는 `./install-user.sh` |

glibc 2.28 이상 (musl 은 안 됨), X11 또는 XWayland, OpenGL 3.3 (EGL). 그래픽 카드가 없으면 Mesa 의 소프트웨어 그리기(llvmpipe)로 됩니다.

- **프로젝트는 양쪽에서 그대로**: Windows 에서 만든 `.enow` 를 열고 저장해도 잃는 것이 없습니다. 원본 영상은 프로젝트 옆 · 하위 폴더에서 저절로 찾고, 위 폴더에서는 크기까지 같을 때만 씁니다. 못 찾으면 '다시 연결'.
- **내보낸 결과가 같습니다**: 같은 프로젝트를 두 시스템에서 내보내 견주었을 때 화면 차이는 평균 0.3/255, 효과 · 전환 · 섞기 170장은 평균 0.05/255 였습니다 (잡티 · 필름 같은 무작위 효과만 점 몇 개가 다릅니다). 글자는 같은 글꼴이 있어야 같은 모양입니다: 맑은 고딕이 없으면 Noto Sans CJK 같은 것으로 그리고, 프로젝트에는 원래 글꼴 이름이 남습니다.
- **압축**: NVIDIA(NVENC) 아니면 소프트웨어(x264 · x265 · SVT-AV1). 실제로 몇 장 압축해 보고 되는 것만 씁니다.
- **소리**: PulseAudio 또는 PipeWire(pipewire-pulse). 없으면 소리 없이 재생됩니다.
- **화질 · 프레임 올리기**: AI 방법이 Vulkan 으로 됩니다(NVIDIA · AMD · Intel 드라이버의 `libvulkan.so.1` 이 있어야 함). **진짜 그래픽 카드가 있는 리눅스에서는 아직 시험하지 못했고**, 소프트웨어 Vulkan 으로만 결과를 확인했습니다. 그래픽카드(빠르게) 방법과 고정된 글자 지키기는 아직 Windows 에만 있습니다. 가변 프레임은 모두 됩니다
- **자동 자막**: 이 컴퓨터 안에서 CPU 로 (whisper.cpp). 모델은 처음 한 번 받습니다.
- 느린 노트북: 설정 › 미리보기 › 화질을 절반 · ¼ 로, 큰 영상은 프록시로. 45초 쉬면 디코더를 놓고 소리 장치도 놓아 배터리를 아낍니다.

**아직 없는 것** (메뉴에서도 빠져 있습니다)
- 화면 · 웹캠 녹화, 내레이션 녹음
- GPU 로 영상 풀기, AMD · Intel 의 하드웨어 압축(VAAPI · Quick Sync · AMF), GPU 자동 자막
- 직접 만든 `.enfx` 효과 (들어 있는 효과 114개는 모두 됩니다)
- 소리 나가는 장치 고르기 (데스크톱의 소리 설정에서), 포터블 표시 파일

설정 · 자동 저장: `~/.config/CutSmith` · 음성 모델 `~/.local/share/CutSmith/models` · 썸네일 · 프록시 `~/.cache/CutSmith` · 기록 `~/.local/state/CutSmith`. 지워도 영상과 프로젝트는 그대로입니다.

그래픽 드라이버 때문에 화면이 이상하면 `cutsmith --software`.

## 만들기
1. 엔진과 FFmpeg (Ubuntu 20.04 뿌리 폴더 안에서, x64 · arm64): `linux/build/rootfs.sh` → `ffmpeg.sh` → `engine.sh` → `ai.sh` → `whisper.sh`. 결과를 `linux/engine/out/linux-<x64|arm64>` · `whisper-linux-…` 에
2. 효과(`effects/*.enfx`)나 `engine/comp.cpp` 의 셰이더를 고쳤으면 `linux/build/shaders.py` 로 `linux/engine/shaders.pack` 을 다시
3. `dotnet publish linux -c Release -r linux-x64`

`linux/app/Wf` 는 앱이 쓰는 만큼의 System.Drawing · Windows Forms 를 Skia · Avalonia 위에 얹은 것이고, `linux/engine/win` · `gl.cpp` 는 엔진이 쓰는 만큼의 Direct3D 11 을 OpenGL 위에 얹은 것입니다. 그래서 새 기능은 `src/` 와 `engine/` 에만 만들면 양쪽에 들어갑니다. 화면 시험: `-p:NowUiTest=true` 로 만들고 `cutsmith --uitest 결과.txt 영상1 영상2 [--layout …]`.

---
**English.** The same editor as on Windows: the interface, editing, project files and export share one code base, and the version is the same. No root needed. Needs glibc 2.28+, X11 or XWayland and OpenGL 3.3 through EGL; without a graphics card Mesa's software renderer does the work.

- **Projects open on both sides.** A `.enow` file made on Windows opens and saves without losing anything. Source clips are found next to the project or in its subfolders; in parent folders only if the size matches. Otherwise use Relink.
- **Export gives the same result.** The same project exported on both systems differed by 0.3/255 on average; 170 test frames of all effects, transitions and blend modes by 0.05/255. Text looks the same only if the same font is installed.
- **Encoding** uses NVIDIA NVENC or software (x264, x265, SVT-AV1). **Sound** goes to PulseAudio or PipeWire. **Captions from speech** run on your CPU. **Improve picture and frame rate**: the AI method runs on Vulkan (`libvulkan.so.1` from your driver). It has **not been tested on Linux with a real graphics card**, only with software Vulkan. The graphics card (fast) method and the protection of fixed text are Windows only for now. All variable frame rate modes work.
- **Not there yet** (and not shown in the menus): screen, webcam and voice recording; GPU decoding; AMD and Intel hardware encoding; GPU captions; your own `.enfx` effects (all 114 built-in ones work); choosing the sound device; the portable marker file.

Settings and autosave are in `~/.config/CutSmith`, speech models in `~/.local/share/CutSmith/models`, thumbnails and proxies in `~/.cache/CutSmith`. If your graphics driver causes trouble, start with `cutsmith --software`.
