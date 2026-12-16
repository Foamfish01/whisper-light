using UnityEngine;
using UnityEngine.UI;

namespace LastLight
{
    public sealed partial class LastLightInterface
    {
        private sealed class SightDisplay
        {
            internal RectTransform Root, Fill, Echo;
            internal CanvasGroup Visibility;
            internal Text Title, Hint, Count;
            internal Image Track;
            internal LastLightEngraving Emblem;
            internal string LastTitle;
            internal int LastCurrent=-1, LastMax;
            internal AtlasKind LastKind;
        }

        private float focusBlend, readingOpacity, sightShift, seenHealth, delayedHealth, resumeDrain;
        private LightReading visibleReading;
        // Render fine lettering at double density so it stays legible on a scaled canvas.
        private static void CrispReading(Text text)
        {
            text.rectTransform.sizeDelta *= 2f;
            text.rectTransform.localScale = new Vector3(.5f,.5f,1);
            text.fontSize *= 2;
            text.resizeTextMaxSize *= 2;
            text.resizeTextMinSize *= 2;
        }

        private SightDisplay BuildReading(Transform parent)
        {
            var s=new SightDisplay();
            s.Root=Rect(parent,"Field reading",Top,0,-54,262,65);
            s.Visibility=s.Root.gameObject.AddComponent<CanvasGroup>();
            s.Visibility.blocksRaycasts=s.Visibility.interactable=false;
            s.Visibility.alpha=0;
            Frame(s.Root,menuPanel,new Color32(6,19,24,244),1.28f);
            Frame(s.Root,menuFrame,new Color32(181,156,107,215),1.28f);
            s.Emblem=Etch(s.Root,LastLightEngraving.Form.Symbol,AtlasKind.Star,Center,-102,2,27,27,Gold);
            Plate(s.Root,"Seam",Center,-79,1,1,33,new Color32(176,151,96,122));
            s.Title=Label(s.Root,"",Center,-5,11,126,23,17,Paper,TextAnchor.MiddleLeft);
            s.Count=Label(s.Root,"",Center,80,11,67,22,13,Gold,TextAnchor.MiddleRight);
            s.Hint=Label(s.Root,"",Center,22,-9,180,21,13,Muted,TextAnchor.MiddleLeft);
            CrispReading(s.Title);
            CrispReading(s.Count);
            CrispReading(s.Hint);
            s.Track=Plate(s.Root,"Vitality",Center,22,-21,180,3,new Color32(64,44,42,244));
            s.Echo=Plate(s.Track.transform,"Recent hit",Center,0,0,0,0,Gold).rectTransform;
            s.Fill=Plate(s.Track.transform,"Remaining",Center,0,0,0,0,new Color32(239,110,80,255)).rectTransform;
            Stretch(s.Echo,Vector2.zero,Vector2.one);
            Stretch(s.Fill,Vector2.zero,Vector2.one);
            return s;
        }

        // Sample once for both eyes. All fixed text remains on the HUD plane.
        private void AdvanceReading()
        {
            if(page!=Page.Play)
            {
                focusBlend=readingOpacity=sightShift=0;
                visibleReading=default;
                return;
            }
            float dt=Mathf.Min(.06f,Time.unscaledDeltaTime);
            var reading=player.Reading;
            bool known=!string.IsNullOrEmpty(reading.Name);
            float amount=known?1f:player.SurfaceInSight?.32f:0;
            focusBlend=Mathf.Lerp(focusBlend,amount,1-Mathf.Exp(-dt*15));
            if(known){
                float ratio=reading.Maximum>0?Mathf.Clamp01(reading.Health/reading.Maximum):0;
                if(visibleReading.Name!=reading.Name || visibleReading.Maximum!=reading.Maximum){
                    delayedHealth=ratio;
                    readingOpacity=Mathf.Min(readingOpacity,.43f);
                }
                else if(ratio<seenHealth)resumeDrain=Time.unscaledTime+.22f;
                seenHealth=ratio;
                if(delayedHealth<ratio)delayedHealth=ratio;
                if(Time.unscaledTime>resumeDrain)delayedHealth=Mathf.MoveTowards(delayedHealth,ratio,dt*1.8f);
                visibleReading=reading;
            }
            readingOpacity=Mathf.MoveTowards(readingOpacity,known?1:0,dt*(known?9:7));
            if(!known && readingOpacity<=0)visibleReading=default;
            float pixels=0;
            if(player.stereo && player.FocusDepth>0)
            {
                float focal=.5f*Screen.height/Mathf.Tan(player.view.fieldOfView*.5f*Mathf.Deg2Rad);
                pixels=Mathf.Min(.032f*focal/Mathf.Max(1.5f,player.FocusDepth),Screen.width*.0065f);
            }
            sightShift=player.stereo?Mathf.Lerp(sightShift,pixels,1-Mathf.Exp(-dt*14)):0;
        }

        private void ShowReading(Display d)
        {
            var a=d.Aim.rectTransform;
            a.anchoredPosition=Vector2.right*(d==left?sightShift:-sightShift)/Mathf.Max(.01f,d.Layout.localScale.x*uiCanvas.scaleFactor);
            a.sizeDelta=Vector2.one*(Options.Crosshair*(player.stereo ? 1.18f : 1f)*(1+player.AttackPulse*.15f+focusBlend*.18f));
            a.localRotation=Quaternion.Euler(0,0,focusBlend*29);
            bool enemy=visibleReading.Maximum>0;
            d.Aim.color=Color.Lerp(Paper,enemy?new Color32(255,192,134,255):Gold,focusBlend);
            var s=d.Sight;
            s.Visibility.alpha=readingOpacity;
            if(readingOpacity<=0)return;
            float center=player.stereo
                ? -d.Compass.Root.anchoredPosition.y+(compassVisible ? 111f : 47f)
                : (compassVisible ? 110f : 49f);
            // The recovery row is independent of quest tracking. Its bottom edge also
            // reserves space when the task compass has been switched off.
            if (d.Compass.ReadingTop>0)
                center=Mathf.Max(center,d.Compass.ReadingTop+s.Root.sizeDelta.y*.5f+6f);
            s.Root.anchoredPosition=Vector2.down*(center-5*(1-readingOpacity));
            if(s.LastTitle!=visibleReading.Name || s.LastKind!=visibleReading.Icon)
            {
                s.LastTitle=s.Title.text=visibleReading.Name;
                s.LastKind=visibleReading.Icon;
                s.Emblem.Style(LastLightEngraving.Form.Symbol,s.LastKind,enemy?new Color32(253,151,106,255):Gold);
                s.Track.gameObject.SetActive(enemy);
                float width=enemy ? 111f : 180f;
                s.Title.rectTransform.sizeDelta=new Vector2(width*2f,46);
                s.Title.rectTransform.anchoredPosition=new Vector2(-68f+width*.5f,11f);
            }
            s.Hint.text=visibleReading.Detail??"";
            int current=Mathf.CeilToInt(visibleReading.Health), max=Mathf.CeilToInt(visibleReading.Maximum);
            if(current!=s.LastCurrent || max!=s.LastMax)
            {
                s.LastCurrent=current; s.LastMax=max;
                s.Count.text=enemy?current+" / "+max:"";
            }
            if(enemy){
                s.Fill.anchorMax=new Vector2(seenHealth,1);
                s.Echo.anchorMax=new Vector2(delayedHealth,1);
            }
        }
    }
}
