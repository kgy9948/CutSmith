# Changelog

## 1.19.2
- Windows 타임라인에서 클립을 끌면 시작과 끝이 가까운 라벨에 먼저 붙습니다. Alt로 잠시 해제하고 N으로 자석을 켜거나 끕니다. 눈금자 우클릭 또는 Ctrl+Alt+M으로 라벨을 만듭니다.

---

- Drag clip edges near a named label to snap to it ahead of the playhead or seams. Hold Alt to bypass snapping or press N to toggle it. Right-click the ruler or use Ctrl+Alt+M to name a label.

## 1.19.1
- Windows에서 눈금자를 우클릭하거나 Ctrl+Alt+M으로 라벨을 만들고 이름을 바꿉니다. 클립 우클릭 → 라벨에서 시작 또는 끝을 맞출 수 있습니다. 기존 표시와 같은 형식으로 저장됩니다.

---

- Right-click the ruler or press Ctrl+Alt+M to name a label. Right-click a clip to align its start or end to a label. Labels use the existing project marker format.

## 1.19.0
- 처음 안내에 편집 입문, CutSmith 둘러보기, 넘기기를 추가했습니다. 설정의 정보에서 다시 열 수 있습니다.
- 본편 첫 클립 앞과 클립 사이에 여백을 둘 수 있습니다. Edits·Acts에서는 재생선을 빈자리에 놓고 Ctrl+Shift+Delete로 닫습니다.
- 소리 줄기별 채널 수와 분리, 앞뒤 클립 기준 음량 맞추기, 분리 소리 연동(기본 끔)을 추가했습니다. 연동은 같은 원본에서 시작점과 길이, 속도가 일치하는 음소거된 영상과 소리에 적용됩니다.
- AI 확대 결과의 색상이 원본과 크게 달라진 프레임은 일반 확대를 사용합니다.
- Windows Edits·Acts의 소리 조절판에서 음량, 좌우, 페이드, 음소거를 따로 또는 한꺼번에 초기화합니다. 선택한 클립, 표시한 구간, 현재 타임라인 전체 중 고릅니다. 잠긴 트랙은 제외됩니다. 표시 구간의 경계에서는 클립을 나누며 한 번에 되돌릴 수 있습니다.
- 왼쪽 만들기에 단색 24개, 그라데이션 16개, 일러스트 12개, 교정용 패턴 12개를 추가했습니다. 미디어에 저장하거나 현재 위치, 표시 구간, 본편 끝에 넣을 수 있습니다.
- 미디어 탭에서 영상·소리·이미지·생성 샘플과 사용 여부로 거릅니다.

---

- First-run choices for beginners, experienced editors and skipping the tour.
- Drag to leave gaps before or between main clips. Close a gap at the playhead with Ctrl+Shift+Delete in Edits or Acts.
- Inspect channel counts, separate audio streams, match adjacent loudness and optionally link cuts and moves of aligned detached audio (off by default).
- Fall back to conventional resizing when sampled AI output colors deviate severely from the source.
- Windows Edits and Acts can reset volume, pan, fades and mute individually or together for selected clips, a marked range or the current timeline. Locked tracks are skipped. Range edges split clips in one undoable action.
- Create adds 64 backgrounds and test patterns. Import to the library, place at the playhead, fill a marked range or append to the main track.
- Filter media by type or timeline usage.

## 1.18.0 (2027-01-02) — 자석과 휠 · Magnet and wheel
**자석** (클립 자석 · 스냅)
- 타임라인 위쪽 띠에 **자석 단추**가 생겼습니다. `N` 으로도 켜고 끕니다. 처음에는 켜져 있습니다
- 클립을 끌 때 앞뒤 가장자리가 모두 달라붙습니다. 여러 개를 함께 끌 때, 끝을 다듬을 때, 미디어를 끌어다 놓을 때, 소리와 글자 클립에서도 됩니다
- 붙는 곳: 모든 트랙의 클립 가장자리, 지금 선, 표시(박자 포함), 표시한 구간, 처음. 노란 선과 함께 **무엇에 붙었는지** 이름이 나옵니다
- 한번 붙으면 조금 더 끌어야 떨어집니다. 끄는 중에도 `Alt` 를 누르면 그동안은 떨어집니다
- **지금 선**을 마우스로 옮길 때도 이음매와 표시에 살짝 걸립니다. 설정 › 화면에서 따로 끌 수 있습니다
- 본편에서 끝을 다듬은 뒤 바로 옆에 아주 좁은 빈자리가 남으면 닫습니다

**휠** (타임라인 위에서)
- 휠: 시간 · `Ctrl`: 크게 · 작게 (마우스 자리를 그대로 두고) · `Shift`: 시간을 크게 · `Alt`: 트랙 위아래 · `Ctrl+Shift`: 트랙 높이 · 트랙 이름 위: 위아래. 옆으로 굴리는 휠과 터치패드도 됩니다
- 설정 › 화면에서 하나씩 바꾸거나, Premiere Pro · DaVinci Resolve · Vegas Pro · CapCut 과 비슷한 묶음을 고릅니다. 한 장씩 넘기기도 고를 수 있습니다
- 빨리 굴리면 모아서 한 번에 그려 더 매끄럽습니다. `Alt` 를 뗄 때 창 메뉴로 넘어가던 것도 없앴습니다
- 미리보기 위에서 `Ctrl`+휠은 보는 크기, `Alt`+휠은 고른 클립의 크기입니다 (1.17 까지는 `Ctrl`+휠이 클립 크기)
- 값 막대: 눌러 고른 막대나 `Ctrl` 을 누른 동안만 휠이 듣고, `Shift` 는 10배, `Alt` 는 0.1배씩

**빨라진 것**
- 나누기 · 되돌리기 · 효과 넣기를 누르면 타임라인과 화면이 먼저 바뀌고, 오른쪽 정보판은 그다음에 따라옵니다. 누르고 타임라인이 바뀌기까지 잰 값은 나누기 73~172 → 2~15 ms, 되돌리기 80~102 → 3~23 ms 입니다
- 재생을 멈췄다 곧바로 다시 틀 때 드물게 앞으로 건너뛰거나 바로 멈출 수 있던 것을 막았습니다

---
**Magnet** (snapping)
- A **magnet button** in the bar above the timeline, also on `N`. On by default
- While dragging, both edges of a clip snap. Also for several clips at once, trimming, media dropped from the list, sound and text clips
- It snaps to clip edges on all tracks, the playhead, markers (beats too), the marked range and the start. A yellow line shows the place and **what it snapped to**
- Once caught, a clip needs a little more movement to let go. Hold `Alt`, also in the middle of a drag, to move freely
- The **playhead** catches lightly on cuts and markers too; separate switch in Settings › Screen
- After trimming on the main track, a tiny gap left right beside the clip is closed

**Wheel** (over the timeline)
- Wheel: time · `Ctrl`: zoom at the mouse position · `Shift`: bigger steps in time · `Alt`: tracks up and down · `Ctrl+Shift`: track height · over the track names: up and down. Sideways wheels and touchpads work too
- Change each one in Settings › Screen, or pick a set similar to Premiere Pro, DaVinci Resolve, Vegas Pro or CapCut. Single frames are possible as well
- Fast turns are gathered into one redraw, so they look smoother. Releasing `Alt` no longer moves to the window menu
- Over the preview `Ctrl` + wheel changes the view size and `Alt` + wheel the size of the selected clip (until 1.17 `Ctrl` + wheel changed the clip)
- Value sliders follow the wheel only when selected or while `Ctrl` is held; `Shift` is 10x, `Alt` 0.1x

**Faster**
- After split, undo and adding an effect, the timeline and the picture change first and the panel on the right follows. Measured time until the window answers: split 73 to 172 ms before, 2 to 15 now; undo 80 to 102 before, 3 to 23 now
- Starting again right after a pause could, rarely, jump ahead or stop at once; that is prevented now

## 1.17.1 (2027-01-02) — 선을 옮기면 화면이 바로 따라옵니다 · The picture follows the playhead at once
**선 옮기기가 빨라졌습니다.** 화면 녹화처럼 키프레임이 드문 영상은 선을 옮길 때마다 앞쪽부터 다시 풀어야 해서 화면이 한참 늦게 따라왔습니다
- 선을 움직이는 동안은 미리 만들어 둔 작은 그림을 바로 보여 주고, 멈추면 원본 화면으로 바뀝니다. 작은 그림도 정확히 그 장입니다
- 작은 그림은 타임라인에 쓴 부분만, 지금 선에서 가까운 데부터 뒤에서 조용히 만듭니다(앞뒤 10분까지). 만든 만큼 곧바로 쓰고, 재생하거나 내보내는 동안에는 쉽니다
- 아직 만들지 못한 곳도 0.03초쯤 안에 가까운 장면부터 보이고, 새 자리로 옮기면 하던 일을 바로 그만둡니다
- 잰 값 (1080p 60프레임 5분 게임 녹화, 키프레임 2~5초마다, Radeon RX 6800):

| | 1.17.0 | 1.17.1 |
|---|---|---|
| 뒤로 끌 때 보이는 그림 | 1초에 5~8장 | 1초에 95~101장 |
| 앞으로 끌 때 | 1초에 9~47장 | 1초에 96~103장 |
| 눌러 옮긴 뒤 그 장이 나올 때까지 | 보통 80, 길면 188 ms | 보통 14, 길면 17 ms |

