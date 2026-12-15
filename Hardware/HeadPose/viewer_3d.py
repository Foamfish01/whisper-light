"""Offline, localhost-only 3D viewer for the existing BMI270 USB firmware.

Run with .venv/Scripts/python.exe viewer_3d.py; --demo or --replay FILE
work without a device. Uses the existing pyserial dependency and fusion.
"""
import argparse
import errno
import http.client
import csv
import json
import math
import secrets
import sys
import threading
import time
import webbrowser
from collections import deque
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import urlparse

import serial
from read_imu import Attitude, DERIVED, FIELDS, G, choose_port, parse_sample, ports

ROOT = Path(__file__).resolve().parent


def multiply(a, b):
    w, x, y, z = a
    v, i, j, k = b
    return [w*v-x*i-y*j-z*k, w*i+x*v+y*k-z*j,
            w*j-x*k+y*v+z*i, w*k+x*j-y*i+z*v]


def rotate(q, v):
    return multiply(multiply(q, [0, *v]), [q[0], -q[1], -q[2], -q[3]])[1:]


def euler(q):
    w, x, y, z = q
    return [math.degrees(math.atan2(2*(w*x+y*z), 1-2*(x*x+y*y))),
            math.degrees(math.asin(max(-1, min(1, 2*(w*y-z*x))))),
            math.degrees(math.atan2(2*(w*z+x*y), 1-2*(y*y+z*z)))]


def demo_sample(index):
    # Analytic body-to-world rotation and corresponding body-frame gyro.
    t = index / 200
    u = max(0, t-3.5)
    r, p, y = .6*math.sin(.7*u), .45*math.sin(.5*u), .5*u
    rd, pd, yd = (.42*math.cos(.7*u), .225*math.cos(.5*u), .5) if u > 0 else (0, 0, 0)
    cr, sr, cp, sp, cy, sy = math.cos(r/2), math.sin(r/2), math.cos(p/2), math.sin(p/2), math.cos(y/2), math.sin(y/2)
    q = [cr*cp*cy+sr*sp*sy, sr*cp*cy-cr*sp*sy, cr*sp*cy+sr*cp*sy, cr*cp*sy-sr*sp*cy]
    acc = rotate([q[0], -q[1], -q[2], -q[3]], [0, 0, G])
    gyro = [rd-yd*math.sin(p), pd*math.cos(r)+yd*math.sin(r)*math.cos(p),
            -pd*math.sin(r)+yd*math.cos(r)*math.cos(p)]
    return dict(zip(FIELDS, [index, index*5000, 0, *acc, *gyro, 192]))


