# 단축키 벌의 근거

설정 › 단축키에서 고르는 벌이 어디서 왔는지 적어 둡니다. 각 편집기의 **기본 키와 그 키가 하는 일**만 옮겼고, 설명 글이나 그림은 가져오지 않았습니다. 이름이 아니라 CutSmith 에서 **실제로 하는 일**에 맞춰 짝지었습니다. 2026-12-25 에 확인했습니다.

| 벌 | 근거 | 판 · 날짜 | 견준 것 |
|---|---|---|---|
| Final Cut Pro | [Apple 사용 설명서](https://support.apple.com/guide/final-cut-pro/keyboard-shortcuts-ver90ba5929/mac) | 13.0, 날짜 표시 없음 | 앱에 든 기본 `.commandset` 사본을 읽어 같은 키가 나오는지 확인 |
| Premiere Pro | Adobe 도움말 "Default keyboard shortcuts" | CC, 2013-09-07 사본 | [Editors Keys 의 목록](https://www.editorskeys.com/blogs/news/premiere-pro-keyboard-shortcuts-pdf-cheat-sheet) (2026-08-15, Adobe 의 2026-01-07 목록과 대조했다고 밝힘) |
| DaVinci Resolve | [Blackmagic 의 단축키 문서](https://documents.blackmagicdesign.com/UserManuals/DaVinci-Resolve-15-Keyboard-Shortcuts.pdf), 18.5 설명서의 메뉴 설명 | 문서 머리에는 11 로 적혀 있음 | [Resolve 21 목록](https://www.editorskeys.com/blogs/news/davinci-resolve-keyboard-shortcuts-pdf-cheat-sheet) (2026-08-11) |
| Shotcut | [shotcut.org 단축키](https://www.shotcut.org/howtos/keyboard-shortcuts/) | 26.11 때의 쪽, 2026년 11월 | [Shotcut 소스](https://github.com/mltframework/shotcut) (0aa8d786f0, 2026-12-22) |
| VEGAS Pro | [VEGAS Pro 2026 도움말](https://cdn.borisfx.com/borisfx/Documentation/vegas/2026/en/content/topics/13-appendix/shortcutkeys.htm) | 2026-04-15 | |

## 확실하지 않은 것
- **Premiere Pro**: 지금의 Adobe 도움말은 자동으로 읽을 수 없어 2013년 사본을 썼습니다. 두 목록이 다른 키는 넣지 않았습니다
- **DaVinci Resolve**: `Ctrl+Shift+[` `]` (당기며 다듬기)는 설명서에 기능만 있고 키는 내보낸 단축키 파일에서 확인했습니다. `Delete` 는 지우고 빈자리를 남기는 쪽으로 두었습니다
- **Shotcut**: `I` · `O` 는 타임라인에서 하는 일(앞뒤 비우기)로 옮겼습니다. 원본 창에서는 시작 · 끝 표시로 듣습니다. 장면 캡처 `Ctrl+Shift+H` 는 소스에서 확인했습니다
- **넣지 않은 것**: Avid Media Composer 와 CapCut 은 지금 판의 공식 목록을 찾지 못했습니다

## 옮긴 방법
- Mac: Command → Ctrl, Option → Alt. Control 은 겹치지 않을 때만 Ctrl 로 넣고, 겹치면 뺍니다
- 그 편집기에만 있는 기능은 목록 아래에 'CutSmith 에 없음' 으로 보입니다
- CutSmith 에만 있는 기능은 그 편집기가 쓰지 않는 키에 넣고 'CutSmith 에서 더함' 으로 적었습니다
- 글자 키는 자판에 적힌 글자를 따릅니다. 기호 키는 한국 · 미국 자판의 자리를 기준으로 합니다

## 가져올 수 있는 파일
| 편집기 | 파일 |
|---|---|
| Premiere Pro | 단축키 창에서 저장한 `.kys` (Windows 판에서 확인) |
| Final Cut Pro | 내보낸 `.commandset` (XML · 이진) |
| DaVinci Resolve | 단축키 창의 Export Preset 글 파일 |
| Shotcut | 설정 파일 `.ini` 의 `[shortcuts]` 부분만 읽음 |
| CutSmith | 내보낸 `.json` |

자료는 `src/Keys/actions.tsv` (기능), `sets.tsv` (벌), `imports.tsv` (파일 속 이름)에 있습니다.

Program names are trademarks of their owners. CutSmith is not affiliated with them.