- **어디에 두나**: Windows 가 든 드라이브를 피해, 20 GB 넘게 남은 다른 드라이브의 `CutSmith Cache` 폴더에 둡니다(SSD 먼저). 그런 드라이브가 없으면 캐시 폴더입니다. 5분에 110~170 MB 쯤이고, 정해 둔 상한(기본 4 GB)을 넘거나 30일 동안 안 쓰면 오래된 것부터 지웁니다. 설정 › 미리보기 · 메모리에서 자리를 보고, 지우고, 끌 수 있습니다
- 내보낸 결과는 그대로입니다. 재생과 내보내기, 장면 캡처는 언제나 원본(또는 고른 프록시)을 씁니다
- **프록시 만들기** 를 타임라인의 클립을 오른쪽 클릭해도 할 수 있습니다
- 처음 효과를 넣을 때 1초쯤 멈추던 것을 줄였습니다

---
**Moving the playhead is fast now.** Recordings with few key frames had to be decoded again from far back every time the playhead moved, so the picture lagged behind
- While the playhead moves you see small pictures prepared beforehand; when it stops, the original picture takes their place. The small picture is exactly the same frame
- They are made quietly in the background, only for the parts on the timeline and starting near the playhead (up to 10 minutes each way). Each part is used as soon as it is ready, and the work rests during playback and export
- Where none exist yet, a nearby picture shows within about 0.03 seconds, and older work is dropped as soon as the playhead moves on
- Measured (5 minutes of 1080p 60 fps game recording, a key frame every 2 to 5 seconds, Radeon RX 6800): dragging backwards 5 to 8 pictures per second before, 95 to 101 now; forwards 9 to 47 before, 96 to 103 now; the exact frame after a click 80 ms typical and 188 ms at worst before, 14 and 17 ms now
- **Where they are kept**: in a `CutSmith Cache` folder on a drive other than the Windows drive with more than 20 GB free (SSD first), or in the cache folder if there is none. About 110 to 170 MB for 5 minutes. The oldest go when the limit (4 GB by default) is passed or after 30 days without use. Settings › Preview and memory shows the place and lets you delete them or turn them off
- Exported results do not change. Playback, export and captures always use the original (or the proxy you chose)
- **Create proxy** is now also in the right-click menu of a clip on the timeline
- The pause of about a second when adding the first effect is shorter

## 1.17.0 (2027-01-01) — 화질 · 프레임 올리기 · 가변 프레임 · Better picture, more frames, variable frame rate
**화질 · 프레임 올리기** (미디어나 클립을 오른쪽 클릭 › 화질 · 프레임 올리기…)
- **좋게 (AI)**: 2배 · 4배로 키우면서 압축 얼룩을 지우고 윤곽을 다시 그립니다. 사이 장면을 만들어 30 → 60 fps 처럼 부드럽게도 합니다. 크기는 그대로 두고 얼룩만 지울 수도 있습니다
- **빠르게 (그래픽카드)**: 얼룩은 남지만 금방 끝납니다. 지금까지의 CPU 방식도 그대로 있습니다
- **AMD · NVIDIA · Intel 을 가리지 않습니다** (AI 는 Vulkan, 빠르게는 Direct3D 11). 시험은 AMD 에서 했습니다. 쓸 수 없는 컴퓨터에서는 까닭을 알려 주고 다른 방법을 권합니다
- **시작하기 전에 압니다**: 두 방법에 걸릴 시간을 이 컴퓨터에서 재서 함께 보여 줍니다. 한 장면을 앞뒤로 견주어 보고, 짧게 만들어 속도와 파일 크기를 잴 수 있습니다
- **화면에 고정된 글자 · 조준점 · 지도를 지킵니다**: 배경이 빨리 돌아도 끌려가지 않습니다. 직접 칸을 그어 지킬 수도 있습니다. 장면이 바뀌는 곳은 섞지 않고, 너무 빨라 맞출 수 없는 곳은 실제 장면을 씁니다
- **느린 장면 부드럽게**: 느리게 한 클립을 오른쪽 클릭하면 모자란 장면을 채웁니다
- 모두 이 PC 안에서 하고, 원본은 그대로입니다. AI 파일은 설치 파일에 들어 있어 따로 받을 것이 없습니다

**가변 프레임** (변환 창과 내보내기의 '프레임 간격')
- **똑같은 화면 빼기**: 화면 녹화 · 강의 · 애니메이션 파일이 작아집니다. 얻을 것이 있는지 먼저 살펴보고 알려 줍니다
- **움직임에 맞춰**, **구간 · 클립마다 정한 속도**, **원본의 간격 그대로**
- 소리는 그대로 맞습니다. 가변 프레임을 잘 다루지 못하는 프로그램도 있어, 같은 창에서 일정하게 되돌릴 수 있습니다

**그 밖에**
- 대기열: 잠깐 멈추기 · 이어 하기, 남은 시간
- 내보내기: 프로젝트보다 큰 크기를 고르면 키우는 방법을 고를 수 있습니다
- 명령줄: `convert` 에 `--up` `--rate gpu | ai` `--vfr` `--test` 등, `export` 에 `--vfr` `--up`
- 고친 것: 너비가 4의 배수가 아닌 영상(854×480 등)의 오른쪽 가장자리에 초록 줄이 비치던 것

**알아 둘 것**: AI 는 비슷하게 지어내므로 실제와 다를 수 있고 아주 작은 글자는 틀릴 수 있습니다. HDR 은 일반 색(SDR)이 됩니다. 앱을 닫으면 하던 변환은 처음부터 다시 해야 합니다.

---
**Better picture, more frames** (right-click media or a clip › Improve picture and frame rate…)
- **Better (AI)**: enlarges 2x or 4x while removing compression marks and redrawing edges, and makes in-between frames, for example 30 to 60 fps. It can also clean up without changing the size
- **Fast (graphics card)**: compression marks stay, but it is done soon. The CPU methods are still there
- **Works with AMD, NVIDIA and Intel** (AI through Vulkan, Fast through Direct3D 11). Tested on AMD. Where it cannot run, CutSmith says why and suggests another method
- **Know before you start**: the time for both methods is measured on your computer and shown side by side. Compare one picture before and after, or make a short piece to learn speed and file size
- **Protects text, crosshairs and maps that are fixed on the screen**, so a fast turning background does not drag them along. You can also draw areas to protect. Cuts are not mixed, and where movement is too fast to match, the real picture is used
- **Smooth slow motion**: right-click a slowed clip to fill in the missing frames
- Everything stays on your PC and originals are not changed. The AI files are part of the installer

**Variable frame rate** ('Frame timing' in the convert window and in export)
- **Leave out repeated frames**: smaller files for screen recordings, lectures and animation. CutSmith first checks whether it would help
- **Follow the movement**, **a rate per section or clip**, **keep the original timing**
- Sound stays in sync. Some programs handle variable frame rate badly; the same window turns a file back to a constant rate

**Also**
- Queue: pause, continue and time left
- Export: choose how to enlarge when the size is larger than the project
- Command line: `convert` has `--up`, `--rate gpu | ai`, `--vfr`, `--test` and more; `export` has `--vfr` and `--up`
- Fixed: a faint green line at the right edge of videos whose width is not a multiple of 4 (such as 854×480)

**Good to know**: AI makes plausible guesses, so details can differ from reality and very small text can come out wrong. HDR becomes SDR. If you close the app, a running conversion has to start over.

## 1.16.0 (2027-01-01) — 휴대폰과 주고받기 · Android 0.1.0 (베타) · To and from the phone
**Android 판이 나왔습니다 (첫 베타, 0.1.0).** 휴대폰에서 영상과 사진을 고르고 자른 뒤, 거기서 끝내거나 PC 로 넘겨 마무리합니다
- 나누기 · 앞 지우기 · 뒤 지우기 · 순서 바꾸기 · 음량 · 빠르기, 지금 화면을 찍어 끼우기, 글자 한 줄, 음악 한 줄. 되돌리기와 저절로 저장, 여러 편집
- 720p · 1080p · 4K, H.264 · HEVC 로 내보내기. 앱을 나가도 계속되고 알림에서 멈출 수 있습니다
- 저장소 권한을 쓰지 않습니다. 고른 것만 읽고, 원본은 고치거나 지우지 않습니다
- 아직 없는 것: 키프레임, 전환, 겹치는 화면, 화질 손실 없는 자르기, HDR 내보내기

**PC (Windows · 리눅스)**
- **휴대폰으로 보낼 묶음 만들기** (프로젝트 메뉴): 프로젝트와 쓰는 원본을 `.enowz` 파일 하나로. 휴대폰에서 온 묶음은 보통 프로젝트처럼 열면 옆 폴더에 풀고 바로 이어 줍니다. 원래 자리에 원본이 그대로 있으면 사본을 꺼내지 않고 그것을 씁니다
- 명령줄: `CutSmith pack`, `CutSmith unpack`
- 형식 설명: [docs/PROJECT-FORMAT.md](docs/PROJECT-FORMAT.md)

프로젝트 파일의 꼴은 1.15 와 같습니다.

---
**The Android version is here (first beta, 0.1.0).** Pick and cut videos and photos on the phone, then finish there or hand over to the PC
- Split, cut before or after, reorder, volume and speed; freeze the current picture and insert it; one line of text and one of music. Undo, autosave and several edits
- Export at 720p, 1080p or 4K in H.264 or HEVC. It keeps going in the background and can be stopped from the notification
- No storage permission. It reads only what you pick, and never changes or deletes originals
- Not there yet: keyframes, transitions, layered pictures, lossless cutting, HDR export

**PC (Windows, Linux)**
- **Make a bundle for the phone** (project menu): the project and the originals it uses in one `.enowz` file. A bundle from the phone opens like any project: it is unpacked next to the file and linked up. If the originals are still in their old place, those are used instead of the copies
- Command line: `CutSmith pack`, `CutSmith unpack`
- The format is described in [docs/PROJECT-FORMAT.md](docs/PROJECT-FORMAT.md)

The project file format is the same as in 1.15.

