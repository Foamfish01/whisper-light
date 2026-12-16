using UnityEngine;
using UnityEngine.UI;

namespace LastLight
{
    public sealed partial class LastLightInterface
    {
        private static readonly Color Gold = new Color32(245, 212, 148, 255);
        private static readonly Color Paper = new Color32(240, 244, 230, 255);
        private static readonly Color Muted = new Color32(173, 204, 198, 255);
        private static readonly Color Ink = new Color32(8, 19, 27, 255);
        private static readonly Color Glass = new Color32(9, 24, 30, 247);
        private static readonly Color Tile = new Color32(19, 43, 50, 241);
        private static readonly Color Held = new Color32(34, 64, 72, 246);
        private static readonly Color Rule = new Color32(181, 160, 117, 232);
        private static readonly Color WindowBorder = new Color32(156, 132, 86, 235);
        private static readonly Color MenuTitle = new Color32(242, 209, 146, 255);
        private static readonly Color LuminousYellow = new Color32(255, 241, 154, 255);
        private static readonly Color CellOutline = new Color32(122, 149, 145, 246);
        private static readonly Color SlotSlate = new Color32(65, 90, 95, 252);
        private static readonly Color EmptySlate = new Color32(31, 55, 62, 230);
        private static readonly Color FocusInset = new Color32(237, 218, 157, 255);
        private static readonly Color SlotLine = new Color32(12, 29, 36, 255);
        private static readonly Vector2 Top = new Vector2(0.5f, 1);
        private static readonly Vector2 Bottom = new Vector2(0.5f, 0);
        private static readonly Vector2 Center = new Vector2(0.5f, 0.5f);
        private const int CellSize = 49;
        private const int CellStep = 58;
        private const float StatusBarThickness = 14f;
        private const float StatusBarY = CellSize * 0.5f + 44f;
        private const int InventoryEnd = LastLightInventory.SlotCount;
        private const int StorageStart = InventoryEnd + 1;
        private const int StorageColumns = 4;
        private const float OffhandX = -269f;

        private sealed class Cell
        {
            internal Image Inset, Border, Icon;
            internal Outline SelectionGlow;
            internal Text Count;
            internal int DisplayedCount = -1;
        }

        private sealed class Display
        {
            internal RectTransform Root, Layout, Hud, Mission, Quickbar;
            internal CompassDisplay Compass;
            internal AtlasView atlas;
            internal Image Aim, Scrim, GestureLamp;
            internal Text Completed, Destination, Resources, PauseNotice, Commission, Errand;
            internal LastLightEngraving MainSign, PostSign;
            internal RectTransform SideRow, LostEnergy;
            internal CanvasGroup HudOpacity;
            internal RawImage Veil;
            internal Image Smaller, Larger, NextSong;
            internal Text SongTitle;
            internal Text SizeLabel;
            internal Text Verse;
            internal MoonPanel Moon;
            internal SightDisplay Sight;
            internal readonly RectTransform[] Menus = new RectTransform[(int)Page.Prologue];
            internal readonly CanvasGroup[] MenuOpacity = new CanvasGroup[(int)Page.Prologue];
            internal int TransitionMenu = -1;
            internal float TransitionStarted;
            internal float StorageStarted = -1f;
            internal readonly Image[] TitleButtons = new Image[5];
            internal readonly Image[] SlotButtons = new Image[LastLightPlayer.ProgressSlots + 1];
            internal readonly Text[] SlotText = new Text[LastLightPlayer.ProgressSlots];
            internal readonly Image[] DeleteSlotButtons = new Image[LastLightPlayer.ProgressSlots];
            internal readonly Image[] DeleteConfirmationButtons = new Image[2];
            internal Text DeleteQuestion, DeleteStatus;
            internal readonly Text[] WorkshopStock = new Text[3];
            internal readonly Image[] CraftButtons = new Image[LastLightPlayer.LampRecipes.Length + 2];
            internal Text SlotStatus, CraftStatus, RouteTitle, RouteStatus;
            internal readonly Image[] RouteButtons = new Image[8], RouteLights = new Image[8];
            internal readonly Text[] RouteNames = new Text[8];
            internal RectTransform sunTrack,sunFill;
            internal Text sunName, dawnVerse;
            internal readonly GrowthPanel growth=new GrowthPanel();
            internal readonly JournalPanel journal = new JournalPanel();
            internal readonly Image[] PauseButtons = new Image[10], SenseButtons = new Image[5];
            internal readonly Text[] SenseCaptions = new Text[5];
            internal readonly Image[] OptionRows = new Image[OptionsBack + 1];
            internal readonly Slider[] Sliders = new Slider[LastLightOptions.Count];
            internal readonly Text[] Values = new Text[LastLightOptions.Count];
            internal readonly Cell[] Hotbar = new Cell[LastLightInventory.HotbarSize];
            internal readonly Cell[] Bag = new Cell[InventoryEnd];
            internal Cell Offhand;
            internal Image BagClose, CreditsBack, MotionToggle, CompassToggle, DebugToggle;
            internal Text PoseReadout;
            internal CanvasGroup StorageOpacity;
            internal Text CarryCount;
            internal RectTransform StoragePanel;
            internal readonly Cell[] Storage = new Cell[LastLightPlayer.StorageSize];
            internal LastLightEngraving StorageCursor;
            internal Image CarryIcon;
            internal RectTransform Health, Energy, Sprint;
            internal LastLightRechargeView Recharge;
        }

