# DropIn — 리눅스

링크로 영상 · 음원을 받고, 가진 파일을 다른 형식으로 바꿉니다. 받기 · 변환 · 대기열 · 명령줄은 Windows 판과 같은 코드(`../src`)이고 버전도 같습니다. 관리자 권한은 쓰지 않습니다.

> **받아도 되는 것만 받으세요.** 내가 만들었거나, 받아도 된다고 허락받은 콘텐츠만 받으세요. 저작권 보호(DRM)가 걸린 콘텐츠는 받지 않으며, 보호를 푸는 기능도 없습니다.

| 받는 파일 | 누구에게 |
|---|---|
| `DropIn-<버전>-linux-x64.AppImage` · `arm64` | 대부분. 실행 권한을 주고 더블 클릭 |
| `.deb` · `.rpm` · `.pkg.tar.zst` | 시스템 꾸러미로 쓰고 싶을 때 |
| `.tar.gz` | 풀어서 바로 (`./dropin`) 또는 `./install-user.sh` |

glibc 2.27 이상 (musl 은 안 됨), X11 또는 XWayland.

- **도구**: 시스템의 것이 쓸 만하면 그것을 씁니다. yt-dlp 는 나온 지 두 달 안, FFmpeg 은 5.1 이상이고 H.264 · HEVC · AV1 · MP3 등이 빠지지 않은 것, Deno 2.3 · Node.js 22 이상. 아니면 '도구 받기' 로 공식 GitHub 릴리스에서 받아 SHA-256 을 확인하고, 이 컴퓨터에서 정말 켜지는지 본 뒤 `~/.local/share/DropIn/tools` 에 둡니다 (받는 양 약 145 MB, 풀면 약 400 MB). 쓰지 않는 까닭은 '도구' 화면에 나옵니다.
- **GPU 인코딩**: NVIDIA(NVENC) · AMD / Intel(VAAPI) · Intel(QSV). 실제로 몇 장을 인코딩해 보고 되는 것만 쓰며, 안 되면 저절로 CPU 로 합니다.
- **저장 위치**: 데스크톱이 정한 다운로드 폴더 안의 `DropIn`. 같은 이름이 있으면 덮어쓰지 않고 (2) 를 붙입니다. `: ? "` 처럼 Windows 나 USB 에서 못 쓰는 글자는 비슷한 글자로 바꿔 저장합니다.
- **앱이 꺼지면** 돌던 도구도 함께 꺼집니다. 받던 것은 다음에 켤 때 '이어받기' 로 이어서 받습니다.
- **복사한 링크 알아채기** (실험실): Wayland 에서는 데스크톱에 따라 이 창이 앞에 있을 때만 됩니다.
- **로그인 쿠키** (실험실): 직접 고른 `cookies.txt` 만 씁니다. 브라우저의 쿠키를 읽지 않습니다.
- **Windows 판과 다른 것**: 포터블 표시 파일(`portable.txt`)과 AMD AMF 인코더가 없습니다. 끝났을 때 작업 표시줄이 깜빡이는 대신 알림을 보냅니다.

설정 · 대기열: `~/.config/DropIn` (나만 읽을 수 있음) · 도구 `~/.local/share/DropIn` · 임시 `~/.cache/DropIn` · 기록 `~/.local/state/DropIn`. 받은 파일은 지우지 않습니다.

만들기: `dotnet publish linux -c Release -r linux-x64`.

---
**English.** Get video and audio from links and convert files you have. Same code as the Windows version for downloads, conversion, the queue and the command line. No root needed. Needs glibc 2.27+, X11 or XWayland. Only download what you made or are allowed to; DRM-protected content is not supported. Suitable tools already on your system are used; otherwise yt-dlp, FFmpeg and Deno come from their official GitHub releases, are checked against the published SHA-256 and kept in `~/.local/share/DropIn/tools`. Hardware encoders (NVENC, VAAPI, QSV) are used only after a real test, with the CPU as fallback. Files are never overwritten. Not on Linux: `portable.txt` and the AMD AMF encoder.
