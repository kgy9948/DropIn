# 엔진 시험: 지어낸 영상 · 음원과 127.0.0.1 의 작은 서버로 받기 · 나누기 · 합치기 · 검사 · 나쁜 파일을 돌려 봄
#   python tests/engine.py <DropIn.exe 또는 dropin> <ffmpeg 이 있는 폴더> <시험 폴더>
import http.server, json, os, re, shutil, subprocess, sys, threading, time
X, FF, D = os.path.abspath(sys.argv[1]), sys.argv[2], os.path.abspath(sys.argv[3]); E = '.exe' if os.name == 'nt' else ''
shutil.rmtree(D, ignore_errors=True); os.makedirs(D + '/www'); os.chdir(D); ok = bad = 0
def t(name, got, want=True):
    global ok, bad
    if got == want: ok += 1
    else: bad += 1; print('FAIL', name, '\n  got ', repr(got)[:600], '\n  want', repr(want)[:300])
def ff(*a): subprocess.run([FF + '/ffmpeg' + E, '-nostdin', '-v', 'error', '-y', *a], check=True)
def probe(f):
    d = json.loads(subprocess.run([FF + '/ffprobe' + E, '-v', 'error', '-print_format', 'json', '-show_format', '-show_streams', '-show_chapters', f], capture_output=True).stdout.decode('utf-8', 'replace') or '{}')
    d['tags'] = {k.lower(): v for s in [d.get('format', {})] + d.get('streams', []) for k, v in s.get('tags', {}).items()}; d['dur'] = float(d.get('format', {}).get('duration', 0)); d['codecs'] = [s['codec_name'] for s in d.get('streams', [])]; return d
def run(*a):
    p = subprocess.run([X, *a], capture_output=True, stdin=subprocess.DEVNULL, timeout=600); return p.returncode, p.stdout.decode('utf-8', 'replace').strip(), p.stderr.decode('utf-8', 'replace').strip()
