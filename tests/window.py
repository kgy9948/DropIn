# 창 시험 (보이지 않는 데스크톱): 받기 → 잠시 멈춤 → 갑자기 끔 → 켜서 이어받기 → 내용이 같은지, 나눠 담기 · 합치기 · 이름 규칙
#   python tests/window.py <포터블 폴더의 사본> <ffmpeg 이 있는 폴더> <그림을 둘 폴더> [en]
import atexit, http.server, json, os, re, subprocess, sys, threading, time
A, FF, P = map(os.path.abspath, sys.argv[1:4]); EN = 'en' in sys.argv[4:]; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); from gui import App, u, C
T = lambda ko, en: en if EN else ko; W = A + '/t'; os.makedirs(W, exist_ok=True); os.makedirs(P, exist_ok=True); ok = bad = 0
def t(n, got, want=True):
    global ok, bad
    if got == want: ok += 1
    else: bad += 1; print('FAIL', n, repr(got)[:400], '| want', repr(want)[:200])
DL = W + '/out'; import shutil; shutil.rmtree(DL, ignore_errors=True); os.makedirs(DL)
for f in ('queue.json', 'queue.json.bak'):
    if os.path.exists(A + '/data/' + f): os.remove(A + '/data/' + f)
s = json.load(open(A + '/data/settings.json', encoding='utf-8')) if os.path.exists(A + '/data/settings.json') else {}
s.update({'lang': T('ko', 'en'), 'theme': 'dark' if EN else 'light', 'boot.anim': False, 'firstrun.done': True, 'dl.dir': DL.replace('/', '\\'), 'cv.dir': '', 'tool.autocheck': False, 'update.auto': False, 'dl.audio': False, 'dl.name': 'own', 'dl.rule': T('{날짜} {제목}', '{date} {title}'), 'cv.video': False, 'cv.afmt': 'mp3'}); json.dump(s, open(A + '/data/settings.json', 'w', encoding='utf-8'))
big = os.urandom(1 << 20) * 24; open(W + '/v.bin', 'wb').write(big)
def ff(*a): subprocess.run([FF + '/ffmpeg.exe', '-nostdin', '-v', 'error', '-y', *a], check=True)
if not os.path.exists(W + '/clip.mp4'): ff('-f', 'lavfi', '-i', 'nullsrc=s=640x360:r=30:d=30,geq=random(1)*255:128:128', '-f', 'lavfi', '-i', 'sine=440:d=30', '-c:v', 'libx264', '-preset', 'ultrafast', '-b:v', '6M', '-maxrate', '6M', '-bufsize', '6M', '-pix_fmt', 'yuv420p', '-c:a', 'aac', W + '/clip.mp4'); ff('-f', 'lavfi', '-i', 'sine=500:d=60', W + '/song.flac')
ranges = []
class H(http.server.BaseHTTPRequestHandler):
    def log_message(s, *a): pass
    def do_GET(s):
        b = open(W + '/clip.mp4', 'rb').read(); r = re.match(r'bytes=(\d+)-', s.headers.get('Range') or ''); a = int(r[1]) if r else 0
        if r: ranges.append(a)
        s.send_response(206 if r else 200); s.send_header('Content-Type', 'video/mp4'); s.send_header('Accept-Ranges', 'bytes'); s.send_header('Content-Length', str(len(b) - a))
        if r: s.send_header('Content-Range', 'bytes %d-%d/%d' % (a, len(b) - 1, len(b)))
        s.end_headers()
        try:
            for i in range(a, len(b), 65536): s.wfile.write(b[i:i + 65536]); time.sleep(.02)
        except OSError: pass
S = http.server.ThreadingHTTPServer(('127.0.0.1', 0), H); threading.Thread(target=S.serve_forever, daemon=True).start(); U = 'http://127.0.0.1:%d/clip.mp4' % S.server_port
def state(): 
    try: return [(j['convert'], j['state'], j.get('outputs'), j.get('error'), j.get('detail')) for j in json.load(open(A + '/data/queue.json', encoding='utf-8'))]
    except (OSError, ValueError): return []
def until(f, n=40):
    e = time.time() + n
    while time.time() < e:
        if f(): return True
        time.sleep(.2)
    return False
def edit(a): return sorted([c for c in a.kids(a.tops()[0]) if 'EDIT' in a.cls(c).upper()], key=lambda c: -a.rect(c)[3])   # 링크 칸이 가장 높음
def nav(a, i):   # 왼쪽 차림표의 i 번째
    w = a.tops()[0]; x0, y0 = a.rect(w)[:2]; x, y = x0 + 100, y0 + 67 + 40 * i; c = min((c for c in a.kids(w) if a.rect(c)[0] <= x < a.rect(c)[0] + a.rect(c)[2] and a.rect(c)[1] <= y < a.rect(c)[1] + a.rect(c)[3]), key=lambda c: a.rect(c)[2] * a.rect(c)[3]); a.click(c, x - a.rect(c)[0], y - a.rect(c)[1]); time.sleep(1)
