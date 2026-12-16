using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LastLight
{
    [DisallowMultipleComponent]
    public sealed partial class LastLightInterface : MonoBehaviour
    {
        private enum Page { Play, Pause, Options, Backpack, Credits, Title, Slots, Craft, DeleteSlot, Routes, Senses, Atlas, Journal, Growth, Prologue }
        private static readonly string[] IconNames = { "", "old-lantern", "hatchet", "hammer", "wood-pile", "stone-pile", "glow-shard", "campfire-kit", "hanging-lamp-kit", "beacon-kit" };
        private static readonly KeyCode[] NumberKeys = { KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4,
            KeyCode.Alpha5, KeyCode.Alpha6, KeyCode.Alpha7, KeyCode.Alpha8 };

        private LastLightPlayer player;
        private LastLightInventory inventory;
        private LastLightInventory storage;
        internal LastLightOptions Options { get; private set; }
        private Page page;
        private int focus;
        private int transferSource = -1;
        private int heldCount;
        private Vector2Int previousDirection;
        private float repeatAt;
        private Display left;
        private Display right;
        private Font font;
        private bool runtimeFont, runtimeBook;
        private readonly Sprite[] icons = new Sprite[IconNames.Length];
        private Sprite aim;
        private Sprite slotFrame, slotPanel, menuFrame, menuPanel, actionFrame, actionPanel, meterFrame, statusFrame, statusPanel, divider, energyGlow;
        private bool gamepad;
        private bool saveOptions;
        private bool suppressMove;
        private int inventoryVersion = -1;
        private float cachedVolume;
        private bool stereoLayout;
        private int layoutWidth, layoutHeight;
        private float layoutGuiScale;

        internal void Initialize(LastLightPlayer owner)
        {
            player = owner;
            inventory = owner.Inventory;
            cachedVolume = AudioListener.volume;
            Options = new LastLightOptions();
            font = Resources.Load<Font>("WenKai");
            runtimeFont = !font;
            if (!font) font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Arial" }, 20);
            for (int index = 1; index < IconNames.Length; index++)
                icons[index] = index == (int)Supply.Wood || index == (int)Supply.Stone
                    ? ResourceGlyph((Supply)index) : LoadSprite(IconNames[index]);
            book = Resources.Load<Font>("XiaoWei");
            runtimeBook = !book;
            if (!book) book = Font.CreateDynamicFontFromOSFont(new[] { "STZhongsong", "SimSun", "Microsoft YaHei UI" }, 34);
            aim = LoadSprite("reticle-cross");
            slotFrame = LoadSprite("Fantasy/slot-border-007", border: 14);
            slotPanel = LoadSprite("Fantasy/slot-panel-007", border: 14);
            menuFrame = LoadSprite("Fantasy/menu-border-031", border: 16);
            menuPanel = LoadSprite("Fantasy/menu-panel-031", border: 16);
            actionPanel = LoadSprite("Fantasy/action-panel-009", border: 12);
            actionFrame = LoadSprite("Fantasy/action-border-009", border: 12);
            statusPanel = LoadSprite("Fantasy/action-panel-004", border: 12);
            energyGlow = LoadSprite("Fantasy/energy-glow");
            meterFrame = LoadSprite("Fantasy/meter-frame", border: 12);
            statusFrame = LoadSprite("Fantasy/status-border-004", border: 12);
            divider = LoadSprite("Fantasy/divider");

            var root = new GameObject("Last Light HUD", typeof(Canvas), typeof(GraphicRaycaster));
            root.transform.SetParent(transform, false);
            var canvas = root.GetComponent<Canvas>();
            uiCanvas = canvas;
            RestoreDisplaySize();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30;
            InitMoon();
            left = BuildDisplay(root.transform);
            right = BuildDisplay(root.transform);
            UpdateLayout();
            RefreshMenu();
        }

        private static Sprite LoadSprite(string key, float border = 0)
        {
            var texture = Resources.Load<Texture2D>("LastLightUI/" + key);
            return texture ? Sprite.Create(texture, new UnityEngine.Rect(0, 0, texture.width, texture.height),
                Vector2.one * 0.5f, 100f, 0, SpriteMeshType.FullRect, Vector4.one * border) : null;
        }

        internal void FinishPassage() => player.SetPaused(page != Page.Play);

        private LastLightChest storageChest;
        private float revealStorageAt;

        internal void OpenStorage(LastLightInventory container, LastLightChest chest)
        {
            storage = container;
            inventory.ShowStoredItems(true);
            storageChest = chest;
            if (!chest) { Show(Page.Backpack); return; }
            chest.Move(true);
            // Pause hazards immediately, but leave the world in focus during the hinge motion.
            player.SetPaused(true, false);
            revealStorageAt = Time.unscaledTime + LastLightChest.PanelDelay;
        }

        private void Show(Page next)
        {
            if (next == Page.Play && saveOptions)
            {
                PlayerPrefs.Save();
                saveOptions = false;
            }

            bool wasPlaying = page == Page.Play;
            bool openingBox = wasPlaying && storage != null;
            page = next;
            if (page != Page.Backpack && storage != null)
            {
                LastLightSfx.Play("chest_close", .54f);
                if (storageChest) storageChest.Move(false);
                storageChest = null;
                storage = null;
                inventory.ShowStoredItems(false);
            }
            focus = page == Page.Backpack ? inventory.Selected : 0;
            transferSource = -1;
            heldCount = 0;
            previousDirection = Vector2Int.zero;
            suppressMove = true;
            repeatAt = Time.unscaledTime;
            if (openingBox || wasPlaying != (page == Page.Play))
                player.SetPaused(page != Page.Play);
            if (page != Page.Play && !EventSystem.current)
            {
                var events = new GameObject("Last Light Event System", typeof(EventSystem), typeof(StandaloneInputModule));
                events.transform.SetParent(transform, false);
                events.GetComponent<EventSystem>().sendNavigationEvents = false;
            }
            RefreshMenu();
        }

        internal bool HandleInput()
        {
            if (page == Page.Play && storage != null)
            {
                if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.E) ||
                    Input.GetKeyDown(KeyCode.JoystickButton1) || Input.GetKeyDown(KeyCode.JoystickButton3) ||
                    Input.GetKeyDown(KeyCode.JoystickButton7)) Show(Page.Play);
                else if (Time.unscaledTime >= revealStorageAt) Show(Page.Backpack);
                return true;
            }
            if(page==Page.Prologue) { ReadStoryInput(); return true; }
            float horizontal=Input.GetAxisRaw("LLTasksX");
            bool taskTap=!horizontalLatched && Mathf.Abs(horizontal)>.55f && Mathf.Abs(Input.GetAxisRaw("LLGestureY"))<.5f;
            horizontalLatched=Mathf.Abs(horizontal)>.32f;
            bool down=Input.GetAxisRaw("LLGestureY")<-.55f;
            bool openPad=down&&!downLatched;
            downLatched=down;
            if(GrowthInput(down,openPad,Input.GetKeyDown(KeyCode.P),Time.unscaledTime))return true;
            if(page==Page.Journal && Input.GetKeyDown(KeyCode.J))
            { LastLightMenuButton.Sound(); CloseJournal(); return true; }
            if(page==Page.Atlas)
            {
                if(openPad || Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.Escape) ||
                   Input.GetKeyDown(KeyCode.JoystickButton7) || Input.GetKeyDown(KeyCode.JoystickButton1) ||
                   Input.GetMouseButtonDown(1))CloseChart();
                else ChartInput(Input.GetKeyDown(KeyCode.JoystickButton0),taskTap ? (horizontal<0 ? -1 : 1) : 0);
                return true;
            }
            if((page==Page.Play || page==Page.Pause) && Input.GetKeyDown(KeyCode.Tab))
            { OpenChart(openPad);return true; }
            bool pausePad = Input.GetKeyDown(KeyCode.JoystickButton7);
            bool bagPad = Input.GetKeyDown(KeyCode.JoystickButton3);
            bool cancelPad = Input.GetKeyDown(KeyCode.JoystickButton1);
            bool confirmPad = Input.GetKeyDown(KeyCode.JoystickButton0);
            if (pausePad || bagPad || cancelPad || confirmPad) gamepad = true;
            if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1)) gamepad = false;

            if (Input.GetKeyDown(KeyCode.F1) && page == Page.Pause) { Show(Page.Play); return true; }
            if (pausePad || Input.GetKeyDown(KeyCode.Escape))
            {
                LastLightMenuButton.Sound();
                if (page == Page.Play) Show(Page.Pause);
                else GoBack();
                return true;
            }
            if ((page == Page.Play || page == Page.Backpack) && (bagPad || Input.GetKeyDown(KeyCode.E)))
            {
                LastLightMenuButton.Sound();
                Show(page == Page.Backpack ? Page.Play : Page.Backpack);
                return true;
            }
            if (page == Page.Play)
            {
                bool main = Input.GetKeyDown(KeyCode.K) || taskTap && horizontal<0;
                if (main || taskTap || Input.GetKeyDown(KeyCode.J))
                {
                    LastLightMenuButton.Sound();
                    if(main) player.TrackMainJourney();
                    else OpenJournal();
                    return true;
                }
                for (int index = 0; index < NumberKeys.Length; index++)
                    if (Input.GetKeyDown(NumberKeys[index])) { gamepad = false; inventory.Select(index); }
                int scroll = (int)Mathf.Sign(Input.mouseScrollDelta.y);
                if (Input.mouseScrollDelta.y != 0) { gamepad = false; inventory.Select(inventory.Selected - scroll); }
                if (Input.GetKeyDown(KeyCode.JoystickButton4)) { gamepad = true; inventory.Select(inventory.Selected - 1); }
                if (Input.GetKeyDown(KeyCode.JoystickButton5)) { gamepad = true; inventory.Select(inventory.Selected + 1); }
                return false;
            }

            if (cancelPad || page != Page.Backpack && Input.GetMouseButtonDown(1))
            {
                LastLightMenuButton.Sound();
                GoBack();
                return true;
            }
            Vector2 stick = new Vector2(Input.GetAxisRaw("LLMoveX"), -Input.GetAxisRaw("LLMoveY"));
            Vector2Int direction = Vector2Int.zero;
            float vertical=Input.GetAxisRaw("LLGestureY");
            if (Mathf.Abs(horizontal)>.55f || Mathf.Abs(vertical)>.55f)
                direction = Mathf.Abs(horizontal)>Mathf.Abs(vertical)
                    ? new Vector2Int(horizontal<0?-1:1,0) : new Vector2Int(0,vertical<0?-1:1);
            else if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.RightArrow))
                direction.x = Input.GetKey(KeyCode.LeftArrow) ? -1 : 1;
            else if (Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.DownArrow))
                direction.y = Input.GetKey(KeyCode.UpArrow) ? 1 : -1;
            else if (stick.magnitude > 0.55f)
            {
                if (Mathf.Abs(stick.x) > Mathf.Abs(stick.y)) direction.x = stick.x < 0 ? -1 : 1;
                else direction.y = stick.y < 0 ? -1 : 1;
            }

            if (direction != Vector2Int.zero || Input.GetKeyDown(KeyCode.Return)) gamepad = true;
            if (direction == Vector2Int.zero) suppressMove = false;
            if (!suppressMove && direction != Vector2Int.zero &&
                (direction != previousDirection || Time.unscaledTime >= repeatAt))
            {
                MoveFocus(direction);
                repeatAt = Time.unscaledTime + (direction != previousDirection ? 0.32f : 0.12f);
            }
            previousDirection = direction;
            if (confirmPad || Input.GetKeyDown(KeyCode.Return)) ActivateFromInput();
            return true;
        }

        private void GoBack()
        {
            if(page==Page.Atlas){CloseChart();return;}
            if(page==Page.Journal){CloseJournal();return;}
            if(page==Page.Craft && player.AtWorkshop(routeSource))
            {
                menuStatus="";
                Show(Page.Routes);
                focus=1;
                RefreshMenu();
                return;
            }
            if (page == Page.Backpack && transferSource >= 0)
            {
                transferSource = -1;
                heldCount = 0;
                RefreshMenu();
            }
            else if (page == Page.Title) return;
            else if (page == Page.Slots) Show(Page.Title);
            else if (page == Page.DeleteSlot) CloseDeleteSlot(false);
            else if (page == Page.Options) { if (saveOptions) { PlayerPrefs.Save(); saveOptions = false; } Show(optionsHome); }
            else if (page==Page.Senses) { Show(Page.Pause); focus=2; RefreshMenu(); }
            else Show(page == Page.Credits ? Page.Pause : Page.Play);
        }

        private void MoveFocus(Vector2Int delta)
        {
            if (page == Page.Backpack)
            {
                if (focus >= StorageStart)
                {
                    int slot = focus - StorageStart;
                    int row = slot / StorageColumns;
                    int column = slot % StorageColumns;
                    if (delta.x < 0 && column == 0)
                        focus = (row + 1) * LastLightInventory.HotbarSize + (LastLightInventory.HotbarSize - 1);
                    else
                    {
                        column = Mathf.Clamp(column + delta.x, 0, StorageColumns - 1);
                        row = Mathf.Clamp(row - delta.y, 0, LastLightPlayer.StorageSize / StorageColumns - 1);
                        focus = StorageStart + row * StorageColumns + column;
                    }
                }
                else if (focus == InventoryEnd)
                {
                    if (delta.y > 0) focus = 0;
                }
                else if (focus == LastLightInventory.OffhandIndex)
                {
                    if (delta.x > 0) focus = 0;
                    else if (delta.y > 0) focus = LastLightInventory.OffhandIndex - LastLightInventory.HotbarSize;
                    else if (delta.y < 0) focus = InventoryEnd;
                }
                else
                {
                    const int columns = LastLightInventory.HotbarSize;
                    int column = focus % columns;
                    int row = (focus / columns + 3) % 4;
                    if (row == 3 && column == 0 && delta.x < 0) focus = LastLightInventory.OffhandIndex;
                    else if (storage != null && column == columns - 1 && delta.x > 0)
                        focus = StorageStart + Mathf.Min(row, LastLightPlayer.StorageSize / StorageColumns - 1) * StorageColumns;
                    else if (row == 3 && delta.y < 0) focus = InventoryEnd;
                    else focus = ((Mathf.Clamp(row - delta.y, 0, 3) + 1) % 4) * columns
                        + Mathf.Clamp(column + delta.x, 0, columns - 1);
                }
            }
            else if (page == Page.Options)
            {
                focus = Mathf.Clamp(focus - delta.y, 0, OptionsBack);
                if (focus == SongRow && delta.x!=0) StepSong(delta.x);
                else if (focus == ResolutionRow && delta.x != 0) StepResolution(delta.x);
                else if (focus < Options.Labels.Length && delta.x != 0)
                    ChangeOption(focus, Options[focus] + Options.Step(focus) * delta.x);
            }
            else if(page==Page.Growth)focus=Mathf.Clamp(focus-delta.y,0,3);
            else if (page == Page.Journal) MoveJournal(delta);
            else if (page == Page.Senses) focus=Mathf.Clamp(focus-delta.y,0,left.SenseButtons.Length-1);
            else if (page == Page.Pause) focus = Mathf.Clamp(focus - delta.y, 0, left.PauseButtons.Length - 1);
            else if (page == Page.Title) focus = Mathf.Clamp(focus - delta.y, 0, left.TitleButtons.Length - 1);
            else if (page == Page.Slots) MoveSaveSlotFocus(delta);
            else if (page == Page.DeleteSlot) focus = Mathf.Clamp(focus + delta.x, 0, 1);
            else if (page == Page.Routes) focus = Mathf.Clamp(focus - delta.y, 0, RouteCount-1);
            else if (page == Page.Craft) focus = Mathf.Clamp(focus - delta.y, 0, left.CraftButtons.Length - 1);
            RefreshMenu();
        }

        private void Activate(int index)
        {
            focus = index;
            switch (page)
            {
                case Page.Growth: Invest(index);return;
                case Page.Journal: ChooseJournal(index); return;
                case Page.Senses:
                    if(index==0) { player.TrackMainJourney(); Show(Page.Play); }
                    else if(index==1) { player.RecenterView(); Show(Page.Play); }
                    else if(index==2) { player.SetStereo(!player.stereo); UpdateLayout(); RefreshMenu(); }
                    else if(index==3)
                    {
                        if(!Application.isFocused) return;
                        Show(Page.Play);
                        player.TogglePair();
                    }
                    else GoBack();
                    return;
                case Page.Pause:
                    if (index==9) { player.RecenterView(); Show(Page.Play); }
                    else if (index==3) { player.SaveProgress(true); RefreshMenu(); }
                    else if (index==5) OpenChart(gamepad);
                    else if (index==6) OpenJournal();
                    else if (index==8) ReturnToTitle();
                    else
                    {
                        optionsHome = Page.Pause;
                        Show(index==0 ? Page.Play : index==1 ? Page.Options : index==2 ? Page.Senses :
                            index==4 ? Page.Backpack : Page.Credits);
                    }
                    return;
                case Page.Options:
                    if (index == OptionsBack) GoBack();
                    else if (index == SongRow) StepSong(1);
                    else if (index == ResolutionRow) StepResolution(1);
                    else if (LastLightOptions.IsToggle(index)) ChangeOption(index, 1f - Options[index]);
                    return;
                case Page.Credits:
                    GoBack();
                    return;
                case Page.Backpack:
                    if (index == InventoryEnd) { Show(Page.Play); return; }
                    ClickSlot(index, false);
                    return;
                default:
                    SelectExtraPage(index);
                    return;
            }
        }

        private LastLightInventory InventoryFor(int index) => index >= StorageStart ? storage : inventory;
        private static int LocalSlot(int index) => index >= StorageStart ? index - StorageStart : index;
        private LastLightInventory.Slot GetSlot(int index) => InventoryFor(index)[LocalSlot(index)];

        private void ClickSlot(int index, bool rightClick)
        {
            if (page != Page.Backpack || index >= StorageStart && storage == null) return;
            focus = index;
            int priorSource = transferSource;
            int priorCount = heldCount;
            int priorVersion = InventoryFor(index).Version;
            if (transferSource < 0)
            {
                int count = GetSlot(index).Count;
                if (count > 0)
                {
                    transferSource = index;
                    heldCount = rightClick ? (count + 1) / 2 : count;
                }
            }
            else if (index == transferSource)
                heldCount = rightClick ? heldCount - 1 : 0;
            else
            {
                int count = InventoryFor(transferSource).PlaceHeld(LocalSlot(transferSource), LocalSlot(index),
                    rightClick ? 1 : heldCount, !rightClick, out bool swapped, InventoryFor(index));
                heldCount = swapped ? GetSlot(transferSource).Count : heldCount - count;
            }

            if (heldCount == 0) transferSource = -1;
            if (priorSource != transferSource || priorCount != heldCount || priorVersion != InventoryFor(index).Version)
                LastLightMenuButton.Sound();
            RefreshMenu();
        }

        private void ChangeOption(int index, float value)
        {
            focus = index;
            Options.Set(index, value);
            if (index == LastLightOptions.MotionBlurIndex) player.UpdateMotionBlur();
            if (index == LastLightOptions.DebugIndex) player.SetDebugMode(Options[index] > 0f);
            UpdateLayout();
            saveOptions = true;
            RefreshMenu();
        }

        private void LateUpdate()
        {
            if (!player) return;
            ConfirmDisplaySize();
            UpdateLayout();
            bool changed = inventoryVersion != inventory.Version;
            if (changed) inventoryVersion = inventory.Version;
            TickArt();
            TickMoon();
            AdvanceReading();
            // Both eyes track the same commission and radio. Resolve the route only once.
            var main = player.MainJourney();
            var guide = main;
            bool selected = !player.FollowingMain && player.TryPatrolGuide(out guide);
            if (!selected) guide = main;
            UpdateHud(left, changed, main.completed, guide, selected);
            if (player.stereo) UpdateHud(right, changed, main.completed, guide, selected);
            Vector2 pointer = Input.mousePosition;
            bool carry = page == Page.Backpack && heldCount > 0;
            bool useRight = player.stereo && pointer.x >= Screen.width * 0.5f;
            UpdateStorageCursor(left);
            if (player.stereo) UpdateStorageCursor(right);
            UpdateCarryGhost(left, carry && (gamepad || !useRight), pointer);
            UpdateCarryGhost(right, carry && player.stereo && (gamepad || useRight), pointer);
            DrawPassage();
        }

        private void UpdateLayout()
        {
            float guiScale = Options.GuiScale;
            if (layoutWidth == Screen.width && layoutHeight == Screen.height && stereoLayout == player.stereo && layoutGuiScale == guiScale) return;
            layoutGuiScale = guiScale;
            layoutWidth = Screen.width;
            layoutHeight = Screen.height;
            if (stereoLayout != player.stereo)
            {
                stereoLayout = player.stereo;
                inventoryVersion = -1;
            }
            right.Root.gameObject.SetActive(stereoLayout);
            if (stereoLayout)
            {
                Stretch(left.Root, Vector2.zero, new Vector2(0.5f, 1));
                Stretch(right.Root, new Vector2(0.5f, 0), Vector2.one);
            }
            else Stretch(left.Root, Vector2.zero, Vector2.one);

            float width = layoutWidth / (stereoLayout ? 2f : 1f);
            float scale = Mathf.Min(width / 960f, layoutHeight / 540f);
            // Generate dynamic glyphs at the final screen density. Counter-scale
            // the eye layouts so HUD anchors, raycasts and world markers stay put.
            float density = Mathf.Clamp(Mathf.Ceil(scale * 1.25f), 2f, 4f);
            if (!Mathf.Approximately(uiCanvas.scaleFactor, density))
            {
                uiCanvas.scaleFactor = density;
                foreach (var label in uiCanvas.GetComponentsInChildren<Text>(true)) label.SetAllDirty();
            }
            Fit(left, width, scale, guiScale);
            if (page==Page.Options) { DrawDisplayChoice(left); DrawDisplayChoice(right); }
            if (stereoLayout) Fit(right, width, scale, guiScale);
        }

        private void Fit(Display display, float width, float scale, float guiScale)
        {
            if (scale <= 0) return;
            float fitted = scale * (guiScale / LastLightOptions.MaxGuiScale);
            float local = fitted / uiCanvas.scaleFactor;
            display.Layout.localScale = new Vector3(local, local, 1);
            // Keep the scaled layout bounds aligned with the viewport edges.
            display.Layout.sizeDelta = new Vector2(width / fitted, Screen.height / fitted);
            // Lens edges are unreliable on the split display. Keep the inventory and status
            // meters together and leave space below the compass for the mission and reading.
            if (stereoLayout)
            {
                Vector2 size = display.Layout.sizeDelta;
                float top = Mathf.Clamp(size.y * .077f, 32, 110);
                float side = Mathf.Min(size.x * .074f, size.x * .5f - 436f);
                display.Mission.anchoredPosition = new Vector2(side, -top - 67f);
                display.Compass.Root.anchoredPosition = new Vector2(0, -top);
                display.Quickbar.anchoredPosition = new Vector2(0, Mathf.Min(size.y * .105f, 144));
                display.Sight.Root.localScale = new Vector3(1.18f, 1.18f, 1f);
                return;
            }
            display.Sight.Root.localScale = Vector3.one;
            float edgePadding = 8f * (scale / fitted);
            display.Mission.anchoredPosition = new Vector2(edgePadding, -edgePadding);
            display.Compass.Root.anchoredPosition = new Vector2(0, -1.4f * edgePadding);
            display.Quickbar.anchoredPosition = new Vector2(0, edgePadding + 7f);
        }

        private void OnDestroy()
        {
            if (saveOptions) PlayerPrefs.Save();
            ReleaseArt();
            if(moonInk) Destroy(moonInk);
            AudioListener.volume = cachedVolume;
            foreach (Sprite icon in icons) if (icon) Destroy(icon);
            if (woodGlyph) Destroy(woodGlyph);
            if (stoneGlyph) Destroy(stoneGlyph);
            if (aim) Destroy(aim);
            if (slotFrame) Destroy(slotFrame);
            if (slotPanel) Destroy(slotPanel);
            if (menuFrame) Destroy(menuFrame);
            if (menuPanel) Destroy(menuPanel);
            if (actionPanel) Destroy(actionPanel);
            if (actionFrame) Destroy(actionFrame);
            if (statusPanel) Destroy(statusPanel);
            if (energyGlow) Destroy(energyGlow);
            if (meterFrame) Destroy(meterFrame);
            if (statusFrame) Destroy(statusFrame);
            if (divider) Destroy(divider);
            if (runtimeFont && font) Destroy(font);
            if (passageInk) Destroy(passageInk);
        }
    }
}
