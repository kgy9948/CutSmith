# 함께 쓰는 오픈 소스 · Third-party software

CutSmith 는 GPL-3.0-or-later 입니다. 아래 라이브러리를 `engine\` 폴더의 FFmpeg DLL 안에 담아 배포합니다(whisper.cpp 와 Silero VAD 는 `whisper\` 폴더). 고치지 않은 원본 소스와 빌드 방법은 릴리스의 `CutSmith-ffmpeg-8.1.4-sources.tar.xz` 와 `.github/workflows/ffmpeg.yml` 에 있습니다.
CutSmith is GPL-3.0-or-later. The libraries below ship inside the FFmpeg DLLs in `engine\` (whisper.cpp and Silero VAD are in `whisper\`). Unmodified sources are attached to the release as `CutSmith-ffmpeg-8.1.4-sources.tar.xz`; the build recipe is `.github/workflows/ffmpeg.yml`.

| 이름 | 라이선스 | 쓰임 |
|---|---|---|
| [FFmpeg 8.1.4](https://ffmpeg.org) | GPL-3.0 (--enable-gpl --enable-version3) | 읽기 · 쓰기 · 소리 효과 |
| [x264](https://www.videolan.org/developers/x264.html) | GPL-2.0-or-later | H.264 소프트웨어 압축 |
| [x265](https://bitbucket.org/multicoreware/x265_git) | GPL-2.0-or-later | HEVC 소프트웨어 압축 |
| [SVT-AV1](https://gitlab.com/AOMediaCodec/SVT-AV1) | BSD-3-Clause-Clear + AOM 특허 | AV1 소프트웨어 압축 |
| [dav1d](https://code.videolan.org/videolan/dav1d) | BSD-2-Clause | AV1 소프트웨어 풀기 |
| [Opus](https://opus-codec.org) | BSD-3-Clause | Opus 소리 |
| [LAME 3.100](https://lame.sourceforge.io) | LGPL-2.0-or-later | MP3 소리 |
| [vid.stab](https://github.com/georgmartius/vid.stab) | GPL-2.0-or-later | 흔들림 보정 필터 |
| [zlib](https://zlib.net) | zlib | 압축 |
| [whisper.cpp 1.9.6 · ggml](https://github.com/ggml-org/whisper.cpp) (`whisper\`) | MIT | 말소리 알아듣기. 빌드 방법은 `.github/workflows/whisper.yml` |
| [Silero VAD](https://github.com/snakers4/silero-vad) (`whisper\vad.bin`) | MIT | 말하는 곳 찾기 |
| [OpenAI Whisper](https://github.com/openai/whisper) 음성 모델 | MIT | 묶음에 없음. 처음 쓸 때 [ggerganov/whisper.cpp](https://huggingface.co/ggerganov/whisper.cpp) 에서 받음 |
| [ncnn 20261020](https://github.com/Tencent/ncnn) (`engine\CutSmith.AI.dll`) | BSD-3-Clause | 신경망을 Vulkan 에서 돌림 |
| [glslang](https://github.com/KhronosGroup/glslang) (`engine\CutSmith.AI.dll`) | BSD-3-Clause 등 | 셰이더 번역 |
| [Real-ESRGAN](https://github.com/xinntao/Real-ESRGAN) v0.2.5.0 가중치 (`engine\ai\natural*` · `anime`) | BSD-3-Clause | 얼룩 지우며 키우기 |
| [ArtCNN](https://github.com/Artoriuz/ArtCNN) v1.6.2 가중치 (`engine\ai\faithful`, 엔진 안의 작은 모델) | MIT | 원본에 충실하게 키우기 |
| [RIFE](https://github.com/hzwer/ECCV2022-RIFE) 4.6 가중치, [rife-ncnn-vulkan](https://github.com/nihui/rife-ncnn-vulkan) 의 것 (`engine\ai\between`) | MIT | 사이 장면 |
| [rife-ncnn-vulkan](https://github.com/nihui/rife-ncnn-vulkan) (옮겨 붙이는 층을 다시 씀) | MIT | 사이 장면 |
| [nv-codec-headers](https://github.com/FFmpeg/nv-codec-headers) | MIT | NVENC · NVDEC 연결 |
| [AMF](https://github.com/GPUOpen-LibrariesAndSDKs/AMF) (헤더) | MIT | AMD 연결 |
| [oneVPL](https://github.com/intel/libvpl) | MIT | Intel Quick Sync 연결 |

H.264 · HEVC · AAC 는 나라에 따라 특허 사용 조건이 있을 수 있습니다. · H.264, HEVC and AAC may be covered by patents in some countries.

AI 부분의 저작권 표시 전문은 `engine\ai\NOTICES.txt`, 만드는 법은 [AI.md](AI.md) 에 있습니다. · Full notices for the AI part are in `engine\ai\NOTICES.txt`; how it is built is in [AI.md](AI.md).