class Stream:
    def __init__(self, args):
        self.args = args
        self.lock = threading.RLock()
        self.stop = threading.Event()
        self.reconnect = threading.Event()
        self.filter = Attitude(continuous=getattr(self.args, "unity_stream", False))
        self.latest = None
        self.last_rx = None
        self.history = deque(maxlen=360)
        self.intervals = deque(maxlen=400)
        self.last_sample = None
        self.last_plot_t = None
        self.heading = 0.0
        self.count = self.gaps = self.resets = self.malformed = 0
        self.generation = 0
        self.port = ''
        self.message = '正在连接传感器…'
        self.state = 'connecting'
        self.mode = 'replay' if args.replay else 'demo' if args.demo else 'live'
        self.record_enabled = self.mode == 'live' and not getattr(args, 'no_record', False)
        self.file = self.writer = None
        self.record_path = ''
        self.thread = threading.Thread(target=self.run, daemon=True)

    def reset_filter(self):
        self.filter = Attitude(continuous=getattr(self.args, "unity_stream", False))
        self.heading = 0.0
        self.latest = None
        self.history.clear()
        self.last_sample = self.last_plot_t = None
        self.intervals.clear()
        self.generation += 1

    def close_recording(self):
        if self.file:
            self.file.close()
        self.file = self.writer = None

    def record(self, s):
        if not self.record_enabled:
            return
        try:
            if self.file is None:
                folder = ROOT / 'recordings'
                folder.mkdir(exist_ok=True)
                path = folder / (time.strftime('3d_%Y%m%d_%H%M%S_') + secrets.token_hex(2) + '.csv')
                self.file = path.open('x', newline='', encoding='utf-8')
                self.writer = csv.DictWriter(self.file, fieldnames=FIELDS+DERIVED)
                self.writer.writeheader()
                self.record_path = str(path)
            self.writer.writerow({k: s[k] for k in FIELDS+DERIVED})
            if self.count % 200 == 0:
                self.file.flush()
        except OSError as exc:
            self.record_enabled = False
            self.close_recording()
            self.message = f'CSV 保存失败：{exc}'

    def ingest(self, s):
        with self.lock:
            if self.last_sample:
                delta = s['t_us'] - self.last_sample['t_us']
                if delta <= 0 or s['seq'] <= self.last_sample['seq']:
                    self.resets += 1
                    self.reset_filter()
                elif delta > 100000:
                    self.reset_filter()
                else:
                    self.intervals.append(delta/1e6)
                    self.gaps += max(0, s['seq']-self.last_sample['seq']-1)
            self.last_sample = dict(s)
            s = dict(s)
            s.update(self.filter.update(s))
            self.count += 1
            self.last_rx = time.monotonic()
            self.state = 'streaming'
            self.latest = s
            self.record(s)
            if self.last_plot_t is None or s['t_us']-self.last_plot_t >= 20000:
                self.last_plot_t = s['t_us']
                self.history.append([s['t_us']/1e6, *[s[k] for k in FIELDS[3:9]]])

    def snapshot(self, compact=False):
        with self.lock:
            now = time.monotonic()
            age = None if self.last_rx is None else now-self.last_rx
            state = 'stale' if self.state == 'streaming' and age > 1 else self.state
            s = self.latest
            result = None
            if s:
                h = math.radians(-self.heading)/2
                q = multiply([math.cos(h), 0, 0, math.sin(h)], [s[k] for k in ('qw','qx','qy','qz')])
                if compact:
                    return {'mode': self.mode, 'state': state, 'generation': self.generation,
                            'age_ms': round(age*1000) if age is not None else -1,
                            'sample': {'q': q, 'calibrated': bool(s['calibrated'])}}
                a = [s[k] for k in FIELDS[3:6]]
                world = rotate(q, a)
                result = {'seq': s['seq'], 't': s['t_us']/1e6, 'q': q, 'euler': euler(q),
                          'acc': a, 'gyro': [s[k] for k in FIELDS[6:9]],
                          'linear': [world[0], world[1], world[2]-G],
                          'calibrated': bool(s['calibrated'])}
            if compact:
                return {'mode': self.mode, 'state': state, 'generation': self.generation,
                        'age_ms': -1, 'sample': None}
            window = self.filter.window
            progress = min(1, (window[-1][0]-window[0][0])/2.8) if len(window) > 1 else 0
            return {'mode': self.mode, 'state': state, 'message': self.message, 'port': self.port,
                    'sample': result, 'age_ms': None if age is None else round(age*1000),
                    'hz': len(self.intervals)/sum(self.intervals) if self.intervals else 0,
                    'count': self.count, 'gaps': self.gaps, 'resets': self.resets,
                    'malformed': self.malformed, 'generation': self.generation,
                    'calibration_progress': 1 if self.filter.calibrated else progress,
                    'recording': self.record_enabled and self.file is not None,
                    'record_path': self.record_path, 'history': list(self.history)}

    def command(self, action):
        with self.lock:
            if action == 'calibrate':
                self.reset_filter()
                self.message = '重新校准：请保持静止约 3 秒。'
            elif action == 'zero':
                if not self.latest:
                    raise ValueError('尚未收到数据，无法归零。')
                self.heading = self.latest['yaw_deg']
                self.generation += 1
            elif action == 'record':
                if self.mode != 'live':
                    raise ValueError('仅实时传感器模式可记录，演示/回放不会写入实测文件。')
                self.record_enabled = not self.record_enabled
                if not self.record_enabled:
                    self.close_recording()
            elif action == 'reconnect':
                if self.mode != 'live':
                    raise ValueError('当前模式无需连接串口。')
                self.reconnect.set()
            else:
                raise ValueError('未知操作。')

    def wait_for_board(self, blocked):
        # Only observe enumeration here. Never open an arbitrary port or use a
        # reset to force detection. After I/O failure require a real change.
        while not self.stop.is_set():
            try:
                matches = [p.device for p in ports() if (p.vid, p.pid) == (0x303A, 0x1001)]
                if blocked not in matches:
                    blocked = None
                if len(matches) == 1 and not blocked:
                    return matches[0]
                state = 'fault' if blocked else 'ambiguous' if len(matches) > 1 else 'absent'
            except (OSError, serial.SerialException):
                state = 'enumeration_error'
            with self.lock:
                self.state = state
                self.message = '等待唯一的 ESP32 接入' if state == 'absent' else '请检查 ESP32 连接'
            self.stop.wait(1.25)
        return None

    def live(self):
        watch = getattr(self.args, 'unity_stream', False) and not self.args.port
        blocked = None
        busy_delay = 2
        while not self.stop.is_set():
            self.reconnect.clear()
            opened = False
            try:
                port = self.wait_for_board(blocked) if watch else choose_port(self.args.port)
                if not port or self.stop.is_set():
                    return
                conn = serial.Serial(port=None, baudrate=115200, timeout=.2)
                conn.dtr = conn.rts = False
                conn.port = port
                with conn:
                    opened = True
                    busy_delay = 2
                    with self.lock:
                        self.reset_filter()
                        self.port = port
                        self.state = 'waiting'
                        self.message = '等待首帧' if watch else '串口已连接；请静止约 3 秒，等待零偏校准。'
                    last_valid = time.monotonic()
                    buf = bytearray()
                    while not self.stop.is_set() and not self.reconnect.is_set():
                        chunk = conn.read(max(1, min(conn.in_waiting, 16384)))
                        buf.extend(chunk)
                        while b'\n' in buf:
                            line, _, remainder = buf.partition(b'\n')
                            buf = bytearray(remainder)
                            text = line.decode('ascii', errors='replace').strip()
                            s = parse_sample(text)
                            if s:
                                self.ingest(s)
                                last_valid = time.monotonic()
                            elif text.startswith('IMU,'):
                                with self.lock:
                                    self.malformed += 1
                            elif text.startswith('#'):
                                with self.lock:
                                    self.message = text[:300]
                        # The board may boot late. Keep the same open handle
                        # for a quiet port; the freshness check already gates input.
                        if not watch and time.monotonic() - last_valid > 5:
                            raise RuntimeError('连续 5 秒未收到有效姿态')
                        if len(buf) > 4096:
                            buf.clear()
            except (NotImplementedError, ValueError, TypeError) as exc:
                with self.lock:
                    self.state = 'error'
                    self.latest = None
                    self.message = f'四元数练习尚未完成或返回值无效：{exc}。请完成 TODO_quaternion.py 的三次检查，再重启观察台。'
                return
            except (serial.SerialException, OSError, RuntimeError) as exc:
                with self.lock:
                    self.state = 'disconnected'
                    self.latest = None
                    self.last_rx = None
                    self.message = f'未连接：{exc}。采集已暂停。确认设备恢复后再手动重连。'
                if watch:
                    # A busy COM port has never been opened by us. Allow its
                    # owner to finish. Never retry a failed live handle by timer.
                    if not opened and (isinstance(exc, PermissionError) or
                                       'PermissionError(13,' in str(exc) or
                                       getattr(exc, 'winerror', None) in (5, 32)):
                        with self.lock:
                            self.state = 'busy'
                        self.stop.wait(busy_delay)
                        busy_delay = min(30, busy_delay * 2)
                        blocked = None
                    else:
                        blocked = port
                    continue
                # A shared USB controller may be stalled. Never reopen it on a timer.
                while not self.stop.is_set() and not self.reconnect.wait(.25):
                    pass

    def replay(self):
        with Path(self.args.replay).open(newline='', encoding='utf-8-sig') as f:
            reader = csv.DictReader(f)
            missing = set(FIELDS) - set(reader.fieldnames or [])
            if missing:
                raise ValueError('CSV 缺少必要列：' + ', '.join(sorted(missing)))
            previous_t = None
            deadline = time.monotonic()
            for row in reader:
                if self.stop.is_set():
                    break
                s = parse_sample('IMU,' + ','.join(row.get(k, '') for k in FIELDS))
                if s is None:
                    self.malformed += 1
                    continue
                if previous_t is not None:
                    delay = max(0, (s['t_us']-previous_t)/1e6)/self.args.speed
                    deadline += delay
                    if self.stop.wait(max(0, deadline-time.monotonic())):
                        break
                previous_t = s['t_us']
                self.ingest(s)
            with self.lock:
                if not self.count:
                    raise ValueError('CSV 中没有有效六轴样本。')
                self.state = 'finished'
                self.message = 'CSV 回放结束。数据保持在最后一帧；重新运行可再次回放。'

    def run(self):
        try:
            if self.mode == 'live':
                self.live()
            elif self.mode == 'replay':
                self.message = '回放 ' + str(self.args.replay) + '（按设备时间戳）'
                self.replay()
            else:
                self.message = '模拟数据，仅演示三维交互；并非真实传感器测量。'
                start = time.monotonic()
                index = 0
                while not self.stop.is_set():
                    self.ingest(demo_sample(index))
                    index += 1
                    self.stop.wait(max(0, start+index/200-time.monotonic()))
        except Exception as exc:
            with self.lock:
                self.state = 'error'
                self.message = f'读取失败：{exc}'
        finally:
            with self.lock:
                self.close_recording()


