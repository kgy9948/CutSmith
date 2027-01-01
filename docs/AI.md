# AI 부분 만들기 · Building the AI part

`CutSmith.AI.dll` 은 화질을 올리고 사이 장면을 만드는 신경망을 Vulkan 위에서 돌립니다. 없어도 CutSmith 의 나머지는 그대로 돌아갑니다. 밖으로 보내거나 받는 것은 없습니다.
`CutSmith.AI.dll` runs the networks for upscaling and in-between frames on Vulkan. CutSmith works without it. It never connects to anything.

1. **ncnn** ([20261020](https://github.com/Tencent/ncnn/releases/tag/20261020), `ncnn-20261020-full-source.zip`, sha256 `699d9acc67489eee0993a551ca1ebc247bbf0f4e33babe1dec810e6a9a52b988`): 정적 라이브러리로. Static library:
   `-DNCNN_VULKAN=ON -DNCNN_SIMPLEVK=ON -DNCNN_BUILD_WITH_STATIC_CRT=ON -DCMAKE_MSVC_RUNTIME_LIBRARY=MultiThreaded -DNCNN_OPENMP=OFF -DNCNN_INT8=OFF -DNCNN_RUNTIME_CPU=OFF -DNCNN_AVX=OFF -DNCNN_FMA=OFF -DNCNN_F16C=OFF -DNCNN_BUILD_TOOLS=OFF -DNCNN_BUILD_EXAMPLES=OFF -DNCNN_BUILD_BENCHMARK=OFF -DNCNN_C_API=OFF`
   쓰는 층만 남기면 작아집니다 · Keep only these layers (`-DWITH_LAYER_…=OFF` for the rest): Convolution ConvolutionDepthWise Deconvolution PReLU ReLU Sigmoid Swish BinaryOp UnaryOp Concat Crop Eltwise Input Interp PixelShuffle Split Packing Cast Clip Padding Permute Reshape Flatten MemoryData InnerProduct GridSample Noop Slice Scale Softmax.
   고친 곳은 하나: `src/platform.h.in` 의 `NCNN_LOGE` 가 환경 변수 `CS_AI_LOG` 가 있을 때만 stderr 에 적습니다. · One change: `NCNN_LOGE` only writes to stderr when `CS_AI_LOG` is set.
2. `engine\build-ai.cmd <ncnn 폴더>` → `engine\build\CutSmith.AI.dll`
3. **모델 · Models** → `ai\`: `python tools/make_models.py <downloads> ai engine/fastnet.h` (torch · onnx · numpy). 값은 32 → 16비트로만 바뀝니다. · Weights are only converted from 32 to 16 bit.

| 파일 · File | 원본 · Source | sha256 | 라이선스 · Licence (code · weights) |
|---|---|---|---|
| `natural` | Real-ESRGAN v0.2.5.0 `realesr-general-x4v3.pth` | `8dc7edb9ac80ccdc30c3a5dca6616509367f05fbc184ad95b731f05bece96292` | BSD-3-Clause |
| `natural-keep` | Real-ESRGAN v0.2.5.0 `realesr-general-wdn-x4v3.pth` | `1641f8c4464b9f097c9fdda5589273713f67cf59f3d909e0bd688f0cee269dca` | BSD-3-Clause |
| `anime` | Real-ESRGAN v0.2.5.0 `realesr-animevideov3.pth` | `b8a8376811077954d82ca3fcf476f1ac3da3e8a68a4f4d71363008000a18b75d` | BSD-3-Clause |
| `faithful` | ArtCNN v1.6.2 `ArtCNN_R8F64.onnx` | `e446f67ce1c36e281d4fccf3082956656d605c101450406fbec0ad372f44722c` | MIT |
| `engine/fastnet.h` | ArtCNN v1.6.2 `ArtCNN_C4F16.onnx` | `7a6436299b8c757dbb7084ac39a25c310db1941133e73d1ee3e74c8b3bddc1ca` | MIT |
| `between` | rife-ncnn-vulkan `models/rife-v4.6` (`flownet.bin`) | `f334ed2260149ce0188a6dcf049844e8b0cdd912e01cbcfb63553157d2508958` | MIT |

시험용 환경 변수 · For tests: `CS_AI_LOG=1`, `CS_AI_CPU=1` (software Vulkan), `CS_AI_FAIL=oom|oomall|lost|lostall`.

## 재 본 값 · Measured
자유 이용 영상(Blender 의 Big Buck Bunny · Tears of Steel)을 줄이거나 장을 솎은 뒤 원본과 견준 것. PSNR 은 클수록, LPIPS(눈에 가까운 차이)와 깜빡임은 작을수록 좋다. Radeon RX 6800.
Free films (Big Buck Bunny, Tears of Steel), shrunk or thinned out and compared with the original. Higher PSNR is better, lower LPIPS (perceived difference) and flicker are better.

**2배로 키우기 · Enlarging 2x**

| | 깨끗한 원본 · clean: PSNR · LPIPS · flicker | H.264 CRF 34: PSNR · LPIPS · flicker |
|---|---|---|
| Lanczos | 44.96 · 0.052 · 1.37 | 31.95 · 0.239 · 3.22 |
| 좋게, 깨끗한 원본 · AI, clean source | 45.66 · 0.038 · 1.30 | 31.88 · 0.229 · 3.27 |
| 좋게, 약하게 · AI, light clean-up | 39.13 · 0.057 · 1.97 | 32.15 · 0.202 · 3.23 |
| 좋게, 강하게 쪽 (1.0) · AI, strongest | 37.47 · 0.119 · 2.05 | 32.01 · 0.226 · 3.25 |

빠르게(그래픽카드)는 다른 묶음에서 쟀다 · Fast, measured on another set: 깨끗한 원본 clean 44.01 / Lanczos 43.62 / FSR 1 40.82 dB, LPIPS 0.044 / 0.061 / 0.044; CRF 28 33.73 / 33.81 / 33.35 dB.
이 표는 Tears of Steel 세 곳에서 잰 것이다. 처음 값 '보통'(0.25)은 따로 재지 않았고, 잰 값 0 과 0.5 사이에서 벽 · 나무의 질감이 덜 뭉개지는 쪽을 눈으로 보고 골랐다. · This table is from three Tears of Steel scenes. The default, Normal (0.25), was not measured itself; it was picked by eye between the measured 0 and 0.5.
얼룩 지우기는 압축된 영상에서만 낫다. 깨끗한 영상에는 '깨끗한 원본' 을 고를 것. · Clean-up only helps compressed videos; pick 'Clean source' for clean ones.

**사이 장면 · In-between frames** (7 clips, every second frame removed and rebuilt)

| | PSNR | LPIPS |
|---|---|---|
| 장면 섞기 · blend | 29.5 | |
| CPU 움직임 보간 · CPU motion | 32.4 | |
| 빠르게 · Fast | 32.2 | 0.068 |
| 좋게 · Better (RIFE 4.6) | 32.7 | 0.057 |

RIFE 4.25 도 견주었으나 (32.4 · 0.057) 낫지 않아 4.6 을 쓴다. · RIFE 4.25 was tried and was not better.

**고정된 글자 지키기 · Fixed text** (made-up clip, dB against the truth; the compressed source itself reaches 29.0 · 25.0)

| | 글자 · 지도 등 모두 · all fixed parts | 조준점 · crosshair |
|---|---|---|
| CPU 움직임 보간 · CPU motion | 24.6 | 12.9 |
| 빠르게: 끔 → 켬 · Fast: off → on | 22.5 → 25.9 | 13.3 → 24.8 |
| 좋게: 끔 → 켬 · Better: off → on | 22.8 → 26.4 | 15.8 → 24.8 |

**시간 · Time** (RX 6800 · i5-12400F, 결과 한 장에, 압축 포함 · per finished frame, encoding included)

| | 1080p → 4K | 1080p 30 → 60 fps |
|---|---|---|
| CPU | 26 ms (Lanczos) | 229 ms |
| 빠르게 · Fast | 19 ms | 6 ms |
| 좋게 · Better | 570 ms (실사 · real), 310 ms (애니 · animation), 445 ms (깨끗한 원본 · clean) | 27 ms |

그래픽 메모리는 좋게에서 약 2.5 ~ 2.9 GB(4K 로 키울 때). 모자라면 더 작게 나누어 한다. · Better uses about 2.5 to 2.9 GB of graphics memory for 4K and works in smaller pieces when there is less.
