# Changelog


## 1.3.1

새 앱 아이콘을 적용했습니다. 기기별 표시와 설치 동작은 추가 확인이 필요합니다.

---

Updated app artwork. Installation and device-specific behavior need further verification.

## 1.3.0 (2027-01-02) — 나눠 담기 · Split
- **나눠 담기** (변환): 긴 공연 · 앨범 · 강의 파일 하나를 제목이 붙은 여러 파일로 나눕니다. 영상 설명에 있는 곡 목록(`0:00 제목`)을 그대로 붙여 넣으면 되고, 파일 안의 챕터 · CUE 파일 · 조용한 곳 · 같은 길이로도 나눕니다. 번호 · 제목 · 앨범 · 가수 정보를 함께 넣습니다
- **받으면서 바로 나누기** (받기 › 자세히): 챕터가 있는 영상은 받은 뒤 챕터마다 파일로 나눕니다
- **하나로 합치기**: 여러 파일을 차례대로 이어 하나로 만들고 파일마다 챕터를 넣습니다. 크기나 소리 설정이 달라도 맞춰 줍니다
- **잠시 멈춤 · 이어받기**: 받던 것을 멈췄다가 그 자리에서 이어받습니다. 앱이나 PC 가 꺼져도 다음에 켤 때 이어받을지 물어봅니다. 기다리는 것의 차례도 바꿉니다
- **내가 정한 파일 이름**: `{올린 사람}/{날짜} {제목}` 처럼 조각으로 정하고 바로 미리 봅니다
- **자주 쓰는 설정**: 자동차 · 오래된 TV · 휴대폰용 설정이 들어 있고, 지금 설정을 이름 붙여 저장합니다
- **멀쩡한지 검사**: 파일을 끝까지 풀어 보고 깨진 곳이나 잘린 끝을 알려 줍니다
- 이미 받은 링크를 다시 넣으면 알려 줍니다. 저장할 공간이 모자라면 받기 전에 알려 줍니다
- 명령줄: `dropin split` · `join` · `check`, `dropin get --split --name "{날짜} {제목}"`
- **실험실**: 장면마다 나누기 (기본 꺼짐)
- **고친 것**: 받다가 실패하면 로그인 쿠키 사본과 영상 정보가 받는 폴더에 남던 것 · 대기열 파일이 깨지면 목록을 모두 잃던 것 · 이름만 영상인 목록 파일이 PC 의 다른 파일이나 인터넷 주소를 열 수 있던 것 · 인터넷의 재생목록이 공유기 같은 집 안쪽 주소를 열게 할 수 있던 것. 업데이트는 SHA-256 확인 값이 맞을 때만 설치합니다

---
- **Split** (Convert): turn one long concert, album or lecture into several named files. Paste the track list from the video description (`0:00 Title`) as it is, or split by the file's chapters, a CUE file, silence or equal length. Number, title, album and artist are filled in
- **Split while downloading** (Download › More): a video with chapters becomes one file per chapter
- **Join**: put several files together in order, with a chapter for each. Different sizes and sound settings are matched
- **Pause and resume**: stop a download and continue from the same place. If the app or PC went off, DropIn asks on the next start whether to continue. You can also change the order of waiting items
- **Your own file names**: build them from pieces such as `{by}/{date} {title}`, with a live preview
- **Presets**: ready-made ones for the car, older TVs and phones, and you can save your own
- **Check for damage**: reads a file to the end and reports damage or a cut-off end
- Tells you when a link is already downloaded, and when the drive is too full before the download starts
- Command line: `dropin split`, `join`, `check`, and `dropin get --split --name "{date} {title}"`
- **Labs**: split by scene (off by default)
- **Fixed**: a copy of the login cookies and the video information stayed in the download folder after a failed download; a damaged queue file lost the whole list; a list file posing as a video could open other files on the PC or internet addresses; a playlist on the internet could point to addresses inside your home network such as the router. Updates are installed only if the SHA-256 value matches

## 1.2.1-2 (리눅스 파일만 다시 · Linux files only, 2026-12-27)
- **켤 때 나오는 로고에 흰 줄이 뒤엉켜 보이던 것을 고쳤습니다**
- **KDE Plasma 의 작업 표시줄과 앱 메뉴에 아이콘이 비어 보이던 것을 고쳤습니다.** 한 번 켜면 이미 있던 메뉴 항목도 고쳐집니다
- 글자 칸에 커서가 있는 동안 CPU 를 2% 쯤 쓰던 것을 고쳤습니다. 한글 입력기(ibus · fcitx)를 데스크톱이 알려 주지 않아도 찾습니다
- 1.2.1 의 리눅스 파일을 바꿔 올린 것이라 먼저 받은 것은 스스로 알아채지 못합니다. 새 NowDock L 이 업데이트로 보여 주고, 아니면 한 번 직접 받아 주세요. rpm 은 `sudo dnf install ./파일.rpm`

---
- **The logo at start is no longer a tangle of white lines**
- **The icon no longer stays empty in the KDE Plasma task bar and app menu.** Opening the app once also repairs the existing menu entry
- A window with the cursor in a text box no longer uses about 2% CPU. The input method (ibus, fcitx) is found even if the desktop does not announce it
- The Linux files of 1.2.1 were replaced, which an earlier download cannot notice. The new NowDock L shows it as an update; otherwise please download it once. For the rpm: `sudo dnf install ./file.rpm`

