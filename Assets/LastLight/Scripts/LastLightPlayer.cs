using UnityEngine;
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
        public float Health { get => DebugMode ? MaxHealth : health; set { if (!DebugMode) health = Mathf.Clamp(value, 0f, MaxHealth); } }
        public float LightEnergy { get => DebugMode ? MaxLight : Mathf.Min(lightEnergy, LightCapacity); set { if (!DebugMode) lightEnergy = Mathf.Clamp(value, 0f, LightCapacity); } }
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
        private LastLightValleyMusic valleyMusic;
        private readonly RaycastHit[] aimHits = new RaycastHit[16];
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
            stereo = sessionStereo;
            useHeadTracking = false;
            ui = gameObject.AddComponent<LastLightInterface>();
            ui.Initialize(this);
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
            InstallForestTower(Terrain.activeTerrain);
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
            InstallValleyLandmarks();
            InstallWatchfires();
            InstallPosts();
            valleyMusic = new LastLightValleyMusic(transform);
            if (Terrain.activeTerrain) forestAudio = new LastLightForestAudio(transform, Terrain.activeTerrain);
            PrepareProgress();
            heldItem = new LastLightHeldItem(viewShake);
            offhandItem = new LastLightHeldItem(viewShake, true);
            AddFog(view);
            InstallMotionBlur();
            SetStereo(stereo);
            StartTracking();
            if (TowerStorageAvailable()) ui.OpenStartMenu();
        }

        private void LateUpdate()
        {
            AnimateWatchfires();
            Supply main = Inventory.MainHand, offhand = Inventory.Offhand;
            if (main == Supply.Lantern && offhand != Supply.Lantern) heldItem?.ContinuePool(offhandItem);
            if (offhand == Supply.Lantern && main != Supply.Lantern) offhandItem?.ContinuePool(heldItem);
            heldItem?.Equip(main);
            offhandItem?.Equip(offhand);
            heldItem?.Sway(stepPhase, stepAmplitude, stereo, AttackPulse);
            offhandItem?.Sway(stepPhase, stepAmplitude, stereo);
            float brightness = ui.Options.LanternBrightness;
            float dt = Time.unscaledDeltaTime;
            float charge = LanternCharge;
            var castingHand = main == Supply.Lantern ? heldItem : offhandItem;
            castingHand?.CastMotion(charge, Time.time - shotAt, shotCharged);
            if (returningToLight && !landedInLight)
            {
                float drop=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,.73f,Time.unscaledTime-passageStart));
                heldItem?.LowerOnFall(drop);
                offhandItem?.LowerOnFall(drop);
                brightness*=1f-drop;
            }
            heldItem?.UpdateLight(brightness, dt, castingHand == heldItem ? charge : 0f);
            offhandItem?.UpdateLight(brightness, dt, castingHand == offhandItem ? charge : 0f);
            UpdateChargeAudio(charge);
            ApplyShake(dt);
            TickWick(Time.time);
            TickWindowPost();
            TickGrove();
            TickSun(Time.deltaTime);
            UpdateBoltVisual();
            bool exploring = !paused && !InPassage;
            forestAudio?.Tick(head.position, exploring, CombatRecent, dt);
            valleyMusic?.Tick((exploring || ui.Audition) && !SeeingDawn, exploring && (CombatRecent||Dueling), ui.Options.Music, dt, ui.SongChoice);
            TickValleyLandmarks();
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
            PollTracking();
            CheckCameraFailure();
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
                // Keep tracking live while the common view rig settles.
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
            else if (Application.isFocused && Input.GetKeyDown(KeyCode.F4)) TogglePair();
            else UpdateGestureSwitch(!blocked && Application.isFocused);
            if (blocked)
            {
                if (!crossing && useHeadTracking && poseValid)
                    head.localRotation = Quaternion.Slerp(head.localRotation, relativePose, 1 - Mathf.Exp(-25 * Time.unscaledDeltaTime));
                return;
            }

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            ApplyHorizontalLook(Input.GetAxisRaw("LLLookX"), Input.GetAxis("Mouse X"), Time.deltaTime);
            if (useHeadTracking && poseValid)
                head.localRotation = Quaternion.Slerp(head.localRotation, relativePose, 1 - Mathf.Exp(-25 * Time.unscaledDeltaTime));
            else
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
            float resetY = respawnPoint ? respawnPoint.position.y - fallResetDistance : initialPosition.y - 2;
            if (transform.position.y < resetY)
            {
                if (!DebugMode && !safeDescent) { BeginPassage(true); return; }
                // Allow visits to low terrain. Recover below the terrain bounds without a death or a scar.
                if (!patrolTerrain || transform.position.y < patrolTerrain.transform.position.y - 2f)
                { Respawn(); return; }
            }

            bool triggerInteract = RouteRightTrigger(interactPressed, interactTriggerHeld, Time.unscaledTime);
            UpdateLanternCombat();
            if (paused) return;
            if (Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.JoystickButton1)) ActivateLightShield();
            HandleWorldActions(Input.GetKeyDown(KeyCode.F) || Input.GetKeyDown(KeyCode.JoystickButton0),
                Input.GetMouseButtonDown(0) || attackPressed, Input.GetMouseButtonDown(1) || triggerInteract);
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
                float pressure = Input.GetAxisRaw(axis);
                bool down = axis == "LLInteract" ? RightTriggerDown(pressure, held) : pressure > .5f;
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
            float range = interact && guideLightLearned ? 18f : SightRange;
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
            Observe(hit);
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
                if (interact && guideLightLearned) TryGuideLight(hit);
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
            bool headset = stereo || (useHeadTracking && poseValid);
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
            if (motionBlur) motionBlur.enabled.Override(ui.Options.MotionBlur && !paused && !stereo);
        }

        private bool restoreTemporalAA;

        private void MatchEyeFilters(bool split)
        {
            // The right camera can start hundreds of frames after the left. Two independent
            // temporal jitter sequences can disagree even when both eyes see a stationary edge.
            if (!view.TryGetComponent<PostProcessing.PostProcessLayer>(out var main)) return;
            if (split)
            {
                if (main.antialiasingMode == PostProcessing.PostProcessLayer.Antialiasing.TemporalAntialiasing)
                {
                    restoreTemporalAA = true;
                    main.antialiasingMode = main.subpixelMorphologicalAntialiasing != null &&
                        main.subpixelMorphologicalAntialiasing.IsSupported()
                        ? PostProcessing.PostProcessLayer.Antialiasing.SubpixelMorphologicalAntialiasing
                        : PostProcessing.PostProcessLayer.Antialiasing.FastApproximateAntialiasing;
                }
                if (rightEye && rightEye.TryGetComponent<PostProcessing.PostProcessLayer>(out var other))
                    other.antialiasingMode = main.antialiasingMode;
            }
            else if (restoreTemporalAA)
            {
                restoreTemporalAA = false;
                main.antialiasingMode = PostProcessing.PostProcessLayer.Antialiasing.TemporalAntialiasing;
                if (main.isActiveAndEnabled) main.ResetHistory();
            }
        }

        public void SetStereo(bool enabled)
        {
            sessionStereo = stereo = enabled;
            UpdateMotionBlur();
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
            MatchEyeFilters(enabled);
            view.rect = enabled ? new Rect(0, 0, 0.5f, 1) : new Rect(0, 0, 1, 1);
            view.transform.localPosition = enabled ? new Vector3(-0.032f, 0, 0) : Vector3.zero;
            if (rightEye)
            {
                if(enabled){
                    rightEye.fieldOfView=view.fieldOfView;
                    rightEye.nearClipPlane=view.nearClipPlane;
                    rightEye.farClipPlane=view.farClipPlane;
                    rightEye.cullingMask=view.cullingMask;
                    rightEye.transform.localRotation=view.transform.localRotation;
                }
                rightEye.gameObject.SetActive(enabled);
                rightEye.rect = new Rect(0.5f, 0, 0.5f, 1);
                rightEye.transform.localPosition = new Vector3(0.032f, 0, 0);
            }
        }

        public void Notify(string value) { message = value; messageUntil = Time.unscaledTime + 5; }
        internal void SetPaused(bool value, bool blurMenu = true)
        {
            paused = value;
            if (paused)
            {
                ClearObservation();
                lastFlightTap = float.NegativeInfinity;
                flightVelocity = Vector3.zero;
            }
            if (value) CancelLanternCharge();
            if (view && view.TryGetComponent<LastLightMenuBlur>(out var blur)) blur.enabled = value && blurMenu;
            if (rightEye && rightEye.TryGetComponent<LastLightMenuBlur>(out var rightBlur)) rightBlur.enabled = value && blurMenu;
            UpdateMotionBlur();
            Time.timeScale = value ? 0 : 1;
            Cursor.lockState = value ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = value;
        }

        private void OnApplicationQuit()
        {
            CloseTransfer();
            if (ProgressChanged) SaveProgress();
        }

        private void OnDisable()
        {
            valleyMusic?.Stop();
            ReleaseInputs();
            Time.timeScale = 1;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        private void OnDestroy()
        {
            ReleaseSun();
            DisposeWatchfires();
            DisposeValleyLandmarks();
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
            var forestLifeMaterials = new[] { fireflyMaterial, woodlandFlowers, woodlandStump, woodlandSpirit, woodlandButterfly, jellyBell, jellyTentacles, wickCold, wickWarm, benchMat, tableMat, barrelMat, bucketMat };
            foreach (var material in forestLifeMaterials)
                if (material) Destroy(material);
            if (motionBlurVolume) PostProcessing.RuntimeUtilities.DestroyVolume(motionBlurVolume, true, true);
        }

    }
}