## 1.15.0 (2026-12-27) — 크기 · 프레임 변환 · Convert size and frame rate
**크기 · 프레임 변환** (미디어나 클립을 오른쪽 클릭 › 크기 · 프레임 변환…)
- **프로젝트에 맞추거나 직접 고르기**: 720p ~ 4K, 세로, 정사각형, 적은 값. 23.976 ~ 120 fps 와 적은 값. 다른 규격의 영상이 들어올 때 묻는 창에서도 고를 수 있습니다
- **비율이 다르면** 여백 넣기, 채우고 자르기(보일 곳 고르기), 늘리기, 흐린 배경. 크기는 Lanczos 로 또렷하게 바꿉니다
- **프레임 속도**: 가까운 장면, 장면 섞기, 움직임 보간(걸릴 시간을 미리 재서 보여 줌, 장면이 바뀌는 곳은 섞지 않음), 한 장도 버리지 않고 빠르기 바꾸기
- **원본은 그대로**: 새 파일을 만들고 끝나면 클립을 저절로 바꿔 끼웁니다. 자른 곳 · 효과 · 키프레임은 같은 순간에 남고, '원본으로' 나 되돌리기로 돌아갑니다. 있는 파일은 덮어쓰지 않습니다
- 휴대폰 영상의 회전 표시와 들쭉날쭉한 프레임 간격도 함께 고칩니다. HDR 은 일반 색(SDR)이 됩니다. 소리 트랙은 다시 압축하지 않고 모두 옮깁니다 (빠르기를 바꿀 때는 첫 트랙만)
- **파일 변환**: 도구 메뉴에서 프로젝트 없이 여러 파일을 한꺼번에. 명령줄은 `CutSmith convert`

**고친 것**
- 첫 영상을 넣은 뒤에도 "맞지 않는 클립" 수가 예전 그대로 보이던 것
- 타임라인 줄이 아주 낮아졌을 때 앱이 꺼질 수 있던 것
- 다른 드라이브나 컴퓨터로 옮긴 프로젝트가 옆이나 하위 폴더에 있는 영상을 찾지 못하던 것
- 리눅스: 켤 때 나오는 로고에 흰 줄이 뒤엉켜 보이던 것, KDE Plasma 의 작업 표시줄과 앱 메뉴에 아이콘이 비어 보이던 것, 가득 찬 창에서 내보내기나 설정 창을 열면 뒤의 창이 옆으로 밀리던 것

프로젝트 파일의 꼴은 1.14 와 같습니다.

---
**Convert size and frame rate** (right-click a video or clip › Convert size or frame rate…)
- **Match the project or choose your own**: 720p to 4K, vertical, square or typed sizes; 23.976 to 120 fps or a typed rate. Also offered when a video of another format comes in
- **Different shape**: add bars, fill and crop (choose the visible part), stretch, or a blurred background. Scaling is sharp (Lanczos)
- **Frame rate**: nearest frame, blended frames, motion interpolation (the time is measured first, and frames are never mixed across a cut), or a speed change that keeps every frame
- **The original stays as it is**: a new file is made and the clips switch over when it is done. Cuts, effects and keyframes stay on the same moment. "Back to original" or undo takes you back. Existing files are never overwritten
- Rotation flags and uneven frame timing of phone videos are fixed along the way. HDR becomes standard colour (SDR). All audio tracks are copied without re-encoding (only the first one when the speed changes)
- **Convert files**: several files at once from the Tools menu, no project needed. On the command line: `CutSmith convert`

**Fixed**
- The number of clips that do not match the project stayed the same after the project followed the first video
- The app could close when a timeline row became very low
- Projects moved to another drive or computer did not find videos next to them or in subfolders
- Linux: the logo at start is no longer a tangle of white lines, and the icon no longer stays empty in the KDE Plasma task bar and app menu, and a maximised window no longer slips aside when the export or settings window opens

The project file format is the same as in 1.14.

## 1.14.0 (2026-12-26) — 움직이는 제목 틀 · 나타나는 움직임 · 박자에 맞춰 자르기 · Animated titles, motion in and out, cut to the beat
**리눅스**
- **리눅스 판이 나왔습니다 (첫 버전).** 화면 · 편집 · 프로젝트 파일 · 내보내기가 Windows 판과 같은 코드라, 만든 프로젝트를 서로 그대로 열고 같은 결과를 내보냅니다. AppImage · deb · rpm · pacman · tar.gz, x64 와 arm64. 그래픽 카드가 없어도 됩니다. 아직 없는 것: 화면 · 웹캠 · 내레이션 녹음, GPU 로 영상 풀기, AMD · Intel 하드웨어 압축, 직접 만든 `.enfx` 효과. 자세한 것은 [linux/README.md](linux/README.md)

**제목과 움직임** (왼쪽 '효과' 탭의 '글자' · '움직임')
- **제목 · 이름표 틀 17가지 더**: 낱말마다 떠오르기, 줄마다 떠오르기, 상자가 열리며. 둘째 줄의 크기와 색, 장식 줄, 둥근 상자를 고칠 수 있고, 이름이 길어져도 시작 자리는 그대로입니다
- **내 틀**: 고친 제목을 이름 붙여 저장하고 다른 프로젝트에서도 씁니다. 틀을 오른쪽 클릭하면 이미 있는 제목에 모양만 입힙니다
- **나타나고 사라지는 움직임** 14가지씩. 누르면 바로 한 번 보여 줍니다. 클립을 자르거나 길이를 바꿔도 앞뒤에 붙어 있습니다
- **글자 찾아 바꾸기** `Ctrl+H`: 제목과 자막 모두에서

**편집**
- **박자에 맞춰 자르기** `Ctrl+Alt+B`: 음악의 빠르기(BPM)를 재서 클립 길이를 박자에 맞추거나, 이음매만 가까운 박자로 옮기거나, 박자마다 나눕니다. 음악은 움직이지 않습니다
- **다른 프로젝트에서 가져오기**: 타임라인을 풀어서 잇거나 묶음 하나로, 또는 파일만
- 화면 속 화면 틀 8가지, 두 클립 서로 자리 바꾸기, 표시한 구간에 **빠르기를 맞춰 채우기**
- 클립에 메모(`Alt+M`)와 색 붙이기, 메모 목록

**소리 · 미리보기**
- 클립마다 재서 **목표 음량(LUFS)** 에 맞추기. 고른 클립끼리 비슷하게도 됩니다
- 안전 영역: 유튜브 쇼츠 · 인스타그램 릴스 · 틱톡 · TV. 앱 단추에 가려지는 곳을 미리보기에만 보여 줍니다

**내보내기**
- HEVC 를 '빠르게 자르기' 로 잘라도 이제 **iPhone · QuickTime 이 읽는 꼴(hvc1)** 을 지킵니다. 규격이 다른 파일을 이어 붙일 때만 예외입니다

**고친 것**
- 제목 틀을 넣으면 되돌리기를 세 번 해야 하던 것, 뒤의 자막과 겹칠 수 있던 것
- 글자의 움직임 칸이 늘 비어 보이던 것
- 묶음 클립을 골라 음량 맞추기를 하면 오류가 나던 것

움직임이나 새 제목 틀을 쓴 프로젝트는 1.13 이하에서 열리지 않습니다. 쓰지 않은 프로젝트는 그대로 열립니다.

---
**Linux**
- **There is a Linux version now (first release).** The interface, editing, project files and export share their code with the Windows version, so projects open on both and export to the same result. AppImage, deb, rpm, pacman and tar.gz, for x64 and arm64. No graphics card needed. Not there yet: screen, webcam and voice recording, GPU decoding, AMD and Intel hardware encoding, and your own `.enfx` effects. Details in [linux/README.md](linux/README.md)

**Titles and motion** (Text and Motion in the Effects tab on the left)
- **17 more title and name tag templates**: word by word, line by line, opening box. Change the size and colour of the second line, the decoration line and the rounded box. The start stays in place when a name gets longer
- **My templates**: save a title you changed under a name and use it in other projects. Right-click a template to apply only its look to an existing title
- **Motion in and out**, 14 each. Click one to see it at once. It stays at the start and end when you cut or trim the clip
- **Find and replace text** `Ctrl+H` in all titles and captions

**Editing**
- **Cut to the beat** `Ctrl+Alt+B`: measures the tempo of your music, then fits clip lengths to the beat, moves only the cuts to the nearest beat, or splits on the beat. The music does not move
- **Import from another project**: add a timeline clip by clip, as one nested clip, or only its files
- 8 picture-in-picture layouts, swap two clips, **fill a marked range with matched speed**
- Notes (`Alt+M`) and colours for clips, and a list of notes

**Sound and preview**
- Measures each clip and matches it to a **target loudness (LUFS)**, or makes the selected clips similar
- Safe areas for YouTube Shorts, Instagram Reels, TikTok and TV show in the preview what the app's buttons will cover

**Export**
- Fast cut of HEVC now keeps the **form iPhones and QuickTime read (hvc1)**. The only exception is joining files of different settings

**Fixed**
- A title template took three undo steps, and could overlap the next caption
- The motion field of a text always looked empty
- Matching the volume of a nested clip gave an error

Projects that use motion or the new title templates do not open in 1.13 and earlier. All others do.

