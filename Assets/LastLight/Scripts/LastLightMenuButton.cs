using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LastLight
{
    [DisallowMultipleComponent]
    internal sealed class LastLightMenuButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
        IPointerEnterHandler, IPointerExitHandler
    {
        private static readonly Color InactiveFace = new Color32(24, 51, 59, 218);
        private static readonly Color ActiveFace = new Color32(243, 225, 184, 255);
        private static readonly Color InactiveEdge = new Color32(118, 150, 145, 240);
        private static readonly Color ActiveEdge = new Color32(252, 226, 162, 255);
        private static readonly Color InactiveText = new Color32(228, 241, 231, 255);
        private static readonly Color ActiveText = new Color32(14, 38, 45, 255);
        private Selectable control;
        private Image surface, border, glyph;
        internal RectTransform Visuals { get; private set; }
        private Text caption;
        private Text[] columns;
        private bool focused, hovering, held, pointerSound, lastAvailable = true;
        private float highlight, pressed, releaseAt;

        internal static void Sound() => LastLightSfx.Play("ui_click", .48f, .02f);

        internal void Initialize(Selectable target, RectTransform visuals, Image face = null, Image edge = null, Text text = null)
        {
            control = target;
            Visuals = visuals;
            surface = face;
            border = edge;
            caption = text;
            Paint(0f);
        }

        internal void AttachGlyph(Image image) => glyph = image;

        internal void AttachColumns(params Text[] values)
        {
            columns = values;
            foreach (var field in columns) field.color = caption.color;
        }

        internal void SetFocus(bool active) => focused = active;

        internal void Confirm()
        {
            if (!pointerSound) Sound();
            pointerSound = false;
            Pulse();
        }

        internal void Pulse()
        {
            releaseAt = Time.unscaledTime + .067f;
            SetPressDepth(Mathf.Max(.68f, pressed));
        }

        public void OnPointerDown(PointerEventData data)
        {
            if (data.button != PointerEventData.InputButton.Left || !control.IsInteractable()) return;
            held = true;
            // Sliders use pointer-down directly. Buttons can also be clicked or submitted without a pointer.
            pointerSound = control is Button;
            Sound();
        }

        public void OnPointerUp(PointerEventData data)
        {
            if (data.button == PointerEventData.InputButton.Left) held = false;
        }

        public void OnPointerEnter(PointerEventData data) => hovering = true;

        public void OnPointerExit(PointerEventData data) => hovering = false;

        private void Update() => Advance(Time.unscaledDeltaTime, Time.unscaledTime);

        private void Advance(float delta, float now)
        {
            bool available = control.IsInteractable();
            float target = !available ? 0f : focused ? 1f : hovering ? .64f : 0f;
            float next = Mathf.MoveTowards(highlight, target, delta * 11f);
            if (next != highlight || available != lastAvailable) Paint(highlight = next);
            float depth = Mathf.MoveTowards(pressed, available && (held || now < releaseAt) ? 1f : 0f,
                delta * (held ? 24f : 15f));
            if (depth != pressed) SetPressDepth(depth);
        }

        private void SetPressDepth(float depth)
        {
            pressed = depth;
            Visuals.localScale = Vector3.one * Mathf.Lerp(1f, .958f, pressed);
        }

        private void Paint(float amount)
        {
            if (!surface) return;
            bool available = lastAvailable = control.IsInteractable();
            surface.color = Color.Lerp(InactiveFace, ActiveFace, amount);
            border.color = available ? Color.Lerp(InactiveEdge, ActiveEdge, amount) : new Color32(53, 65, 71, 255);
            caption.color = available ? Color.Lerp(InactiveText, ActiveText, amount) : new Color32(174, 186, 192, 255);
            if (glyph) glyph.color = caption.color;
            if (columns != null) foreach (var field in columns) field.color = caption.color;
        }

        private void OnDisable()
        {
            held = hovering = pointerSound = false;
            pressed = releaseAt = 0f;
            if (Visuals) Visuals.localScale = Vector3.one;
        }
    }
}
