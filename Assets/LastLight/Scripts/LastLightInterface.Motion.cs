using UnityEngine;
using UnityEngine.UI;

namespace LastLight
{
    public sealed partial class LastLightInterface
    {
        private const float MenuTransitionTime = .24f;

        private void ActivateFromInput()
        {
            Image primary = FocusedControl(left);
            if (primary && primary.TryGetComponent(out LastLightMenuButton button))
            {
                var selectable = primary.GetComponent<Selectable>();
                if (!selectable.IsInteractable()) return;
                LastLightMenuButton.Sound();
                button.Pulse();
                Image secondary = player.stereo ? FocusedControl(right) : null;
                if (secondary && secondary.TryGetComponent(out LastLightMenuButton other)) other.Pulse();
            }
            Activate(focus);
        }

        private Image FocusedControl(Display d)
        {
            switch (page)
            {
                case Page.Title: return d.TitleButtons[focus];
                case Page.Slots: return focus < FirstDeleteAction ? d.SlotButtons[focus] : d.DeleteSlotButtons[focus - FirstDeleteAction];
                case Page.DeleteSlot: return d.DeleteConfirmationButtons[focus];
                case Page.Routes: return d.RouteButtons[focus];
                case Page.Craft: return d.CraftButtons[focus];
                case Page.Senses: return d.SenseButtons[focus];
                case Page.Growth: return d.growth.buttons[focus];
                case Page.Journal: return d.journal.rows[focus];
                case Page.Pause: return d.PauseButtons[focus];
                case Page.Options:
                    if (focus == LastLightOptions.DebugIndex) return d.DebugToggle;
                    if (focus == LastLightOptions.CompassIndex) return d.CompassToggle;
                    if (focus == LastLightOptions.MotionBlurIndex) return d.MotionToggle;
                    if (focus == SongRow) return d.NextSong;
                    if (focus == ResolutionRow) return d.Larger;
                    return focus == OptionsBack ? d.OptionRows[focus] : null;
                case Page.Credits: return d.CreditsBack;
                case Page.Backpack: return focus == InventoryEnd ? d.BagClose : null;
                default: return null;
            }
        }

        private static void UpdateMenuTransition(Display display)
        {
            if (display.TransitionMenu >= 0)
            {
                int index = display.TransitionMenu;
                float elapsed = Time.unscaledTime - display.TransitionStarted;
                AnimatePanel(display.Menus[index], display.MenuOpacity[index], elapsed);
                if (elapsed >= MenuTransitionTime) display.TransitionMenu = -1;
            }
            if (display.StorageStarted >= 0f)
            {
                float elapsed = Time.unscaledTime - display.StorageStarted;
                AnimatePanel(display.StoragePanel, display.StorageOpacity, elapsed);
                if (elapsed >= MenuTransitionTime) display.StorageStarted = -1f;
            }
        }

        private static void AnimatePanel(RectTransform panel, CanvasGroup opacity, float elapsed)
        {
            float progress = Mathf.SmoothStep(0f, 1f, elapsed / MenuTransitionTime);
            opacity.alpha=Mathf.Lerp(.17f,1f,progress);
            float ease=1-Mathf.Pow(1-Mathf.Clamp01(elapsed/MenuTransitionTime),3);
            panel.localScale=new Vector3(Mathf.Lerp(.94f,1f,ease),Mathf.Lerp(.91f,1f,ease),1);
        }
    }
}