## 1.13.3 (2026-12-25) — HEVC 빠르게 자르기, 깨진 프로젝트, 큰 배율 · HEVC fast cut, damaged projects, large scaling
- **휴대폰이나 그래픽 카드로 찍은 HEVC 영상을 '빠르게 자르기' 로 자르면 앞뒤 화면이 깨지던 것**. 키프레임이 아닌 곳에서 잘랐을 때였습니다. 전에 그렇게 만든 파일이 있으면 다시 내보내 주세요. 이렇게 자른 파일은 아이폰 · QuickTime 에서는 열리지 않을 수 있으니, 거기서 볼 것은 다른 프리셋으로 내보내세요
- HEVC 영상을 '빠르게 자르기' 로 자를 때 **끝의 몇 프레임이 빠질 수 있던 것**
- 프로젝트 파일이 깨져 열리지 않으면, CutSmith 가 남겨 둔 **앞의 저장으로 열지** 묻습니다
- 내보내기 대기열에 줄이 많으면 **아래쪽 줄을 볼 수 없던 것**. 이제 굴려 보고, 실패한 줄을 누르면 까닭 전체가 나옵니다
- 소프트웨어(CPU)로 압축해 녹화한 파일에서 **그림이 소리보다 두 프레임쯤 늦던 것**
- 키프레임을 읽지 못하는 파일이 있으면 내보내기 창이 끝없이 다시 그려지며 **멎던 것**
- 다른 규격의 영상에 대해 고른 답이 다음 프로젝트의 다른 영상에까지 쓰이던 것
- 배율 200% 에서 '열기' 단추가 Cuts · Edits · Acts 스위치에 가려지던 것, 오른쪽 판의 긴 제목이 잘리던 것
- 영어 화면에서 프로젝트를 열지 못했다는 말이 반쯤만 번역되던 것
- 명령줄에서 `--max-mb` 를 `--preset` 없이 쓰면 말없이 넘기던 것. 이제 알려 줍니다

---
- **Fast cut of HEVC video from phones and graphics cards broke the picture at the start and end** when a cut was not on a keyframe. If you made such files, please export them again. Files cut this way may not open on an iPhone or in QuickTime; use another preset for those
- Fast cut of HEVC video **could lose the last few frames**
- When a project file is damaged, CutSmith offers to **open the earlier save** it kept
- With many files in the export queue **the lower rows could not be reached**. It now scrolls, and clicking a failed row shows the whole reason
- Recordings compressed in software (CPU) had **the picture about two frames behind the sound**
- The export window **froze**, redrawing for ever, when the keyframes of a file could not be read
- Your answer for a video of another size was also used for a different video in the next project
- At 200 % scaling the Open button was hidden behind the Cuts, Edits and Acts switch, and long titles in the right panel were cut
- In English, the message about a project that cannot be opened was only half translated
- On the command line, `--max-mb` without `--preset` was ignored without a word. It now says so

## 1.13.2 (2026-12-25) — 창이 그대로인 판 바꾸기, 그리고 찾아낸 잘못들 · Mode changes in the same window, and more fixes
**창**
- Cuts · Edits · Acts 를 바꿀 때 **창이 닫혔다 다시 뜨던 것**. 이제 같은 창 안에서 바로 바뀌고, 재생도 이어집니다. 테마 · 언어 · 화면 배율을 바꿀 때와 다른 판의 프로젝트를 열 때도 같습니다
- 최대화하거나 최소화했다가 돌아올 때마다 창이 조금씩 길어져 **아래쪽이 화면 밖으로 나가던 것**
- 폴더를 직접 골라 모든 사용자용으로 설치했을 때, 앱 안에서 업데이트하면 **다른 곳에 하나 더 설치되고 쓰던 것은 옛 버전으로 남던 것**

**편집**
- 다른 프로젝트에 붙여넣으면 **엉뚱한 영상**이 들어가던 것
- 본편과 그 위의 제목을 함께 붙여넣거나 복제하면 제목이 뒤로 밀리던 것
- 묶은 클립을 복사한 뒤 복사본을 지우면 원래 것까지 지워지던 것
- 본편을 잠가도 앞 지우기 · 뒤 지우기 · 구간 지우기가 되던 것
- 미디어 메뉴의 '프로젝트 규격을 이 영상에 맞추기' 뒤에 이음매가 프레임 사이에 놓이던 것
- 다듬는 중에 `Esc` 나 오른쪽 단추로 그만둘 수 있습니다. 다른 창이 끼어들어도 클립이 마우스를 따라다니지 않습니다
- 노출 값을 직접 적으면 100분의 1로 들어가던 것
- 다른 타임라인에서 쓰는 파일을 뺄 때 묻지 않던 것
- 휴대폰으로 세워 찍은 사진의 손잡이와 맞춤이 어긋나던 것

**내보내기**
- 이름에 점이 있으면(여행 2026.12.25) 설정을 바꿀 때 끝이 잘리던 것. 프리셋을 바꿔도 적은 이름이 남습니다
- 비트레이트에 8,000 이라고 적으면 8 로 읽던 것
- 묶음 안에 찾을 수 없는 파일이 있어도 알려 주지 않던 것
- AV1 · VP9 처럼 키프레임에서만 자를 수 있는 영상을 '빠르게 자르기' 로 내보내면 앞이 조금 길어질 수 있다고 알려 줍니다
- 남은 공간이 모자랄 때 알기 쉽게 말하고, 닫을 때 쓰다 만 파일을 남기지 않습니다
- 폴더를 직접 골라 모든 사용자용으로 설치했을 때, 앱 안에서 업데이트하면 **다른 곳에 하나 더 설치되고** 쓰던 것은 옛 버전으로 남던 것

---
**Window**
- Switching Cuts, Edits and Acts **closed the window and opened a new one**. It now changes in place and playback goes on. The same goes for theme, language, display scaling and opening a project of another mode
- The window grew a little each time it came back from maximised or minimised, until **its lower part left the screen**
- For an installation for all users in a folder you chose, updating inside the app **installed a second copy elsewhere and left yours on the old version**

**Editing**
- Pasting into another project inserted **the wrong video**
- Pasting or duplicating a main clip together with a title moved the title behind the clip
- Deleting a copy of grouped clips also deleted the originals
- Trim start, trim end and range delete worked on a locked main track
- "Match the project to this video" in the media menu left cuts between frames
- Cancel a trim with `Esc` or the right button. When another window cuts in, the clip no longer follows the mouse
- A typed exposure value was taken as a hundredth
- Removing a file that another timeline uses now asks first
- Handles and fit were off for photos taken upright on a phone

**Export**
- A name with dots (Trip 2026.12.25) lost its end when a setting changed. The typed name also stays when you choose another preset
- A bitrate typed as 8,000 was read as 8
- Missing files inside a nested timeline are reported
- Fast cut says so when a video such as AV1 or VP9 can only be cut at keyframes and starts a little early
- Clear words when the disk is full, and no half-written file is left when you close the app
- Updating inside the app installed **a second copy elsewhere** when CutSmith was installed for all users in a folder you chose

## 1.13.1 (2026-12-25) — 편집을 잃거나 결과가 달라지던 것 · Lost edits and wrong files
**급하게 고친 것**
- Windows 를 끄거나 다시 시작할 때, 또는 작업 관리자가 창을 닫을 때 **저장하지 않은 편집이 사라지던 것**. 이제 다음에 켤 때 되살릴 수 있습니다
- 창을 여러 개 쓰다가 함께 꺼졌을 때, 하나를 되살리면 **나머지 편집이 지워지던 것**. 하나씩 묻고, 고르지 않은 것은 남겨 둡니다
- TS · M2TS 녹화 파일을 '빠르게 자르기' 로 내보내면 **화면이 없거나 앞이 잘리던 것**. MPG 는 자른 곳보다 뒤에서 시작하던 것
- 키프레임이 드문 TS 파일이 중간부터 검게 보이던 것
- 좌우로 뒤집거나, 트랙 소리를 끄거나, 음량을 바꾼 편집을 '빠르게 자르기' 로 내보내면 **바꾼 것이 빠진 채** 나오던 것. 이제 그대로 옮길 수 없는 까닭을 보여 주고 다른 프리셋을 고릅니다

---
**Urgent fixes**
- Unsaved edits were **lost when Windows shut down or restarted**, or when Task Manager closed the window. They can now be brought back at the next start
- When several windows went down together, bringing one back **deleted the others**. CutSmith now asks one by one and keeps what you did not choose
- Fast cut of TS and M2TS recordings gave files **without a picture or with a missing start**. MPG files started later than the cut
- TS files with few keyframes were black when you jumped into the middle
- Fast cut ignored flips, a muted or hidden track and changed volume. It now says why the original cannot be kept and another preset is chosen

## 1.13.0 (2026-12-25) — 파일 다시 연결 · 영상 바꾸기 · 따라다니는 가리기 · Relink, replace, covers that follow
**고친 것 (중요)**
- 1.12 의 내보내기 창에서 **직접 친 숫자와 파일 이름이 무시되던 것**: 비트레이트, 용량 제한, 길이 제한, 저장할 파일 이름, 이름 규칙의 보기
- AMD GPU 로 용량 제한이 있는 프리셋을 내보내면 다시 만들어도 제한을 넘던 것. 이제 넘친 만큼 낮춰 다시 하고, 그래도 넘으면 CPU 로 정확히 맞춥니다
- 피사체 따라가기에서 클립의 처음과 끝에 피사체가 한쪽으로 밀리던 것

**미디어**
- **파일 다시 연결**: 옮기거나 이름을 바꾼 파일을 **내용으로** 찾아 한꺼번에 잇습니다. 이름만 같은 다른 영상은 저절로 잇지 않습니다
- **영상 바꾸기**: 자리 · 길이 · 효과 · 움직임은 그대로 두고 원본만 바꿉니다. 미디어를 `Alt` 를 누른 채 클립 위에 놓아도 됩니다
- 이름으로 찾기, 별표, 폴더, **아직 안 쓴 것**만 보기, 정렬

**편집**
- **가리기**: 얼굴이나 번호판을 네모로 그리면 모자이크 · 흐림이 앞뒤로 따라갑니다. 놓친 곳부터 이어서 할 수 있습니다. Edits 판에서도 됩니다
- **가로 · 세로 따로 늘리기**: 미리보기에서 변 가운데를 끕니다
- **트랙마다 높이**: 트랙 머리 아래 경계를 끌면 그 트랙만, `Shift` 를 누르면 모두 바뀝니다
- **작업 기록**: 되돌리기 단추를 오른쪽 클릭하면 여러 단계를 한 번에 오갑니다
- 본편 빈자리 모두 닫기, 두 번 쓴 장면 표시 (타임라인 이름을 눌러 켭니다)

