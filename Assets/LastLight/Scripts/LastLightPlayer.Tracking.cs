using System;
using System.IO;
using System.Threading;
using UnityEngine;
using Process = System.Diagnostics.Process;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        // Keep samples off the render thread. A slow frame must not produce
        // a queue of old turns, even when a scene or a menu is loading.
        private sealed class PoseFeed
        {
            private static readonly object SessionGate = new object();
            private readonly object sync = new object();
            private Process child;
            private volatile bool closing;
            private string newest;
            private long received;
            internal volatile string Failure;
            private readonly string endpoint;
            internal PoseFeed(string url)
            {
                endpoint = url;
                new Thread(Run) { IsBackground = true, Name = "Light head pose" }.Start();
            }

            internal void Stop(bool waitForCamera)
            {
                closing = true;
                lock (sync)
                {
                    if (child == null) return;
                    try
                    {
                        if (waitForCamera)
                        {
                            child.StandardInput.BaseStream.WriteByte((byte)'C');
                            child.StandardInput.BaseStream.Flush();
                        }
                        child.StandardInput.Close();
                    }
                    catch (IOException) { }
                    catch (InvalidOperationException) { }
                }
            }

            private void Publish(string line)
            {
                lock (sync) { newest = line; received = Stopwatch.GetTimestamp(); }
            }

            internal string Take(out float elapsedMs)
            {
                lock (sync)
                {
                    elapsedMs = 1000f * (Stopwatch.GetTimestamp() - received) / Stopwatch.Frequency;
                    string result = newest;
                    newest = null;
                    return result;
                }
            }

            private void Run()
            {
                lock (SessionGate)
                {
                    if (closing) return;
                    try
                    {
                        if (endpoint != DefaultPoseUrl) { ReadExisting(); return; }
                        string root = Environment.GetEnvironmentVariable("WHISPER_LIGHT_POSE_BRIDGE");
                        if (string.IsNullOrWhiteSpace(root)) root = @"D:\LXB-challenge\vr_imu";
                        if (!Path.IsPathRooted(root)) { Failure = "头姿桥需要绝对路径"; return; }
                        var info = new System.Diagnostics.ProcessStartInfo
                        {
                            WorkingDirectory = root,
                            FileName = Path.Combine(root, @".venv\Scripts\python.exe"),
                            Arguments = "-B viewer_3d.py --no-browser --no-record --unity-stdin --unity-stream",
                            UseShellExecute = false, CreateNoWindow = true,
                            RedirectStandardInput = true, RedirectStandardOutput = true
                        };
                        if (!File.Exists(info.FileName) || !File.Exists(Path.Combine(root, "viewer_3d.py")))
                        { Failure = "未安装头姿服务"; return; }
                        using (var process = Process.Start(info))
                        {
                            if (process == null) { Failure = "头姿服务未启动"; return; }
                            lock (sync)
                            {
                                child = process;
                                if (closing) process.StandardInput.Close();
                            }
                            try
                            {
                                string hello = process.StandardOutput.ReadLine();
                                if (hello == "LXB_READY")
                                {
                                    while (!closing)
                                    {
                                        string line = process.StandardOutput.ReadLine();
                                        if (line == null) break;
                                        Publish(line);
                                    }
                                }
                                else if (hello == "LXB_EXISTING") ReadExisting();
                                if (!closing) Failure = "头姿服务已退出";
                            }
                            finally
                            {
                                Stop(false);
                                lock (sync) child = null;
                                process.WaitForExit(13000);
                            }
                        }
                    }
                    catch (Exception e) { Failure = "头姿服务不可用 " + e.GetType().Name; }
                }
            }

            // A manually opened viewer owns its own port. Only read a local
            // stream in that case, and never close or reconfigure its device.
            private void ReadExisting()
            {
                if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) ||
                    uri.Scheme != "http" || uri.Host != "127.0.0.1")
                { Failure = "姿态地址无效"; return; }
                string url = endpoint == DefaultPoseUrl ? endpoint + "?compact=1" : endpoint;
                while (!closing)
                {
                    var request = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(url);
                    request.Proxy = null;
                    request.AllowAutoRedirect = false;
                    request.Timeout = request.ReadWriteTimeout = 1200;
                    var timer = Stopwatch.StartNew();
                    using (var response = request.GetResponse())
                    using (var reader = new StreamReader(response.GetResponseStream()))
                    {
                        string line = reader.ReadLine();
                        if (line != null && line.Length < 4096 && timer.ElapsedMilliseconds < 180) Publish(line);
                    }
                    Thread.Sleep(20);
                }
            }
        }

        private const string DefaultPoseUrl = "http://127.0.0.1:8765/api/state";
        private PoseFeed feed;
        private bool poseStandby, pairPending, resetOnSample;
        private float lastPoseAt;
        private string lastInputState;
        private static bool sessionStereo = true, desktopLaunch;
        private static TrackingTransfer transfer;

        // Reloading the same scene to go home must not cycle either USB device.
        private sealed class TrackingTransfer
        {
            internal PoseFeed Feed;
            internal GestureSource Camera;
            internal bool Head, Standby, Pending, Gestures, Quiet, CameraAttempted;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            desktopLaunch = Array.Exists(Environment.GetCommandLineArgs(),
                arg => string.Equals(arg, "-wl-desktop", StringComparison.OrdinalIgnoreCase));
            sessionStereo = !desktopLaunch;
            CloseTransfer();
        }

        private static void CloseTransfer()
        {
            if (transfer == null) return;
            transfer.Feed?.Stop(transfer.Camera != null && transfer.Camera.OwnsProvider);
            transfer.Camera?.Stop();
            transfer = null;
        }

        internal void KeepTrackingForTitle()
        {
            transfer = new TrackingTransfer { Feed=feed, Camera=gestureSource, Head=useHeadTracking,
                Standby=poseStandby, Pending=pairPending, Gestures=gesturesEnabled, Quiet=quietCamera,
                CameraAttempted=cameraAttempted };
            feed = null;
            gestureSource = null;
            gesturesEnabled = pairPending = useHeadTracking = poseStandby = false;
        }

        private bool LiveHardwareAllowed => !Application.isBatchMode && poseUrl == DefaultPoseUrl;

        private void StartTracking()
        {
            if (transfer != null)
            {
                feed = transfer.Feed;
                gestureSource = transfer.Camera;
                useHeadTracking = transfer.Head;
                poseStandby = transfer.Standby;
                pairPending = transfer.Pending;
                gesturesEnabled = transfer.Gestures;
                quietCamera = transfer.Quiet;
                cameraAttempted = transfer.CameraAttempted;
                if (poseStandby) SetInputState("体感已暂停");
                lastCapture = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                transfer = null;
                return;
            }
            // Desktop mode starts without a bridge. Explicit F2 / F4 still works.
            if (!desktopLaunch) BeginHeadInput();
        }

        private void BeginHeadInput()
        {
            useHeadTracking = true;
            poseStandby = false;
            if (!cameraAttempted && !gesturesEnabled) pairPending = LiveHardwareAllowed;
            if (feed != null && feed.Failure != null) { feed.Stop(false); feed = null; }
            poseValid = false;
            if (feed == null && (LiveHardwareAllowed || poseUrl != DefaultPoseUrl))
                feed = new PoseFeed(poseUrl);
            SetInputState("正在检测 ESP32");
        }

        private void EndHeadInput(bool waitForCamera = false)
        {
            poseStandby = pairPending = useHeadTracking = poseValid = hadLivePose = false;
            feed?.Stop(waitForCamera);
            feed = null;
            SetInputState("头姿未启用");
        }

        internal string PairAction => useHeadTracking ? "暂停体感" :
            poseStandby || GestureStandby ? "恢复体感" : "开启体感";

        internal void TogglePair()
        {
            if (useHeadTracking)
            {
                pairPending = false;
                poseStandby = true;
                useHeadTracking = poseValid = false;
                PauseGestureInput();
                CancelLanternCharge();
                SetInputState("体感已暂停");
                return;
            }
            bool resume = poseStandby;
            BeginHeadInput();
            pairPending = LiveHardwareAllowed && !gesturesEnabled && (!resume || GestureStandby || !cameraAttempted);
        }

        private void ReleaseInputs()
        {
            EndHeadInput(gestureSource != null && gestureSource.OwnsProvider);
            if (gesturesEnabled || gestureSource != null) SetGestureEnabled(false, true);
            cameraAttempted = false;
        }

        private void SetInputState(string status)
        {
            poseStatus = status;
            if (lastInputState == status) return;
            lastInputState = status;
            Debug.Log("[LightInput] " + status);
        }

        internal void RecenterView()
        {
            // Snap in this frame, including while paused or before the first
            // packet. Only the headset offset changes, never the avatar's yaw.
            resetOnSample = !poseValid;
            if (poseValid) poseOrigin = rawPose;
            relativePose = Quaternion.identity;
            pitch = shakeAmount = 0f;
            head.localRotation = Quaternion.identity;
            if (viewMotion) viewMotion.localRotation = Quaternion.identity;
            if (viewShake) viewShake.localRotation = Quaternion.identity;
        }

        private bool UpdateHeadPose(PoseState data)
        {
            if (data == null || data.mode != "live" || data.state != "streaming"
                || !(data.age_ms >= 0f && data.age_ms < 250f) || data.sample == null) return false;
            var q = data.sample.q;
            if (q == null || q.Length != 4) return false;
            var rotation = new Quaternion(-q[1], -q[3], -q[2], q[0]);
            float norm = Quaternion.Dot(rotation, rotation);
            if (!(norm > .25f && norm < 2.25f)) return false;
            rawPose = rotation.normalized;
            if (!hadLivePose || poseGeneration != data.generation || resetOnSample)
            {
                poseOrigin = rawPose;
                resetOnSample = false;
            }
            poseGeneration = data.generation;
            hadLivePose = true;
            lastPoseAt = Time.realtimeSinceStartup - data.age_ms * .001f;
            relativePose = Quaternion.Inverse(poseOrigin) * rawPose;
            return true;
        }

        private void PollTracking()
        {
            if (!useHeadTracking || feed == null) return;
            string json = feed.Take(out float elapsed);
            PoseState data = null;
            if (json != null && elapsed < 250f)
            {
                try { data = JsonUtility.FromJson<PoseState>(json); }
                catch (ArgumentException) { }
                if (data != null && data.age_ms >= 0f) data.age_ms += elapsed;
            }
            if (UpdateHeadPose(data))
            {
                poseValid = true;
                SetInputState("头姿在线");
                if (pairPending && Application.isFocused)
                {
                    pairPending = false;
                    if (!gesturesEnabled && LiveHardwareAllowed) SetGestureEnabled(true, true);
                }
                return;
            }
            // A missed frame should not freeze the view or stop the bridge.
            bool disconnected = data != null && (data.mode != "live" || data.state != "streaming");
            if (poseValid && !disconnected && Time.realtimeSinceStartup - lastPoseAt < .32f) return;
            if (poseValid)
            {
                ResetGesture(true);
                pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, head.localEulerAngles.x), -65f, 65f);
                poseValid = false;
                SetInputState("等待 ESP32");
            }
            if (feed.Failure != null) SetInputState(feed.Failure);
            else if (data != null)
            {
                if (data.state == "busy") SetInputState("ESP32 串口被占用");
                else if (data.mode != "live") SetInputState("未接入实时头姿");
                else if (data.state == "ambiguous") SetInputState("检测到多个 ESP32");
                else if (data.state == "fault" || data.state == "enumeration_error") SetInputState("ESP32 通信异常");
                else if (data.state == "absent") SetInputState("等待 ESP32");
                else if (data.state == "stale" || data.state == "waiting") SetInputState("正在等待姿态数据");
                else if (data.state != "streaming") SetInputState("正在检测 ESP32");
            }
        }
    }
}
