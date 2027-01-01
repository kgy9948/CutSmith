# 프로젝트 파일 형식 (.enow · .enowz)

Windows · 리눅스 · Android 판이 같은 파일을 씁니다. 시험 파일은 [`tests/shared`](../tests/shared) 에 있고 PC(`tests/t_shared.py`, `tests/t_pack.py`)와 Android(`EdTest.kt`)가 함께 읽습니다.

## .enow
UTF-8 JSON 하나. 기본값과 같은 항목은 적지 않습니다.

- **시간**은 모두 틱입니다. 1초 = 705,600,000. 클립의 시작과 길이는 프로젝트 프레임에 맞춥니다. n 번째 프레임 = `n × 705600000 × fd ÷ fn` (버림)
- `enow` 형식 번호. 지금은 5 까지. 1: 타임라인 하나 · 2: 여러 개, 시작 · 끝 표시 · 3: 매트, 펜 마스크, 도형, 낱말 노래방, 미리 렌더링 · 4: 가로 · 세로 따로 늘리기 · 5: 나타나고 사라지는 움직임, 꾸민 제목. 쓰는 기능에 필요한 가장 낮은 번호를 적고, 모르는 높은 번호는 열지 않습니다
- `w` `h` `fn` `fd` 화면 크기와 프레임 속도(분수) · `next` 다음에 쓸 번호 · `bg` 바탕(ARGB 정수) · `master` `limiter` 전체 소리 · `auto` 첫 영상에 맞출지
- `media[]` 원본: `id` `path` `kind`(video 는 생략 · image · audio) `dur` `w` `h` `fn` `fd` `audio`(소리 줄기 수) `rot` `hdr` `vfr` `sig`(`크기-지문`: 앞 · 가운데 · 뒤 64KB 의 SHA-256 앞 10바이트) …
- `tracks[]` 아래에서 위로. 첫 영상 트랙이 본편이고 언제나 빈틈이 없습니다. `video`(기본 true) `role`(`sub` = 자막) `mute` `solo` `hide` `lock` `vol` `clips[]`
- 클립: `id` `type`(video 는 생략 · image · title · audio · color · adjust · seq) `start` `dur` `in`(원본에서 시작하는 시각) `speed` `media` `name` `mute` `vr`(가변 프레임으로 내보낼 때 이 클립의 프레임 속도, 1~240 · 1.17부터, 없으면 정하지 않은 것) `vol` `opacity` `x` `y`(화면에 대한 비율, 아래가 +) `scale` `rot` `fit`(0 전체 · 1 채우기 · 2 늘리기 · 3 · 4 원래 크기) `tin` `tout` 전환 `fx` `mask` `text` …
- 키프레임이 되는 값은 수 하나 또는 `[[시각, 값, 완급], …]`
- `seqs[]` 둘째부터의 타임라인, `cur` 열려 있는 번호, `markers[]` 표시

**모르는 항목**: Android 판은 읽은 JSON 을 그대로 들고 고치므로 모르는 항목과 숫자의 적힌 꼴까지 그대로 돌려 씁니다. PC 판은 아는 항목만 다시 적습니다. 그래서 Android 판은 PC 가 모르는 항목을 만들지 않습니다.

## .enowz
zip 입니다. PC 는 `프로젝트 메뉴 › 휴대폰으로 보낼 묶음 만들기`(명령줄 `CutSmith pack`)로 만들고, 여는 것은 보통 프로젝트와 같습니다(`CutSmith unpack`).

- `project.enow`
- `bundle.json` : `{"cutsmith-bundle":1,"media":{"3":"media/산.mp4"}}`. 미디어 번호 → zip 안의 파일. 없으면 파일 이름으로 찾습니다
- `media/…` 원본. 압축하지 않습니다. 담지 않은 원본(프로젝트만 보내기)은 `bundle.json` 에 없습니다

프로젝트 안의 `path` 는 원래 PC 의 경로를 그대로 둡니다. 고쳐서 돌아왔을 때 같은 크기의 원본이 그 자리에 있으면 그것에 잇고, 없으면 묶음의 것을 풉니다. 경로에는 폴더 이름이 드러날 수 있으니 묶음을 남에게 줄 때 유의하세요.

**남이 만든 파일로 다룹니다**: zip 안의 이름을 경로로 쓰지 않습니다(이름만 남기고 못 쓰는 글자를 바꿈). 파일 3,000개, 프로젝트 16MB, 남은 공간에서 200MB 를 뺀 만큼까지만 풉니다. 영상 · 소리 · 사진이 아닌 것은 꺼내지 않습니다. 실패하면 푼 것을 지웁니다.

---
# Project files (.enow, .enowz)
The Windows, Linux and Android versions share these files. The test files in [`tests/shared`](../tests/shared) are read by both the PC tests and the Android unit tests.

**.enow** is one UTF-8 JSON object; values equal to their default are left out. All times are ticks, 705,600,000 per second, and clip starts and lengths sit on project frames (frame n = `n × 705600000 × fd ÷ fn`, rounded down). `enow` is the format number (1 to 5, the lowest that covers what is used; unknown higher numbers are refused). `media[]` lists the originals, `tracks[]` goes from bottom to top, and the first video track is the main line, which never has gaps. A value that can move is either a number or `[[time, value, ease], …]`. `seqs[]` holds the second and later timelines. A clip may have `vr` (since 1.17): its frame rate, 1 to 240, for exports with variable frame rate. Older versions ignore it.

**Unknown items**: the Android version edits the JSON it read, so anything it does not know is written back as it was, down to how numbers are spelled. The PC version writes only what it knows, so the Android version never adds items the PC would drop.

**.enowz** is a zip with `project.enow`, `bundle.json` (media number → file in the zip; without it files are matched by name) and the uncompressed originals in `media/`. Make one from the project menu or with `CutSmith pack`; open it like any project or with `CutSmith unpack`. The `path` values keep the original PC paths, so an edited project coming back links to the originals if files of the same size are still there. Those paths can show folder names, so keep that in mind before giving a bundle to someone else.

Bundles are treated as untrusted: names in the zip are never used as paths, at most 3,000 files, 16 MB of project and the free space minus 200 MB are unpacked, only media files are taken out, and everything is removed again on failure.
