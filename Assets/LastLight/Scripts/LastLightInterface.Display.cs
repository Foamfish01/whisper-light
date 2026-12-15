using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LastLight
{
    public sealed partial class LastLightInterface
    {
        private const int ResolutionRow=LastLightOptions.Count;
        private const int OptionsBack=ResolutionRow+1;
        private const string WidthKey="LastLight.Display.Width";
        private const string HeightKey="LastLight.Display.Height";
        private Canvas uiCanvas;
        private readonly List<Vector2Int> sizes=new List<Vector2Int>();
        private Vector2Int nativeSize;
        private Vector2Int? requestedSize;
        private float requestDeadline;

        private void ReadDisplaySizes()
        {
            var display=UnityEngine.Display.main;
            nativeSize=new Vector2Int(display.systemWidth,display.systemHeight);
            if(nativeSize.x<=0 || nativeSize.y<=0)
                nativeSize=new Vector2Int(Screen.currentResolution.width,Screen.currentResolution.height);
            sizes.Clear();
            void Add(int w,int h)
            {
                var size=new Vector2Int(w,h);
                if(w>0 && h>0 && w<=nativeSize.x && h<=nativeSize.y && !sizes.Contains(size)) sizes.Add(size);
            }
            Add(1280,720); Add(1600,900); Add(1920,1080); Add(2560,1440); Add(3840,2160);
            Add(nativeSize.x,nativeSize.y);
        }

        private void RestoreDisplaySize()
        {
            ReadDisplaySizes();
#if UNITY_STANDALONE && !UNITY_EDITOR
            var last=new Vector2Int(PlayerPrefs.GetInt(WidthKey),PlayerPrefs.GetInt(HeightKey));
            if(!sizes.Contains(last) || (Screen.width==last.x && Screen.height==last.y)) return;
            // Respect an explicit launch size, including automated and accessibility setups.
            foreach(string arg in System.Environment.GetCommandLineArgs())
                if(arg=="-screen-width" || arg=="-screen-height") return;
            ApplySize(last);
#endif
        }

        private void ApplySize(Vector2Int size)
        {
#if !UNITY_EDITOR
            // Use a borderless window for the panel's native size, keeping the desktop mode intact.
            bool fill=Screen.fullScreen || size.x>=nativeSize.x || size.y>=nativeSize.y;
            requestedSize=size;
            requestDeadline=Time.unscaledTime+2;
            Screen.SetResolution(size.x,size.y,fill ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
#endif
        }

        private void ConfirmDisplaySize()
        {
            if(!requestedSize.HasValue) return;
            var actual=new Vector2Int(Screen.width,Screen.height);
            if(actual==requestedSize.Value)
            {
                PlayerPrefs.SetInt(WidthKey,actual.x);
                PlayerPrefs.SetInt(HeightKey,actual.y);
                saveOptions=true;
            }
            else if(Time.unscaledTime<requestDeadline) return;
            requestedSize=null;
            if(page==Page.Options) RefreshMenu();
        }

        private void StepResolution(int direction)
        {
            if(requestedSize.HasValue) return;
            ReadDisplaySizes();
            if(sizes.Count==0) return;
            int current=sizes.IndexOf(new Vector2Int(Screen.width,Screen.height));
            int next;
            if(current>=0) next=(current+direction+sizes.Count)%sizes.Count;
            else
            {
                next=sizes.FindIndex(s=>s.x*s.y>Screen.width*Screen.height);
                if(next<0) next=sizes.Count;
                next=(next+(direction<0 ? -1 : 0)+sizes.Count)%sizes.Count;
            }
            focus=ResolutionRow;
            ApplySize(sizes[next]);
            RefreshMenu();
        }

        private void BuildDisplayChoice(Display d,RectTransform panel)
        {
            var row=d.OptionRows[ResolutionRow]=Plate(panel,"Resolution",Top,0,-72-ResolutionRow*37,476,34,Color.clear);
            Frame(row.transform,actionPanel,Tile,1.16f).name="Setting surface";
            Frame(row.transform,actionFrame,WindowBorder,1.16f);
            Label(row.transform,"分辨率",Center,-158,0,128,30,16,Paper,TextAnchor.MiddleLeft);
            d.Smaller=Action(row.transform,"＜",Center,-63,0,44,30,()=>StepResolution(-1));
            d.Larger=Action(row.transform,"＞",Center,177,0,44,30,()=>StepResolution(1));
            d.SizeLabel=Label(row.transform,"",Center,57,0,186,31,17,Gold);
        }

        private void DrawDisplayChoice(Display d)
        {
            var size=requestedSize ?? new Vector2Int(Screen.width,Screen.height);
            d.SizeLabel.text=size.x+" × "+size.y;
#if UNITY_EDITOR
            d.SizeLabel.text+=" · 预览";
            d.Smaller.GetComponent<Button>().interactable=false;
            d.Larger.GetComponent<Button>().interactable=false;
#endif
            Emphasize(d.OptionRows[ResolutionRow],focus==ResolutionRow);
            Emphasize(d.Larger,focus==ResolutionRow);
        }
    }
}