**내보내기**
- 화질로 정하는 프리셋은 짧은 토막을 실제로 만들어 용량을 재 봅니다
- 고쳐 쓴 설정을 '지난번 설정' 으로 기억합니다
- 표시를 챕터로 파일에 담기 (MP4 · MKV · MOV, 기본은 꺼짐)

가로 · 세로를 따로 늘린 프로젝트는 1.12 이하에서 열리지 않습니다. 쓰지 않은 프로젝트는 그대로 열립니다.

---
**Fixed (important)**
- In the 1.12 export window, **typed numbers and file names were ignored**: bitrate, size limit, length limit, file name and the naming preview
- On AMD GPUs, presets with a size limit could stay over the limit even after a second pass. The bitrate now drops by the actual overshoot, and the CPU finishes the job if that is not enough
- With Follow, the subject drifted to one side at the start and end of a clip

**Media**
- **Relink files**: moved or renamed files are found **by content** and relinked together. Another video that only shares the name is not relinked by itself
- **Replace video**: swaps the source and keeps position, length, effects and motion. You can also hold `Alt` and drop media on a clip
- Find by name, stars, folders, show only what is **not used yet**, sorting

**Editing**
- **Cover**: draw a box over a face or number plate, and a mosaic or blur follows it in both directions. Continue from where it was lost. Works in Edits too
- **Stretch width and height separately** by dragging the middle of a side in the preview
- **Height per track**: drag the edge below a track header for that track, or hold `Shift` for all
- **History**: right-click the undo button to move several steps at once
- Close all gaps in the main track, mark repeated footage (click the timeline name)

**Export**
- Quality-based presets measure their size with short sample encodes
- Settings you changed are kept as Last settings
- Store markers as chapters in the file (MP4, MKV, MOV, off by default)

Projects with separately stretched clips do not open in 1.12 and earlier. All others do.

## 1.12.0 (2026-12-25) — 내보내기 프리셋 · 프레임 매치 · 처음 안내 · Export presets, frame match, welcome guide
**내보내기 프리셋**
- 내보내기 창에서 **어디에 쓸지**만 고르면 됩니다: 빠르게 자르기 · 유튜브 1080p/1440p/4K · 쇼츠/릴스/틱톡 · 인스타그램 피드 · 디스코드 · 메신저 · 보관용 · 편집용 · 투명 배경 · 소리만 · GIF · 정지 화면 묶음
- 나올 크기 · 예상 용량 · 제한에 들어가는지 · 무엇이 달라지는지를 내보내기 전에 보여 줍니다. 용량 제한이 있으면 끝난 뒤 실제 크기를 재고, 넘으면 다시 만듭니다
- 비율이 다르면 맞춤 · 채우기 · 피사체 따라가기 가운데 고르고 결과를 먼저 봅니다. 말없이 자르지 않습니다
- 내 프리셋: 저장 · 이름 · 색 · 묶음 · 즐겨찾기 · 차례 · 되살리기 · 파일로 주고받기 · 프로젝트마다 기본 프리셋
- 여러 프리셋을 한꺼번에 대기열로. 파일 이름은 `{프로젝트} {프리셋} {날짜}` 같은 규칙으로 정하고, 있는 파일은 덮어쓰지 않습니다
- 바로 내보내기 `Ctrl+Alt+E`: 마지막에 쓴 프리셋으로 묻지 않고 대기열에 (다른 단축키 모음은 `Ctrl+Alt+Q`, Premiere 는 `Ctrl+Alt+Shift+Q`)
- 명령줄: `CutSmith export 프로젝트.enow --preset "유튜브 1080p" -o 폴더`, `CutSmith presets`

**프레임 매치**
- 크기 · 비율 · 프레임 속도가 프로젝트와 다른 영상이 들어오면 **프로젝트를 영상에 / 영상을 프로젝트에 / 그대로** 가운데 고릅니다. 빈 프로젝트의 첫 영상은 묻지 않고 맞추고, 되돌릴 수 있습니다
- 프레임 처리: 가까운 장면 · 섞기 · 움직임 보간 · 한 장도 버리지 않기
- 맞지 않는 클립에 ≠ 표시가 붙고, 목록에서 모두 맞출 수 있습니다
- 프로젝트의 프레임 속도를 바꿔도 이음매는 같은 시각에 남습니다. 한 프레임보다 적게 옮겨진 곳이 있으면 알려 줍니다

**처음 안내**
- 처음 켤 때 묻는 것을 두 화면으로 줄였습니다. 짧은 따라 하기 · 샘플 타임라인 · 내 영상 · 빈 화면 가운데 고릅니다. 쓰던 분에게는 나오지 않고, 설정 › 정보에서 열 수 있습니다
- 샘플 영상과 음악은 이 PC 에서 직접 만듭니다. 받는 것이 없고 설치 파일도 커지지 않습니다

**고친 것**
- 휴대폰 · OBS 처럼 프레임 간격이 고르지 않은 영상에서 같은 장면이 두 번 나오던 것

---
**Export presets**
- In the export window you only choose **what it is for**: fast cut, YouTube 1080p/1440p/4K, Shorts/Reels/TikTok, Instagram feed, Discord, messengers, archive, editing master, transparent, audio only, GIF, image sequence
- See the resulting size, the estimated file size, whether it fits the limit and what changes before you export. With a size limit the finished file is measured, and made again if it is over
- When the shape differs, choose fit, fill or follow the subject and see the result first. Nothing is cropped silently
- Your own presets: save, name, colour, groups, favourites, order, bring back, share as a file, and a default per project
- Queue several presets at once. File names follow a pattern such as `{project} {preset} {date}`, and existing files are not overwritten
- Quick export `Ctrl+Alt+E` queues the last preset without asking (`Ctrl+Alt+Q` in other shortcut sets, `Ctrl+Alt+Shift+Q` in the Premiere set)
- Command line: `CutSmith export project.enow --preset "YouTube 1080p" -o folder`, `CutSmith presets`

**Frame match**
- When a video with another size, shape or frame rate comes in, choose **project to video / video to project / leave as it is**. The first video in an empty project is matched without asking, and you can undo it
- Frames: nearest, blend, interpolate motion, or keep every frame
- Clips that do not match carry a ≠ sign, and a list matches them all
- Changing the project's frame rate keeps cuts at the same time, and tells you if something moved by less than a frame

**Welcome guide**
- The first start now asks on two screens only. Choose a short tutorial, a sample timeline, your own video or an empty screen. Existing users do not see it, and can open it in Settings › Info
- The sample videos and music are made on your PC. Nothing is downloaded and the installer does not grow

**Fixed**
- Videos with uneven frame timing, such as phone and OBS recordings, showed some frames twice

## 1.11.0 (2026-12-25) — 화면에서 바로 옮기고 키우기 · 내 마음대로 배치 · Move and zoom in the preview, your own layout
**미리보기에서 바로** (Edits · Acts)
- 클립을 고르면 화면에 손잡이가 보입니다. 끌면 옮기고, 모서리로 크기를, 바깥 손잡이로 회전을 바꿉니다. 두 번 누르면 원래대로입니다
- 가운데 · 가장자리 · 삼등분 선 · 다른 화면에 달라붙습니다. Alt 를 누르면 붙지 않고, 방향키는 1점(Shift 10점)씩 옮깁니다
- 미리보기 아래 줄에서 맞춤 · 채우기 · 뒤집기 · 불투명도 · 밝아지며 시작 · 어두워지며 끝을 바꿉니다. 타임라인 클립의 위 모서리로도 됩니다
- **천천히 확대**: 처음과 끝에 보일 네모를 정하면 그 사이를 천천히 움직입니다
- 움직임 점은 말없이 생기지 않습니다. '움직임 기록'(◇)을 켰거나 이미 점이 있을 때만 생기고, 움직이는 길과 점이 화면에 보여 끌어 고칠 수 있습니다
- 겹친 화면은 Alt 를 누른 채 눌러 아래 것을 고르고, 자막은 두 번 눌러 그 자리에서 고칩니다
- 휠은 **보는 크기만** 바꿉니다. 영상 크기는 Ctrl+휠입니다. 1.10 까지는 휠이 고른 클립의 크기를 바꿨습니다

**양옆 판**
- 오른쪽은 고른 것에 필요한 것부터: 화면 · 속도 · 소리 · 색 · 효과 · 전환 탭. 크기 · 위치가 맨 앞이고, 숫자를 눌러 바로 적을 수 있습니다
- 왼쪽은 미디어 · 장면 · 효과 · 자막 · 믹서 탭. 미디어는 큰 그림으로 보이고, 마우스를 올려 훑어보고, ＋ 로 바로 넣습니다. 효과 · 전환 · 글자 모양은 그림과 함께 나옵니다
- 클립 메뉴는 자주 쓰는 것부터 짧게, 나머지는 묶음으로 정리했습니다
- 지금 판(Cuts · Edits · Acts)에 없는 기능은 어디 있는지 알려 주고 그 자리에서 바꿀 수 있습니다

**배치**
- 판 사이 경계와 트랙 높이를 끌어 바꾸고, 양옆을 접고, 서로 바꾸고, 미리보기를 따로 띄웁니다
- 만들어 둔 배치 6가지와 내 배치. 모니터 크기마다 따로 기억하고, `Ctrl+Alt+0` 으로 처음 배치로 돌아갑니다

