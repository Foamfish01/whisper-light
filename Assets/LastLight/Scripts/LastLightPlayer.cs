using System.Collections;
using UnityEngine;
using UnityEngine.Networking;
using PostProcessing = UnityEngine.Rendering.PostProcessing;

namespace LastLight
{
    [RequireComponent(typeof(CharacterController))]
    public sealed partial class LastLightPlayer : MonoBehaviour
    {
        public Transform head;
        public Camera view;
        public Transform respawnPoint;
        public bool lanternFog;
        [Min(1f)] public float fallResetDistance = 10f;
        public string objective = "修复木桥，点亮林地灯塔";
        public string introduction = "欢迎来到雾谷 · 先在营地周围收集木料";
        public string respawnMessage = "已返回营地 · 收集木料修桥，或从西侧石滩绕行";
        public bool towerLit;
        public bool useHeadTracking;
        public bool stereo;
        [SerializeField, Range(0f, 100f)] private float health = 100f;
        [SerializeField, Range(0f, 100f)] private float lightEnergy = 100f;
        public float Health { get => health; set => health = Mathf.Clamp(value, 0f, 100f); }
        public float LightEnergy { get => lightEnergy; set => lightEnergy = Mathf.Clamp(value, 0f, LightCapacity); }
        public string poseUrl = "http://127.0.0.1:8765/api/state";
        public string poseStatus = "头姿未启用";
        private CharacterController controller;
        private LastLightObject target;
        private float pitch;
        private bool paused;
        private string message;
        private float messageUntil;
        private Quaternion poseOrigin = Quaternion.identity;
        private Quaternion rawPose = Quaternion.identity;
        private Quaternion relativePose = Quaternion.identity;
        private bool poseValid;
        private bool hadLivePose;
        private int poseGeneration;
        private Camera rightEye;
        private PostProcessing.PostProcessVolume motionBlurVolume;
        private PostProcessing.MotionBlur motionBlur;
        private LastLightInterface ui;
        private LastLightHeldItem heldItem;
        private LastLightHeldItem offhandItem;
        private Transform viewMotion;
        private Transform viewShake;
        private LastLightForestAudio forestAudio;
        private readonly RaycastHit[] aimHits = new RaycastHit[8];
        private float stepPhase;
        private float stepAmplitude;
        private const float AttackInterval = .34f;
        private float lastAttack = -1f;
        private float lastAttackViewAt = -1f;
        private bool attackTriggerHeld;
        private bool interactTriggerHeld;
        private bool attackAxisAvailable = true;
        private bool interactAxisAvailable = true;
        private bool stickSprinting;
        internal LastLightInventory Inventory { get; } = new LastLightInventory();
        internal string Interaction => target && !target.completed ? target.Prompt() : "";
        /// <summary>Object under the crosshair this frame, or null. Read by interaction halos.</summary>
        internal LastLightObject AimTarget => target;
        internal string Message => Time.unscaledTime < messageUntil ? message : "";
        private Vector3 initialPosition;
        internal Vector3 ClearAreaCenter => respawnPoint ? respawnPoint.position : initialPosition;
        internal Vector4 MainLantern => FogLight(heldItem);
        internal Vector4 OffhandLantern => FogLight(offhandItem);
        internal Vector2 LanternGlow => new Vector2(heldItem?.Glow ?? 0f, offhandItem?.Glow ?? 0f);
        internal float AttackPulse
        {
            get
            {
                float progress = (Time.unscaledTime - lastAttackViewAt) / AttackInterval;
                float swing = progress >= 0f && progress < 1f ? Mathf.Sin(progress * Mathf.PI) : 0f;
                return Mathf.Max(0f, swing - strikeRecoil * .34f);
            }
        }

        // Viewer sends a right-handed Z-up quaternion in w,x,y,z order.
        [System.Serializable] private class PoseSample
        { public float[] q; public bool calibrated; }
        [System.Serializable] private class PoseState
        { public string mode, state; public float age_ms; public int generation; public PoseSample sample; }

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            standingHeight = controller.height;
            standingCenter = controller.center;
            standingHeadY = head.localPosition.y;
            initialPosition = transform.position;
            message = introduction;
            messageUntil = Time.unscaledTime + 9;
            ui = gameObject.AddComponent<LastLightInterface>();
            ui.Initialize(this);
            StartCoroutine(ReadPose());
        }

