# CutSmith

(옛 이름: EditNow · Formerly EditNow)

**'지금' 선 하나로 자르고 잇는 영상 편집기 — 원본 화질 그대로, GPU 로 빠르게, 메모리는 적게.**
**A video editor built around the Now line — original quality, GPU-fast, light on memory.**

Windows 10 · 11, 리눅스 · Linux ([linux/README.md](linux/README.md)), Android 8+ 베타 · beta ([아래](#android-베타))

**[🌐 웹사이트 · Website](https://kgy9948.github.io/CutSmith/)** · [다운로드 · Download](../../releases/latest)

![CutSmith](docs/img/main-dark.png)

## Android (베타)
휴대폰에서 고르고 자른 뒤, 그 자리에서 끝내거나 PC 로 넘겨 마무리하는 작은 편집기입니다. 프로젝트 파일이 PC 판과 같습니다.

- **본편 한 줄**: 나누기 · 앞 지우기 · 뒤 지우기 · 순서 바꾸기 · 복제 · 음량 · 빠르기(음높이 유지). 지금 선은 가운데에 있고 필름이 손가락을 따라 움직입니다
- **장면 찍기**: 지금 화면을 사진으로 찍어 그 자리에 끼웁니다 · **글자 한 줄**과 **음악 한 줄**
- **내보내기**: 720p · 1080p · 4K, H.264 · HEVC (그 폰의 압축기가 되는 것만 보입니다). 앱을 나가도 계속되고 알림에서 멈출 수 있습니다
- **이음매**: 소리를 표본 단위로 직접 섞어, 나눈 자리가 끊기지 않고 클립이 많아도 화면과 어긋나지 않습니다 (40번 이은 영상으로 잰 차이: 처음부터 끝까지 같음)
- **PC 와 주고받기**: 묶음 파일(`.enowz`)을 공유나 파일로 보내고 받습니다. 폰이 모르는 부분(효과 · 전환 · 여러 트랙 …)은 지우지 않고 '이 부분은 PC 에서 편집' 으로 표시합니다. PC 는 1.16 부터 묶음을 바로 엽니다. 형식은 [docs/PROJECT-FORMAT.md](docs/PROJECT-FORMAT.md)
- **권한**: 저장소 권한 없이 시스템 선택 창에서 고른 것만 읽습니다. 원본은 고치거나 지우지 않고, 인터넷은 새 버전 확인에만 씁니다

아직 없는 것: 키프레임, 전환, 겹치는 화면, 화질 손실 없는 자르기, HDR 내보내기(보통 색으로 바꿔 냅니다), PC 와 Wi-Fi 로 바로 주고받기.

## 세 판
설치는 하나, 프로젝트 파일도 하나입니다. 아래 판에서 만든 프로젝트를 위 판에서 그대로 엽니다.

| 판 | 하는 일 | 상태 |
|---|---|---|
| **Cuts** | 자르기 · 나누기 · 순서 바꾸기 · 이어 붙이기 · 원본 화질 그대로 내보내기 | ✅ 1.0 |
| **Edits** | 여러 트랙 · 부드러운 확대 · 크롭 · 자막 · 볼륨 믹서 · 전환 · 속도 · 색 보정 | ✅ 1.1 |
| **Acts** | 크로마키 · 효과 84가지 · 마스크 · 키프레임 · 소리 효과 43가지 · LUT · 확장 | ✅ 1.2 |

판별 기능과 참고한 오픈 소스 편집기는 [docs/DESIGN.md](docs/DESIGN.md), 앞으로 채울 기능 목록은 [docs/FEATURES.md](docs/FEATURES.md) 에 있습니다.

## Cuts 로 할 수 있는 것
- **지금 선**: 자를 곳이 늘 화면 가운데에 있습니다. 필름을 밀어 맞추고 `S`(나누기) · `Q`(앞 지우기) · `W`(뒤 지우기)
- **스마트 컷**: 자른 자리 몇 장만 새로 압축하고 나머지는 원본을 그대로 옮깁니다. 프레임 단위로 정확합니다
- **키프레임 컷**: 아무것도 새로 압축하지 않습니다. 시작점이 앞 키프레임으로 당겨질 수 있습니다
- **조용한 구간 지우기**: 말소리 사이의 빈 시간을 찾아 한 번에
- **다시 인코딩**: H.264 · HEVC · AV1 · ProRes 422 HQ, 8 · 10비트, MP4 · MKV · MOV · WebM
- 되돌리기 · 다시 하기, 자동 저장, 갑자기 꺼진 뒤 되살리기, 한국어 · 영어, 심플 다크 · 심플 라이트

## Edits 로 할 수 있는 것
- **여러 트랙**: 영상 · 사진 · 소리 트랙 개수 제한 없음. 본편을 자르면 다른 트랙이 함께 따라옵니다
- **화면에서 바로**: 클립을 고르면 미리보기에 손잡이가 보입니다. 끌어 옮기고, 모서리로 키우고, 바깥에서 돌립니다
- **부드러운 확대 · 이동**: 처음과 끝 네모를 정해 천천히 확대하거나, 네모를 그려 그곳으로 미끄러져 들어갑니다
- **화면**: 크롭 · 위치 · 크기 · 회전 · 불투명도 · 뒤집기, 전환 9가지, 색 보정 8가지
- **자막**: SRT · VTT · ASS 불러오기, SRT · ASS 저장, 글꼴 · 외곽선 · 상자 · 위치
- **소리**: 트랙별 음량 · 좌우 · 혼자 듣기 · 레벨 미터, 페이드, 소리 떼어 내기, 넘침 막기
- **속도**: 0.1~16배, 거꾸로 재생, 목소리 높이 유지

## Acts 로 할 수 있는 것
- **키**: 크로마키(화면에서 색 찍기 · 색 번짐 지우기), 밝기 · 색으로 지우기
- **효과 84가지**: 흐림 · 선명 · 노이즈, 커브 · 색상환 · 레벨 · LUT, 스타일, 변형, 빛 · 입자, 가리기. 쌓고 순서를 바꾸고 키프레임을 넣습니다
- **합성**: 마스크 3가지, 섞기 방식 20가지, 조정 레이어, 단색 배경
- **소리 효과 43가지**: 잡음 · 웅 소리 · 치찰음 줄이기, EQ, 컴프레서, 울림, 목소리 높이 등
- **확장**: HLSL 로 쓴 `.enfx` 파일을 설정 폴더의 `effects` 에 넣으면 목록에 나타납니다. 형식은 `effects\*.enfx` 와 `tools\make_fx.py` 를 참고하세요

## 도구 메뉴 (1.3)
장면마다 나누기 · 슬립 · 롤 · J/L 컷 · 소리로 맞추기 · 속도 램프 · 장면 캡처 · 흔들림 보정 · 슬로모션 보간 · 움직임 추적 · 색 맞추기 · 말할 때 음악 줄이기 · 스코프 · 내보내기 대기열 · GIF · EDL/FCPXML. 무엇이 되고 무엇이 아직인지는 [docs/FEATURES.md](docs/FEATURES.md) 에 표로 있습니다.

## 말소리 자막 · 멀티캠 · 중첩 (1.5)
- **말소리로 자막 만들기**: 자막 탭의 단추 하나로 말을 자막으로 바꿉니다. 이 PC 안에서만 처리하며, 음성 모델은 처음 한 번 [공식 배포처](https://huggingface.co/ggerganov/whisper.cpp)에서 받습니다. RX 6800 에서 9분짜리 소리를 약 25초에 처리했습니다. 잡음이 많거나 여럿이 함께 말하면 틀릴 수 있으니 목록에서 고쳐 쓰세요
- **멀티캠**: 함께 찍은 클립을 고르고 도구 › 자르기 › 멀티캠 만들기. `F8` 창에서 화면을 누르거나 숫자 키로 바꿉니다
- **중첩**: `Ctrl+Shift+N` 으로 묶고 두 번 눌러 안으로 들어갑니다. 타임라인은 왼쪽 위 이름을 눌러 오갑니다
- **원본에서 골라 넣기**: 미디어를 오른쪽 클릭해 열고 `I` · `O` 로 쓸 부분을 정합니다

## 녹음 · 녹화 (1.6)
- **내레이션 녹음** `F7`: 타임라인을 재생하며 말하면 들은 자리에 맞춰 놓입니다
- **화면 · 웹캠 녹화** `Shift+F7`: 화면 전체 · 창 하나 · 네모로 고른 곳. 화면 · 웹캠 · 마이크를 따로 저장하고 타임라인에 나란히 놓습니다
- 화면을 잡는 데는 Windows 10 1903 이상이 필요합니다. RX 6800 에서 1080p 60fps 창을 녹화할 때 CPU 는 코어 하나의 약 5% 를 더 썼습니다
- 웹캠과 마이크는 직접 켤 때까지 켜지지 않고, 녹화한 파일은 이 PC 에만 저장합니다

## 1.7 에서 더한 도구
- **합성**: 펜 마스크(따라가기 포함), 트랙 매트, 도형 8가지, 분할 화면 6가지, 앞뒤 비교, 로고, 진행 막대, 타이머, 소리 그림 5가지
- **만들기**: 사진 슬라이드쇼, 그림 연속, 타임랩스, 피사체를 따라가는 세로 화면, 멀티캠 자동 전환, 음악 길이 맞추기, 미리 렌더링
- **말소리**: 노래방 자막, 영어로 옮겨 적기, 군말 지우기
- **보기**: 키프레임 곡선 `F6`, 안내선 · 얼룩말 무늬 · 초점 강조 · 노출 색 지도, 문제 화면 찾기, 방송 음량(LUFS)
- **내보내기**: 투명 영상(ProRes 4444), 자막 트랙, 목표 용량, 클립 · 표시마다 따로, 여러 프로젝트, OpenTimelineIO
- 저장할 때마다 앞의 프로젝트를 30개까지 남깁니다

## 장면 캡처 · 글로 자르기 · 갈래 (1.9)
![장면 캡처](docs/img/capture-dark.png)

- **장면 캡처** `F`: 지금 선의 화면을 담아 바로 타임라인에 씁니다. 끼우기 · 겹치기 · 끝에 잇기, 보이는 그대로 또는 원본 크기. 담은 장면은 왼쪽 아래 모음에 남고, 앞뒤 프레임으로 다시 찍을 수 있습니다
- **담은 장면으로 만들기**: 두 장면 비교, 그린 자리만 움직이는 장면, 멈춘 인물 제목
- **글로 자르기** `F5`: 받아 적은 글에서 낱말을 지우면 영상도 잘립니다. 지운 낱말은 다시 살릴 수 있습니다. 받아 적기는 이 PC 안에서만 하고, 틀리게 들은 낱말이 있을 수 있습니다
- **갈래** `F4`: 다른 컷을 시험하고, 다른 곳만 골라 가져옵니다. 묶음(중첩) 안을 고치면 두 갈래에 함께 바뀝니다
- **LABS**: 방금 한 것 따라 하기 · 비슷한 장면 찾기. 설정에서 켤 때만 나옵니다

## 화질 · 프레임 올리기 · 가변 프레임 (1.17)
- 미디어나 클립을 오른쪽 클릭 › **화질 · 프레임 올리기…**: **좋게 (AI)** 는 압축 얼룩을 지우며 2배 · 4배로 키우고 사이 장면을 만듭니다. **빠르게 (그래픽카드)** 는 얼룩은 남지만 금방 끝납니다. 두 방법에 걸릴 시간을 먼저 재서 보여 줍니다
- AMD · NVIDIA · Intel 의 Vulkan 으로 돌고(시험은 AMD 에서만 했습니다), 모두 이 PC 안에서 합니다. 화면에 고정된 글자와 조준점은 지킵니다
- **가변 프레임**: 똑같은 화면 빼기 · 움직임에 맞춰 · 구간이나 클립마다 · 원본 간격 그대로. 같은 창에서 일정하게 되돌릴 수 있습니다
- 명령줄: `CutSmith convert 영상.mp4 --size 1080p --fps 60 --up ai --rate ai`, `CutSmith convert 녹화.mp4 --vfr same`

## 크기 · 프레임 변환 (1.15)
- 미디어나 클립을 오른쪽 클릭해 **프로젝트에 맞추거나 원하는 크기 · 프레임 속도로** 바꾼 새 파일을 만듭니다. 끝나면 클립을 바꿔 끼우고, 원본은 그대로 남습니다
- 비율이 다르면 여백 · 채우고 자르기 · 늘리기 · 흐린 배경, 프레임은 가까운 장면 · 섞기 · 움직임 보간 · 빠르기 바꾸기
- **도구 › 파일 변환**: 프로젝트 없이 여러 파일을 한꺼번에. 명령줄: `CutSmith convert 영상.mp4 --size 1080p --fps 30`

## 제목 틀 · 움직임 · 박자 (1.14)
![제목 틀과 움직임](docs/img/titles-dark.png)

- **제목 · 이름표 틀** 23가지와 내 틀: 왼쪽 '효과' 탭의 '글자' 에서 누르면 지금 선에 들어갑니다. 오른쪽 클릭하면 이미 있는 제목에 모양만 입힙니다
- **나타나고 사라지는 움직임** 14가지씩: 클립을 자르거나 길이를 바꿔도 앞뒤에 붙어 있습니다
- **박자에 맞춰 자르기** `Ctrl+Alt+B`: 음악의 빠르기를 재서 이음매를 박자에 놓습니다. 박자가 뚜렷하지 않은 음악은 큰 소리를 씁니다
- **글자 찾아 바꾸기** `Ctrl+H`, 다른 프로젝트에서 가져오기, 화면 속 화면, 클립끼리 음량 맞추기(LUFS), 클립 메모 `Alt+M`
- 안전 영역(쇼츠 · 릴스 · 틱톡 · TV)은 미리보기에만 보입니다. 쇼츠는 Google, 릴스는 Meta 의 광고 안내를 따랐고 틱톡은 어림입니다

## 다시 연결 · 바꾸기 · 가리기 (1.13)
![따라다니는 가리기](docs/img/cover-dark.png)

- 옮기거나 이름을 바꾼 파일을 내용으로 찾아 한꺼번에 다시 잇습니다
- 자리와 꾸밈은 그대로 두고 영상만 바꿉니다 (`Alt` 를 누른 채 클립 위에 놓기)
- 얼굴이나 번호판을 네모로 그리면 모자이크 · 흐림이 앞뒤로 따라갑니다. 무늬를 따라가는 방식이라 가려지거나 크게 바뀌면 놓칠 수 있습니다. 놓친 곳을 알려 주니 **내보내기 전에 꼭 확인하세요**
- 미디어 찾기 · 별표 · 폴더 · 아직 안 쓴 것, 트랙마다 높이, 여러 단계를 오가는 작업 기록

## 내보내기 프리셋 · 프레임 매치 · 처음 안내 (1.12)
![내보내기 프리셋](docs/img/presets-dark.png)

- **어디에 쓸지**만 고릅니다: 유튜브 · 쇼츠/릴스/틱톡 · 인스타그램 · 디스코드 · 메신저 · 보관 · 편집용 · 소리만 · GIF. 예상 용량과 달라지는 것을 먼저 보여 줍니다
- 내 프리셋을 만들고 파일로 주고받습니다. 여러 개를 한꺼번에 대기열에 넣거나 `Ctrl+Alt+E` 로 바로 내보냅니다
- 플랫폼 권장값의 출처와 확인한 날짜는 [docs/PRESETS.md](docs/PRESETS.md) 에 있습니다. 제한은 바뀔 수 있어 모두 고칠 수 있습니다
- **프레임 매치**: 크기나 프레임 속도가 다른 영상이 들어오면 프로젝트를 맞출지, 영상을 맞출지, 그대로 둘지 고릅니다. 맞지 않는 클립에는 ≠ 표시가 붙습니다
- 처음이라면 2~3분짜리 **따라 하기**나 **샘플 타임라인**으로 시작해 보세요 (설정 › 정보 › 처음 안내 다시). 샘플은 이 PC 에서 직접 만들어 받는 것이 없습니다

## 자석과 휠 (1.18)
- **자석**: 타임라인 위쪽 띠의 자석 단추나 `N` 으로 켜고 끕니다. 클립 · 소리 · 글자를 끌거나 끝을 다듬을 때 모든 트랙의 가장자리, 지금 선, 표시, 표시한 구간, 처음에 달라붙고, 어디에 붙었는지 노란 선과 이름으로 보입니다. 끄는 중에도 `Alt` 를 누르면 떨어집니다
- 지금 선도 이음매와 표시에 살짝 걸립니다 (설정 › 화면에서 따로 끕니다)
- **휠**: 그냥 굴리면 시간, `Ctrl` 크게 · 작게, `Shift` 시간을 크게, `Alt` 트랙 위아래, `Ctrl+Shift` 트랙 높이. 설정 › 화면에서 하나씩 바꾸거나 Premiere Pro · DaVinci Resolve · Vegas Pro · CapCut 과 비슷한 묶음을 고릅니다

## 배치 (1.11)
![미리보기의 손잡이와 양옆 판](docs/img/handles-dark.png)

- 경계를 끌어 크기를 바꾸고, 양옆을 접거나 서로 바꾸고, 미리보기를 다른 모니터에 띄웁니다. 창 위쪽의 배치 단추에 6가지 배치가 있습니다
- 미리보기 위에서 휠과 `Ctrl`+휠은 보는 크기만, `Alt`+휠은 고른 클립의 크기를 바꿉니다. `Ctrl+Alt+0` 은 처음 배치로

## 단축키 (1.10)
![CutSmith 단축키](docs/img/keys.png)

- 설정 › 단축키에서 **Final Cut Pro · Premiere Pro · DaVinci Resolve · Shotcut · VEGAS Pro** 의 기본 단축키를 그대로 고르거나, CutSmith 에 맞춰 짠 것을 씁니다
- 다른 편집기에서 내보낸 단축키 파일을 가져오고, 복사해서 고치고, 파일로 내보낼 수 있습니다
- 어디서 가져왔고 무엇이 확실하지 않은지는 [docs/SHORTCUTS.md](docs/SHORTCUTS.md) 에 있습니다. 프로그램 이름은 각 회사의 상표입니다

## 하드웨어 가속
말소리 알아듣기는 Vulkan 을 지원하는 GPU 를 쓰고, 없으면 CPU 로 합니다 (AMD 에서만 확인). 영상을 풀 때는 Direct3D 11(D3D11VA)로 Intel · AMD · NVIDIA GPU 를 모두 씁니다. 압축할 때는 실제로 한 장을 압축해 보고 되는 것만 고릅니다. 안 되면 다음 장치, 마지막에는 CPU 가 맡습니다.

| | 풀기 | 압축 | 직접 확인 |
|---|---|---|---|
| AMD Radeon (AMF) | D3D11VA · AMF | H.264 · HEVC · HEVC 10비트 · AV1 | ✅ RX 6800 에서 풀기 전부, H.264 · HEVC · HEVC 10비트 압축 (이 GPU 는 AV1 압축 없음) |
| NVIDIA (NVENC · NVDEC) | D3D11VA · CUVID | H.264 · HEVC · AV1 | ⚠️ 코드는 들어 있으나 **실제 장치로 확인하지 못함** |
| Intel (Quick Sync) | D3D11VA · QSV | H.264 · HEVC · AV1 | ⚠️ 코드는 들어 있으나 **실제 장치로 확인하지 못함** |
| 소프트웨어 | FFmpeg · dav1d | x264 · x265 · SVT-AV1 · ProRes | ✅ |

NVIDIA · Intel 에서 문제가 있으면 앱의 설정 › 정보 › 버그 리포트로 알려 주세요.

## 메모리
2시간짜리 4K 60fps HEVC(11 GB) 하나를 열어 잰 값입니다 (RX 6800 · 32 GB · Windows 11). '전체'는 프로세스 전용 메모리의 최고값이고 드라이버가 잡는 GPU 몫이 포함됩니다.

| 하는 일 | 전체 최고 | 그중 GPU |
|---|---|---|
| 열기 | 224 MB | 99 MB |
| 아무 데나 30번 옮기기 | 255 MB | 132 MB |
| 4K60 재생 | 341 MB | 171 MB |
| 2,001조각으로 나누고 섞어서 재생 | 672 MB | 330 MB |
| 위에 4K 두 겹 · 효과 · 자막 500개를 더해 재생 | 1,009 MB | 586 MB |

1.3.0 으로 세 번 잰 값 가운데 큰 쪽입니다. 4K 60fps 세 겹은 이 GPU 의 디코드 한계(초당 약 165장)를 넘어 끊기며, 프록시를 만들면 놓치는 프레임 없이 재생됩니다.

키프레임이 드문 영상(화면 녹화 등)은 타임라인에 쓴 부분의 작은 그림을 뒤에서 만들어 두어 선을 옮기면 바로 보입니다 (1.17.1). 5분에 110~170 MB 쯤이고, 지금 선에서 앞뒤 10분까지만 만듭니다. Windows 가 든 드라이브가 아닌 곳의 `CutSmith Cache` 폴더에 정한 상한까지만 두고, 설정 › 미리보기 · 메모리에서 지우거나 끌 수 있습니다. 멈춘 화면 · 재생 · 내보내기는 원본 그대로입니다.

클립이 2,001개일 때 편집 하나를 처리하는 데 약 0.01초가 걸립니다. 같은 파일을 쓰는 클립은 수천 개여도 디코더를 2개만 엽니다. 상한은 설정 › 미리보기 · 메모리에서 바꿉니다. `CutSmith.exe --uitest 결과.txt 영상.mp4 --mem` 으로 다시 잴 수 있습니다.

## CLI
```
CutSmith info 영상.mp4
CutSmith hw
CutSmith cut 영상.mp4 --from 0:10 --to 0:20 -o 결과.mp4
CutSmith join 1.mp4 2.mp4 -o 결과.mp4
CutSmith export 프로젝트.enow -o 결과.mp4 --codec hevc --quality 70
```
종료 코드: 0 성공 · 1 실패 · 2 잘못된 인자 · 3 엔진 시작 실패

## 앱 성격
| 항목 | |
|---|---|
| 관리자 권한 | X |
| 자동 실행 | X |
| NowDock 실행 · 관리 · 업데이트 | O |
| 앱 자체 자동 업데이트 | O |
| CLI | O |
| 필요한 것 | Windows 10 · 11 64비트 |

## 라이선스와 GPL
CutSmith 는 **GPL-3.0-or-later** 입니다. x264 · x265 가 들어간 FFmpeg 을 함께 배포하기 때문에 앱 전체가 GPL 을 따릅니다.
- 앱을 쓰는 것, 만든 영상을 팔거나 공개하는 것에는 제한이 없습니다. GPL 은 영상에 적용되지 않습니다
- CutSmith 를 고쳐서 나눠 줄 때는 고친 소스도 GPL 로 공개해야 합니다
- FFmpeg 과 라이브러리의 원본 소스는 릴리스에 첨부합니다. 목록은 [docs/THIRD-PARTY.md](docs/THIRD-PARTY.md)

다른 Now 앱은 대부분 MIT 이지만 CutSmith 는 다릅니다.

## 빌드
1. `.github/workflows/ffmpeg.yml` 로 만든 FFmpeg 을 `ffmpeg\` 에 풉니다 (릴리스의 소스 묶음으로 직접 만들어도 됩니다)
2. `.github/workflows/whisper.yml` 로 만든 whisper.cpp 를 `whisper\` 에 풉니다 (말소리 자막)
3. `engine\build.cmd` (Visual Studio 2022 C++ x64) → `engine\build\CutSmith.Engine.dll`
4. `dotnet build -c Release`

시험: `tests\all.sh 1` · `2` · `3` (편집 동작 · 결과 파일 · 화면 조작), `tests\t_speech.py` (말소리 자막). 화면 조작 시험은 보이지 않는 데스크톱에서 돕니다.

## English
CutSmith keeps the cut point — the **Now line** — fixed in the middle of the screen while the film moves under it. Line it up and press `S` to split, `Q` to trim before, `W` to trim after. **Smart cut** exports at original quality, re-encoding only a few frames at each cut; **keyframe cut** re-encodes nothing. You can also re-encode to H.264, HEVC, AV1 or ProRes.

One install and one project format cover three editions: **Cuts**, **Edits** (tracks, smooth zoom and pan, crop, captions, mixer, transitions, speed, colour) and **Acts** (chroma key, effects, masks, keyframes, sound FX, LUTs, extensions). All three are out. **Convert** videos to the size and frame rate of the project, or to your own, with sharp scaling and optional motion interpolation (`CutSmith convert` on the command line). **Captions from speech** run on your PC only (whisper.cpp; the model is downloaded once), and there are multicam, nested and multiple timelines, and three-point editing. **Capture a scene** (`F`) puts the picture at the Now line on the timeline at once; **cut by text** (`F5`) cuts the video as you delete words; **branches** (`F4`) let you try another cut and take over the parts you like. Move, resize and rotate clips right in the preview, and arrange the window as you like. **Shortcuts** can follow Final Cut Pro, Premiere Pro, DaVinci Resolve, Shotcut or VEGAS Pro, or a file you exported there. Acts adds chroma key, 84 video effects, 43 audio effects, 20 blend modes, masks, adjustment layers and keyframes.

**Magnet and wheel** (1.18): the magnet button (or `N`) snaps clips, trims and dropped media to edges on all tracks, the playhead, markers and the start, and shows what it snapped to; hold `Alt` to drag freely. Over the timeline the wheel moves in time, `Ctrl` zooms, `Shift` takes bigger steps, `Alt` moves the tracks up and down. Each can be changed in Settings › Screen.

**Improve picture and frame rate** (1.17): **Better (AI)** enlarges 2x or 4x while removing compression marks and makes in-between frames; **Fast (graphics card)** is done soon but leaves the marks. The time for both is measured first. Uses Vulkan, so AMD, NVIDIA and Intel work the same way (tested on AMD only), and everything stays on your PC. **Variable frame rate**: leave out repeated frames, follow the movement, set rates per section or clip, or keep the original timing.

Decoding uses D3D11VA on any GPU; encoding tries NVENC, AMF or Quick Sync and falls back to the CPU. AMD was tested on an RX 6800. **NVIDIA and Intel paths are implemented but have not been tested on real hardware.**

Licence: GPL-3.0-or-later, because the bundled FFmpeg includes x264 and x265. Videos you make are not affected.

---
NAMU.LABS · kgy9948@naver.com · [X](https://x.com/daenamu_Labs)

### Android (beta)
A small editor for picking and cutting on the phone, then finishing there or handing over to the PC. Same project files.

- **One main line**: split, cut before or after, reorder, duplicate, volume and speed (pitch kept). The Now line stays in the middle and the film follows your finger
- **Still**: freeze the picture at the line and insert it. Plus **one line of text** and **one line of music**
- **Export**: 720p, 1080p or 4K in H.264 or HEVC, showing only what the phone's encoder can do. It keeps going in the background and can be stopped from the notification
- **Joints**: sound is mixed sample by sample, so splits don't click and it stays in step with the picture however many clips there are (measured over 40 joins: no drift)
- **To and from the PC**: share or save a bundle (`.enowz`). Anything the phone doesn't know (effects, transitions, more tracks…) is kept and marked as edited on the PC. The PC opens bundles from 1.16 on. Format: [docs/PROJECT-FORMAT.md](docs/PROJECT-FORMAT.md)
- **Permissions**: no storage permission; it reads only what you pick in the system picker. Originals are never changed or deleted, and the internet is used only to look for new versions

Not there yet: keyframes, transitions, layered pictures, lossless cutting, HDR export (converted to standard colour), direct Wi-Fi transfer to the PC.