**고친 것**
- 오른쪽 판의 아래쪽이 잘려 크기 · 위치가 보이지 않던 것, 카드 안의 큰 빈자리
- 배율이 다른 모니터로 옮기면 내용이 위아래로 어긋나던 것
- 좁은 창에서 긴 알림이 잘리던 것

---
**Right in the preview** (Edits and Acts)
- Select a clip and handles appear on the picture. Drag to move, use a corner to resize and the outer handle to rotate. Double-click resets
- It snaps to the centre, edges, thirds and other layers. Hold Alt to turn snapping off. Arrow keys move by 1 pixel, Shift by 10
- The bar under the preview has fit, fill, flip, opacity and fades. The upper corners of a timeline clip set fades too
- **Slow zoom**: choose what shows at the start and at the end, and the clip moves slowly between them
- Motion points never appear silently. They are added only when Record motion (◇) is on or the value already has points. The motion path is drawn on the picture, and you can drag its points
- Alt+click picks the layer below. Double-click a caption to edit it in place
- The wheel now changes **only the view**. Ctrl+wheel resizes the clip. Up to 1.10 the wheel resized the selected clip

**Both sides**
- The right side shows what the selected thing needs, in tabs: Screen, Speed, Audio, Colour, Effects, Transition. Size and position come first, and you can click a number to type it
- The left side has tabs for Media, Scenes, Effects, Captions and Mixer. Media has bigger pictures, hover to skim and + to add. Effects, transitions and text styles come with pictures
- The clip menu is shorter: the most used first, the rest in groups
- If the current edition (Cuts, Edits or Acts) lacks something, it says where it is and lets you switch right there

**Layout**
- Drag the borders and track heights, fold either side, swap them, or put the preview in its own window
- Six ready layouts and your own. Each monitor size is remembered separately, and `Ctrl+Alt+0` resets

**Fixed**
- The right side was cut off at the bottom, hiding size and position, and some cards had large gaps
- Content shifted up or down after moving to a monitor with another scale
- Long notices were cut off in narrow windows

## 1.10.0 (2026-12-25) — 쓰던 편집기의 단축키 그대로 · Shortcuts from the editor you know
**단축키 고르기** (설정 › 단축키)
- **Final Cut Pro · Premiere Pro · DaVinci Resolve · Shotcut · VEGAS Pro** 의 기본 단축키를 그대로 고를 수 있습니다. 무엇을 근거로 했는지는 [docs/SHORTCUTS.md](docs/SHORTCUTS.md) 에 있습니다
- **CutSmith 단축키**를 새로 짰습니다. 왼손 하나로, 왼쪽 줄(Q · A · Z)은 지금 선 앞, 가운데(W · S · X)는 지금, 오른쪽(E · D · C)은 뒤입니다
- 지금까지 쓰던 사람은 1.9 의 단축키 그대로이고, 바꿔 쓰던 키는 '내 단축키' 로 옮겨집니다. 새로 쓰는 사람은 처음 설정에서 고릅니다
- 다른 편집기에서 내보낸 파일(`.kys` · `.commandset` · Resolve 글 파일 · Shotcut 설정)을 열어, 가져올 것과 없는 것을 보고 내 것으로 만듭니다
- 복사 · 이름 바꾸기 · 내보내기 · 하나씩 처음으로. 다른 기능이 쓰는 키를 누르면 먼저 알려 줍니다
- **이 키는 뭐지?**: 키를 누르면 무엇을 하는지 나옵니다. 키보드 그림은 PNG 로 저장하거나 인쇄합니다
- 메뉴와 풍선말이 고른 단축키를 보여 줍니다. 한글이 켜져 있어도 글자 키가 듣습니다

**새로 더한 편집 기본기**
- 지금 선 앞뒤를 지우고 빈자리 남기기, 가까운 이음매를 지금 선으로, 고른 클립 1 · 5 · 10프레임 밀기
- 구간만 재생, 되풀이 재생, 느리게 · 빠르게 재생, 5 · 10프레임 이동, 달라붙기 켜고 끄기
- 표시 사이 오가기, 지금 클립만큼 구간 표시, 지금 선의 클립 고르기, 앞뒤 클립 고르기, 고른 원본 바로 넣기, 소리 1dB 씩

---
**Choose your shortcuts** (Settings › Shortcuts)
- Use the default shortcuts of **Final Cut Pro, Premiere Pro, DaVinci Resolve, Shotcut or VEGAS Pro**. Sources are listed in [docs/SHORTCUTS.md](docs/SHORTCUTS.md)
- A new **CutSmith set** for the left hand alone: the left column (Q, A, Z) works before the Now line, the middle (W, S, X) at it and the right (E, D, C) after it
- Existing users keep the 1.9 shortcuts, and keys you changed become "My shortcuts". New users choose during setup
- Open a file exported from another editor (`.kys`, `.commandset`, Resolve text, Shotcut settings), see what fits and what does not, and use it as your own set
- Copy, rename, export and reset one by one. CutSmith tells you first when a key is already taken
- **What does this key do?** Press it and see. Save the keyboard picture as PNG or print it
- Menus and tips show the set you chose. Letter keys work with Korean input on

**New editing basics**
- Trim before or after the Now line and leave a gap, move the nearest cut to the Now line, nudge a clip by 1, 5 or 10 frames
- Play only the range, loop, play slower or faster, move by 5 or 10 frames, snapping on and off
- Jump between markers, mark the range of a clip, select the clip at the Now line or its neighbours, add the selected source directly, 1 dB volume steps

## 1.9.0 (2026-12-25) — 장면 캡처 · 글로 자르기 · 갈래 · Capture a scene, cut by text, branches
**장면 캡처**
- 재생 단추 옆의 **장면 캡처** 또는 `F` 한 번이면 지금 선의 화면이 바로 타임라인에 들어갑니다. 멈춘 화면 뒤는 같은 프레임부터 그대로 이어지고, 되돌리기도 한 번입니다
- 놓을 자리: 지금 자리에 끼우기(화면과 소리가 함께 멈춤) · 위에 겹치기(화면만 멈추고 소리는 이어짐, `Shift+F`) · 이 클립 끝에 잇기 · 모음에만 담기
- 담을 화면: 자막과 효과까지 보이는 그대로, 또는 효과 없이 원본 크기 그대로. 화질을 줄이지 않는 PNG 로 담습니다
- 담은 장면은 왼쪽 아래 **캡처 모음**에 모입니다. 끌어다 다시 쓰고, `Ctrl+←` `Ctrl+→` 로 앞뒤 프레임을 다시 찍고, 찍은 자리로 돌아갈 수 있습니다. 가장자리를 끌어 정한 길이는 다음에도 씁니다
- 프로젝트를 저장하면 장면도 옆의 `이름.stills` 폴더로 옮겨집니다. 파일이 사라지면 원본에서 다시 찍습니다
- 지금 화면을 클립보드로 복사 `Ctrl+Shift+C`

**담은 장면으로 만들기** (도구 · 장면 캡처 메뉴)
- 두 장면 비교: 나란히 · 밀어 보기 · 번갈아
- 부분만 움직이기: 화면은 멈춘 채 그린 자리만 이음매 없이 움직입니다
- 멈춘 인물 제목: 화면을 멈추고, 오려 낸 사람 옆에 이름을 적습니다

**글로 자르기** `F5`
- 받아 적은 말을 글처럼 보며 낱말을 지우면 영상도 잘립니다. 군말과 긴 침묵을 한꺼번에 고를 수 있고, 지운 낱말은 줄이 그어진 채 남아 다시 살릴 수 있습니다

**갈래** `F4`
- 지금 편집을 그대로 두고 다른 컷을 시험합니다. 두 갈래의 다른 곳만 목록으로 보고, 같은 장면끼리 화면을 나눠 견주고, 마음에 드는 부분만 가져옵니다

**LABS** (설정 › LABS, 꺼져 있음)
- 방금 한 것 따라 하기, 비슷한 장면 찾기

**바뀐 것 · 고침**
- `F` 가 '정지 화면 2초 넣기' 에서 장면 캡처로 바뀌었습니다. 고른 클립만 멈추기는 도구 › 속도에 있습니다
- 지금 화면을 사진으로 저장할 때 화면 보조(안내선 등)가 함께 찍히던 문제
- 한 폴더로 모으기가 다른 타임라인과 묶음에서만 쓰는 파일을 빠뜨리던 문제

---
**Capture a scene**
- Press **Capture scene** next to the play button, or `F`, and the picture at the Now line is on the timeline. The video goes on from the very same frame, and one undo takes it back
- Where it goes: insert here (picture and sound both stop), overlay (only the picture stops, `Shift+F`), after this clip, or only the tray
- What it holds: exactly what you see, captions and effects included, or the source picture at full size. Saved as PNG without quality loss
- **Captured scenes** collect in a tray at the bottom left: drag them out again, retake one frame earlier or later with `Ctrl+←` `Ctrl+→`, or go back to where they were taken. The length you drag is used next time
- Scenes move with the project, into a `name.stills` folder beside it. If a file is lost, it is taken again from the source
- Copy the picture to the clipboard with `Ctrl+Shift+C`

**Make from captured scenes**
- Compare two scenes: side by side, slider or alternating
- Living photo: everything stays still except the area you draw, in a seamless loop
- Freeze-frame title: the picture stops and a name appears beside the cut-out person

**Cut by text** `F5`
- Read the speech as text and delete words to cut the video. Select all fillers or long pauses at once. Deleted words stay struck through and can be brought back

**Branches** `F4`
- Try another cut while the first stays as it is. See only what differs, compare the same scene in a split preview, and take over the parts you like

**LABS** (Settings › LABS, off)
- Do the same to other clips; find similar scenes

