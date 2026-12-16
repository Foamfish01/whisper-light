using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LastLight
{
    public sealed partial class LastLightInterface
    {
        private Page optionsHome = Page.Pause;
        private const int SlotBack = LastLightPlayer.ProgressSlots;
        private const int FirstDeleteAction = SlotBack + 1;
        private bool creatingSlot;
        private int pendingDelete = -1;
        private string deleteStatus = "";
        private readonly bool[] deletableSlots = new bool[LastLightPlayer.ProgressSlots];
        private string menuStatus = "";
        private readonly bool[] availableSlots = new bool[LastLightPlayer.ProgressSlots];
        private readonly string[] slotLabels = new string[LastLightPlayer.ProgressSlots];

        internal void OpenStartMenu() => Show(Page.Title);

        private void BuildWorkshopAndTitle(Display d)
        {
            BuildRoutes(d);
            BuildEvening(d);
            var slots = Window(d, Page.Slots, "选择存档", 448, 405);
            for (int i = 0; i < availableSlots.Length; i++)
            {
                int row = i;
                int y = -93 - i * 48;
                d.SlotButtons[i] = Action(slots, "存档", Top, -48, y, 254, 39, () => Activate(row));
                d.SlotText[i] = d.SlotButtons[i].GetComponentInChildren<Text>();
                d.DeleteSlotButtons[i] = Action(slots, "删除", Top, 137, y, 92, 39, () => Activate(FirstDeleteAction + row));
            }
            d.SlotStatus = Label(slots, "", Bottom, 0, 76, 368, 22, 14, Muted);
            d.SlotButtons[SlotBack] = Action(slots, "返回", Bottom, 0, 34, 148, 38, GoBack);

            var deletion = Window(d, Page.DeleteSlot, "删除存档", 414, 221);
            d.DeleteQuestion = Label(deletion, "", Top, 0, -97, 366, 27, 18, Paper);
            d.DeleteStatus = Label(deletion, "", Top, 0, -130, 366, 24, 14, Muted);
            d.DeleteConfirmationButtons[0] = Action(deletion, "取消", Bottom, -83, 38, 140, 39, GoBack);
            d.DeleteConfirmationButtons[1] = Action(deletion, "确认删除", Bottom, 83, 38, 140, 39, () => Activate(1));

            var craft = Window(d, Page.Craft, "灯火工坊", 548, 422);
            var headings = new[] { "配方", "木料", "石料", "辉光", "退雾半径" };
            int[] x = { -142, -44, 22, 88, 175 };
            for (int i=0; i<headings.Length; i++)
            {
                Label(craft, headings[i], Top, x[i], -76, 88, 22, 14, Brass);
                if (i>0 && i<4) d.WorkshopStock[i-1] = Label(craft, "", Top, x[i], -96, 64, 19, 12, Turquoise);
            }
            int refine = LastLightPlayer.LampRecipes.Length;
            for (int i = 0; i <= refine; i++)
            {
                int row = i;
                bool shard = i == refine;
                var lamp = LastLightPlayer.LampRecipes[shard ? 0 : i];
                var entry = d.CraftButtons[i] = Action(craft, shard ? "凝炼辉光" : lamp.label, Top, 0, -137 - i*50, 466, 41, () => Activate(row));
                var button = entry.GetComponent<LastLightMenuButton>();
                var title = entry.GetComponentInChildren<Text>();
                title.rectTransform.anchoredPosition = new Vector2(x[0],0);
                title.rectTransform.sizeDelta = new Vector2(95,34);
                var glyph = Plate(button.Visuals, "Recipe icon", Center, -204, 0, 23, 23, Paper);
                glyph.sprite = icons[(int)(shard ? Supply.GlowShard : lamp.item)];
                glyph.preserveAspect = true;
                glyph.enabled = glyph.sprite != null;
                button.AttachGlyph(glyph);
                Text Cost(int col, string value) => Label(button.Visuals,value,Center,x[col],0,72,31,16,Paper);
                button.AttachColumns(Cost(1,shard?"1":lamp.wood.ToString()), Cost(2,shard?"2":lamp.stone==0?"—":lamp.stone.ToString()),
                    Cost(3,shard?"+1":lamp.glow.ToString()),Cost(4,shard?"—":lamp.radius.ToString("0")+" m"));
            }
            d.CraftStatus = Label(craft, "", Bottom, 0, 75, 490, 24, 14, Muted);
            d.CraftButtons[refine + 1] = Action(craft, "返回", Bottom, 0, 33, 148, 37, GoBack);
        }

        private void OpenSaveSlots(bool create)
        {
            creatingSlot = create;
            pendingDelete = -1;
            RefreshSaveSlots();
            Show(Page.Slots);
            int initial = System.Array.IndexOf(availableSlots, true);
            focus = initial >= 0 ? initial : FocusSaveSlotFrom(0, 1, false);
            RefreshMenu();
        }

        private void RefreshSaveSlots()
        {
            for (int i = 0; i < availableSlots.Length; i++)
            {
                slotLabels[i] = player.ProgressSlotLabel(i, out bool readable, out bool empty);
                availableSlots[i] = creatingSlot ? empty : readable;
                deletableSlots[i] = !empty;
            }
            menuStatus = System.Array.IndexOf(availableSlots, true) < 0
                ? creatingSlot ? "没有空档位" : "没有可读取的存档" : "";
        }

        private int FocusSaveSlotFrom(int row, int step, bool preferDelete)
        {
            for (; row >= 0 && row < SlotBack; row += step)
            {
                if (deletableSlots[row] && (preferDelete || !availableSlots[row]))
                    return FirstDeleteAction + row;
                if (availableSlots[row]) return row;
            }
            return SlotBack;
        }

        private void MoveSaveSlotFocus(Vector2Int delta)
        {
            bool deleting = focus >= FirstDeleteAction;
            int row = deleting ? focus - FirstDeleteAction : focus;
            if (delta.y != 0)
            {
                int next = FocusSaveSlotFrom(row - delta.y, -delta.y, deleting);
                if (next != SlotBack || delta.y < 0) focus = next;
            }
            else if (row < SlotBack)
            {
                if (delta.x > 0 && deletableSlots[row]) focus = FirstDeleteAction + row;
                else if (delta.x < 0 && availableSlots[row]) focus = row;
            }
        }

        private void CloseDeleteSlot(bool deleted)
        {
            int row = pendingDelete;
            pendingDelete = -1;
            RefreshSaveSlots();
            if (deleted) menuStatus = $"存档 {row + 1} 已删除";
            Show(Page.Slots);
            focus = FocusSaveSlotFrom(row, 1, !deleted);
            if (focus == SlotBack) focus = FocusSaveSlotFrom(row - 1, -1, false);
            RefreshMenu();
        }

        private void SelectExtraPage(int index)
        {
            if (page == Page.Routes) { ChooseRoute(index); return; }
            if (page == Page.Title)
            {
                if (index <= 1) OpenSaveSlots(index == 0);
                else if (index == 2) { optionsHome = Page.Title; Show(Page.Options); }
                else if (index == 3) BeginStory(true);
                else if (index == 4) Application.Quit();
            }
            else if (page == Page.Slots)
            {
                if (index == SlotBack) { GoBack(); return; }
                if (index >= FirstDeleteAction)
                {
                    int row = index - FirstDeleteAction;
                    if (!deletableSlots[row]) return;
                    pendingDelete = row;
                    deleteStatus = "该存档的进度将永久删除。";
                    Show(Page.DeleteSlot);
                }
                else if (availableSlots[index] && player.StartProgressSlot(index, !creatingSlot))
                {
                    if (creatingSlot) BeginStory(false);
                    else EnterValley();
                }
                else { menuStatus = "这个档位暂时无法使用"; RefreshMenu(); }
            }
            else if (page == Page.DeleteSlot)
            {
                if (index == 0) GoBack();
                else if (player.DeleteProgressSlot(pendingDelete)) CloseDeleteSlot(true);
                else
                {
                    deleteStatus = "暂时无法删除，请重试。";
                    RefreshMenu();
                }
            }
            else if (page == Page.Craft)
            {
                if (index == LastLightPlayer.LampRecipes.Length + 1) { GoBack(); return; }
                if (!player.AtWorkshop(WorkshopSource)) { Show(Page.Play); return; }
                bool crafted = player.CraftLamp(index);
                if (crafted) LastLightSfx.Play("craft", .62f);
                menuStatus = crafted && player.DebugMode ? "调试模式 · 无限供应" : crafted ? (index == LastLightPlayer.LampRecipes.Length
                    ? "辉光已放入背包" : "灯具已放入背包")
                    : index == LastLightPlayer.LampRecipes.Length && !player.GlowCraftUnlocked
                        ? "解除林路结界后可凝炼辉光" : "材料不足或背包已满";
                RefreshMenu();
            }
        }

        private void RefreshExtraPage(Display d)
        {
            if (page == Page.Routes) RefreshRoutes(d);
            if (page == Page.Title)
                for (int i = 0; i < d.TitleButtons.Length; i++) Emphasize(d.TitleButtons[i], focus == i);
            if (page == Page.Slots)
            {
                for (int i = 0; i < availableSlots.Length; i++)
                {
                    var row = d.SlotButtons[i].rectTransform;
                    row.anchoredPosition = new Vector2(deletableSlots[i] ? -48 : 4, row.anchoredPosition.y);
                    row.sizeDelta = new Vector2(deletableSlots[i] ? 254 : 358, 39);
                    d.SlotText[i].text = $"存档 {i + 1}    {slotLabels[i]}";
                    d.SlotButtons[i].GetComponent<Button>().interactable = availableSlots[i];
                    Emphasize(d.SlotButtons[i], focus == i && availableSlots[i]);
                    d.DeleteSlotButtons[i].gameObject.SetActive(deletableSlots[i]);
                    Emphasize(d.DeleteSlotButtons[i], focus == FirstDeleteAction + i && deletableSlots[i]);
                }
                Emphasize(d.SlotButtons[SlotBack], focus == SlotBack);
                d.SlotStatus.text = menuStatus;
            }
            if (page == Page.DeleteSlot)
            {
                d.DeleteQuestion.text = $"确定删除存档 {pendingDelete + 1}？";
                d.DeleteStatus.text = deleteStatus;
                for (int i = 0; i < d.DeleteConfirmationButtons.Length; i++)
                    Emphasize(d.DeleteConfirmationButtons[i], focus == i);
            }
            if (page == Page.Craft)
            {
                for (int i = 0; i < d.CraftButtons.Length; i++) Emphasize(d.CraftButtons[i], focus == i);
                for (int j=0;j<3;j++)
                    d.WorkshopStock[j].text = "持有 " + inventory.Stock(LastLightPlayer.SheetCurrency((j+1)%3));
                d.CraftStatus.text = menuStatus;
            }
        }

        private void ReturnToTitle()
        {
            if (!player.SaveProgress(true)) return;
            player.KeepTrackingForTitle();
            SceneManager.LoadScene(player.gameObject.scene.name);
        }
    }
}
