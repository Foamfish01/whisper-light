using UnityEngine;
using UnityEngine.UI;

namespace LastLight
{
    public sealed partial class LastLightInterface
    {
        private Page journalReturn;
        private sealed class JournalPanel
        {
            internal readonly Image[] rows=new Image[LastLightPlayer.JournalCount+1];
            internal readonly Text[] labels=new Text[LastLightPlayer.JournalCount+1];
            internal Text progress, destination;
        }

        private void BuildJournal(Display d)
        {
            var panel=Window(d,Page.Journal,"任务簿",674,486);
            var j=d.journal;
            Action(panel,"返回",Top,257,-37,92,30,CloseJournal);
            for(int i=0;i<j.rows.Length;i++)
            {
                int row=i;
                float x=i==0?0:((i-1)%2==0?-147:147);
                float y=i==0?-87:-137-((i-1)/2)*43;
                j.rows[i]=Action(panel,"",Top,x,y,i==0?574:280,36,()=>ChooseJournal(row));
                j.labels[i]=j.rows[i].GetComponentInChildren<Text>();
            }
            j.progress=Label(panel,"",Bottom,0,78,582,31,18,Gold);
            j.destination=Label(panel,"",Bottom,0,45,598,28,17,Paper);
        }

        private void OpenJournal(bool quick)
        {
            journalReturn=page==Page.Pause ? Page.Pause : Page.Play;
            Show(Page.Journal);
            focus=quick ? 1 : player.JournalSelection;
            RefreshMenu();
        }

        private void CloseJournal()
        {
            Show(journalReturn);
            if(journalReturn==Page.Pause){focus=6;RefreshMenu();}
        }

        private void MoveJournal(Vector2Int move)
        {
            if (focus==0)
            {
                if(move.y<0) focus=1;
            }
            else if(move.y!=0)
            {
                int next=focus-2*move.y;
                if(next<=LastLightPlayer.JournalCount)focus=Mathf.Max(0,next);
            }
            else if(move.x!=0)
                focus=Mathf.Min(LastLightPlayer.JournalCount,1+(focus-1)/2*2+(move.x>0?1:0));
        }

        private void ChooseJournal(int row)
        {
            if(page!=Page.Journal)return;
            focus=row;
            if(player.TrackJournal(row)) Show(Page.Play);
            else RefreshMenu();
        }

        private void RefreshJournal(JournalPanel j)
        {
            int active=player.JournalSelection;
            for(int i=0;i<j.rows.Length;i++)
            {
                j.labels[i].text=(i==active?"◇  ":"")+player.JournalTitle(i);
                Emphasize(j.rows[i],focus==i);
            }
            var preview=player.JournalPreview(focus);
            j.progress.text=preview.title;
            j.destination.text=preview.next;
            j.destination.color=preview.available?Paper:Muted;
        }
    }
}
