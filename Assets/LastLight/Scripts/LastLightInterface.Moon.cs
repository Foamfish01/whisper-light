using UnityEngine;
using UnityEngine.UI;

namespace LastLight
{
    public sealed partial class LastLightInterface
    {
        internal const string GameTitle = "掬月归山";

        // The title and both eyes share a single score, cue track and story clock.
        private static readonly string[] StoryLines =
        {
            "从前，站在瞭望塔上，能看见一路灯火通到湖边。",
            "那晚，浓雾从湖面漫上来。\n先是渡口，接着是林子，路灯一盏盏灭了。",
            "林间的塔被缠灯兽占了。\n湖岸塔下，沉钟守卫挡住了去路。",
            "整条山路，只剩瞭望塔的灯还亮着。",
            "你在塔屋醒来。桌上放着一盏提灯，\n灯下压着一封没有落款的信。",
            "「请把山下两座塔的灯点起来。\n雾散了，我们就能回家了。」"
        };
        private static readonly float[] StoryHolds = { 3.25f, 6.7f, 4.45f, 3.45f, 4.65f, 5.5f };
        private static readonly string[] StorySounds = { "Moonfall", "Fireflies", "Watchfire", "EmptyTower", "Unfold", "WaterLetter" };
        private readonly AudioClip[] storyClips = new AudioClip[StorySounds.Length];
        private AudioSource moonMusic, moonFoley;
        private Material moonInk;
        private float leafTime, storyClock;
        private int leaf;
        private bool replay;
        private sealed class MoonPanel
        {
            internal Text Lines;
            internal CanvasGroup TextGroup;
            internal Image[] Marks;
        }

        private void InitMoon()
        {
            var shader=Resources.Load<Shader>("LastLightMoonStory");
            if(shader && shader.isSupported) moonInk=new Material(shader);
            AudioSource Voice(string id)
            {
                var child=new GameObject(id);
                child.transform.SetParent(transform,false);
                var voice=child.AddComponent<AudioSource>();
                voice.playOnAwake=false;
                voice.spatialBlend=0;
                voice.dopplerLevel=0;
                return voice;
            }
            moonMusic=Voice("月下归山");
            moonMusic.clip=Resources.Load<AudioClip>("MoonScore/MoonHome");
            moonMusic.loop=true;
            moonMusic.volume=0;
            moonFoley=Voice("序章 · 回响");
            for(int i=0;i<StorySounds.Length;i++) storyClips[i]=Resources.Load<AudioClip>("MoonScore/"+StorySounds[i]);
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            // Keep the Unity product key for existing progress and PlayerPrefs.
            // Only the window owned by this player gets the localized caption.
            var hwnd=GetActiveWindow();
            if(hwnd!=System.IntPtr.Zero)
            {
                GetWindowThreadProcessId(hwnd,out uint owner);
                if(owner==GetCurrentProcessId()) SetWindowTextW(hwnd,GameTitle);
            }
#endif
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern System.IntPtr GetActiveWindow();
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(System.IntPtr hwnd,out uint processId);
        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern uint GetCurrentProcessId();
        [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode,ExactSpelling=true)]
        private static extern bool SetWindowTextW(System.IntPtr handle,string caption);
#endif

        private void BuildMoon(Display d)
        {
            var panel=Rect(d.Layout,"无名信",Center,0,0,0,0);
            Stretch(panel,Vector2.zero,Vector2.one);
            int slot=(int)Page.Prologue-1;
            d.Menus[slot]=panel;
            d.MenuOpacity[slot]=panel.gameObject.AddComponent<CanvasGroup>();
            var wash=panel.gameObject.AddComponent<RawImage>();
            if(moonInk) wash.material=moonInk;
            else wash.color=new Color(.018f,.053f,.078f);
            wash.raycastTarget=false;
            var m=d.Moon=new MoonPanel();
            var words=Rect(panel,"序章",Center,0,-127,828,106);
            m.TextGroup=words.gameObject.AddComponent<CanvasGroup>();
            m.Lines=Label(words,"",Center,0,0,816,100,28,Gold);
            Typeset(m.Lines);
            m.Lines.lineSpacing=1.28f;
            m.Lines.horizontalOverflow=HorizontalWrapMode.Wrap;
            m.Marks=new Image[StoryLines.Length];
            for(int j=0;j<m.Marks.Length;j++)
            {
                var mark=Plate(panel,"月痕",Center,(j-2.5f)*20,-210,4,4,Brass);
                mark.rectTransform.localRotation=Quaternion.Euler(0,0,45);
                m.Marks[j]=mark;
            }
            for(int j=-1;j<=1;j+=2)
            {
                var ray=Plate(panel,"月痕",Center,j*107,-210,77,14,Edge);
                ray.sprite=divider;
                ray.rectTransform.localScale=new Vector3(-j,1,1);
            }
        }