        private Display BuildDisplay(Transform parent)
        {
            var d = new Display();
            d.Root = Rect(parent, "Eye viewport", Center, 0, 0, 0, 0);
            d.Scrim = Plate(d.Root, "Menu dimmer", Center, 0, 0, 0, 0, new Color32(3, 14, 21, 204));
            Stretch(d.Scrim.rectTransform, Vector2.zero, Vector2.one);
            d.Scrim.raycastTarget = true;
            d.Layout = Rect(d.Root, "Scaled interface", Center, 0, 0, 960, 540);
            d.Hud = Rect(d.Layout, "Gameplay HUD", Center, 0, 0, 0, 0);
            Stretch(d.Hud, Vector2.zero, Vector2.one);
            Vector2 topLeft = new Vector2(0, 1);
            d.Mission = Rect(d.Hud, "Mission panel", topLeft, 0, 0, 266, 109);
            d.Mission.pivot = topLeft;
            WindowSurface(d.Mission);
            d.HudOpacity=d.Hud.gameObject.AddComponent<CanvasGroup>();
            d.MainSign=Etch(d.Mission,LastLightEngraving.Form.Symbol,AtlasKind.Star,Top,-107,-26,16,16,Gold);
            d.Completed=Label(d.Mission,"",Top,13,-26,200,24,15,Gold,TextAnchor.MiddleLeft);
            d.Destination=Label(d.Mission,"",Top,13,-50,200,26,17,Paper,TextAnchor.MiddleLeft);
            d.SideRow=Rect(d.Mission,"Commission",Top,0,-96,230,56);
            FineRule(d.SideRow,0,26,212,Edge);
            d.PostSign=Etch(d.SideRow,LastLightEngraving.Form.Symbol,AtlasKind.Letter,Center,-107,6,16,16,Turquoise);
            d.Commission=Label(d.SideRow,"",Center,13,6,200,23,15,Turquoise,TextAnchor.MiddleLeft);
            d.Errand=Label(d.SideRow,"",Center,13,-17,200,26,16,Paper,TextAnchor.MiddleLeft);
            d.Resources=Label(d.Mission,"",Bottom,0,25,222,22,13,Muted,TextAnchor.MiddleLeft);

            d.Compass = BuildCompass(d.Hud);
            d.Sight = BuildReading(d.Hud);
            BuildSunHUD(d);
            d.Aim = Plate(d.Hud, "View reticle", Center, 0, 0, 22, 22, Paper);
            d.Aim.sprite = aim;
            d.Aim.preserveAspect = true;
            var aimShadow = d.Aim.gameObject.AddComponent<UnityEngine.UI.Outline>();
            aimShadow.effectColor = new Color(0, 0, 0, 0.85f);
            aimShadow.effectDistance = new Vector2(.91f, -.91f);
            d.Aim.enabled = aim != null;
            d.GestureLamp = Plate(d.Hud, "Gesture lantern", Center, 0, -27, 16, 18, Paper);
            d.GestureLamp.sprite = icons[(int)Supply.Lantern];
            d.GestureLamp.preserveAspect = true;
            d.GestureLamp.enabled = false;
            var gestureOutline = d.GestureLamp.gameObject.AddComponent<Outline>();
            gestureOutline.effectColor = Ink;
            gestureOutline.effectDistance = new Vector2(1, -1);
            d.Quickbar = Rect(d.Hud, "Quickbar and status", Bottom, 0, 0, 0, 0);
            var bed=Rect(d.Quickbar,"Instrument rail",Bottom,-42,34,574,96);
            Frame(bed,menuPanel,new Color32(5,15,22,172),1.35f);
            Frame(bed,menuFrame,new Color32(182,154,103,184),1.35f);
            Etch(d.Quickbar,LastLightEngraving.Form.Symbol,AtlasKind.Star,Bottom,-32.5f,StatusBarY,14,14,Gold);
            d.Health = MakeMeter(d.Quickbar, "生命", -172, new Color32(211, 59, 67, 255), false);
            d.Energy = MakeMeter(d.Quickbar, "光能", 107, new Color32(245, 252, 255, 255), true);
            var flow = Rect(d.Energy.parent.parent, "回能流光", Center, 0, 0, 206, 9);
            d.Recharge = flow.gameObject.AddComponent<LastLightRechargeView>();
            d.Recharge.raycastTarget = false;
            d.LostEnergy=Plate(d.Energy.parent,"Spent wick",Center,0,0,0,0,new Color32(134,70,57,159)).rectTransform;
            Stretch(d.LostEnergy,Vector2.right,Vector2.one);
            Plate(d.LostEnergy,"Wick end",new Vector2(0,.5f),0,0,1.6f,8,Brass).raycastTarget=false;
            d.Sprint = MakeSprintMeter(d.Quickbar);
            d.Offhand = MakeCell(d.Quickbar, Bottom, OffhandX, CellSize * 0.5f, LastLightInventory.OffhandIndex, false);
            for (int index = 0; index < d.Hotbar.Length; index++)
                d.Hotbar[index] = MakeCell(d.Quickbar, Bottom, CellX(index), CellSize * 0.5f, index, false);

            RectTransform panel = Window(d, Page.Pause, "已暂停", 636, 485);
            string[] actions = { "返回游戏", "设置", "视野与体感", "保存进度", "背包", "山谷舆图", "任务簿", "素材鸣谢", "主菜单" };
            for (int index = 0; index < actions.Length; index++)
            {
                int action = index;
                d.PauseButtons[index] = Action(panel, actions[index], Top, 135, -81 - index * 41, 294, 36, () => Activate(action));
            }

            d.PoseReadout = Label(panel, "", Center, -173, 157, 221, 27, 17, Gold);
            Plate(panel, "Recenter backing", Center, -173, -99, 181, 38, new Color32(10, 24, 30, 236)).raycastTarget = false;
            d.PauseButtons[9] = Action(panel, "视角回中", Center, -173, -99, 183, 40, () => Activate(9));
            d.PauseNotice = Label(panel, "", Bottom, 135, 33, 308, 26, 15, Muted);
            panel = Window(d, Page.Senses, "视野与体感", 458, 362);
            for (int i=0; i<d.SenseButtons.Length; i++)
            {
                int row=i;
                var button=d.SenseButtons[i]=Action(panel, i==0?"追踪主线":i==4?"返回":"", Top,0,-96-i*52,337,41,()=>Activate(row));
                d.SenseCaptions[i]=button.GetComponentInChildren<Text>();
            }
            panel = Window(d, Page.Options, "设置", 540, 546);
            for (int index = 0; index < Options.Labels.Length; index++)
            {
                int option = index;
                Image row = d.OptionRows[index] = Plate(panel, "Setting row", Top, 0, -72 - index * OptionPitch, 476, 32, Color.clear);
                Frame(row.transform, actionPanel, Tile, 1.16f).name = "Setting surface";
                Frame(row.transform, actionFrame, WindowBorder, 1.16f);
                Label(row.transform, Options.Labels[index], Center, -158, 0, 128, 30, 16, Paper, TextAnchor.MiddleLeft);
                if (LastLightOptions.IsToggle(option))
                {
                    Image toggle = Action(row.transform, "", Center, 22, 0, 200, 30, () => Activate(option));
                    if (option == LastLightOptions.CompassIndex)
                    { toggle.name = "Compass toggle"; d.CompassToggle = toggle; }
                    else if (option == LastLightOptions.DebugIndex)
                    { toggle.name = "Debug toggle"; d.DebugToggle = toggle; }
                    else { toggle.name = "Motion blur toggle"; d.MotionToggle = toggle; }
                    d.Values[index] = toggle.GetComponentInChildren<Text>();
                }
                else
                {
                    d.Values[index] = Label(row.transform, "", Center, 188, 0, 74, 30, 16, Paper);
                    d.Sliders[index] = MakeSlider(row.transform, option);
                }
            }
            BuildDisplayChoice(d, panel);
            d.OptionRows[OptionsBack] = Action(panel, "返回", Bottom, 0, 39, 154, 40, GoBack);

            panel = Window(d, Page.Backpack, "背包", 630, 426);
            Label(panel, "随身物品", Top, 0, -72, 444, 22, 14, Brass, TextAnchor.MiddleLeft);
            FineRule(panel,42,141,358,Edge);
            for (int index = 8; index < LastLightInventory.OffhandIndex; index++)
                d.Bag[index] = MakeCell(panel, Top, CellX(index % 8), -113 - (index / 8 - 1) * CellStep, index, true);
            Label(panel, "快捷栏", Top, 0, -275, 444, 22, 14, Brass, TextAnchor.MiddleLeft);
            FineRule(panel,42,-62,358,Edge);
            for (int index = 0; index < d.Hotbar.Length; index++)
                d.Bag[index] = MakeCell(panel, Top, CellX(index), -318, index, true);
            d.Bag[LastLightInventory.OffhandIndex] = MakeCell(panel, Top, OffhandX, -318, LastLightInventory.OffhandIndex, true);
            d.BagClose = Action(panel, "返回游戏", Bottom, 0, 36, 148, 37, () => Show(Page.Play));

            d.StoragePanel = BuildStoragePanel(d);
            d.StorageOpacity = d.StoragePanel.gameObject.AddComponent<CanvasGroup>();
            BuildWorkshopAndTitle(d);
            BuildChart(d);
            BuildJournal(d);
            BuildGrowth(d);

            panel = Window(d, Page.Credits, "素材鸣谢", 574, 408);
            Label(panel, "界面与准星 · Kenney\n物品图标 · Delapouite、Lorc / Game-icons.net\n装备 · Poly Haven　　　 雾灵 · seyXR", Top,
                0, -101, 516, 80, 16, Paper);
            Label(panel, "山谷生灵   /   Sketchfab", Top, 0, -165, 490, 28, 16, Gold);
            Label(panel, "石灵 · shadow798　　　 霜脊 · InaLaAtzu\n衔曦鸟 · NORBERTO-3D　　 逐云兽 · witsanusuperball\n蜂鸟 · Animal Animator　　 噬露灵 · Witsanu Superball", Top,
                0, -238, 534, 104, 16, Paper);
            Label(panel, "建筑与生灵鸣谢详见随附素材说明", Top, 0, -311, 496, 26, 14, Muted);
            d.CreditsBack = Action(panel, "返回", Bottom, 0, 42, 158, 40, GoBack);

            d.CarryIcon = Plate(d.Layout, "Item on cursor", Center, 0, 0, 37, 37, Paper);
            d.CarryIcon.preserveAspect = true;
            var itemShadow = d.CarryIcon.gameObject.AddComponent<Shadow>();
            itemShadow.effectColor = Color.black;
            itemShadow.effectDistance = new Vector2(2, -2);
            d.CarryCount = Quantity(d.CarryIcon.transform);
            d.CarryIcon.gameObject.SetActive(false);
            d.StorageCursor = Etch(d.Layout, LastLightEngraving.Form.Focus, AtlasKind.Star,
                Center, 0, 0, CellSize+5, CellSize+5, Gold);
            d.StorageCursor.name = "Inventory focus";
            d.StorageCursor.gameObject.SetActive(false);
            BuildMoon(d);
            BuildPassage(d);
            return d;
        }