        private void Start()
        {
            viewMotion = new GameObject("View motion").transform;
            viewMotion.SetParent(head, false);
            viewShake = new GameObject("View impact").transform;
            viewShake.SetParent(viewMotion, false);
            view.transform.SetParent(viewShake, false);
            RegisterSceneLamps();
            InstallTowerBase();
            InstallForestEncounter();
            InstallLakeTower();
            InstallTrailGathering();
            InstallTrailShed();
            InstallForestLife();
            InstallShorePier();
            InstallShoreAngler();
            InstallForestEcology();
            InstallExploration();
            InstallHavens();
            InstallWindowPost();
            if (Terrain.activeTerrain) forestAudio = new LastLightForestAudio(transform, Terrain.activeTerrain);
            PrepareProgress();
            heldItem = new LastLightHeldItem(viewShake);
            offhandItem = new LastLightHeldItem(viewShake, true);
            AddFog(view);
            InstallMotionBlur();
            SetStereo(stereo);
            if (TowerStorageAvailable()) ui.OpenStartMenu();
        }

        private void LateUpdate()
        {
            Supply main = Inventory.MainHand, offhand = Inventory.Offhand;
            heldItem?.Equip(main);
            offhandItem?.Equip(offhand);
            heldItem?.Sway(stepPhase, stepAmplitude, stereo, AttackPulse);
            offhandItem?.Sway(stepPhase, stepAmplitude, stereo);
            float brightness = ui.Options.LanternBrightness;
            float dt = Time.unscaledDeltaTime;
            float charge = LanternCharge;
            var castingHand = main == Supply.Lantern ? heldItem : offhandItem;
            castingHand?.CastMotion(charge, Time.time - shotAt, shotCharged);
            heldItem?.UpdateLight(brightness, dt, castingHand == heldItem ? charge : 0f);
            offhandItem?.UpdateLight(brightness, dt, castingHand == offhandItem ? charge : 0f);
            UpdateChargeAudio(charge);
            ApplyShake(dt);
            TickWindowPost();
            UpdateBoltVisual();
            forestAudio?.Tick(head.position, !paused, CombatRecent, dt);
            TickExploration();
            RefreshVisibility();
            AutosaveProgress();
        }

        private static Vector4 FogLight(LastLightHeldItem item)
        {
            if (item == null || item.FogRadius < 0.1f) return Vector4.zero;
            Vector3 pos = item.LightPosition;
            return new Vector4(pos.x, pos.y, pos.z, item.FogRadius);
        }

        private void AddFog(Camera camera)
        {
            if (lanternFog) camera.gameObject.AddComponent<LastLightFog>().Initialize(this);
            camera.gameObject.AddComponent<LastLightDamageView>().enabled = false;
            camera.gameObject.AddComponent<LastLightMenuBlur>().enabled = paused;
            camera.gameObject.AddComponent<LastLightOutlineView>().Initialize(this);
        }

        private void Update()
        {
            UpdateHitstop();
            if (GestureStandby && gestureSource.Failed)
            {
                SetGestureEnabled(false);
                SetProgressNotice("相机连接已中断");
            }
            if (MonitoringPose && hadLivePose && Time.realtimeSinceStartup - lastPoseAt > .5f)
                FailHeadInput("头姿超时，体感已暂停");
            if (Input.GetKeyDown(KeyCode.F2))
            {
                if (useHeadTracking) { EndHeadInput(); SetProgressNotice("头姿已关闭"); }
                else BeginHeadInput();
            }
            if (Input.GetKeyDown(KeyCode.F3)) SetStereo(!stereo);
            if (Input.GetKeyDown(KeyCode.Home) || Input.GetKeyDown(KeyCode.JoystickButton6))
                RecenterView();
            bool attackPressed = ReadTriggerPressed("LLAttack", ref attackAxisAvailable, ref attackTriggerHeld);
            bool interactPressed = ReadTriggerPressed("LLInteract", ref interactAxisAvailable, ref interactTriggerHeld);
            bool crossing = InPassage;
            if (crossing)
            {
                // Do not freeze head orientation or animate the camera during a fade.
                if (useHeadTracking && poseValid)
                    head.localRotation = Quaternion.Slerp(head.localRotation,relativePose,1-Mathf.Exp(-25*Time.unscaledDeltaTime));
                AdvancePassage(Time.unscaledTime);
            }
            bool blocked = crossing || ui.HandleInput() || paused;
            if (Application.isFocused && Input.GetKeyDown(KeyCode.F4) &&
                (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)))
            {
                ReleaseInputs();
                SetProgressNotice("正在关闭体感连接");
            }
            else if (!blocked && Application.isFocused && Input.GetKeyDown(KeyCode.F4)) TogglePair();
            else UpdateGestureSwitch(!blocked && Application.isFocused);
            if (blocked) return;

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            ApplyHorizontalLook(Input.GetAxisRaw("LLLookX"), Input.GetAxis("Mouse X"), Time.deltaTime);
            if (useHeadTracking && poseValid)
                head.localRotation = Quaternion.Slerp(head.localRotation, relativePose, 1 - Mathf.Exp(-25 * Time.unscaledDeltaTime));
            else if (!useHeadTracking)
            {
                float lookDelta = -Input.GetAxis("Mouse Y") * 2 + Input.GetAxisRaw("LLLookY") * 75 * Time.deltaTime;
                pitch = Mathf.Clamp(pitch + lookDelta * ui.Options.Look, -65, 65);
                head.localRotation = Quaternion.Euler(pitch, 0, 0);
            }

