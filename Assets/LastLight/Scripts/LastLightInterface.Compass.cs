using UnityEngine;
using UnityEngine.UI;

namespace LastLight
{
    public sealed partial class LastLightInterface
    {
        private const float CompassWidth = 396f;
        private const float CompassHalfArc = 65f;
        private const int CompassTickStep = 15;
        private static readonly string[] CompassCardinals = { "N", "E", "S", "W" };
        private bool compassVisible => Options.Compass;
        internal bool DeferPin { get; set; }
        private bool horizontalLatched;
        internal void FollowJourney()
        {
            DeferPin = player.HasAtlasMark;
        }
        private float compassHeading;
        private LastLightActionTarget nearestThreat;
        private float nextThreatCheck;

        private sealed class CompassDisplay
        {
            internal RectTransform Root, LabelPlate;
            internal Text Marker, Caption, Flank;
            internal LastLightEngraving Enemy;
            internal Image Lantern;
            internal readonly Image[] Ticks = new Image[11];
            internal readonly Text[] Bearings = new Text[11];
            internal string Destination;
            internal int Distance = -1, Elevation;
        }

        private CompassDisplay BuildCompass(Transform parent)
        {
            var c = new CompassDisplay();
            c.Root = Rect(parent, "Mission compass", Top, 0, -12, CompassWidth, 59);
            c.Root.pivot = Top;
            var face = Plate(c.Root, "Compass ribbon", Top, 0, -24, CompassWidth, 22,
                new Color32(14, 25, 31, 212));
            Frame(face.transform, meterFrame, WindowBorder, 1.3f);
            for (int i = 0; i < c.Ticks.Length; i++)
            {
                var tick = c.Ticks[i] = Plate(face.transform, "Bearing tick", Center, 0, 0, 1, 8, Rule);
                c.Bearings[i] = Label(tick.transform, "", Center, 0, 16, 28, 19, 15, Paper);
                var shadow = c.Bearings[i].gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color32(9, 16, 21, 215);
                shadow.effectDistance = new Vector2(.8f, -.8f);
            }

            Plate(face.transform, "Forward index", Center, 0, -8, 1.5f, 11, Paper);
            c.Marker = Label(face.transform, "", Center, 0, 0, 22, 22, 16, Gold);
            c.Lantern = Plate(c.Marker.transform,"Guide lantern", Center,0,0,18,19,Gold);
            c.Lantern.sprite = icons[(int)Supply.Lantern];
            c.Lantern.preserveAspect=true;
            var rim=c.Lantern.gameObject.AddComponent<Shadow>();
            rim.effectColor=new Color32(55,30,4,240);
            rim.effectDistance=new Vector2(1,-1);
            c.LabelPlate = Rect(face.transform, "Mission waypoint label", Center, 0, -24, 150, 22);
            WindowSurface(c.LabelPlate, 1.45f);
            c.Caption = Label(c.LabelPlate, "", Center, 0, 0, 140, 20, 13, Paper);
            c.Flank = Label(face.transform, "", Center, 0, -11, 16, 15, 11, new Color32(255,135,102,255));
            c.Enemy = Etch(c.Flank.transform, LastLightEngraving.Form.Symbol, AtlasKind.Danger,
                Center, 0, 0, 15, 15, new Color32(255,135,102,255));
            var outline = c.Enemy.gameObject.AddComponent<Outline>();
            outline.effectDistance = new Vector2(1, -1);
            outline.effectColor = new Color32(39,14,12,244);
            c.Root.gameObject.SetActive(false);
            return c;
        }


