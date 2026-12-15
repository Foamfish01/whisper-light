"""Local USB BMI270 reader, CSV logger and optional desktop live view.

Only pyserial is required. Quaternion is body-to-local-world, w,x,y,z,
right-handed, with +Z up. Sensor axes are NOT yet mapped to a VR engine.
Six-axis fusion does not observe absolute yaw or absolute position.
"""
import argparse
import csv
import json
import math
import queue
import statistics
import threading
import time
from collections import deque
from pathlib import Path

from TODO_quaternion import axis_angle_to_quaternion

import serial
from serial.tools import list_ports

G = 9.80665
FIELDS = ['seq', 't_us', 'sensor_ticks', 'ax_m_s2', 'ay_m_s2', 'az_m_s2',
          'gx_rad_s', 'gy_rad_s', 'gz_rad_s', 'status']
DERIVED = ['host_time_ns', 'qw', 'qx', 'qy', 'qz', 'roll_deg', 'pitch_deg', 'yaw_deg', 'calibrated']


def parse_sample(line):
    parts = line.strip().split(',')
    if len(parts) != 11 or parts[0] != 'IMU':
        return None
    try:
        vals = [int(x) for x in parts[1:4]] + [float(x) for x in parts[4:10]] + [int(parts[10])]
    except ValueError:
        return None
    if not all(math.isfinite(x) for x in vals):
        return None
    if min(vals[:3]) < 0 or not 0 <= vals[-1] <= 255:
        return None
    return dict(zip(FIELDS, vals))


def ports():
    return list(list_ports.comports())


def choose_port(requested):
    if requested:
        return requested
    matches = [p.device for p in ports() if p.vid == 0x303A and p.pid == 0x1001]
    if len(matches) != 1:
        raise RuntimeError('Specify --port COMxx; Espressif ports: ' + ', '.join(matches))
    return matches[0]


def rotation_step(theta, axis):
    """使用学生实现，并拒绝无法用于旋转的返回值。"""
    q = tuple(axis_angle_to_quaternion(theta, *axis))
    if len(q) != 4 or not all(math.isfinite(v) for v in q):
        raise ValueError("TODO_quaternion.py 必须返回四个有限数 (w,x,y,z)")
    if abs(sum(v*v for v in q)-1) > 1e-5:
        raise ValueError("TODO_quaternion.py 返回的四元数长度必须为 1")
    return q


def compose(a, b):
    w,x,y,z = a
    v,i,j,k = b
    return [w*v-x*i-y*j-z*k, w*i+x*v+y*k-z*j,
            w*j-x*k+y*v+z*i, w*k+x*j-y*i+z*v]


class Attitude:
    def __init__(self, calibration=True, *, continuous=False):
        self.q = None
        self.last_t = None
        self.bias = [0., 0., 0.]
        self.window = deque(maxlen=600)
        self.calibration = calibration
        self.continuous = continuous
        self.calibrated = False

    def update(self, s):
        a = [s[k] for k in FIELDS[3:6]]
        w = [s[k] for k in FIELDS[6:9]]
        norm = math.sqrt(sum(x*x for x in a))
        t = s['t_us'] / 1e6
        if self.last_t is not None and t <= self.last_t:
            self.q = None
            self.window.clear()
        dt = 0 if self.last_t is None else t-self.last_t
        self.last_t = t
        if self.calibration and not self.calibrated:
            # Require a stationary 3-second window, not just 600 arbitrary samples.
            if abs(norm-G) < 0.12*G and max(abs(x) for x in w) < 0.12:
                self.window.append((t, w))
            else:
                self.window.clear()
            if len(self.window) > 400 and self.window[-1][0]-self.window[0][0] >= 2.8:
                values = list(zip(*(r[1] for r in self.window)))
                if max(statistics.pstdev(v) for v in values) < 0.008:
                    self.bias = [statistics.mean(v) for v in values]
                    self.calibrated = True
                    # The headset has already been tracking since the first packet.
                    # Updating bias must not reset yaw to the initial heading.
                    if not self.continuous:
                        self.q = None
        if self.q is None and norm > 1e-6:
            roll = math.atan2(a[1], a[2])
            pitch = math.atan2(-a[0], math.hypot(a[1], a[2]))
            self.q = compose(rotation_step(pitch, (0,1,0)),
                             rotation_step(roll, (1,0,0)))
        if self.q is None:
            self.q = list(rotation_step(0, (1,0,0)))
        if 0 < dt < 0.1:
            qw, qx, qy, qz = self.q
            omega = [v-b for v,b in zip(w,self.bias)]
            if abs(norm-G) < 0.15*G:
                measured = [x/norm for x in a]
                predicted = [2*(qx*qz-qw*qy), 2*(qw*qx+qy*qz), 1-2*(qx*qx+qy*qy)]
                error = [measured[1]*predicted[2]-measured[2]*predicted[1],
                         measured[2]*predicted[0]-measured[0]*predicted[2],
                         measured[0]*predicted[1]-measured[1]*predicted[0]]
                omega = [v+1.5*e for v,e in zip(omega,error)]
            # 本次小旋转：角度 = 角速度模长 × dt，旋转轴沿角速度。
            speed = math.hypot(*omega)
            axis = omega if speed > 0 else (1,0,0)
            dq = rotation_step(speed*dt, axis)
            self.q = compose(self.q, dq)
            qnorm = math.sqrt(sum(x*x for x in self.q))
            self.q = [x/qnorm for x in self.q]
        qw,qx,qy,qz = self.q
        r = math.atan2(2*(qw*qx+qy*qz),1-2*(qx*qx+qy*qy))
        p = math.asin(max(-1,min(1,2*(qw*qy-qz*qx))))
        y = math.atan2(2*(qw*qz+qx*qy),1-2*(qy*qy+qz*qz))
        return dict(zip(DERIVED, [time.time_ns(),*self.q,*[math.degrees(v) for v in (r,p,y)],int(self.calibrated)]))


