"""六方向头部视角框架。先启动 viewer_3d.py，再运行本文件。"""
import argparse, json, math, queue, threading, time, urllib.request
import tkinter as tk
from controller_support import AXES, unit_q, mul, conjugate, dot, cross, source_ready
from TODO_scene import make_objects, POSITIONS

def rotate(q,v):
    return mul(mul(q,(0,*v)),conjugate(q))[1:]

def camera_point(point,q,zero,forward,up):
    f,u=AXES[forward],AXES[up]
    if dot(f,u): raise ValueError("朝前轴与朝上轴必须垂直")
    basis=(cross(f,u),u,f)
    rel=mul(conjugate(unit_q(zero)),unit_q(q))
    columns=[tuple(dot(b,rotate(rel,a)) for b in basis) for a in basis]
    return tuple(dot(c,point) for c in columns)

def placeholder(name,center):
    v=[(x*.4,y*.4,z*.4) for z in (-1,1) for y in (-1,1) for x in (-1,1)]
    quads=[(0,1,3,2),(4,6,7,5),(0,4,5,1),(2,3,7,6),(0,2,6,4),(1,5,7,3)]
    faces=[t for a,b,c,d in quads for t in ((a,b,c),(a,c,d))]
    return dict(name=name,center=center,vertices=v,faces=faces,color="#888888")

class App:
    def __init__(self,root,url):
        self.root,self.url=root,url
        self.q0=None; self.state=None; self.stamp=0; self.gen=None
        self.stop=threading.Event(); self.mail=queue.Queue()
        self.forward=tk.StringVar(value="-Z");self.up=tk.StringVar(value="+X")
        supplied=make_objects()
        self.pending=not supplied
        self.objects=supplied or [placeholder(n,p) for n,p in POSITIONS.items()]
        root.title("六方向头部视角")
        root.geometry("1000x720")
        bar=tk.Frame(root);bar.pack()
        tk.Label(bar,text="朝前轴").pack(side="left")
        tk.OptionMenu(bar,self.forward,*AXES,command=self.reset).pack(side="left")
        tk.Label(bar,text="朝上轴").pack(side="left")
        tk.OptionMenu(bar,self.up,*AXES,command=self.reset).pack(side="left")
        tk.Button(bar,text="设为正前方 (R)",command=self.zero).pack(side="left")
        self.label=tk.Label(root,text="等待真实数据");self.label.pack()
        self.canvas=tk.Canvas(root,bg="#102030");self.canvas.pack(fill="both",expand=True)
        root.bind("<r>",lambda e:self.zero());root.bind("<R>",lambda e:self.zero())
        root.protocol("WM_DELETE_WINDOW",self.close)
        threading.Thread(target=self.worker,daemon=True).start();self.tick()
    def reset(self,*args): self.q0=None
    def zero(self):
        if source_ready(self.state,self.stamp,time.perf_counter()):
            self.q0=tuple(self.state["sample"]["q"])
    def worker(self):
        while not self.stop.is_set():
            t=time.perf_counter()
            try:
                with urllib.request.urlopen(self.url+"/api/state",timeout=.5) as r: s=json.load(r)
            except Exception: s=None
            self.mail.put((s,t));self.stop.wait(.033)
    def close(self): self.stop.set();self.root.destroy()
    def tick(self):
        try:
            while True:self.state,self.stamp=self.mail.get_nowait()
        except queue.Empty:pass
        s=self.state
        if s and self.gen!=s.get("generation"):
            self.gen=s.get("generation");self.q0=None
        ready=source_ready(s,self.stamp,time.perf_counter())
        status="实时传感器" if ready else "数据未就绪：请检查连接并静止校准"
        status+=" | 请按 R 设为正前方" if self.q0 is None else " | 已归中"
        status+=" | 灰色占位体，学生任务未完成" if self.pending else " | 学生场景"
        self.label.config(text=status)
        c=self.canvas;c.delete("all")
        w,h=max(c.winfo_width(),1),max(c.winfo_height(),1)
        if not ready or self.q0 is None:
            c.create_text(w/2,h/2,text="静止校准后，把板子固定在额头，面向正前方并按 R",fill="white")
        else:
            try:
                q=s["sample"]["q"];focal=min(w,h)*.8;triangles=[];labels=[]
                for obj in self.objects:
                    center=obj["center"]
                    pts=[camera_point(tuple(v[i]+center[i] for i in range(3)),q,self.q0,self.forward.get(),self.up.get()) for v in obj["vertices"]]
                    for face in obj["faces"]:
                        vs=[pts[i] for i in face]
                        if any(v[2]<.08 for v in vs):continue
                        xy=[a for x,y,z in vs for a in (w/2+focal*x/z,h/2-focal*y/z)]
                        triangles.append((sum(v[2] for v in vs)/3,xy,obj["color"]))
                    x,y,z=camera_point(center,q,self.q0,self.forward.get(),self.up.get())
                    if z>.08:labels.append((w/2+focal*x/z,h/2-focal*y/z,obj["name"]))
                for _,xy,col in sorted(triangles,key=lambda t:t[0],reverse=True):
                    c.create_polygon(xy,fill=col,outline="#182332",width=1)
                for x,y,name in labels:c.create_text(x,y+65,text=name,fill="white",font=("Microsoft YaHei",16))
                c.create_line(w/2-6,h/2,w/2+6,h/2,fill="white")
                c.create_line(w/2,h/2-6,w/2,h/2+6,fill="white")
            except Exception as e:c.create_text(w/2,h/2,text=str(e),fill="orange")
        self.root.after(33,self.tick)

if __name__=="__main__":
    p=argparse.ArgumentParser();p.add_argument("--url",default="http://127.0.0.1:8765");a=p.parse_args()
    if not a.url.startswith(("http://127.0.0.1:","http://localhost:")):p.error("只连接本机数据服务")
    root=tk.Tk();App(root,a.url.rstrip("/"));root.mainloop()