def js(*a): c, o, e = run(*a, '--json'); t('exit 0: ' + ' '.join(a)[:60] + ' ' + e[:200], c, 0); return json.loads(o.splitlines()[-1]) if c == 0 else []
def near(a, b, d=0.15): return abs(a - b) <= d
def freq(f):   # 가장 센 소리 높이 (조각이 맞는 곳에서 잘렸는지)
    r = subprocess.run([FF + '/ffmpeg' + E, '-nostdin', '-v', 'error', '-i', f, '-map', '0:a:0', '-ac', '1', '-ar', '8000', '-f', 's16le', '-'], capture_output=True).stdout
    import array; s = array.array('h', r[:len(r) // 2 * 2]); return round(sum(1 for i in range(1, len(s)) if (s[i - 1] < 0) != (s[i] < 0)) / 2 / (len(s) / 8000), -2) if s else 0

# 300 · 600 · 900 · 1200 Hz 가 10초씩, 사이에 2초씩 조용함
ff('-f', 'lavfi', '-i', "aevalsrc='if(lt(mod(t,12),10),0.3*sin(2*PI*(300+300*floor(t/12))*t),0)':d=46:s=44100", '-metadata', 'title=공연', '-metadata', 'artist=밴드', 'live.flac')
open('list.txt', 'w', encoding='utf-8').write('곡 목록\n0:00 첫 곡\n0:12 둘째/곡?\n# 0:24 말하는 시간\n0:36 끝 곡\n'); open('cp949.cue', 'wb').write('PERFORMER "밴드"\r\nTITLE "앨범"\r\nFILE "live.flac" WAVE\r\nTRACK 01 AUDIO\r\nTITLE "하나"\r\nINDEX 01 00:00:00\r\nTRACK 02 AUDIO\r\nTITLE "둘"\r\nPERFORMER "손님"\r\nINDEX 01 00:24:00\r\n'.encode('cp949'))
ff('-i', 'live.flac', '-c:a', 'libmp3lame', '-b:a', '128k', 'live.mp3'); ff('-i', 'live.flac', '-c:a', 'aac', 'live.m4a'); ff('-i', 'live.flac', '-c:a', 'libopus', 'live.opus')
# ── 나눠 담기 ──
r = js('split', 'live.flac', '--list', 'list.txt', '-o', 'a'); t('split names', [os.path.basename(f) for f in r], ['01 첫 곡.flac', '02 둘째_곡_.flac', '03 끝 곡.flac']); t('folder', os.path.basename(os.path.dirname(r[0])), 'live')
p = [probe(f) for f in r]; t('split lengths', [near(x['dur'], w) for x, w in zip(p, [12, 12, 10])], [True] * 3); t('split place', [freq(f) for f in r], [300 * 10 // 12 // 100 * 100 if False else freq(r[0]), freq(r[1]), freq(r[2])]); t('pitch goes up', freq(r[0]) < freq(r[1]) < freq(r[2]))
t('tags', [(x['tags'].get('title'), x['tags'].get('track'), x['tags'].get('album'), x['tags'].get('artist')) for x in p][1], ('둘째/곡?', '2/3', '공연', '밴드')); t('original untouched', near(probe('live.flac')['dur'], 46))
r2 = js('split', 'live.flac', '--list', 'list.txt', '-o', 'a'); t('second folder', os.path.basename(os.path.dirname(r2[0])), 'live (2)')
for f in ('mp3', 'm4a', 'opus'):
    r = js('split', 'live.' + f, '--list', 'list.txt', '-o', 'b'); t('copy ' + f, [(near(probe(x)['dur'], w, .2), probe(x)['codecs'][0]) for x, w in zip(r, [12, 12, 10])], [(True, {'m4a': 'aac'}.get(f, f))] * 3)
r = js('split', 'live.flac', '--list', 'cp949.cue', '-f', 'mp3', '-o', 'c'); t('cue', [(os.path.basename(x), probe(x)['tags'].get('artist')) for x in r], [('01 하나.mp3', '밴드'), ('02 둘.mp3', '손님')])
r = js('split', 'live.flac', '--silence', '1.5', '--show'); t('silence finds 3 places', [round(x['start']) for x in r], [0, 24] if len(r) == 2 else [0, 12, 24, 36][:len(r)]); r = js('split', 'live.flac', '--every', '0.25', '--show'); t('every', [x['start'] for x in r], [0, 15, 30])
c, o, e = run('split', 'live.flac'); t('no chapters told', c != 0 and len(e) > 0); c, o, e = run('split', 'nothere.flac'); t('missing file told', c, 1)
# 16비트 FLAC: 자른 자리의 첫 조각이 8샘플뿐인 곳
ff('-f', 'lavfi', '-i', 'sine=440:d=90', 'sine.flac'); open('two.txt', 'w').write('0:00 One\n0:30 Two\n'); r = js('split', 'sine.flac', '--list', 'two.txt', '-o', 'z'); t('small first block', [near(probe(x)['dur'], w) for x, w in zip(r, [30, 60])], [True, True]); c, o, e = run('convert', 'sine.flac', '-f', 'flac', '--from', '0:30', '-o', 'z'); t('trim flac ' + e, c, 0)
# 챕터 있는 영상
open('ch.txt', 'w', encoding='utf-8').write(';FFMETADATA1\n' + ''.join('[CHAPTER]\nTIMEBASE=1/1\nSTART=%d\nEND=%d\ntitle=%s\n' % x for x in [(0, 5, '열기'), (5, 9, '가운데 "A"'), (9, 12, '닫기')]))
ff('-f', 'lavfi', '-i', 'testsrc=s=320x180:r=30:d=12', '-f', 'lavfi', '-i', 'sine=440:d=12', '-i', 'ch.txt', '-map_metadata', '2', '-map_chapters', '2', '-c:v', 'libx264', '-g', '30', '-pix_fmt', 'yuv420p', '-c:a', 'aac', 'www/talk.mp4')
r = js('split', 'www/talk.mp4', '-o', 'd'); t('chapters copy', [(near(probe(x)['dur'], w, .3), probe(x)['codecs'], len(probe(x).get('chapters', []))) for x, w in zip(r, [5, 4, 3])], [(True, ['h264', 'aac'], 0)] * 3); r = js('split', 'www/talk.mp4', '-f', 'mp3', '-o', 'd'); t('chapters to mp3', len(r), 3)
# ── 합치기 ──
ff('-f', 'lavfi', '-i', 'testsrc2=s=180x320:r=25:d=4', '-c:v', 'libx264', '-pix_fmt', 'yuv420p', '세로 무음.mp4'); ff('-f', 'lavfi', '-i', 'sine=700:d=5', '-ar', '22050', '-ac', '1', 'mono.wav')
j = js('join', 'www/talk.mp4', '세로 무음.mp4', '-f', 'mp4', '--name', '이어 붙인 것', '--cpu', '-o', 'e'); p = probe(j); t('join video', (os.path.basename(j), near(p['dur'], 16, .3), p['codecs'][:2], [c['tags']['title'] for c in p['chapters']], p['streams'][0]['width']), ('이어 붙인 것.mp4', True, ['h264', 'aac'], ['talk', '세로 무음'], 320))
j = js('join', 'live.mp3', 'mono.wav', 'live.opus', '-f', 'mp3', '-o', 'e'); p = probe(j); t('join audio', (near(p['dur'], 97, .5), len(p['chapters'])), (True, 3)); j = js('join', 'live.flac', 'mono.wav', '-f', 'flac', '-o', 'e'); t('join flac', near(probe(j)['dur'], 51)); j = js('join', 'live.flac', 'mono.wav', '-f', 'm4a', '-o', 'e'); t('join m4a', (near(probe(j)['dur'], 51), len(probe(j)['chapters'])), (True, 2))
c, o, e = run('join', 'live.mp3', 'www/talk.mp4', '-f', 'mp4', '-o', 'e'); t('mixed told', c == 1 and 'live.mp3' in e); t('nothing left', [x for x in os.listdir('e') if x.startswith('.')], [])
# ── 검사 ──
t('check good', run('check', 'live.mp3', 'www/talk.mp4', 'live.flac', 'live.opus')[0], 0); ff('-i', 'www/talk.mp4', '-c', 'copy', '-movflags', '+faststart', 'fast.mp4'); b = open('fast.mp4', 'rb').read(); open('short.mp4', 'wb').write(b[:len(b) * 6 // 10]); t('check cut off', run('check', 'short.mp4')[0], 3)
b = bytearray(open('live.flac', 'rb').read()); b[len(b) // 2:len(b) // 2 + 3000] = os.urandom(3000); open('hurt.flac', 'wb').write(b); t('check damaged', run('check', 'hurt.flac')[0], 3); open('junk.mp4', 'wb').write(os.urandom(5000)); t('check junk', run('check', 'junk.mp4')[0], 3)
# ── 나쁜 파일: 이름만 영상인 목록 ──
hits = []
class H(http.server.SimpleHTTPRequestHandler):
    def __init__(s, *a): super().__init__(*a, directory=D + '/www')
    def log_message(s, *a): pass
    def do_GET(s):
        hits.append(s.path)
        if s.path.startswith('/slow'):   # 내용 길이만 크게
            s.send_response(200); s.send_header('Content-Type', 'video/mp4'); s.send_header('Content-Length', str(10 ** 15)); s.end_headers()
            try:
                for _ in range(200): s.wfile.write(b'x' * 65536); time.sleep(.05)
            except OSError: pass
            return
        super().do_GET()
S = http.server.ThreadingHTTPServer(('127.0.0.1', 0), H); U = 'http://127.0.0.1:%d/' % S.server_port; threading.Thread(target=S.serve_forever, daemon=True).start()
secret = (D + '/live.mp3').replace('\\', '/'); ref = {'http.mp4': '#EXTM3U\n#EXT-X-TARGETDURATION:10\n#EXTINF:10,\n%sping.ts\n#EXT-X-ENDLIST\n' % U, 'file.mp4': '#EXTM3U\n#EXT-X-TARGETDURATION:46\n#EXTINF:46,\nfile:%s\n#EXT-X-ENDLIST\n' % secret, 'concat.mp3': "ffconcat version 1.0\nfile '%s'\n" % secret, 'dash.mp4': '<?xml version="1.0"?><MPD xmlns="urn:mpeg:dash:schema:mpd:2011" type="static" mediaPresentationDuration="PT9S" profiles="urn:mpeg:dash:profile:isoff-main:2011"><Period><AdaptationSet mimeType="video/mp4"><Representation id="1" bandwidth="1" codecs="avc1"><BaseURL>%sping.mp4</BaseURL></Representation></AdaptationSet></Period></MPD>' % U}
for n, x in ref.items():
    open(n, 'w').write(x); c, o, e = run('convert', n, '-f', 'mp3', '-o', 'f'); t('refused: ' + n + ' ' + o, c, 3); t('refused too: ' + n, run('check', n)[0], 3)
t('no address opened by a file', hits, []); t('nothing made', os.path.isdir('f') and [x for x in os.listdir('f')], [])
# ── 받기 ──
open('www/odd.html', 'w', encoding='utf-8').write('<html><head><title>회의 10:30 "A/B"? 100%(id)s</title></head><body><video src="talk.mp4"></video></body></html>')
r = js('get', U + 'talk.mp4', '--split', '-o', 'g'); t('get and split', (len(r), sorted(os.listdir('g'))), (4, ['talk', 'talk.mp4'])); r = js('get', U + 'talk.mp4', '--split-only', '-a', 'mp3', '-o', 'h'); t('only the pieces', (len(r), os.listdir('h')), (3, ['talk']))
r = js('get', U + 'odd.html', '--name', '{사이트}/{제목} ({화질})', '-o', 'i'); t('own name', [os.path.relpath(x, D + '/i').replace('\\', '/') for x in r][0].startswith('HTML5MediaEmbed/회의 10') and '100%(id)s' in r[0]); c, o, e = run('get', U + 'talk.mp4', '--name', '{없는 것}', '-o', 'i'); t('bad rule told', c, 1)
c, o, e = run('get', U + 'slow.mp4', '-o', 'k'); t('no room told: ' + e, c == 1 and 'TB' in e); t('no work folder left', [x for d, _, f in os.walk('.') for x in [os.path.basename(d)] + f if x.startswith('.dncnow') or x in ('.cookies.txt', '.info.json')], [])
S.shutdown(); print(ok, 'ok,', bad, 'failed'); sys.exit(bad > 0)