        private RectTransform BuildStoragePanel(Display d)
        {
            RectTransform panel = BuildWindow(d, "储物箱", 252, 258, true);
            panel.anchoredPosition = new Vector2(325f, 72f);
            for (int index = 0; index < d.Storage.Length; index++)
            {
                float x = (index % StorageColumns - 1.5f) * CellStep;
                float y = -84 - index / StorageColumns * CellStep;
                d.Storage[index] = MakeCell(panel, Top, x, y, StorageStart + index, true);
            }
            return panel;
        }

        private RectTransform Window(Display d, Page forPage, string title, int width, int height)
        {
            RectTransform panel = BuildWindow(d, title, width, height, forPage == Page.Backpack);
            int index = (int)forPage - 1;
            d.Menus[index] = panel;
            d.MenuOpacity[index] = panel.gameObject.AddComponent<CanvasGroup>();
            return panel;
        }

        private RectTransform BuildWindow(Display d, string title, int width, int height, bool backpack)
        {
            RectTransform panel = Rect(d.Layout, title, Center, 0, 0, width, height);
            WindowSurface(panel);
            var heading = Label(panel, title, Top, 0, -37, width - 48, 45, 29, backpack ? Paper : MenuTitle);
            Emboss(panel,title,heading,width);
            return panel;
        }