def acquire(args, updates, stop):
    count = malformed = gaps = resets = 0
    first_t = last_t = previous_seq = None
    norms, dt_values = [], []
    gyro = [[],[],[]]
    start = last_print = last_rx = time.monotonic()
    attitude = Attitude(not args.no_calibration)
    outfile = None
    try:
        port = choose_port(args.port)
        output = Path(args.csv) if args.csv else Path(__file__).parent/'recordings'/time.strftime('imu_%Y%m%d_%H%M%S.csv')
        output.parent.mkdir(parents=True,exist_ok=True)
        outfile = output.open('w',newline='',encoding='utf-8')
        writer = csv.DictWriter(outfile,fieldnames=FIELDS+DERIVED)
        writer.writeheader()
        updates.put(('info', f'{port} | CSV: {output} | Hold still for 3 seconds'))
        # Set line states BEFORE opening to avoid intentionally resetting the board.
        conn = serial.Serial(port=None,baudrate=115200,timeout=0.25,write_timeout=1)
        conn.dtr=False
        conn.rts=False
        conn.port=port
        with conn:
            while not stop.is_set() and (not args.seconds or time.monotonic()-start < args.seconds):
                raw = conn.read_until(b'\n',size=512)
                line = raw.decode('ascii',errors='replace').strip()
                s = parse_sample(line)
                if s is None:
                    if line.startswith('IMU,'): malformed += 1
                    elif line: updates.put(('info',line))
                    if time.monotonic()-last_rx > 5:
                        updates.put(('info','No IMU samples for 5 seconds; check power/firmware/port.'))
                        last_rx=time.monotonic()
                    continue
                last_rx=time.monotonic()
                t=s['t_us']
                if last_t is not None:
                    if t <= last_t or s['seq'] <= previous_seq:
                        resets += 1
                    else:
                        dt_values.append((t-last_t)/1e6)
                        gaps += max(0,s['seq']-previous_seq-1)
                if first_t is None: first_t=t
                last_t,previous_seq=t,s['seq']
                count+=1
                norms.append(math.sqrt(sum(s[k]**2 for k in FIELDS[3:6])))
                for values,key in zip(gyro,FIELDS[6:9]): values.append(s[key])
                # Keep summary memory bounded for indefinite live viewing.
                if len(norms)>12000:
                    norms=norms[-6000:]
                    gyro=[v[-6000:] for v in gyro]
                    dt_values=dt_values[-6000:]
                if not args.raw_only:
                    s.update(attitude.update(s))
                writer.writerow(s)
                if count % 200 == 0: outfile.flush()
                updates.put(('sample',s))
                if time.monotonic()-last_print >= 1:
                    hz=1/statistics.mean(dt_values[-200:]) if dt_values else 0
                    updates.put(('status',f'{hz:.1f} Hz | n={count} gaps={gaps} | '+
                                 ('bias calibrated' if attitude.calibrated else 'hold still / uncalibrated')))
                    last_print=time.monotonic()
        summary={'samples':count,'sequence_gaps':gaps,'reboots':resets,'malformed_lines':malformed,
                 'mean_rate_hz':1/statistics.mean(dt_values) if dt_values else None,
                 'max_interval_ms':1000*max(dt_values) if dt_values else None,
                 'mean_acc_norm_m_s2':statistics.mean(norms) if norms else None,
                 'mean_gyro_rad_s':[statistics.mean(v) if v else None for v in gyro],
                 'gyro_bias_rad_s':attitude.bias,'calibrated':attitude.calibrated,
                 'csv':str(output),'note':'Statistics use at most the latest 12000 samples. Position is not estimated.'}
        output.with_suffix('.summary.json').write_text(json.dumps(summary,ensure_ascii=False,indent=2),encoding='utf-8')
        updates.put(('summary',summary))
    except Exception as exc:
        updates.put(('error',str(exc)))
    finally:
        if outfile: outfile.close()
        stop.set()


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--port',help='Default: automatically select the only ESP USB serial port')
    parser.add_argument('--seconds',type=float,default=0,help='0 = continuous')
    parser.add_argument('--csv',help='CSV output; default: timestamped file in recordings')
    parser.add_argument('--gui',action='store_true',help='Desktop live plots')
    parser.add_argument('--list-ports',action='store_true')
    parser.add_argument('--no-calibration',action='store_true')
    parser.add_argument('--raw-only',action='store_true',help='Only record raw six-axis data; no attitude or GUI')
    args=parser.parse_args()
    if args.list_ports:
        for p in ports(): print(p.device,p.description,p.hwid)
        return
    updates,stop=queue.Queue(),threading.Event()
    if args.raw_only and args.gui:
        parser.error("--raw-only 不支持姿态界面，请去掉 --gui")
    if args.gui:
        import tkinter as tk
        root=tk.Tk()
        root.title('ESP32-C5 / BMI270 - USB IMU')
        root.geometry('1080x760')
        root.configure(bg='#101923')
        title=tk.Label(root,text='BMI270  |  6-axis USB live data',font=('Segoe UI',22,'bold'),bg='#101923',fg='#f2f5f8')
        title.pack(pady=12)
        info=tk.StringVar(value='Connecting...')
        tk.Label(root,textvariable=info,font=('Segoe UI',10),bg='#101923',fg='#a5b9cc',wraplength=1040).pack()
        status=tk.StringVar()
        tk.Label(root,textvariable=status,font=('Consolas',13),bg='#101923',fg='#4ddcb7').pack(pady=8)
        canvas=tk.Canvas(root,bg='#152332',highlightthickness=0)
        canvas.pack(fill='both',expand=True,padx=16)
        pose=tk.StringVar(value='Waiting for sensor data')
        tk.Label(root,textvariable=pose,font=('Consolas',17),bg='#101923',fg='#f2f5f8').pack(pady=10)
        tk.Label(root,text='Hold still for initial gyro bias calibration. Yaw is relative and may drift. No position tracking.',
                 bg='#101923',fg='#f3c879',font=('Segoe UI',11)).pack(pady=(0,12))
        history=deque(maxlen=1000)
        latest=None
        def pump():
            nonlocal latest
            while True:
                try: kind,value=updates.get_nowait()
                except queue.Empty: break
                if kind=='sample': history.append(value); latest=value
                elif kind in ('info','error'): info.set(value)
                elif kind=='status': status.set(value)
                elif kind=='summary': info.set(f"Saved {value['samples']} samples: {value['csv']}")
            canvas.delete('all')
            width,height=max(400,canvas.winfo_width()),max(200,canvas.winfo_height())
            if latest:
                for row,(keys,label,minimum) in enumerate(((FIELDS[3:6],'Acceleration (m/s^2)',12),(FIELDS[6:9],'Angular velocity (rad/s)',1))):
                    top=row*height/2+30; bottom=(row+1)*height/2-20
                    middle=(top+bottom)/2
                    scale=max(minimum,max(abs(v[k]) for v in history for k in keys)*1.15)
                    canvas.create_text(12,top-16,text=f'{label}  +/- {scale:.2f}',fill='#d5e3ef',anchor='w',font=('Segoe UI',12))
                    canvas.create_line(45,middle,width-15,middle,fill='#435465')
                    canvas.create_text(10,middle,text='0',fill='#99adc1',anchor='w')
                    for key,color in zip(keys,('#ff7575','#62ddaa','#6faaff')):
                        xy=[]
                        for v in history:
                            x=45+(width-60)*(1+(v['t_us']-latest['t_us'])/5e6)
                            if x>=45: xy.extend((x,middle-v[key]/scale*(bottom-top)/2))
                        if len(xy)>3: canvas.create_line(*xy,fill=color,width=2)
                    canvas.create_text(width-20,top-16,anchor='e',fill='#c3d5e5',font=('Consolas',12),
                                       text='  '.join(f'{k[0:2]}={latest[k]:+8.3f}' for k in keys))
                pose.set('Roll {roll_deg:+7.1f}   Pitch {pitch_deg:+7.1f}   Relative yaw {yaw_deg:+7.1f} deg'.format(**latest))
            root.after(40,pump)
        thread=threading.Thread(target=acquire,args=(args,updates,stop))
        thread.start()
        def close():
            stop.set()
            thread.join(timeout=3)
            root.destroy()
        root.protocol('WM_DELETE_WINDOW',close)
        pump()
        root.mainloop()
    else:
        thread=threading.Thread(target=acquire,args=(args,updates,stop))
        thread.start()
        error=False
        last_sample_print=0
        try:
            while thread.is_alive() or not updates.empty():
                try: kind,value=updates.get(timeout=0.25)
                except queue.Empty: continue
                if kind=='sample':
                    if time.monotonic()-last_sample_print>1:
                        print('a=',[round(value[k],4) for k in FIELDS[3:6]],'m/s2; w=',
                              [round(value[k],4) for k in FIELDS[6:9]],'rad/s',flush=True)
                        last_sample_print=time.monotonic()
                else:
                    print(kind, json.dumps(value,ensure_ascii=False) if isinstance(value,dict) else value,flush=True)
                    if kind=='error': error=True
                    if kind=='summary' and value['samples']==0: error=True
        except KeyboardInterrupt:
            stop.set()
        finally:
            stop.set(); thread.join(timeout=3)
        if error: raise SystemExit(1)


if __name__=='__main__': main()