def handler_for(stream, token):
    class Handler(BaseHTTPRequestHandler):
        def log_message(self, *args):
            pass

        def send(self, code, body, mime='application/json; charset=utf-8'):
            if isinstance(body, (dict, list)):
                body = json.dumps(body, ensure_ascii=False, allow_nan=False)
            if isinstance(body, str):
                body = body.encode('utf-8')
            self.send_response(code)
            self.send_header('Content-Type', mime)
            self.send_header('Content-Length', str(len(body)))
            self.send_header('Cache-Control', 'no-store')
            self.send_header('X-Content-Type-Options', 'nosniff')
            self.end_headers()
            try:
                self.wfile.write(body)
            except (BrokenPipeError, ConnectionResetError):
                pass

        def local(self):
            if self.headers.get('Host') not in {f'127.0.0.1:{self.server.server_port}', f'localhost:{self.server.server_port}'}:
                self.send(403, {'error': 'Local access only'})
                return False
            return True

        def do_GET(self):
            if not self.local():
                return
            path = urlparse(self.path).path
            if path == '/api/state':
                self.send(200, stream.snapshot(compact=urlparse(self.path).query == 'compact=1'))
            elif path == '/':
                self.send(200, (ROOT/'viewer3d/index.html').read_text(encoding='utf-8').replace('__TOKEN__', token), 'text/html; charset=utf-8')
            elif path in ('/app.js', '/style.css'):
                self.send(200, (ROOT/'viewer3d'/path[1:]).read_bytes(), 'text/javascript; charset=utf-8' if path.endswith('.js') else 'text/css; charset=utf-8')
            else:
                self.send(404, {'error': 'Not found'})

        def do_POST(self):
            if not self.local():
                return
            if self.headers.get('X-Viewer-Token') != token:
                self.send(403, {'error': 'Invalid local session'})
                return
            try:
                length = int(self.headers.get('Content-Length', '0'))
                if length > 512 or length < 0:
                    raise ValueError('请求过长')
                action = json.loads(self.rfile.read(length)).get('action')
                if self.path != '/api/control':
                    self.send(404, {'error': 'Not found'})
                elif action == 'shutdown':
                    stream.stop.set()
                    self.send(200, {'ok': True})
                    threading.Thread(target=self.server.shutdown, daemon=True).start()
                else:
                    stream.command(action)
                    self.send(200, {'ok': True})
            except (ValueError, TypeError, AttributeError) as exc:
                self.send(400, {'error': str(exc)})
    return Handler