        private void WindowSurface(Transform panel, float thickness = .72f)
        {
            var face=Frame(panel,menuPanel,Glass,thickness);
            face.name="Window surface";
            var emboss=face.gameObject.AddComponent<Shadow>();
            emboss.effectColor=new Color32(1,7,12,140);
            emboss.effectDistance=new Vector2(0,-3.3f);
            var wash=Etch(panel,LastLightEngraving.Form.Wash,AtlasKind.Star,Center,0,0,0,0,new Color32(30,62,69,126));
            Stretch(wash.rectTransform,Vector2.zero,Vector2.one);
            float inset=11/thickness;
            wash.rectTransform.offsetMin=Vector2.one*inset;
            wash.rectTransform.offsetMax=Vector2.one*-inset;
            Frame(panel, menuFrame, WindowBorder, thickness);
        }

        private static float CellX(int column) => (column - 3.5f) * CellStep;

        private Cell MakeCell(Transform parent, Vector2 anchor, float x, float y, int index, bool interactive)
        {
            var cell = new Cell();
            var tile = Plate(parent, "Slot " + (index + 1), anchor, x, y, CellSize, CellSize, Color.clear);
            cell.Inset = Frame(tile.transform, slotPanel, SlotSlate);
            cell.Inset.type = Image.Type.Simple;
            cell.Border = Frame(tile.transform, slotFrame, CellOutline);
            cell.Border.type = Image.Type.Simple;
            if (!interactive)
            {
                cell.SelectionGlow = cell.Border.gameObject.AddComponent<Outline>();
                cell.SelectionGlow.effectColor = new Color32(255, 211, 43, 125);
                cell.SelectionGlow.effectDistance = new Vector2(0.95f, -0.95f);
                cell.SelectionGlow.enabled = false;
            }
            cell.Icon = Plate(tile.transform, "Item icon", Center, 0, 1, 33, 33, Paper);
            cell.Icon.preserveAspect = true;
            var iconShadow = cell.Icon.gameObject.AddComponent<Shadow>();
            iconShadow.effectColor = new Color32(8, 15, 21, 150);
            iconShadow.effectDistance = new Vector2(1f, -1.5f);
            cell.Count = Quantity(tile.transform);
            if (interactive)
            {
                tile.canvasRenderer.cullTransparentMesh = false;
                tile.raycastTarget = true;
                tile.gameObject.AddComponent<LastLightSlotPointer>().Click = rightClick => ClickSlot(index, rightClick);
            }
            return cell;
        }

