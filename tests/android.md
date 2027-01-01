# Android 시험 · Android tests
- 규칙과 형식 (PC 에서, 몇 초): `cd android && ./gradlew testDebugUnitTest`. PC 와 같은 답인지 `tests/shared` 로 견줍니다. PC 쪽은 `python tests/t_shared.py`, `python tests/t_pack.py`
- 내보내기 (에뮬레이터): `python tests/android_media.py 폴더` 로 번호 적힌 장면과 삐 소리가 든 영상을 만들어 `/data/local/tmp/cm` 에 넣고 `./gradlew assembleDebug assembleDebugAndroidTest` 뒤 `am instrument -e class com.namulabs.cutsmith.ExportTest …`. 나온 파일은 `python tests/android_read.py 파일…` 로 장면 번호와 삐 소리를 되읽습니다
- Rules and format run on the PC in seconds and are compared with the PC app through `tests/shared`. Exports are checked on an emulator by reading back numbered frames and beeps.

## 잰 값 · Measured (에뮬레이터, Android API 37, Media3 1.11.2)
| | Media3 가 클립마다 푸는 소리 | CutSmith 의 섞기 |
|---|---|---|
| 이어지는 소리를 나눈 자리 | 20 ms 쯤 빔 | 빈 곳 없음 |
| 40번 이은 51초, 끝에서 소리와 화면의 차이 | 0.1초 넘게 벌어짐 | 처음과 같음 (9 ms) |
| 장면 | 빠지거나 겹친 것 없음 | 같음 |