        private void UpdateCompass(CompassDisplay c, Transform target, string landmark)
        {
            c.Root.gameObject.SetActive(compassVisible);
            if (!compassVisible || !player.view) return;
            Vector3 forward = player.view.transform.forward;
            if (forward.x * forward.x + forward.z * forward.z > .0001f)
                compassHeading = Bearing(forward);

            int first = Mathf.FloorToInt((compassHeading - CompassHalfArc) / CompassTickStep);
            for (int i = 0; i < c.Ticks.Length; i++)
            {
                int tickIndex = first + i;
                float angle = tickIndex * CompassTickStep - compassHeading;
                Image tick = c.Ticks[i];
                bool visible = Mathf.Abs(angle) <= CompassHalfArc;
                tick.gameObject.SetActive(visible);
                if (!visible) continue;
                bool cardinal = tickIndex % 6 == 0;
                tick.rectTransform.anchoredPosition = new Vector2(CompassX(angle), 0f);
                tick.rectTransform.sizeDelta = cardinal ? new Vector2(1.5f, 13f) : new Vector2(1f, tickIndex % 2 == 0 ? 9f : 5f);
                tick.color = cardinal ? Muted : Rule;
                c.Bearings[i].text = cardinal ? CompassCardinals[(tickIndex / 6 + 4) % 4] : "";
            }

            UpdateThreat(c);
            bool pinned=player.HasAtlasMark && !DeferPin;
            c.Marker.gameObject.SetActive(pinned || target);
            c.LabelPlate.gameObject.SetActive(pinned || target);
            if (!pinned && !target) return;
            if(pinned)landmark=player.AtlasMarkName;

            Vector3 offset = pinned ? new Vector3(player.AtlasMark.x-player.head.position.x,0,player.AtlasMark.y-player.head.position.z) :
                target.position - player.head.position;
            float delta = offset.x * offset.x + offset.z * offset.z < .25f
                ? 0f : Mathf.DeltaAngle(compassHeading, Bearing(offset));
            float x = Mathf.Clamp(CompassX(delta), -CompassWidth * .5f + 12f, CompassWidth * .5f - 12f);
            c.Marker.rectTransform.anchoredPosition = new Vector2(x, 1f);
            c.Marker.text = delta < -CompassHalfArc ? "◀" : delta > CompassHalfArc ? "▶" : "";
            c.Lantern.enabled = Mathf.Abs(delta)<=CompassHalfArc;
            c.Lantern.color = Color.Lerp(Gold,Paper,.32f+.22f*Mathf.Sin(Time.unscaledTime*2.6f));
            c.LabelPlate.anchoredPosition = new Vector2(Mathf.Clamp(x, -CompassWidth * .5f + 76f, CompassWidth * .5f - 76f), nearestThreat ? -37f : -24f);
            int distance = Mathf.RoundToInt(offset.magnitude);
            int elevation = offset.y > 4f ? 1 : offset.y < -4f ? -1 : 0;
            if (c.Destination == landmark && c.Distance == distance && c.Elevation == elevation) return;
            c.Destination = landmark;
            c.Distance = distance;
            c.Elevation = elevation;
            string grade = elevation > 0 ? " ↑" : elevation < 0 ? " ↓" : "";
            c.Caption.text = $"{landmark}  {distance} m{grade}";
        }

        private void UpdateThreat(CompassDisplay c)
        {
            if (Time.unscaledTime >= nextThreatCheck || (nearestThreat && !nearestThreat.Hostile))
            {
                nearestThreat = LastLightActionTarget.Nearest(player.head.position);
                nextThreatCheck = Time.unscaledTime + .13f;
            }
            c.Flank.gameObject.SetActive(nearestThreat != null);
            if (!nearestThreat) return;
            Vector3 diff = nearestThreat.transform.position - player.head.position;
            float delta = Mathf.DeltaAngle(compassHeading, Bearing(diff));
            bool outside = Mathf.Abs(delta) > CompassHalfArc;
            float x = Mathf.Clamp(CompassX(delta), -CompassWidth * .5f + 19, CompassWidth * .5f - 19);
            c.Flank.rectTransform.anchoredPosition = new Vector2(x, -16);
            c.Flank.text = !outside ? "" : delta < 0 ? "◀" : "▶";
            c.Enemy.rectTransform.anchoredPosition = new Vector2(outside ? -Mathf.Sign(delta)*14 : 0, 0);
            float near = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(4,24,diff.magnitude));
            c.Enemy.rectTransform.localScale = Vector3.one * (1 + near*(.14f+.07f*Mathf.Sin(Time.unscaledTime*4)));
            c.Enemy.color = Color.Lerp(new Color32(240,147,115,230),new Color32(255,83,60,255),near);
        }

        private static float Bearing(Vector3 direction) =>
            Mathf.Repeat(Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg, 360f);

        private static float CompassX(float headingOffset) => headingOffset * (CompassWidth * .5f - 10f) / CompassHalfArc;
    }
}