        private void BeginStory(bool preview)
        {
            replay=preview;
            storyClock=0;
            Show(Page.Prologue);
            TurnLeaf(0);
        }

        private void TurnLeaf(int index)
        {
            leaf=index;
            leafTime=0;
            if(leaf==StoryLines.Length)
            {
                EndStory();
                return;
            }
            void Compose(MoonPanel m)
            {
                m.Lines.text=StoryLines[leaf];
                m.Lines.font=leaf==StoryLines.Length-1 ? font : book;
                m.Lines.fontSize=m.Lines.resizeTextMaxSize=leaf==StoryLines.Length-1 ? 33 : 28;
                m.Lines.color=leaf==StoryLines.Length-1 ? Gold : new Color32(244,237,210,255);
                for(int j=0;j<m.Marks.Length;j++)
                {
                    m.Marks[j].color=j==leaf ? Gold : j<leaf ? Brass : new Color32(123,153,158,132);
                    m.Marks[j].rectTransform.sizeDelta=Vector2.one*(j==leaf?7:4);
                }
            }
            left.Moon.TextGroup.alpha=right.Moon.TextGroup.alpha=0;
            Compose(left.Moon);
            Compose(right.Moon);
            if(storyClips[leaf]) moonFoley.PlayOneShot(storyClips[leaf],leaf==4 ? .59f : .32f);
        }

        private void EndStory()
        {
            if(replay)
            {
                Show(Page.Title);
                focus=3;
                RefreshMenu();
            }
            else EnterValley();
        }

        private void EnterValley()
        {
            Show(Page.Play);
            player.BeginPassage(false);
        }

        private void ReadStoryInput()
        {
            if(leafTime<.28f) return;
            if(Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.JoystickButton1) ||
               Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.JoystickButton7))
                EndStory();
            else if(Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space) ||
                    Input.GetKeyDown(KeyCode.JoystickButton0) || Input.GetMouseButtonDown(0))
                TurnLeaf(leaf+1);
        }

        private void TickMoon()
        {
            float dt=Time.unscaledDeltaTime;
            bool story=page==Page.Prologue;
            bool home=page==Page.Title || page==Page.Slots || page==Page.DeleteSlot ||
                      (page==Page.Options && optionsHome==Page.Title);
            float gain=Options.Music * (story ? .29f : home && !Audition ? .225f : 0);
            if(moonMusic.clip && (gain>0 || moonMusic.isPlaying))
            {
                if(!moonMusic.isPlaying) moonMusic.Play();
                moonMusic.volume=gain<=0 && !player.InPassage ? 0 : Mathf.MoveTowards(moonMusic.volume,gain,dt*.24f);
                if(moonMusic.volume<=0 && gain==0) moonMusic.Stop();
            }
            if(moonFoley.isPlaying || story)
            {
                moonFoley.volume=Mathf.MoveTowards(moonFoley.volume,story?1:0,dt*2.4f);
                if(!story && moonFoley.volume<=0) moonFoley.Stop();
            }
            if(!story) return;
            dt=Mathf.Min(.24f,dt);
            storyClock+=dt;
            leafTime+=dt;
            float hold=StoryHolds[leaf];
            if(leafTime>=hold) { TurnLeaf(leaf+1); return; }
            if(moonInk)
            {
                Vector2 size=left.Layout.rect.size;
                moonInk.SetVector("_Scroll",new Vector4(size.x/540f,size.y/540f,leaf,leafTime));
                moonInk.SetFloat("_Clock",storyClock);
            }
            float reveal=leaf==StoryLines.Length-1 ? (leafTime-.31f)/.55f : leafTime/.54f;
            float fade=Mathf.SmoothStep(0,1,Mathf.Min(reveal,(hold-leafTime)/.38f));
            left.Moon.TextGroup.alpha=right.Moon.TextGroup.alpha=fade;
        }
    }
}