## 1.2.1 (2026-12-25) — 창 크기와 업데이트 고침 · Window size and update fixes
- 받는 동안 창을 최소화하거나 최대화했다가 되돌리면 그때마다 창이 길어지던 문제를 고쳤습니다
- 앱 안에서 업데이트하면 지금 쓰는 DropIn 이 그 자리에서 바뀝니다. 모든 사용자용으로 폴더를 직접 골라 설치했을 때 사용자 폴더에 하나 더 깔리고 쓰던 것은 옛 버전으로 남던 문제를 고쳤습니다
- **리눅스 판이 나왔습니다 (첫 버전).** 받기 · 변환 · 대기열 · 명령줄이 Windows 판과 같습니다. AppImage · deb · rpm · pacman · tar.gz, x64 와 arm64. yt-dlp · FFmpeg 이 시스템에 있고 충분히 새 것이면 그것을 쓰고, 아니면 공식 배포처에서 받아 확인한 뒤 내 폴더에 둡니다 (관리자 권한 없음). 리눅스 판에 없는 것: 포터블 표시 파일(`portable.txt`), AMD AMF 인코더(대신 VAAPI). 자세한 것은 [linux/README.md](linux/README.md)
---
- The window no longer gets taller each time you minimise or maximise it and bring it back
- Updating from inside the app now replaces the DropIn you use. If it was installed for all users in a folder of your choice, a second copy went into your user folder and the one in use stayed old
- **There is a Linux version now (first release).** Downloads, conversion, the queue and the command line work as on Windows. AppImage, deb, rpm, pacman and tar.gz, for x64 and arm64. If your system has yt-dlp and FFmpeg and they are new enough, those are used; otherwise they come from the official releases, are checked, and stay in your own folder (no root). Not on Linux: the `portable.txt` file, and the AMD AMF encoder (VAAPI instead). Details: [linux/README.md](linux/README.md)

## 1.2.0 (2026-12-25) — 새 이름 DropIn · New name: DropIn
- **DNCNow 의 이름이 DropIn 으로 바뀌었습니다.** 설정과 기록은 그대로 이어집니다. 옛 명령 `dncnow` 도 계속 쓸 수 있습니다
- 아이콘 · 시작 애니메이션 · 강조 색을 새로 만들었습니다
- **업데이트한 뒤 다시 켜기** (설정 › 업데이트): 업데이트가 끝나면 쓰던 상태로 다시 켤지 고릅니다
- 받아 둔 도구(yt-dlp · FFmpeg · Deno)는 다시 받지 않고 그대로 씁니다. 다운로드 폴더에 DNCNow 폴더가 있으면 계속 그곳에 받습니다
- 업데이트로 받은 파일이 릴리스에 적힌 SHA-256 과 다르면 지우고 설치하지 않습니다

---
- **DNCNow is now DropIn.** Your settings and history carry over, and the old `dncnow` command keeps working
- New icon, start animation and accent colour
- **Reopen after an update** (Settings › Updates): choose whether the app comes back the way it was
- The tools you already have (yt-dlp, FFmpeg, Deno) are kept, not downloaded again. If your Downloads folder has a DNCNow folder, files keep going there
- A downloaded update that does not match the SHA-256 of the release is deleted, not installed

## 1.1.0 (2026-12-22) — 부팅 애니메이션 · Startup animation
- **앱을 켤 때 짧은 부팅 애니메이션**: 화살표가 받침으로 떨어졌다가 다른 형식으로 나갑니다. 이어서 로고 자리에서 원이 열리며 바로 앱 화면이 나옵니다 (약 1.5초)
- **끄기**: 설정 › 화면 의 부팅 애니메이션 항목. 클릭하거나 키를 누르면 그때만 건너뜁니다. Windows 의 애니메이션 효과를 꺼 두었으면 나오지 않습니다

---
- **A short startup animation**: the arrow drops onto the tray and leaves as another format, then a circle opens from the logo onto the app (about 1.5 s)
- **Turn it off** with the startup animation switch in Settings › Display. Click or press a key to skip it once. It does not play when animation effects are off in Windows

## 1.0.0 (2026-12-22) — 첫 공개 · First release
- **받기**: 유튜브와 yt-dlp 가 지원하는 사이트에서 영상(MP4 · MKV · WebM · 원본)과 음원(MP3 · M4A · OGG · Opus · FLAC · WAV · 원본). 화질 · 음질 고르기, 재생목록에서 골라 받기, 자막 · 표지 · 곡 정보, 형식 직접 고르기
- **변환**: MP3 · M4A · WAV · OGG · FLAC · Opus · ALAC · AIFF · WMA · AC-3 · MP4 · MKV · WebM · MOV · AVI · WMV · GIF. 여러 파일 한꺼번에, GPU 인코딩(안 되면 CPU), 구간 자르기, 바꿀 필요가 없으면 그대로 옮기기
- **대기열**: 진행률 · 속도 · 남은 시간, 취소, 다시 시도(이어받기), 저장 위치 바꾸기
- **도구**: yt-dlp · FFmpeg · Deno 를 공식 배포처에서 받아 SHA-256 확인, 앱 안에서 업데이트
- **실험실** 8가지 (모두 기본 꺼짐)
- 심플 다크 / 심플 라이트 / 자동, 한국어 · English, 포터블, CLI

---
- **Download** video and audio from YouTube and every site yt-dlp supports, with quality choice, a playlist picker, subtitles, cover art, tags and manual format selection
- **Convert** between 17 audio and video formats, in batches, with GPU encoding (CPU fallback), trimming and stream copy
- **Queue** with progress, speed, time left, cancel, resume, and a save folder you choose
- **Tools** (yt-dlp, FFmpeg, Deno) come from their official releases, are checked by SHA-256 and update inside the app
- Eight **Labs** features, all off by default
- Dark, light and automatic themes, Korean and English, portable mode, command line
