using UnityEngine;

namespace DungeonGen
{
    // The journal is a clue, never a key. Reading leaves movement and combat live.
    public sealed class SurveyJournal : MonoBehaviour,IInteractable
    {
        internal string entry;
        internal RecipeJournal recipes;
        public string Prompt=>recipes ? reader?"Roll up scroll":recipes.Learned?"Review recipe scroll":"Read recipe scroll" :
            reader?"Put down journal":"Read survey journal";
        Transform reader;
        Font type;
        Texture2D paper;
        GUIStyle title,body;
        float opened;
        Vector3 start;

        public void Interact(Transform interactor)
        {
            if(!interactor)return;
            if(reader){Close();return;}
            if(recipes && !recipes.Read(interactor))return;
            reader=interactor;
            start=reader.position;
            opened=Time.time;
            paper=Resources.Load<Texture2D>("CartographersScroll");
            if(!type)type=Font.CreateDynamicFontFromOSFont(new[]{"Georgia","Times New Roman","DejaVu Serif","Arial"},32);
            OneShotAudioPool.Play(Resources.Load<AudioClip>("ScrollOpen"),transform.position,.26f,1.18f,null,AudioSpatial.Default);
            enabled=true;
        }

        void Close(){
            reader=null;
            enabled=false;
        }

        void Update(){
            if(!reader || (reader.position-start).sqrMagnitude>4 || Time.time-opened>13 ||
               Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Escape))Close();
        }

        void OnDestroy(){if(type)Destroy(type);}
        void OnGUI(){
            if(!reader || !paper || Event.current.type!=EventType.Repaint)return;
            float width=Mathf.Min(Screen.width*.64f,Screen.height*.89f);
            float h=width*.47f;
            float fade=Mathf.Clamp01((Time.time-opened)*6)*Mathf.Clamp01((opened+13-Time.time)*2);
            var rect=new Rect((Screen.width-width)*.5f,Screen.height*.08f+(1-fade)*14,width,h);
            var old=GUI.color;
            GUI.color=new Color(1,1,1,fade);
            GUI.DrawTexture(rect,paper);
            title??=new GUIStyle(GUI.skin.label){font=type,alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold};
            body??=new GUIStyle(GUI.skin.label){font=type,alignment=TextAnchor.MiddleCenter,wordWrap=true};
            title.fontSize=Mathf.RoundToInt(width*.034f);
            body.fontSize=Mathf.RoundToInt(width*(recipes?.026f:.03f));
            title.normal.textColor=new Color(.32f,.105f,.045f);
            body.normal.textColor=new Color(.16f,.085f,.043f);
            GUI.Label(new Rect(rect.x,rect.y+h*.13f,width,h*.19f),recipes?"The Apothecary’s Notes":"The Lower Survey",title);
            GUI.Label(new Rect(rect.x+width*.15f,rect.y+h*.29f,width*.70f,h*.54f),entry,body);
            GUI.color=old;
        }
    }
}