**Changed and fixed**
- `F` now captures a scene instead of inserting a 2-second freeze. Freezing only the selected clip is under Tools › Speed
- Saving the frame as a photo no longer includes preview aids such as guides
- Collecting a project into one folder no longer leaves out files used only in other or nested timelines

## 1.8.0 (2026-12-25) — 새 이름 CutSmith (옛 이름 EditNow) · New name: CutSmith (formerly EditNow)
- **이름이 CutSmith 로 바뀌었습니다** (옛 이름 EditNow). 설정과 기록은 그대로 이어집니다. 업데이트하면 바로 가기 이름도 함께 바뀝니다. 명령줄 이름은 `cutsmith` 이고, `editnow` 도 계속 됩니다
- 새 아이콘과 새 시작 애니메이션, 새 포인트 색
- **업데이트한 뒤 다시 켜기** (설정 › 업데이트): 끄면 새 버전으로 바꾸기만 하고 편집기를 다시 열지 않습니다

---
- **The editor is now called CutSmith** (formerly EditNow). Your settings and records carry over, and the shortcuts are renamed when you update. The command is now `cutsmith`; `editnow` keeps working
- New icon, new startup animation and a new accent colour
- **Reopen after updating** (Settings › Updates): when off, it only installs the new version and does not open the editor again

## 1.7.1 (2026-12-24) — 처음 설정이 멈추던 문제 · Setup freeze
- **고침**: 처음 설정 2단계(속도와 메모리)에서 앱이 멈추던 문제. 가속 확인이 끝나면 화면을 끝없이 다시 그렸습니다
- 가속을 확인하지 못했을 때 그렇다고 알려 줍니다

---
- **Fixed**: the app froze on step 2 of the first-run setup (Speed and memory). It kept redrawing the page once the hardware check finished
- The setup now says so when the hardware check fails

## 1.7.0 (2026-12-22) — 도구 50여 가지 · Fifty more tools
**합성**
- 펜 마스크: 점을 찍어 원하는 모양으로 가리고 곡선으로 부드럽게. 마스크가 움직이는 것을 따라가게도 됩니다
- 트랙 매트: 위 트랙의 글자나 모양을 틀로 써서 그 안에만 영상이 보이게
- 도형 8가지, 그러데이션 · 격자 배경, 진행 막대, 타이머 · 초읽기, 로고 넣기, 소리 그림 5가지
- 분할 화면 6가지, 앞뒤 비교(밀어 보기), 전환 빠르기 4가지

**만들기**
- 사진 슬라이드쇼(켄 번스 · 박자에 맞추기), 그림 연속 불러오기, 타임랩스(최고 60배)
- 세로 화면으로 바꾸며 피사체 따라가기, 멀티캠을 말하는 쪽으로 자동 전환, 음악을 영상 끝에 맞추기
- 미리 렌더링: 무거운 묶음을 영상으로 바꿔 두고 언제든 풀기
- 움직임 번짐, 빛 궤적, 번쩍임 누그러뜨리기

**말소리**
- 노래방 자막: 말하는 낱말부터 색이 찹니다. 영어로 옮겨 적기(빠름 · 보통 모델)
- 군말 지우기: "음…", "어…" 와 되풀이한 낱말을 찾아 자릅니다

**보기와 소리**
- 키프레임 곡선 창(F6): 점을 끌어 값과 시각을 고칩니다
- 안내선, 얼룩말 무늬, 초점 강조, 노출 색 지도, 기준 화면과 견주기 (미리보기에만 나옵니다)
- 검은 화면 · 멈춘 화면 · 흐린 화면 · 빠른 번쩍임 찾기
- 방송 음량(LUFS) 재기와 맞추기
- 마이크가 음소거이거나 소리가 들어오지 않으면 녹음 창에서 알려 줍니다

**내보내기와 관리**
- 투명 영상(ProRes 4444), 켜고 끄는 자막 트랙, 목표 용량, 클립마다 · 표시 사이마다 파일 하나씩, 여러 프로젝트 한꺼번에
- OpenTimelineIO 저장과 불러오기, 저장 기록 30개, 단축키 바꾸기
- 고침: 설정 창의 스크롤 막대가 어두운 테마에서 하얗게 나오던 문제, 한국어 Acts 화면의 탭이 잘리던 문제
- 매트 · 펜 마스크 · 도형 · 노래방 자막 · 미리 렌더링을 쓴 프로젝트는 1.6 이하에서 열리지 않습니다

---
**Compositing**
- Pen masks with smooth curves and tracking, track mattes, eight shapes, gradient and grid backgrounds, progress bar, timers and countdowns, logos, five audio visualizers, six split-screen layouts, before/after slider, transition easing

**Create**
- Photo slideshows (Ken Burns, beat sync), image sequences, time-lapse up to 60×, vertical reframing that follows a subject, multicam that switches to whoever is speaking, music fitted to the end of the video, pre-rendering of heavy nests, motion blur, light trails, flash reduction

**Speech**
- Karaoke captions timed to each spoken word, translation to English (Fast and Normal models), filler-word removal

**View and sound**
- Keyframe curve editor (F6), guides, zebra, focus peaking, false colour and reference comparison (preview only), detection of black, frozen, blurry and flashing footage, LUFS measuring and matching, a warning when the microphone is muted or silent

**Export and management**
- Transparent video (ProRes 4444), switchable caption tracks, target file size, one file per clip or marker, several projects at once, OpenTimelineIO in and out, 30 saved versions, custom shortcuts
- Projects that use mattes, pen masks, shapes, karaoke captions or pre-rendering do not open in 1.6 or earlier
- Fixed: white scroll bar in dark settings, clipped tabs in the Korean Acts layout

## 1.6.0 (2026-12-22) — 녹음과 녹화 · Recording
- **내레이션 녹음**(F7): 타임라인을 보며 말하면 그 자리에 놓입니다. 들리는 소리에 맞춰 자리를 잡고, 늦게 들리는 블루투스 헤드폰은 따로 보정합니다
- **화면 · 웹캠 녹화**(Shift+F7): 화면 전체, 창 하나, 네모로 고른 곳을 녹화합니다. 웹캠 · 마이크 · 컴퓨터 소리를 함께 담을 수 있습니다
- **따로 저장, 나란히 놓기**: 화면 · 얼굴 · 목소리를 따로 저장하고 시작 시각을 맞춰 타임라인에 놓습니다. 나중에 얼굴만 옮기거나 목소리만 다듬을 수 있습니다
- 녹화하는 동안 작은 막대에서 잠깐 멈추고 끝냅니다. Ctrl+Shift+F9 로도 끝낼 수 있습니다
- 녹화 중에 앱이 꺼져도 그때까지 저장된 부분을 되살립니다
- 웹캠과 마이크는 직접 켤 때까지 켜지지 않습니다
- 설정에서 소리 나가는 장치를 고를 수 있습니다
- 명령줄에 `record` 를 더했습니다

---
- **Record narration** (F7): speak while the timeline plays and your voice lands in the right place. It lines up with what you hear, with a correction for late Bluetooth headphones
- **Record screen and webcam** (Shift+F7): a whole screen, one window or an area you draw, with webcam, microphone and computer sound
- **Saved separately, placed together**: screen, face and voice are separate files that start at the same moment, so you can move or polish each one later
- Pause or stop from a small bar while recording, or stop with Ctrl+Shift+F9
- If the app closes during a recording, the part already saved is recovered
- The webcam and microphone stay off until you turn them on
- Choose the sound output device in Settings
- New `record` command

## 1.5.0 (2026-12-22) — 말소리 자막과 멀티캠 · Speech captions and multicam
- **말소리로 자막 만들기**: 말을 알아듣고 자막을 제자리에 넣습니다. 이 PC 안에서만 처리하고 영상이나 소리를 인터넷으로 보내지 않습니다. 음성 모델은 처음 한 번만 받습니다(148 · 190 · 574 MB 가운데 고름). 한 문장씩 · 짧게 · 낱말마다 가운데 고를 수 있습니다
- **글로 자르기**: 자막을 고르고 '고른 자막만큼 영상 잘라 내기' 를 누르면 그 말이 나오는 동안의 영상이 잘립니다
- **멀티캠**: 함께 찍은 영상을 묶어 한 창에서 모두 보고, 숫자 키나 화면을 눌러 카메라를 바꿉니다(F8). 소리는 한 카메라 것을 이어서 씁니다
- **여러 타임라인과 중첩**: 프로젝트 하나에 타임라인을 여러 개 두고, 고른 클립을 하나로 묶거나(Ctrl+Shift+N) 다른 타임라인을 클립처럼 넣습니다. 두 번 누르면 안으로 들어갑니다
- **원본에서 골라 넣기**: 원본 창에서 시작(I) · 끝(O)을 정해 끼워 넣기 · 덮어쓰기 · 끝에 잇기 · 위에 겹치기. 타임라인에도 I · O 를 표시하면 그 길이에 맞춥니다
- **구간 표시**: I · O 로 표시한 구간만 지우거나 내보냅니다
- **슬라이드**(Ctrl+Alt+, · .), **대체 테이크**(Shift+T), **빈자리 남기고 지우기**(Shift+Delete)
- **앱 안 업데이트**: 새 버전 내용을 보고 받아서 설치하는 일을 앱 안에서 끝냅니다
- 명령줄에 `captions` 를 더했습니다
- 타임라인을 여러 개 쓰거나 구간을 표시한 프로젝트는 1.4 이하에서 열리지 않습니다