def wait_for_camera_exit(timeout=9.5, *, event_name=r"Local\LXB.Gesture.Active.v2"):
    """Only for paired game shutdown. Never signal or restart a device."""
    if sys.platform != 'win32':
        return
    import ctypes as ct
    from ctypes import wintypes as wt

    kernel = ct.WinDLL("kernel32", use_last_error=True)
    kernel.OpenEventW.argtypes = [wt.DWORD, wt.BOOL, wt.LPCWSTR]
    kernel.OpenEventW.restype = wt.HANDLE
    kernel.CloseHandle.argtypes = [wt.HANDLE]
    deadline = time.monotonic() + timeout
    while time.monotonic() < deadline:
        # Observe existence only. Keeping a handle open would keep the event alive.
        handle = kernel.OpenEventW(0x00100000, False, event_name)
        if handle:
            kernel.CloseHandle(handle)
        elif ct.get_last_error() != 5:
            time.sleep(.2)
            return
        time.sleep(.05)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--port', help='Serial port, default: detect the single Espressif USB device')
    parser.add_argument('--list-ports', action='store_true', help='List Windows serial ports and exit')
    source = parser.add_mutually_exclusive_group()
    source.add_argument('--demo', action='store_true')
    source.add_argument('--replay', type=Path)
    parser.add_argument('--speed', type=float, default=1, help='CSV replay speed')
    parser.add_argument('--http-port', type=int, default=8765)
    parser.add_argument('--unity-stdin', action='store_true', help='Stop when the owning game closes its input pipe')
    parser.add_argument('--unity-stream', action='store_true', help='Publish compact live states to the owning game')
    parser.add_argument('--no-browser', action='store_true')
    parser.add_argument('--no-record', action='store_true', help='Do not start saving a CSV automatically')
    args = parser.parse_args()
    if args.unity_stream and (not args.unity_stdin or args.port or args.demo or args.replay):
        parser.error('--unity-stream requires automatic live Unity input')
    if args.list_ports:
        for port in sorted(ports()):
            print(f'{port.device}: {port.description} [{port.hwid}]')
        return
    if not math.isfinite(args.speed) or args.speed <= 0:
        parser.error('--speed must be positive and finite')
    stream = Stream(args)
    # Bind before acquiring serial so a duplicate launch never steals the device.
    class PoseServer(ThreadingHTTPServer):
        # Windows permits a second bind when both listeners enable address
        # reuse. A duplicate must exit before stream.thread can open the IMU.
        allow_reuse_address = False
        allow_reuse_port = False

    # A port conflict during shutdown does not establish that a usable
    # bridge exists. Probe the loopback listener before returning EXISTING.
    # This bounded wait never touches the serial port.
    deadline = time.monotonic() + 2.0
    while True:
        try:
            server = PoseServer(('127.0.0.1', args.http_port), handler_for(stream, secrets.token_urlsafe(24)))
            break
        except OSError as exc:
            if not args.unity_stdin or (exc.errno != errno.EADDRINUSE and getattr(exc, 'winerror', None) != 10048):
                raise SystemExit(f'Cannot start local viewer: {exc}.')
            client = http.client.HTTPConnection('127.0.0.1', args.http_port, timeout=.35)
            try:
                client.request('GET', '/api/state?compact=1', headers={'Connection': 'close'})
                response = client.getresponse()
                preview = json.loads(response.read(4096))
                if response.status != 200 or not isinstance(preview, dict) or 'mode' not in preview or 'state' not in preview:
                    raise SystemExit('Pose port occupied by another application.')
                print('LXB_EXISTING', flush=True)
                return
            except (OSError, http.client.HTTPException):
                if time.monotonic() >= deadline:
                    raise SystemExit('Previous local listener did not finish closing.')
                time.sleep(.06)
            except ValueError:
                raise SystemExit('Unexpected local listener.')
            finally:
                client.close()
    paired_close = threading.Event()
    if args.unity_stdin:
        # The Unity instance owns only this child. The viewer bound the port
        # before touching hardware, so a second instance cannot steal the IMU.
        def until_release():
            try:
                if sys.stdin.buffer.read(1) == b'C':
                    paired_close.set()
            except (OSError, ValueError, AttributeError):
                pass
            server.shutdown()
        threading.Thread(target=until_release, daemon=True).start()
    stream.thread.start()
    url = f'http://127.0.0.1:{server.server_port}'
    if args.unity_stdin:
        print('LXB_READY', flush=True)
        if args.unity_stream:
            def publish():
                # Independent of serial reads. Unity drains the pipe on a
                # background thread and only uses the newest sample each frame.
                while not stream.stop.is_set():
                    data = stream.snapshot(compact=True)
                    try:
                        print(json.dumps(data, separators=(',', ':'), allow_nan=False), flush=True)
                    except (OSError, ValueError):
                        return
                    stream.stop.wait(.011 if data['state'] == 'streaming' else .10)
            threading.Thread(target=publish, name='Unity pose', daemon=True).start()
    else:
        print(f'3D IMU viewer: {url}\nMode: {stream.mode}. Ctrl+C to stop.', flush=True)
    if not args.no_browser:
        webbrowser.open(url)
    try:
        server.serve_forever(poll_interval=.2)
    except KeyboardInterrupt:
        pass
    finally:
        # HTTP polling has stopped. Keep the listener bound and drain the serial
        # connection until the camera process releases its own session marker.
        try:
            if paired_close.is_set() and stream.mode == 'live':
                wait_for_camera_exit()
        finally:
            stream.stop.set()
            stream.thread.join(timeout=3)
            server.server_close()


if __name__ == '__main__':
    main()