        private Text Quantity(Transform parent)
        {
            var count = Label(parent, "", Bottom, 0, 1, 45, 19, 14, Paper);
            count.name = "Item quantity";
            count.fontStyle = FontStyle.Bold;
            var outline = count.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color32(9, 14, 18, 255);
            outline.effectDistance = new Vector2(1.55f, -1.55f);
            return count;
        }

        private Slider MakeSlider(Transform parent, int index)
        {
            Image track = Plate(parent, Options.Labels[index], Center, 22, 0, 200, 30, Color.clear);
            RectTransform visuals = ControlVisuals(track);
            Frame(visuals, actionPanel, Ink, 1.16f).name = "Track surface";
            track.canvasRenderer.cullTransparentMesh = false;
            track.raycastTarget = true;
            var slider = track.gameObject.AddComponent<Slider>();
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            slider.transition = Selectable.Transition.None;
            slider.targetGraphic = track;
            Frame(visuals, actionFrame, Rule, 1.16f);
            var feedback = track.gameObject.AddComponent<LastLightMenuButton>();
            feedback.Initialize(slider, visuals);
            var rail = Rect(visuals, "Slider rail", Center, 0, 0, 181, 4);
            Plate(rail, "Track", Center, 0, 0, 181, 5, Held);
            Image fill = Plate(rail, "Fill", Center, 0, 0, 0, 0, Gold);
            Stretch(fill.rectTransform, Vector2.zero, Vector2.one);
            slider.fillRect = fill.rectTransform;
            var handle = Plate(rail, "Handle", Center, 0, 0, 11, 11, Paper);
            handle.rectTransform.localRotation=Quaternion.Euler(0,0,45);
            Plate(handle.transform,"Inset", Center,0,0,5,5,Ink);
            slider.handleRect = handle.rectTransform;
            slider.minValue = Options.Min(index);
            slider.maxValue = Options.Max(index);
            slider.wholeNumbers = index == 1 || index == 3;
            slider.onValueChanged.AddListener(value => ChangeOption(index, value));
            return slider;
        }

        private Image Action(Transform parent, string caption, Vector2 anchor, float x, float y, float w, float h, UnityEngine.Events.UnityAction action)
        {
            Image background = Plate(parent, caption, anchor, x, y, w, h, Color.clear);
            RectTransform visuals = ControlVisuals(background);
            var surface = Frame(visuals, actionPanel, Held, .82f);
            surface.name = "Button surface";
            var border = Frame(visuals, actionFrame, Rule, .82f);
            var text = Label(visuals, caption, Center, 0, 0, w - 16, h, 17, Paper);
            text.fontStyle = FontStyle.Normal;
            background.canvasRenderer.cullTransparentMesh = false;
            background.raycastTarget = true;
            var button = background.gameObject.AddComponent<Button>();
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.transition = Selectable.Transition.None;
            var feedback = background.gameObject.AddComponent<LastLightMenuButton>();
            feedback.Initialize(button, visuals, surface, border, text);
            button.onClick.AddListener(() => { feedback.Confirm(); action(); });
            return background;
        }

        private static RectTransform ControlVisuals(Image hitArea)
        {
            var face = Rect(hitArea.transform, "Control visuals", Center, 0, 0, 0, 0);
            Stretch(face, Vector2.zero, Vector2.one);
            return face;
        }

