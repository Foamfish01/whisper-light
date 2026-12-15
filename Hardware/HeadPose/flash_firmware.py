"""把课程固件烧录到 ESP32-C5（不需要 Arduino IDE、不需要 ESP-IDF 命令行）。

用法（在 vr_imu 目录下）：
    .venv\\Scripts\\python.exe flash_firmware.py              # 先列串口，再让你输入
    .venv\\Scripts\\python.exe flash_firmware.py --list       # 只列串口
    .venv\\Scripts\\python.exe flash_firmware.py --port COM11 # 直接烧

镜像文件：firmware/sensair_usb_imu_merged.bin（已按 0x2000/0x8000/0x10000 合并好，
从 0x0 一次写入即可）。若它不存在，会退回用 build/ 里分开的三个 bin。
"""
import argparse
import pathlib
import subprocess
import sys

HERE = pathlib.Path(__file__).resolve().parent
MERGED = HERE / "firmware" / "sensair_usb_imu_merged.bin"
BUILD = HERE / "firmware" / "build"
PARTS = [
    ("0x2000", BUILD / "bootloader" / "bootloader.bin"),
    ("0x8000", BUILD / "partition_table" / "partition-table.bin"),
    ("0x10000", BUILD / "sensair_usb_imu.bin"),
]


def list_ports():
    from serial.tools import list_ports as lp
    ports = list(lp.comports())
    if not ports:
        print("没有检测到任何串口。")
        return []
    for p in ports:
        vid_pid = f"{p.vid:04X}:{p.pid:04X}" if p.vid and p.pid else "----:----"
        flag = "  <== Espressif" if p.vid == 0x303A else ""
        print(f"  {p.device}  VID:PID={vid_pid}  {p.description}{flag}")
    return ports


def espressif_ports():
    from serial.tools import list_ports as lp
    return [p.device for p in lp.comports() if p.vid == 0x303A]


def flash(port):
    if MERGED.exists():
        args = ["write-flash", "0x0", str(MERGED)]
        what = f"{MERGED.name} @0x0"
    else:
        missing = [str(p) for _, p in PARTS if not p.exists()]
        if missing:
            print("[错误] 找不到可烧写的镜像：")
            for m in missing + [str(MERGED)]:
                print("       ", m)
            print("      请在 ESP-IDF 终端里进入 firmware/ 执行：idf.py build")
            return 2
        args = ["write-flash"]
        for addr, path in PARTS:
            args += [addr, str(path)]
        what = "bootloader + partition-table + app（分开写）"

    cmd = [sys.executable, "-m", "esptool", "--chip", "esp32c5",
           "--port", port, "--baud", "460800",
           "--before", "default-reset", "--after", "hard-reset"] + args
    print(f"\n=== 烧录到 {port} ===\n镜像：{what}\n")
    print(" ".join(cmd), "\n")
    rc = subprocess.call(cmd)
    if rc == 0:
        print("\n[完成] 固件已写入。请拔插一次 USB，然后运行 start_3d_viewer.cmd")
    else:
        print("\n[失败] 常见原因：")
        print("  1. 串口被别的程序占用（串口助手、Mu、Thonny、另一个 viewer_3d.py）")
        print("  2. USB 线只供电不传数据")
        print("  3. 没有进入下载模式：按住 BOOT 键再插 USB / 再上电，然后重跑本脚本")
        print("  4. 端口填错：先跑本脚本加 --list")
    return rc


def main():
    ap = argparse.ArgumentParser(description="烧录 ESP32-C5 课程固件")
    ap.add_argument("--port", help="串口，例如 COM11")
    ap.add_argument("--list", action="store_true", help="只列出串口")
    ap.add_argument("--yes", action="store_true", help="端口来自自动识别时不再确认")
    a = ap.parse_args()

    if a.list:
        list_ports()
        return 0

    port = a.port
    if not port:
        print("=== 当前串口 ===")
        list_ports()
        guess = espressif_ports()
        if len(guess) == 1:
            port = guess[0]
            print(f"\n自动识别到 Espressif 设备：{port}")
            if not a.yes:
                ans = input(f"烧录到 {port}？直接回车确认，输入其它端口号可覆盖：").strip()
                port = ans or port
        else:
            port = input("请输入串口（例如 COM11）：").strip()
    if not port:
        print("[错误] 没有输入串口。")
        return 1
    return flash(port)


if __name__ == "__main__":
    sys.exit(main())