---
- **Captions from speech**: recognises speech and places captions on time. Everything runs on this PC; your video and audio never go online. The speech model is downloaded once (148, 190 or 574 MB). Pick sentence, short or one-word captions
- **Edit by text**: select captions and choose "Cut video under selected captions" to remove that part of the video
- **Multicam**: group shots filmed together, watch them all in one window and switch with number keys or a click (F8). Audio stays on one camera
- **Several timelines and nesting**: keep many timelines in a project, pack clips into one (Ctrl+Shift+N) or insert a timeline as a clip. Double-click to go inside
- **Source window**: set in (I) and out (O), then insert, overwrite, append or overlay. Mark I and O on the timeline too and the clip fits that range
- **Marked range**: delete or export only the range between I and O
- **Slide** (Ctrl+Alt+, and .), **alternate takes** (Shift+T), **delete and leave a gap** (Shift+Delete)
- **In-app updates**: read what changed, download and install without leaving the app
- New `captions` command
- Projects with several timelines or a marked range do not open in 1.4 or earlier

## 1.4.0 (2026-12-22) — 부팅 애니메이션 · Startup animation
- **앱을 켤 때 짧은 부팅 애니메이션**: 양쪽 클립이 붙고 재생선이 훑고 지나 가운데에 섭니다. 이어서 로고 자리에서 원이 열리며 바로 앱 화면이 나옵니다 (약 1.5초)
- **끄기**: 설정 › 화면 의 부팅 애니메이션 항목. 클릭하거나 키를 누르면 그때만 건너뜁니다. Windows 의 애니메이션 효과를 꺼 두었으면 나오지 않습니다

---
- **A short startup animation**: two clips join and the playhead sweeps across and stops in the middle, then a circle opens from the logo onto the app (about 1.5 s)
- **Turn it off** with the startup animation switch in Settings › Display. Click or press a key to skip it once. It does not play when animation effects are off in Windows

## 1.3.0 (2026-12-22) — 심화 도구 · Advanced tools
- **도구 메뉴**(창 오른쪽 위)에 심화 기능을 모았습니다
- **자르기**: 장면마다 나누기, 표시마다 나누기, 슬립 · 롤, J · L 컷, 묶기, 본편 소리에 자동으로 맞추기, 박자에 표시
- **속도**: 정지 화면(F), 속도 램프 5가지, 프레임을 계산해 채우는 슬로모션
- **움직임 추적**: 따라가며 모자이크 · 흐리게, 자막이나 겹친 화면이 따라다니게
- **화면**: 흔들림 보정, 강한 노이즈 제거, 깜빡임 · 가로줄 · 계단 무늬 없애기, 세로 · 정사각 전환, 자동 색 보정, 화면끼리 색 맞추기, 스코프 4가지(F9)
- **글자**: 움직임 8가지(타자기 · 노래방 · 엔딩 롤 등), 제목 6가지
- **소리**: 말할 때 음악 줄이기, 음량 맞추기
- **내보내기**: 유튜브 · 쇼츠 · 디스코드 등 빠른 설정, 대기열, 소리만, GIF · 움직이는 PNG · 그림 연속, EDL · FCPXML, 유튜브 챕터, 한 폴더로 모으기
- 고침: ProRes 422 HQ 가 Standard 로 만들어지던 문제
- 효과 묶음 저장, 효과를 두 번째부터 바로 표시, 재생 중에는 뒤 분석을 멈춰 덜 끊김, 무거운 화면이면 프록시 권유

---
- **Tools menu** at the top right gathers the advanced features
- **Cutting**: split at scene changes or markers, slip, roll, J/L-cuts, grouping, sync by sound, beat markers
- **Speed**: freeze frame (F), five speed ramps, frame-interpolated slow motion
- **Motion tracking**: tracked mosaic or blur, captions and overlays that follow
- **Picture**: stabilization, strong denoise, deflicker, deinterlace, deband, vertical and square reframing, auto colour, colour matching, four scopes (F9)
- **Titles**: eight text motions including typewriter, karaoke and credit roll, six templates
- **Audio**: ducking under speech, loudness matching
- **Export**: presets for YouTube, Shorts, Discord and more, a queue, audio only, GIF, animated PNG, image sequences, EDL, FCPXML, YouTube chapters, project collection
- Fixed: ProRes 422 HQ was written as Standard
- Effect presets, faster effect loading, background analysis pauses during playback, proxy suggestion for heavy scenes

## 1.2.0 (2026-12-22) — Acts 판 · The Acts edition
- **Acts 판**: Cuts · Edits · Acts 를 창 위쪽에서 오갑니다
- **크로마키**: 화면에서 지울 색을 바로 찍고 허용 범위 · 부드러움 · 색 번짐을 맞춥니다. 밝기 · 한 가지 색으로 지우기도 됩니다
- **영상 효과 84가지**: 흐림 · 선명 · 노이즈 줄이기, 커브 · 색상환 · 레벨 · 색상별 조절 · LUT(.cube), 글리치 · VHS · 만화 · 유화, 네 모서리 고정 · 렌즈 바로잡기 · 360도, 눈 · 비 · 불티 · 빛줄기, 모자이크 · 로고 지우기 · 그림자 등
- **효과 쌓기**: 순서 바꾸기 · 켜고 끄기, 거의 모든 값에 키프레임과 다섯 가지 빠르기 모양
- **마스크 3가지 · 섞기 방식 20가지 · 조정 레이어 · 단색 배경**, 꾸밈만 붙여넣기
- **소리 효과 43가지**: 잡음 · 웅 소리 · 치찰음 줄이기, 7밴드 EQ, 컴프레서, 울림 · 메아리, 목소리 높이, 전화 · 로봇 등. 트랙마다 EQ · 컴프레서 · 게이트
- **전환 23가지**로 늘어남
- `.enfx` 효과 파일을 설정 폴더의 `effects` 에 넣으면 목록에 나타납니다

---
- **Acts edition**: switch between Cuts, Edits and Acts at the top
- **Chroma key** with an on-screen colour picker, tolerance, softness and spill control; luma and colour keys too
- **84 video effects**, including blur, denoise, curves, wheels, levels, selective colour, LUT (.cube), glitch, VHS, cartoon, corner pin, lens correction, 360 view, snow, rain, light rays, mosaic and logo removal
- **Effect stacks** with reorder and bypass, and keyframes with five easings on almost every value
- **Three mask shapes, 20 blend modes, adjustment layers, solids**, paste look
- **43 audio effects**: noise, hum and sibilance reduction, 7-band EQ, compressor, reverb, echo, pitch, telephone, robot and more; per-track EQ, compressor and gate
- **23 transitions**
- Drop `.enfx` files into `effects` in the settings folder to add your own

## 1.1.0 (2026-12-22) — Edits 판 · The Edits edition
- **Edits 판**: 창 위쪽에서 Cuts ↔ Edits 를 바꿉니다. 프로젝트는 그대로 이어집니다
- **여러 트랙**: 영상 · 사진 · 소리 트랙을 원하는 만큼. 끌어 올리면 트랙이 생기고, 본편을 자르면 다른 트랙도 따라옵니다
- **부드러운 확대 · 이동**: 미리보기에 네모를 그리면 그곳으로 미끄러져 들어갑니다. 움직임 점으로 크기 · 위치 · 회전을 이어 움직일 수도 있습니다
- **크롭 · 위치 · 크기 · 회전 · 불투명도 · 뒤집기**: 미리보기에서 바로 끌고 휠로 크기 조절
- **자막**: SRT · VTT · ASS 불러오기, SRT · ASS 저장, 글꼴 · 외곽선 · 상자 · 위치, 모든 자막에 한 번에 적용
- **볼륨 믹서**: 트랙별 음량 · 좌우 · 혼자 듣기, 레벨 미터, 넘침 막기, 페이드, 소리 떼어 내기
- **전환 9가지**, 속도 0.1~16배 · 거꾸로 재생, 색 보정 8가지
- 고침: 긴 영상을 여러 조각으로 나눈 프로젝트의 메모리와 끊김, 영어 화면에서 파일 이름이 번역되던 문제

---
- **Edits edition**: switch at the top of the window; projects carry over
- **Unlimited tracks** for video, photos and audio; other tracks follow when you cut the main track
- **Smooth zoom and pan**: draw a box on the preview and the shot glides into it, or animate size, position and rotation with motion points
- **Crop, position, size, rotation, opacity, flip**, directly on the preview
- **Captions**: import SRT, VTT, ASS; save SRT, ASS; fonts, outline, box, position, apply to all
- **Mixer**: per-track volume, pan and solo, level meters, limiter, fades, detach audio
- **Nine transitions**, speed 0.1–16× and reverse, eight colour controls
- Fixed: memory use and stutter in heavily cut projects, file names being translated in the English interface

## 1.0.0 (2026-12-22) — 첫 공개 · First release: Cuts
- **Cuts 판**: 나누기 · 앞 지우기 · 뒤 지우기 · 끌어서 순서 바꾸기 · 가장자리 끌기 · 복제 · 이음매 합치기 · 조용한 구간 한 번에 지우기
- **'지금' 선**: 자를 곳이 늘 화면 가운데. 선이 움직이는 방식으로도 바꿀 수 있음
- **원본 화질 그대로 내보내기**: 자른 자리 몇 장만 새로 압축하는 스마트 컷, 아무것도 압축하지 않는 키프레임 컷
- **다시 인코딩**: H.264 · HEVC · AV1 · ProRes, 8 · 10비트, NVENC · AMF · Quick Sync · 소프트웨어 자동 선택
- 프록시 편집, 메모리 상한 설정, 자동 저장과 비정상 종료 뒤 되살리기, 명령줄

---
- **Cuts edition**: split, trim before / after, drag to reorder, drag edges, duplicate, join cuts, remove silences in one go
- **The Now line**: the cut point stays mid-screen; a moving line is available too
- **Export at original quality**: smart cut re-encodes only a few frames per cut, keyframe cut re-encodes nothing
- **Re-encode**: H.264, HEVC, AV1, ProRes, 8 / 10-bit, automatic NVENC / AMF / Quick Sync / software
- Proxy editing, memory limits, autosave with crash recovery, command line
