using System;
using System.IO;
using System.Threading;
using System.Runtime.InteropServices;
using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        private enum HandPose : uint { Missing, Fist, Open, Transition }
        private const int GestureTimeoutMs = 350;
        private const int FistConfirmMs = 100;
        private const int PalmConfirmMs = 60;
        private bool gesturesEnabled, gesturePadHeld, gestureOnline;
        private float gestureDown = -1f;
        private long lastCapture, poseSince, fistSince, lastFist;
        private uint handGeneration;
        private HandPose candidatePose;
        private bool waitForRelax;
        private GestureSource gestureSource;

        internal bool GestureEnabled => gesturesEnabled;
        internal bool GestureStandby => gestureSource != null && !gesturesEnabled;
        internal bool GestureOnline => gestureOnline;
        internal bool HandInView => gestureOnline && candidatePose != HandPose.Missing;
        private bool announcedCamera;
        internal string InputHint
        {
            get
            {
                if (useHeadTracking && !poseValid) return poseStatus;
                if (!gesturesEnabled) return null;
                if (!gestureOnline && !announcedCamera) return "正在连接外接相机";
                if (!HoldingLantern) return "主手或副手装备提灯";
                return null;
            }
        }

        private const string GestureFrameVariable = "WHISPER_LIGHT_GESTURE_FRAME";

        private void UpdateGestureSwitch(bool playing)
        {
            bool up = Input.GetAxisRaw("LLGestureY") > .55f;
            bool pressed = up && !gesturePadHeld;
            gesturePadHeld = up;
            if (playing && (pressed || Input.GetKeyDown(KeyCode.H)))
            {
                if (pairPending) { pairPending = false; SetProgressNotice("已取消相机启动"); }
                else if (!gesturesEnabled && useHeadTracking && !poseValid) pairPending = true;
                else SetGestureEnabled(!gesturesEnabled);
            }
        }

        private void PauseGestureInput()
        {
            gesturesEnabled = announcedCamera = gestureOnline = false;
            ResetGesture(false);
            lastCapture = 0;
            gestureSource?.Suspend(true);
        }

        private void SetGestureEnabled(bool enabled)
        {
            gesturesEnabled = enabled;
            announcedCamera = false;
            gestureOnline = false;
            ResetGesture(false);
            if (!enabled)
            {
                gestureSource?.Stop();
                gestureSource = null;
            }
            lastCapture = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            SetProgressNotice(enabled ? "正在连接外接相机" : "手势施法已关闭");
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            if (enabled && gestureSource != null)
            {
                gestureSource.Suspend(false);
                return;
            }
            if (enabled)
            {
                string frame = Environment.GetEnvironmentVariable(GestureFrameVariable);
                if (string.IsNullOrWhiteSpace(frame) || !Path.IsPathRooted(frame))
                {
                    gesturesEnabled = false;
                    SetProgressNotice("请先配置手势桥接程序");
                    return;
                }
                gestureSource = new GestureSource(frame, false);
                gestureSource.Start();
            }
#endif
        }

        // All disk and scheduler access stays off Unity's rendering thread.
        private sealed class GestureSource
        {
            private static readonly object CameraSession = new object();
            private readonly object sync = new object();
            private readonly string path;
            private readonly bool manageCamera;
            private volatile bool stopping;
            private volatile bool suspended;
            private int pauseVersion;
            private IntPtr pauseEvent;
            private const string PauseSignal = @"Local\LXB.Gesture.Pause.v3";
            internal volatile bool Failed, OwnsProvider;
            internal volatile string Reason;
            private const string Active = @"Local\LXB.Gesture.Active.v2";
            private const string Owner = @"Local\LXB.Gesture.Unity.v2";

            [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
            private static extern IntPtr CreateEventW(IntPtr attributes, bool manual, bool initial, string name);
            [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
            private static extern IntPtr OpenEventW(uint access, bool inherit, string name);
            [DllImport("kernel32.dll")] private static extern bool SetEvent(IntPtr handle);
            [DllImport("kernel32.dll")] private static extern bool ResetEvent(IntPtr handle);
            [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);

            private static bool ProviderRunning()
            {
                var handle = OpenEventW(0x00100000, false, Active);
                if (handle == IntPtr.Zero) return Marshal.GetLastWin32Error() == 5;
                CloseHandle(handle);
                return true;
            }
            private long captured;
            private uint pose, generation;

            internal GestureSource(string path, bool manageCamera)
            {
                this.path = path;
                this.manageCamera = manageCamera;
            }

            internal void Start()
            {
                new Thread(ReadLoop) { Name = "Light gesture input", IsBackground = true }.Start();
            }

            internal void Stop() => stopping = true;

            internal void Suspend(bool value)
            {
                lock (sync)
                {
                    suspended = value;
                    captured = 0;
                    pose = generation = 0;
                    Interlocked.Increment(ref pauseVersion);
                    if (pauseEvent != IntPtr.Zero && !(value ? SetEvent(pauseEvent) : ResetEvent(pauseEvent)))
                    {
                        Reason = "相机暂停信号异常，已停止";
                        Failed = stopping = true;
                    }
                }
            }

            internal void Latest(out long time, out uint value, out uint epoch)
            {
                lock (sync)
                {
                    time = captured;
                    value = pose;
                    epoch = generation;
                }
            }

            private static bool StartProvider()
            {
                var info = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = Path.Combine(Environment.SystemDirectory, "schtasks.exe"),
                    Arguments = "/Run /TN \"LXB External USB Camera\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                try
                {
                    using (var command = System.Diagnostics.Process.Start(info))
                        return command != null && command.WaitForExit(4000) && command.ExitCode == 0;
                }
                catch (Exception error) when (error is System.ComponentModel.Win32Exception || error is InvalidOperationException)
                {
                    return false;
                }
            }

            private void ReadLoop()
            {
                // Serialize off/on so an earlier stop cannot close a newly started camera.
                lock (CameraSession)
                {
                    if (stopping) return;
                    IntPtr owner = IntPtr.Zero;
                    bool attached = false;
                    bool started = false;
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    FileStream stream = null;
                    var frame = new byte[24];
                    long lastFresh = -1, nextCheck = 0, freshSince = 0;
                    int observedVersion = 0;
                    try
                    {
                        if (manageCamera)
                        {
                            lock (sync)
                            {
                                pauseEvent = CreateEventW(IntPtr.Zero, true, suspended, PauseSignal);
                                if (pauseEvent == IntPtr.Zero || Marshal.GetLastWin32Error() == 183)
                                {
                                    Reason = "已有手势会话，请等待退出";
                                    Failed = true;
                                    return;
                                }
                            }
                            // A standalone session belongs to its launcher. Never end it from the game.
                            attached = ProviderRunning();
                            if (!attached)
                            {
                                owner = CreateEventW(IntPtr.Zero, true, false, Owner);
                                if (owner == IntPtr.Zero || Marshal.GetLastWin32Error() == 183)
                                {
                                    if (owner != IntPtr.Zero) CloseHandle(owner);
                                    owner = IntPtr.Zero;
                                    Failed = true;
                                    return;
                                }
                                if (stopping) return;
                                OwnsProvider = started = StartProvider();
                                if (!started) { Reason = "相机任务启动失败，请检查授权"; Failed = true; return; }
                            }
                        }
                        while (!stopping)
                        {
                            int version = Volatile.Read(ref pauseVersion);
                            if (observedVersion != version)
                            {
                                observedVersion = version;
                                lastFresh = -1;
                                freshSince = clock.ElapsedMilliseconds;
                            }
                            if (suspended)
                            {
                                if (manageCamera && clock.ElapsedMilliseconds >= nextCheck)
                                {
                                    nextCheck = clock.ElapsedMilliseconds + 250;
                                    bool active = ProviderRunning();
                                    if (!active && (attached || clock.ElapsedMilliseconds > 6000))
                                    {
                                        Failed = true;
                                        return;
                                    }
                                    attached |= active;
                                }
                                Thread.Sleep(30);
                                continue;
                            }
                            long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                            try
                            {
                                if (stream == null && File.Exists(path))
                                    stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                                        FileShare.ReadWrite | FileShare.Delete, 1);
                                if (stream != null)
                                {
                                    stream.Position = 0;
                                    if (stream.Read(frame, 0, frame.Length) == frame.Length)
                                    {
                                        long stamp = BitConverter.ToInt64(frame, 0);
                                        if (stamp > 0 && stamp == BitConverter.ToInt64(frame, 16)
                                            && stamp != captured && stamp <= now && now - stamp <= GestureTimeoutMs)
                                        {
                                            lock (sync)
                                            {
                                                if (suspended || version != pauseVersion) continue;
                                                lastFresh = clock.ElapsedMilliseconds;
                                                captured = stamp;
                                                pose = BitConverter.ToUInt32(frame, 8);
                                                generation = BitConverter.ToUInt32(frame, 12);
                                            }
                                        }
                                    }
                                }
                            }
                            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
                            {
                                stream?.Dispose();
                                stream = null;
                            }

                            if (manageCamera && clock.ElapsedMilliseconds >= nextCheck)
                            {
                                long elapsed = clock.ElapsedMilliseconds;
                                nextCheck = elapsed + 200;
                                bool running = ProviderRunning();
                                if ((attached && !running) || (!running && elapsed > 6000) ||
                                    (lastFresh < 0 ? elapsed - freshSince > 30000 : elapsed - lastFresh > 2000))
                                {
                                    Failed = true;
                                    return;
                                }
                                attached |= running;
                            }
                            Thread.Sleep(stream == null ? 80 : 20);
                        }
                    }
                    finally
                    {
                        stream?.Dispose();
                        if (owner != IntPtr.Zero)
                        {
                            // Keep the signal alive until the provider finishes native teardown.
                            SetEvent(owner);
                            if (started)
                            {
                                var shutdown = System.Diagnostics.Stopwatch.StartNew();
                                while (shutdown.ElapsedMilliseconds < 11000)
                                {
                                    bool active = ProviderRunning();
                                    if (!active && attached) break;
                                    attached |= active;
                                    Thread.Sleep(40);
                                }
                            }
                            CloseHandle(owner);
                        }
                        lock (sync)
                        {
                            if (pauseEvent != IntPtr.Zero) CloseHandle(pauseEvent);
                            pauseEvent = IntPtr.Zero;
                        }
                    }
                }
            }
        }

        private void ResetGesture(bool requireRelax)
        {
            if (gestureDown >= 0f) UpdateChargeAudio(0f);
            gestureDown = -1f;
            candidatePose = HandPose.Missing;
            waitForRelax = requireRelax;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) { pairPending = false; CancelLanternCharge(); }
        }

        private void PollGesture()
        {
            if (!gesturesEnabled) return;
            long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            if (now - lastCapture > GestureTimeoutMs || now < lastCapture)
            {
                if (gestureOnline) ResetGesture(waitForRelax);
                gestureOnline = false;
                if (now < lastCapture) lastCapture = 0;
            }
            if (gestureSource == null) return;
            if (gestureSource.Failed)
            {
                string reason = gestureSource.Reason;
                SetGestureEnabled(false);
                SetProgressNotice(reason ?? "相机中断，请检查外接 USB 连接");
                return;
            }
            gestureSource.Latest(out long captured, out uint pose, out uint generation);
            HandleGestureFrame(captured, pose, generation, now);
            if (gestureOnline && !announcedCamera)
            {
                announcedCamera = true;
#if UNITY_EDITOR
                Debug.Log("[LightInput] camera online");
#endif
                SetProgressNotice(!HoldingLantern ? "主手或副手装备提灯" :
                    poseValid ? "头姿与手势已就绪" : "相机已就绪");
            }
        }

        private void HandleGestureFrame(long captured, uint value, uint generation, long now)
        {
            if (!gesturesEnabled || captured <= lastCapture || captured > now || now - captured > GestureTimeoutMs)
                return;

            bool continuous = generation == handGeneration && captured - lastCapture <= GestureTimeoutMs;
            if (!continuous)
                ResetGesture(waitForRelax && generation == handGeneration);
            handGeneration = generation;
            lastCapture = captured;
            gestureOnline = continuous;
            var pose = (HandPose)value;
            if (pose == HandPose.Missing || value > (uint)HandPose.Transition)
            {
                ResetGesture(false);
                return;
            }
            if (paused || !HoldingLantern || keyLightDown >= 0f || padLightDown >= 0f)
            {
                ResetGesture(true);
                return;
            }

            if (gestureDown >= 0f && captured - lastFist > GestureTimeoutMs)
                ResetGesture(true);
            if (candidatePose != pose)
            {
                candidatePose = pose;
                poseSince = captured;
            }
            if (pose == HandPose.Fist)
            {
                if (waitForRelax) return;
                lastFist = captured;
                if (gestureDown < 0f && captured - poseSince >= FistConfirmMs)
                {
                    fistSince = poseSince;
                    gestureDown = Time.unscaledTime - (captured - fistSince) * .001f;
                    gestureDown = Mathf.Max(0f, gestureDown);
                }
                return;
            }
            if (pose != HandPose.Open || captured - poseSince < PalmConfirmMs) return;
            bool release = gestureDown >= 0f;
            bool charged = (poseSince - fistSince) * .001f >= ChargeSeconds;
            ResetGesture(false);
            if (release && CastLanternBolt(charged))
            {
#if UNITY_EDITOR
                Debug.Log($"[LightInput] cast: pose={poseValid} focus={Application.isFocused} charged={charged} aimDelta={Vector3.Angle(Vector3.forward, head.localRotation * Vector3.forward):F1} energy={LightEnergy:F0}");
#endif
            }
        }
    }
}