            var stickMove = new Vector2(Input.GetAxisRaw("LLMoveX"), -Input.GetAxisRaw("LLMoveY"));
            var keyboardMove = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            Vector2 move = Vector2.ClampMagnitude(keyboardMove + stickMove, 1f);
            const KeyCode controllerJump = KeyCode.JoystickButton8; // ML maps to left stick click (L3) in XInput.
            bool jumpPressed = Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(controllerJump);
            bool jumpHeld = Input.GetKey(KeyCode.Space) || Input.GetKey(controllerJump);
            bool crouchHeld = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)
                || Input.GetKey(KeyCode.JoystickButton9); // MR maps to right stick click (R3) in XInput.
            bool sprintHeld = UpdateStickSprint(stickMove, crouchHeld) || Input.GetKey(KeyCode.R);
            MovePlayer(move, jumpPressed, jumpHeld, crouchHeld, sprintHeld, Time.deltaTime);
            if (InPassage) return;
            RefreshForestEcology();
            if (transform.position.y < (respawnPoint ? respawnPoint.position.y - fallResetDistance : initialPosition.y - 2))
            {
                BeginPassage(true);
                return;
            }

            UpdateLanternCombat();
            if (paused) return;
            if (Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.JoystickButton1)) ActivateLightShield();
            HandleWorldActions(Input.GetKeyDown(KeyCode.F) || Input.GetKeyDown(KeyCode.JoystickButton0) || interactPressed,
                Input.GetMouseButtonDown(0) || attackPressed, Input.GetMouseButtonDown(1));
        }

        private void ApplyHorizontalLook(float stick, float mouse, float deltaTime)
        {
            const float stickDegreesPerSecond = 95f;
            float yaw = (stick * stickDegreesPerSecond * deltaTime + mouse * 2f) * ui.Options.Look;
            transform.Rotate(0f, yaw, 0f);
        }

        private bool UpdateStickSprint(Vector2 stick, bool crouchHeld)
        {
            float threshold = stickSprinting ? .90f : .96f;
            stickSprinting = !crouchHeld && stick.sqrMagnitude >= threshold * threshold;
            return stickSprinting;
        }

        private static bool ReadTriggerPressed(string axis, ref bool axisAvailable, ref bool held)
        {
            if (!axisAvailable) return false;
            try
            {
                bool down = Input.GetAxisRaw(axis) > .5f;
                bool pressed = down && !held;
                held = down;
                return pressed;
            }
            catch (System.ArgumentException)
            {
                axisAvailable = false;
                return false;
            }
        }

        private void HandleWorldActions(bool interact, bool attack, bool gatherOrBreak)
        {
            if ((interact || gatherOrBreak) && TryPlaceFromHand()) return;
            if (attack && TryStartPlunge()) return;
            attack = attack && !plunging && Time.time - lastAttack >= AttackInterval;
            if (attack)
            {
                lastAttack = Time.time;
                lastAttackViewAt = Time.unscaledTime;
            }
            // The eye sits below the top of the capsule, so a steep downward ray would hit the player
            // first and silently swallow the interaction. Take the nearest hit that is not our own body.
            float range = interact && guideLightLearned ? 18f : 3.2f;
            int count = Physics.RaycastNonAlloc(viewMotion.position, viewMotion.forward, aimHits, range, ~0,
                QueryTriggerInteraction.Ignore);
            RaycastHit hit = default;
            float nearest = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                if (aimHits[i].collider.transform.IsChildOf(transform)) continue;
                if (aimHits[i].distance >= nearest) continue;
                nearest = aimHits[i].distance;
                hit = aimHits[i];
            }
            if (nearest == float.MaxValue)
            {
                if (attack) PlayMiss();
                target = null;
                return;
            }

            if (hit.distance > 3.2f)
            {
                if (attack) PlayMiss();
                target = null;
                if (interact) TryGuideLight(hit);
                return;
            }

            target = hit.collider.GetComponentInParent<LastLightObject>();
            if ((interact || gatherOrBreak) && target && target.Use(this))
            {
                if (target.kind != ObjectKind.Bed && target.kind != ObjectKind.Storage)
                    RequestProgressSave();
                return;
            }
            if (interact) TryGuideLight(hit);
            if ((!attack && !gatherOrBreak) || !hit.collider) return;

            var actionTarget = hit.collider.GetComponentInParent<LastLightActionTarget>();
            if (attack)
            {
                if (hit.distance > 2.7f) PlayMiss();
                else if (actionTarget && actionTarget.isActiveAndEnabled)
                {
                    int beforeHit = meleeContacts;
                    actionTarget.Attack(BuildStrike(hit.point, hit.normal, false));
                    if (meleeContacts == beforeHit) PlaySurfaceContact(hit);
                }
                else PlaySurfaceContact(hit);
            }
            if (gatherOrBreak && actionTarget && actionTarget.isActiveAndEnabled) actionTarget.GatherOrBreak(this);
        }

        private void ApplyWalkingMotion(float speed, float dt)
        {
            float weight = crouched ? .48f : 1f;
            float target = Mathf.Min(speed / WalkSpeed, 1.26f) * weight;
            stepAmplitude = Mathf.Lerp(stepAmplitude, target, 1f - Mathf.Exp(-(target > stepAmplitude ? 10f : 13f)*dt));
            // Footfall samples and the body share the same measured ground distance.
            if (speed > .01f)
                stepPhase = (leadFoot ? Mathf.PI : 0f) + Mathf.PI * (1f - strideRemaining / measuredStride);
            bool headset = stereo || useHeadTracking;
            float comfort = ui.Options.WalkBob * (headset ? .12f : 1f);
            float stride = Mathf.Sin(stepPhase - .34f);
            float down = .5f + .5f * Mathf.Cos(2f * (stepPhase - .34f));
            landingAge += dt;
            float settle = landingWeight * Mathf.Exp(-landingAge * 12f) * Mathf.Sin(landingAge * 23f);
            viewMotion.localPosition = new Vector3(stride*.022f*stepAmplitude,
                -(.029f*down + .010f*down*down)*stepAmplitude - settle*.068f,
                .009f*Mathf.Sin(2f*stepPhase)*stepAmplitude) * comfort;
            viewMotion.localRotation = headset ? Quaternion.identity :
                Quaternion.Euler(.18f*down*stepAmplitude + .62f*settle,0f,-stride*.33f*stepAmplitude) ;
            if (!headset) viewMotion.localRotation = Quaternion.SlerpUnclamped(Quaternion.identity, viewMotion.localRotation, comfort);
        }

        private void RecenterView()
        {
            if (useHeadTracking && !poseValid)
            {
                Notify("姿态尚未校准 · 保持眼镜静止");
                return;
            }
            poseOrigin = rawPose;
            relativePose = Quaternion.identity;
            pitch = 0f;
            Notify("视角已归中");
        }

        private bool UpdateHeadPose(PoseState data)
        {
            if (data == null || data.mode != "live" || data.state != "streaming"
                || !(data.age_ms >= 0f && data.age_ms < 250f)
                || data.sample == null || !data.sample.calibrated) return false;

            float[] q = data.sample.q;
            if (q == null || q.Length != 4) return false;

            // Service order is [w, x, y, z], right-handed with Z up.
            var rotation = new Quaternion(-q[1], -q[3], -q[2], q[0]);
            float norm = Quaternion.Dot(rotation, rotation);
            if (!(norm > .25f && norm < 2.25f)) return false;

            lastPoseAt = Time.realtimeSinceStartup;
            rawPose = rotation.normalized;
            if (!hadLivePose || poseGeneration != data.generation)
            {
                poseOrigin = rawPose;
                Notify("头姿已校准 · View / Home 归中");
            }
            poseGeneration = data.generation;
            hadLivePose = true;
            relativePose = Quaternion.Inverse(poseOrigin) * rawPose;
            return true;
        }

        private bool startPoseOnce, pairPending, poseStandby;
        private bool MonitoringPose => useHeadTracking || poseStandby;
        private static System.Diagnostics.Process retiringPose;
        private float poseDeadline, lastPoseAt, stableSince = -1f;
        private int poseRequest;
        private System.Diagnostics.Process poseChild;
        private const string DefaultPoseUrl = "http://127.0.0.1:8765/api/state";

        private void BeginHeadInput()
        {
            if (useHeadTracking) return;
            if (poseStandby)
            {
                poseStandby = false;
                useHeadTracking = true;
                if (startPoseOnce) poseDeadline = Time.realtimeSinceStartup + 25f;
                // Preserve the original calibrated origin. Wait for a fresh poll before casting.
                poseValid = false;
                return;
            }
            poseRequest++;
            useHeadTracking = true;
            poseValid = hadLivePose = false;
            stableSince = -1f;
            poseDeadline = Time.realtimeSinceStartup + 25f;
            startPoseOnce = poseUrl == DefaultPoseUrl;
            poseStatus = "头姿连接中";
            SetProgressNotice("保持眼镜静止，等待校准");
        }

        private void EndHeadInput()
        {
            poseRequest++;
            poseStandby = pairPending = useHeadTracking = startPoseOnce = poseValid = hadLivePose = false;
            poseStatus = "头姿未启用";
            stableSince = -1f;
            if (poseChild == null) return;
            try { poseChild.StandardInput.Close(); }
            catch (System.IO.IOException) { }
            catch (System.InvalidOperationException) { }
            retiringPose = poseChild;
            poseChild = null;
        }

        internal string PairAction => pairPending || (useHeadTracking && gesturesEnabled) ?
            "暂停体感" : poseStandby || GestureStandby ? "恢复体感" : "开启头姿与手势";

        internal void TogglePair()
        {
            if (pairPending || (useHeadTracking && gesturesEnabled))
            {
                pairPending = false;
                poseStandby = useHeadTracking;
                useHeadTracking = false;
                PauseGestureInput();
                SetProgressNotice(GestureStandby ? "体感已暂停 · 相机仍连接" : "体感已暂停");
#if UNITY_EDITOR
                Debug.Log("[LightInput] F4 pause");
#endif
                return;
            }
            bool resume = poseStandby || GestureStandby;
            BeginHeadInput();
            pairPending = true;
#if UNITY_EDITOR
            Debug.Log(resume ? "[LightInput] F4 resume" : "[LightInput] F4 start");
#endif
            SetProgressNotice(resume ? "正在恢复体感" : "眼镜朝前，静止约三秒");
        }

        private void ReleaseInputs()
        {
            // C tells our bridge to let the owned camera close first. The bridge
            // handles the bounded wait even if Unity is unloading its scripts.
            if (poseChild != null && gestureSource != null && gestureSource.OwnsProvider)
            {
                try
                {
                    var pipe = poseChild.StandardInput.BaseStream;
                    pipe.WriteByte((byte)'C');
                    pipe.Flush();
                }
                catch (System.IO.IOException) { }
                catch (System.InvalidOperationException) { }
            }
            EndHeadInput();
            if (gesturesEnabled || gestureSource != null) SetGestureEnabled(false);
        }

        private void FailHeadInput(string reason)
        {
            bool lost = useHeadTracking && hadLivePose;
            ReleaseInputs();
            CancelLanternCharge();
            if (lost) ui.PauseForTrackingLoss();
            SetProgressNotice(reason);
#if UNITY_EDITOR
            Debug.LogWarning("[LightInput] " + reason);
#endif
        }

        private bool LaunchPoseBridge()
        {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            // An explicit path opts in to launching a locally configured bridge.
            string root = System.Environment.GetEnvironmentVariable("WHISPER_LIGHT_POSE_BRIDGE");
            if (string.IsNullOrWhiteSpace(root) || !System.IO.Path.IsPathRooted(root)) return false;
            var info = new System.Diagnostics.ProcessStartInfo
            {
                WorkingDirectory = root,
                FileName = System.IO.Path.Combine(root, @".venv\Scripts\python.exe"),
                Arguments = "-B viewer_3d.py --no-browser --no-record --unity-stdin",
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true
            };
            try
            {
                if (!System.IO.File.Exists(info.FileName) ||
                    !System.IO.File.Exists(System.IO.Path.Combine(root, "viewer_3d.py"))) return false;
                poseChild = System.Diagnostics.Process.Start(info);
                return poseChild != null;
            }
            catch (System.Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is System.InvalidOperationException)
            {
                Debug.LogWarning("Could not start pose bridge: " + ex.Message);
            }
#endif
            return false;
        }

        private IEnumerator ReadPose()
        {
            var idle = new WaitForSecondsRealtime(.15f);
            var period = new WaitForSecondsRealtime(.025f);
            while (true)
            {
                if (!MonitoringPose || (poseStandby && startPoseOnce)) { yield return idle; continue; }
                int requestId = poseRequest;
                string endpoint = poseUrl == DefaultPoseUrl ? poseUrl + "?compact=1" : poseUrl;
                PoseState data = null;
                if (startPoseOnce && !hadLivePose)
                {
                    // Explicit release and F2 still shut down the process. Do not reuse
                    // an endpoint whose provider has not finished closing its serial port.
                    if (retiringPose != null)
                    {
                        float timeout = Time.realtimeSinceStartup + 13f;
                        while (retiringPose != null && !retiringPose.HasExited &&
                               Time.realtimeSinceStartup < timeout && requestId == poseRequest)
                            yield return null;
                        if (requestId != poseRequest || !useHeadTracking) continue;
                        if (retiringPose != null && !retiringPose.HasExited)
                        {
                            FailHeadInput("上次姿态服务尚未退出");
                            continue;
                        }
                        retiringPose?.Dispose();
                        retiringPose = null;
                    }
                    startPoseOnce = false;
                    if (!LaunchPoseBridge())
                    {
                        FailHeadInput("未找到姿态服务，请检查本机安装");
                        continue;
                    }
                    // Wait for the localhost bind. No failed HTTP request on cold start.
                    var ready = poseChild.StandardOutput.ReadLineAsync();
                    float until = Time.realtimeSinceStartup + 7f;
                    while (!ready.IsCompleted && requestId == poseRequest && Time.realtimeSinceStartup < until)
                        yield return null;
                    if (!MonitoringPose || requestId != poseRequest) continue;
                    if (!ready.IsCompleted || ready.IsFaulted || ready.IsCanceled ||
                        (ready.Result != "LXB_READY" && ready.Result != "LXB_EXISTING"))
                    {
                        FailHeadInput("姿态服务启动失败");
                        continue;
                    }
                    if (ready.Result == "LXB_EXISTING")
                    {
                        poseChild.Dispose();
                        poseChild = null;
                    }
                }
                float sent = Time.realtimeSinceStartup;
                using (UnityWebRequest request = UnityWebRequest.Get(endpoint))
                {
                    request.timeout = 2;
                    yield return request.SendWebRequest();
                    if (!MonitoringPose || requestId != poseRequest) continue;
                    if (request.result == UnityWebRequest.Result.Success)
                    {
                        try { data = JsonUtility.FromJson<PoseState>(request.downloadHandler.text); }
                        catch (System.ArgumentException) { }
                    }
                }
                float now = Time.realtimeSinceStartup;
                if (data != null && data.mode != "live")
                {
                    FailHeadInput("姿态端口被演示服务占用");
                    continue;
                }
                if (data != null && (data.state == "disconnected" || data.state == "error" || data.state == "stale"))
                {
                    FailHeadInput("头姿中断，请检查 ESP32 连接");
                    continue;
                }
                poseValid = now - sent < .35f && UpdateHeadPose(data);
                if (!poseValid)
                {
                    stableSince = -1f;
                    if (hadLivePose) FailHeadInput("头姿信号中断，体感已暂停");
                    else if (now > poseDeadline)
                        FailHeadInput(data == null ? "姿态服务无响应" : "校准未完成，请让眼镜保持静止");
                    else poseStatus = data == null ? "头姿连接中" : "眼镜朝前，保持静止";
                }
                else
                {
                    if (stableSince < 0f)
                    {
                        stableSince = now;
#if UNITY_EDITOR
                        Debug.Log("[LightInput] pose calibrated");
#endif
                        if (!poseStandby) SetProgressNotice(pairPending ? "头姿就绪，正在连接外接相机" : "头姿已校准");
                    }
                    poseStatus = "头姿在线";
                    if (pairPending && now - stableSince >= .6f && !paused)
                    {
                        pairPending = false;
                        if (!gesturesEnabled) SetGestureEnabled(true);
                    }
                }
                yield return poseStandby ? idle : period;
            }
        }

        private void InstallMotionBlur()
        {
            var layer = view.GetComponent<PostProcessing.PostProcessLayer>();
            if (!layer || layer.volumeLayer.value == 0) return;

            int layerIndex = 0;
            while ((layer.volumeLayer.value & (1 << layerIndex)) == 0) layerIndex++;
            motionBlur = ScriptableObject.CreateInstance<PostProcessing.MotionBlur>();
            motionBlur.shutterAngle.Override(135f);
            motionBlur.sampleCount.Override(8);
            motionBlurVolume = PostProcessing.PostProcessManager.instance.QuickVolume(layerIndex, 100f, motionBlur);
            motionBlurVolume.name = "Last Light motion blur";
            UpdateMotionBlur();
        }

        internal void UpdateMotionBlur()
        {
            if (motionBlur) motionBlur.enabled.Override(ui.Options.MotionBlur && !paused);
        }

        public void SetStereo(bool enabled)
        {
            stereo = enabled;
            if (enabled && !rightEye)
            {
                var eye = new GameObject("Right Eye");
                eye.SetActive(false);
                eye.transform.SetParent(viewShake ? viewShake : head, false);
                rightEye = eye.AddComponent<Camera>();
                rightEye.CopyFrom(view);
                eye.layer = view.gameObject.layer;
                var postProcess = view.GetComponent<PostProcessing.PostProcessLayer>();
                if (postProcess)
                {
                    var copy = eye.AddComponent(postProcess.GetType());
                    JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(postProcess), copy);
                }
                AddFog(rightEye);
            }
            view.rect = enabled ? new Rect(0, 0, 0.5f, 1) : new Rect(0, 0, 1, 1);
            view.transform.localPosition = enabled ? new Vector3(-0.032f, 0, 0) : Vector3.zero;
            if (rightEye)
            {
                rightEye.gameObject.SetActive(enabled);
                rightEye.rect = new Rect(0.5f, 0, 0.5f, 1);
                rightEye.transform.localPosition = new Vector3(0.032f, 0, 0);
            }
        }

        public void Notify(string value) { message = value; messageUntil = Time.unscaledTime + 5; }
        internal void SetPaused(bool value)
        {
            paused = value;
            if (value) { pairPending = false; CancelLanternCharge(); }
            if (view && view.TryGetComponent<LastLightMenuBlur>(out var blur)) blur.enabled = value;
            if (rightEye && rightEye.TryGetComponent<LastLightMenuBlur>(out var rightBlur)) rightBlur.enabled = value;
            UpdateMotionBlur();
            Time.timeScale = value ? 0 : 1;
            Cursor.lockState = value ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = value;
        }

        private void OnApplicationQuit()
        {
            if (ProgressChanged) SaveProgress();
        }

        private void OnDisable()
        {
            ReleaseInputs();
            Time.timeScale = 1;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        private void OnDestroy()
        {
            DisposeWindowPost();
            DisposeLanternCombat();
            heldItem?.Dispose();
            offhandItem?.Dispose();
            if (crateMaterial) Destroy(crateMaterial);
            if (builtHangingMaterial) Destroy(builtHangingMaterial);
            if (builtLightMap) Destroy(builtLightMap);
            if (patrolRoot) Destroy(patrolRoot.gameObject);
            if (relayMaterial) Destroy(relayMaterial);
            if (patrolChestMaterial) Destroy(patrolChestMaterial);
            if (patrolClearMap) Destroy(patrolClearMap);
            if (wardMaterial) Destroy(wardMaterial);
            RestoreVisibility();
            if (forestEcology) Destroy(forestEcology.gameObject);
            var forestLifeMaterials = new[] { woodlandFlowers, woodlandDandelion, woodlandStump, woodlandSpirit, woodlandButterfly, jellyBell, jellyTentacles, wickCold, wickWarm, benchMat, tableMat, barrelMat, bucketMat };
            foreach (var material in forestLifeMaterials)
                if (material) Destroy(material);
            if (motionBlurVolume) PostProcessing.RuntimeUtilities.DestroyVolume(motionBlurVolume, true, true);
        }

    }
}