live = []; atexit.register(lambda: [p.kill() for p in live if p.poll() is None])
def start(): a = App(A + '/DropIn.exe', A); live.append(a.p); return a
def parts(): return [os.path.join(d, f) for d, _, fs in os.walk(DL) for f in fs if f.endswith('.part')]
a = start()
a.find(T('받기', 'Download'), nth=1, wait=40)
def add():
    time.sleep(3); a.edit(edit(a)[0], U); time.sleep(.5); a.btn(T('받기', 'Download'), nth=1); return until(lambda: len(state()) > 0, 8)
t('added', add() or add())
t('starts', until(lambda: any(os.path.getsize(p) > 2e6 for p in parts()))); a.btn(T('잠시 멈춤', 'Pause')); t('paused', until(lambda: [x[1] for x in state()] == ['Paused'])); t('part kept', len(parts()), 1); n = os.path.getsize(parts()[0]); time.sleep(1); t('really stopped', os.path.getsize(parts()[0]), n); a.shot(a.tops()[0], P + '/paused.png')
a.btn(T('이어받기', 'Resume')); t('goes on', until(lambda: parts() and os.path.getsize(parts()[0]) > n + 1e6)); t('from there', ranges and max(ranges) > 1e6); time.sleep(1); a.p.kill(); time.sleep(1); t('part after a crash', len(parts()), 1); m = len(ranges)
a = start(); a.find(T('나중에', 'Later'), wait=40); time.sleep(.5); a.shot(a.tops()[0], P + '/left.png'); a.btn(T('이어받기', 'Resume')); t('done', until(lambda: [x[1] for x in state()] == ['Done'])); t('not from the start', len(ranges) > m and ranges[m] > 1e6)
o = state()[0][2][0]; md = lambda f: subprocess.run([FF + '/ffmpeg.exe', '-v', 'error', '-i', f, '-map', '0:v', '-c', 'copy', '-f', 'md5', '-'], capture_output=True).stdout; t('same video', md(o), md(W + '/clip.mp4')); t('no work folder', [x for x in os.listdir(DL) if x.startswith('.')], [])
# 같은 링크를 또
a.edit(edit(a)[0], U); a.btn(T('받기', 'Download'), nth=1); a.find(T('그래도 받기', 'Download anyway')); a.shot(a.tops()[0], P + '/again.png'); a.btn(T('취소', 'Cancel'), top=a.tops()[0]); time.sleep(.5); t('not added twice', len(state()), 1)
# 이름 규칙
a.btn(T('자세히…', 'More…')); time.sleep(.8); a.shot(a.tops()[0], P + '/more.png'); a.close(a.tops()[0]); time.sleep(.5)
# 나눠 담기 · 합치기
a.p.kill(); time.sleep(.5); q = json.load(open(A + '/data/queue.json', encoding='utf-8')); q = [dict(id='%08x' % i, convert=True, source=W.replace('/', '\\') + '\\' + f, title=f, state='Ready', opt={}, outputs=[], detail='') for i, f in enumerate(['song.flac'])]; json.dump(q, open(A + '/data/queue.json', 'w', encoding='utf-8'))
a = start(); a.find(T('자세히…', 'More…'), wait=40); nav(a, 1); a.btn(T('나눠 담기…', 'Split…')); a.find(T('나누기', 'Split'), wait=20); time.sleep(.6); d = a.tops()[0]
e = [c for c in a.kids(d) if 'EDIT' in a.cls(c).upper()][0]; u.SendMessageW(e, 0xC2, 1, C.cast(C.create_unicode_buffer('0:00 One\r\n0:20 Two\r\n# 0:30 no\r\n0:40 Three'), C.c_void_p)); time.sleep(.4); a.shot(d, P + '/split.png'); a.btn(T('나누기', 'Split'), top=d); t('split done', until(lambda: any(x[1] == 'Done' for x in state()))); r = [x[2] for x in state() if x[1] == 'Done'][0]; t('pieces', [os.path.basename(x) for x in r], ['01 One.flac', '02 Two.flac', '03 Three.flac'])
time.sleep(.5); a.shot(a.tops()[0], P + '/convert.png'); a.close(a.tops()[0]); t('closes', until(lambda: a.p.poll() is not None)); 
if a.p.poll() is None: a.p.kill()
S.shutdown(); print(ok, 'ok,', bad, 'failed'); sys.exit(bad > 0)