        private static RectTransform Rect(Transform parent, string name, Vector2 anchor, float x, float y, float w, float h)
        {
            var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        private static void Stretch(RectTransform rt, Vector2 lower, Vector2 upper)
        {
            rt.anchorMin = lower;
            rt.anchorMax = upper;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        private static Image Plate(Transform parent, string name, Vector2 anchor, float x, float y, float w, float h, Color color)
        {
            var plate = Rect(parent, name, anchor, x, y, w, h).gameObject.AddComponent<Image>();
            plate.color = color;
            plate.raycastTarget = false;
            return plate;
        }

        private static Image Frame(Transform parent, Sprite sprite, Color color, float multiplier = 1f)
        {
            Image frame = Plate(parent, "Border", Center, 0, 0, 0, 0, color);
            Stretch(frame.rectTransform, Vector2.zero, Vector2.one);
            frame.sprite = sprite;
            frame.type = Image.Type.Sliced;
            frame.pixelsPerUnitMultiplier = multiplier;
            frame.enabled = sprite != null;
            return frame;
        }

        private void Ornament(Transform parent, float y, float width)
        {
            var line = Plate(parent, "Divider", Center, 0, y, width, 8, Rule);
            line.sprite = divider;
            line.enabled = divider != null;
        }

        private RectTransform MakeMeter(Transform parent, string label, float x, Color color, bool glowing)
        {
            const float width = 218f;
            var track = Plate(parent, label + " bar", Bottom, x, StatusBarY, width, StatusBarThickness, Color.clear);
            Frame(track.transform, statusPanel, Ink, 1.65f).name = "Meter surface";
            var rail = Rect(track.transform, "Bar interior", Center, 0, 0, width - 12, glowing ? 9f : 7f);
            var fill = Plate(rail, "Bar fill", Center, 0, 0, 0, 0, color);
            Stretch(fill.rectTransform, Vector2.zero, Vector2.one);
            if (glowing)
                fill.sprite = energyGlow;
            Frame(track.transform, statusFrame, Rule, 1.65f);
            return fill.rectTransform;
        }

        private RectTransform MakeSprintMeter(Transform parent)
        {
            const float height = StatusBarY + StatusBarThickness * 0.5f;
            const float x = OffhandX - CellSize * 0.5f - StatusBarThickness * 0.5f - 7f;
            var track = Plate(parent, "疾跑 bar", Bottom, x, height * 0.5f, StatusBarThickness, height, Color.clear);
            Frame(track.transform, statusPanel, Ink, 1.65f).name = "Meter surface";
            var rail = Rect(track.transform, "Bar interior", Center, 0, 0, 7f, height - 12f);
            var fill = Plate(rail, "Bar fill", Center, 0, 0, 0, 0, new Color32(65, 147, 235, 255));
            Stretch(fill.rectTransform, Vector2.zero, Vector2.one);
            Frame(track.transform, statusFrame, Rule, 1.65f);
            return fill.rectTransform;
        }

        private static void UpdateMeter(RectTransform fill, float fraction, bool vertical = false)
        {
            float percent = Mathf.Clamp01(fraction);
            fill.anchorMax = vertical ? new Vector2(1f, percent) : new Vector2(percent, 1f);
            fill.gameObject.SetActive(percent > 0f);
        }

        private void UpdateCarryGhost(Display d, bool active, Vector2 pointer)
        {
            d.CarryIcon.gameObject.SetActive(active);
            if (!active) return;
            var ghost = d.CarryIcon.rectTransform;
            if (gamepad)
            {
                bool overButton = focus == InventoryEnd;
                bool empty = !overButton && (GetSlot(focus).Count == 0 ||
                    (focus == transferSource && GetSlot(focus).Count == heldCount));
                var origin = overButton ? d.BagClose.rectTransform : d.StorageCursor.rectTransform;
                var offset = overButton ? new Vector3(88, 8) : empty ? new Vector3(0, 2) : new Vector3(16, 18);
                ghost.position = origin.TransformPoint(offset);
                ghost.localScale = Vector3.one * (empty ? .92f : .72f);
                d.CarryIcon.color = Turquoise;
            }
            else
            {
                ghost.localScale = Vector3.one;
                d.CarryIcon.color = Paper;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(d.Layout, pointer, null, out Vector2 local))
                    ghost.anchoredPosition = local + new Vector2(14, -14);
            }
            d.CarryIcon.sprite = icons[(int)GetSlot(transferSource).Item];
            string quantity = heldCount.ToString();
            if (d.CarryCount.text != quantity) d.CarryCount.text = quantity;
        }

        private void UpdateStorageCursor(Display d)
        {
            bool visible = page == Page.Backpack && gamepad && focus != InventoryEnd;
            d.StorageCursor.gameObject.SetActive(visible);
            if (!visible) return;
            Cell cell = focus >= StorageStart ? d.Storage[LocalSlot(focus)] : d.Bag[focus];
            var cursor = d.StorageCursor.rectTransform;
            var tile = cell.Inset.rectTransform.parent;
            if (cursor.parent != tile)
            {
                cursor.SetParent(tile, false);
                cursor.anchoredPosition = Vector2.zero;
            }
            d.StorageCursor.color = heldCount > 0 ? Turquoise : Gold;
        }

        private Text Label(Transform parent, string value, Vector2 anchor, float x, float y, float w, float h, int size, Color color,
            TextAnchor alignment = TextAnchor.MiddleCenter)
        {
            var label = Rect(parent, value == "" ? "Text" : value, anchor, x, y, w, h).gameObject.AddComponent<Text>();
            label.font = font;
            label.horizontalOverflow=HorizontalWrapMode.Wrap;
            if(h<=41f){label.resizeTextForBestFit=true;label.resizeTextMinSize=Mathf.Max(10,size-3);label.resizeTextMaxSize=size;}
            label.fontSize = size;
            label.color = color;
            label.raycastTarget = false;
            label.alignment = alignment;
            label.text = value;
            return label;
        }

        private void UpdateHud(Display d, bool changed)
        {
            var main = player.MainJourney();
            bool hasSide = player.TryPatrolGuide(out var side);
            bool selected = hasSide && !player.FollowingMain;
            bool preview = !hasSide && player.HasDeskLetter;
            bool pin = player.HasAtlasMark && !DeferPin;
            d.Completed.text=main.completed;
            d.Destination.text=main.destination;
            d.MainSign.color=d.Completed.color=selected || pin ? Muted : Gold;
            d.Destination.color=selected || pin ? Muted : Paper;
            d.SideRow.gameObject.SetActive(hasSide || preview);
            if (hasSide || preview)
            {
                d.PostSign.color=d.Commission.color=selected && !pin ? Turquoise : Muted;
                d.Commission.text=preview ? "塔屋来信" : side.completed;
                d.Errand.text=preview ? "听听厨房的电台" : side.destination;
                d.Errand.color=selected && !pin ? Paper : Muted;
            }
            var guide=selected ? side : main;
            if (page == Page.Pause) d.PoseReadout.text = player.poseStatus;
            if (page == Page.Senses)
            {
                d.SenseCaptions[2].text = player.stereo ? "切换到单目" : "切换到双目";
                d.SenseCaptions[3].text = player.PairAction;
            }
            if(page==Page.Play && !player.Dueling) UpdateCompass(d.Compass, guide.target, guide.landmark);
            d.LostEnergy.gameObject.SetActive(player.LightCapacity<player.MaxLight);
            d.LostEnergy.anchorMin=Vector2.right*(player.LightCapacity/(float)player.MaxLight);
            UpdateMenuTransition(d);
            ShowReading(d);
            PaintSunHUD(d);
            d.GestureLamp.enabled = player.GestureEnabled || player.GestureStandby;
            if (d.GestureLamp.enabled)
            {
                d.GestureLamp.rectTransform.anchoredPosition = d.Aim.rectTransform.anchoredPosition + Vector2.down * (d.Aim.rectTransform.sizeDelta.x * .5f + 15f);
                d.GestureLamp.color = player.GestureStandby ? new Color(.43f, .63f, .79f, .75f) :
                    !player.GestureOnline ? CellOutline :
                    !player.HandInView ? Paper : Color.Lerp(Gold, LuminousYellow, player.LanternCharge);
            }
            UpdateMeter(d.Health, player.Health / player.MaxHealth);
            UpdateMeter(d.Energy, player.LightEnergy / player.MaxLight);
            Color energyTint = player.LightReboundReady ? new Color(.62f, .91f, 1f) : Paper;
            d.Recharge.Refresh(player);
            Color recovery = player.RechargeCool ? new Color(.18f,.58f,.91f) : new Color(1f,.60f,.20f);
            if (!player.LightReboundReady) energyTint = Color.Lerp(energyTint, recovery, player.RechargePulse*.85f);
            d.Energy.GetComponent<Image>().color = Color.Lerp(energyTint, LuminousYellow, player.LanternCharge);
            UpdateMeter(d.Sprint, player.SprintStamina, vertical: true);
            d.Resources.text = player.InputHint ?? player.ProgressNotice ?? player.LampCarryHint ?? string.Empty;
            d.Mission.sizeDelta=new Vector2(266,(hasSide || preview ? 136 : 77)+(d.Resources.text.Length>0 ? 28 : 0));
            d.PauseNotice.text = player.ProgressNotice ?? string.Empty;
            if (!changed) return;
            for (int index = 0; index < d.Hotbar.Length; index++)
                RefreshCell(d.Hotbar[index], index, false);
            RefreshCell(d.Offhand, LastLightInventory.OffhandIndex, false);
        }

        private void RefreshMenu()
        {
            RefreshMenu(left);
            RefreshMenu(right);
        }

        private void RefreshMenu(Display d)
        {
            d.Hud.gameObject.SetActive(page == Page.Play);
            d.dawnVerse.gameObject.SetActive(page==Page.Play && player.SeeingDawn);
            d.Scrim.gameObject.SetActive(page != Page.Play);
            RefreshExtraPage(d);
            if (page==Page.Growth) PaintGrowth(d.growth);
            if (page==Page.Journal) RefreshJournal(d.journal);
            for (int index = 0; index < d.Menus.Length; index++)
            {
                bool visible = index == (int)page - 1;
                if (visible && page!=Page.Prologue && !d.Menus[index].gameObject.activeSelf)
                {
                    d.TransitionMenu = index;
                    d.TransitionStarted = Time.unscaledTime;
                    AnimatePanel(d.Menus[index], d.MenuOpacity[index], 0f);
                }
                d.Menus[index].gameObject.SetActive(visible);
            }
            if(page==Page.Senses)
            {
                d.SenseCaptions[1].text="视角回中";
                d.SenseCaptions[2].text=player.stereo ? "切换到单目" : "切换到双目";
                d.SenseCaptions[3].text=player.PairAction;
                for(int i=0;i<d.SenseButtons.Length;i++) Emphasize(d.SenseButtons[i],i==focus);
            }
            if (page == Page.Pause)
                for (int index = 0; index < d.PauseButtons.Length; index++)
                    Emphasize(d.PauseButtons[index], index == focus);
            if (page == Page.Options)
            {
                for (int index = 0; index < d.Sliders.Length; index++)
                {
                    if (d.Sliders[index]) d.Sliders[index].SetValueWithoutNotify(Options[index]);
                    d.Values[index].text = Options.Display(index);
                    Emphasize(d.OptionRows[index], index == focus);
                }
                Emphasize(d.CompassToggle, focus == LastLightOptions.CompassIndex);
                Emphasize(d.DebugToggle, focus == LastLightOptions.DebugIndex);
                Emphasize(d.MotionToggle, focus == LastLightOptions.MotionBlurIndex);
                DrawDisplayChoice(d);
                Emphasize(d.OptionRows[OptionsBack], focus == OptionsBack);
            }
            if (page == Page.Credits) Emphasize(d.CreditsBack, true);
            bool showStorage = page == Page.Backpack && storage != null;
            if (showStorage && !d.StoragePanel.gameObject.activeSelf)
            {
                d.StorageStarted = Time.unscaledTime;
                AnimatePanel(d.StoragePanel, d.StorageOpacity, 0f);
            }
            d.StoragePanel.gameObject.SetActive(showStorage);
            d.Menus[(int)Page.Backpack - 1].anchoredPosition = showStorage ? new Vector2(-135, 0) : Vector2.zero;
            if (page == Page.Backpack)
            {
                for (int index = 0; index < d.Bag.Length; index++)
                    RefreshCell(d.Bag[index], index, true);
                if (showStorage)
                    for (int index = 0; index < d.Storage.Length; index++)
                        RefreshCell(d.Storage[index], StorageStart + index, true);
                Emphasize(d.BagClose, focus == InventoryEnd);
            }
        }

        private void RefreshCell(Cell cell, int index, bool bag)
        {
            LastLightInventory.Slot slot = GetSlot(index);
            if (bag && index == transferSource) slot.Count -= heldCount;
            cell.Icon.sprite = icons[(int)slot.Item];
            cell.Icon.enabled = slot.Count > 0 && cell.Icon.sprite != null;
            bool infinite = inventory.UsingPalette && slot.Count > 0 && slot.Item >= Supply.Wood;
            int displayCount = infinite ? -2 : slot.Count;
            if (cell.DisplayedCount != displayCount)
            {
                cell.DisplayedCount = displayCount;
                cell.Count.text = infinite ? "∞" : slot.Count > 0 ? slot.Count.ToString() : string.Empty;
            }
            bool equipped = index == inventory.Selected || index == LastLightInventory.OffhandIndex && slot.Count > 0;
            bool highlighted = !bag && equipped;
            cell.Border.color = highlighted ? LuminousYellow : CellOutline;
            cell.Inset.color = highlighted ? FocusInset : slot.Count > 0 ? SlotSlate : EmptySlate;
            if (cell.SelectionGlow) cell.SelectionGlow.enabled = highlighted;
            cell.Icon.color = highlighted ? SlotLine : Paper;
        }

        private void Emphasize(Image plate, bool active)
        {
            if (plate.TryGetComponent(out LastLightMenuButton button))
            {
                button.SetFocus(active);
                return;
            }
            plate.transform.Find("Border").GetComponent<Image>().color = active ? Brass : Color.clear;
            plate.transform.Find("Setting surface").GetComponent<Image>().color = active ? Held : new Color32(18, 40, 50, 110);
        }
    }
}
