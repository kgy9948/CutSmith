# 내보내기 프리셋의 근거

플랫폼의 권장값과 제한은 **2026년 12월 25일**에 각 회사의 문서에서 확인했습니다. 자주 바뀌므로 앱에서 모든 값을 고칠 수 있습니다. 앱은 예상 용량을 보여 주고, 용량 제한이 있는 프리셋은 끝난 뒤 실제 크기를 재서 넘으면 다시 만듭니다. 플랫폼이 파일을 받아 줄지는 약속하지 않습니다.

| 프리셋 | 쓰는 값 | 근거 |
|---|---|---|
| 유튜브 1080p · 1440p · 4K | MP4, H.264, AAC 384 kbps. 30fps / 60fps 비트레이트 8/12 · 16/24 · 40/60 Mbps | [YouTube 권장 인코딩 설정](https://support.google.com/youtube/answer/1722171) (4K 는 35~45 / 53~68 Mbps 가운데) |
| 쇼츠 · 릴스 · 틱톡 | 1080×1920, 60fps 까지, 3분 · 300 MB 제한 | [쇼츠 3분](https://support.google.com/youtube/answer/15424877), [Instagram 릴스 300 MB · 15분 · 25 Mbps](https://developers.facebook.com/documentation/instagram-platform/instagram-graph-api/reference/ig-user/media), [TikTok 4 GB · 10분 · 23~60fps](https://developers.tiktok.com/doc/content-posting-api-media-requirements) |
| 인스타그램 피드 | 1080×1350 (4:5), 60fps 까지, 15분 · 300 MB 제한 | 위의 Instagram 문서 |
| 디스코드 | 20 MB 제한 | [Discord 개발자 문서](https://docs.discord.com/developers/reference): 기본 20 MiB. Nitro 나 부스트한 서버는 더 큽니다 |
| 카카오톡 · 메신저 | 720p · 30fps 까지, 300 MB 제한 | [카카오 고객센터](https://cs.kakao.com/helps_html/1073209399?locale=ko): 파일당 300 MB |

Instagram 과 TikTok 의 값은 개발자용 올리기 문서의 것입니다. 앱에서 직접 올릴 때는 다를 수 있습니다.

## 고르는 방법
- 원본보다 크게 키우지 않습니다. 비율이 다른 프리셋만 정해진 크기로 만듭니다
- 비율이 다르면 맞춤 · 채우기 · 피사체 따라가기 가운데 고르고, 결과를 먼저 봅니다
- 용량 제한에 걸리면 소리 → 크기 → 프레임 차례로 줄이고, 무엇이 달라지는지 적습니다

프로그램과 서비스 이름은 각 회사의 상표입니다. CutSmith 는 그 회사들과 관계가 없습니다.
