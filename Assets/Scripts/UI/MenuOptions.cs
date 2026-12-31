using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DungeonGen
{
    // Shared by the title screen and the in-game pause canvas.
    internal sealed partial class MenuOptions
    {
        readonly Font font = Font.CreateDynamicFontFromOSFont(new[]{"Georgia","Times New Roman","DejaVu Serif","Arial"},36);
        readonly Color gold = new Color32(216,169,92,255);
        readonly Color ivory = new Color32(255,232,188,255);
        readonly Color jade = new Color32(83,196,182,255);
        readonly RectTransform settings, confirm;
        readonly Transform home;
        readonly Button options, quit, cancel, resume, returnToTitle;
        readonly Text question, confirmCaption;
        readonly UnityAction leaveRun;
        bool toTitle;
        public bool InSubmenu => !home.gameObject.activeSelf;
        readonly Slider graphics, music, effects, sensitivity;
        public float Music => settings.gameObject.activeSelf ? music.value/100f : GameOptions.Music;

        public MenuOptions(MainMenuController menu) : this(menu.foreground.transform.parent, menu.foreground.transform, null, null)
        {
            SetupCoop(menu);
            var scaler = menu.menuRoot.GetComponent<CanvasScaler>();
            if (scaler) scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        }

        public MenuOptions(Transform canvas, Transform title, UnityAction continueGame, UnityAction mainMenu)
        {
            leaveRun = mainMenu;
            if (title)
            {
                home = title;
                var links = Rect(home,"Menu actions",0,-98,460,68);
                links.anchorMin = links.anchorMax = new Vector2(.234f,.345f);
                options = Action(links,"O P T I O N S",-95,0,208,ShowOptions);
                quit = Action(links,"Q U I T",123,0,150,()=>ShowQuit(false));
                Diamond(links,28,0,10,gold);
                Line(links,0,-36,290);
            }
            else
            {
                home = Panel(canvas,"Pause",560);
                Label(home,"P A U S E D",0,196,500,48,ivory);
                Rule(home,132);
                resume = Action(home,"R E S U M E",0,72,440,continueGame);
                options = Action(home,"O P T I O N S",0,-6,440,ShowOptions);
                returnToTitle = Action(home,"M A I N   M E N U",0,-84,440,()=>ShowQuit(true));
                quit = Action(home,"Q U I T",0,-162,440,()=>ShowQuit(false));
                Rule(home,-224);
                if (Campaign.Active) campaignInfo = Label(home,"",0,-253,578,19,jade);
                home.gameObject.SetActive(true);
            }

            settings = Panel(canvas,"Options",650);
            Label(settings,"O P T I O N S",0,242,470,46,ivory);
            Rule(settings,187);
            graphics = Row("Graphics",131,0,3,v=>GameOptions.Presets[v]);
            music = Row("Music",34,0,100,v=>v+"%");
            effects = Row("Sound effects",-63,0,100,v=>v+"%");
            sensitivity = Row("Mouse sensitivity",-160,25,300,v=>(v/100f).ToString("0.00")+"x");
            Rule(settings,-239);
            Action(settings,"B A C K",-176,-282,145,Back);
            Action(settings,"DEFAULTS",0,-282,160,Defaults);
            Action(settings,"A P P L Y",176,-282,145,Apply);

            confirm = Panel(canvas,"Confirm quit",title ? 290 : 340);
            question = Label(confirm,"Quit Forgotten?",0,title ? 60 : 100,580,40,ivory);
            if (!title) Label(confirm,Campaign.Active ? (Campaign.Run.Bound ? "Your expedition will be saved." : "Continue from the last checkpoint.") : "Your current run will be lost.",0,45,560,25,gold);
            Rule(confirm,0);
            cancel = Action(confirm,"B A C K",-122,-68,180,Back);
            confirmCaption = Action(confirm,"Q U I T",122,-68,216,Confirm).GetComponent<Text>();
        }

        Text campaignInfo;
        public void FocusResume()
        {
            if (campaignInfo && Campaign.Active)
            {
                var run = Campaign.Run;
                campaignInfo.text = run.linked ? "Sanctuary   ·   Return passage to Depth " + run.depth :
                    "Checkpoint   ·   " + run.Place +
                    (run.Bound ? "     /     Recall gem   " + run.charge + "%" : "");
            }
            resume.Select();
        }

        void ShowOptions()
        {
            Values(GameOptions.Graphics,GameOptions.Music,GameOptions.Effects,GameOptions.Sensitivity);
            home.gameObject.SetActive(false);
            settings.gameObject.SetActive(true);
            graphics.Select();
        }

        void ShowQuit(bool mainMenu)
        {
            toTitle = mainMenu;
            question.text = toTitle ? "Return to main menu?" : "Quit Forgotten?";
            confirmCaption.text = toTitle ? "R E T U R N" : "Q U I T";
            confirmCaption.name = confirmCaption.text;
            home.gameObject.SetActive(false);
            confirm.gameObject.SetActive(true);
            cancel.Select();
        }

        public void Back()
        {
            if(memories && memories.gameObject.activeSelf)
            {
                memories.gameObject.SetActive(false);
                ShowCampaign();
                rehearse.Select();
                return;
            }
            if(preview && preview.gameObject.activeSelf)
            {
                preview.gameObject.SetActive(false);
                ShowCampaign();
                practice.Select();
                return;
            }
            if (campaign && campaign.gameObject.activeSelf)
            {
                if (replacing) { ShowCampaign(); return; }
                campaign.gameObject.SetActive(false);
                home.gameObject.SetActive(true);
                return;
            }
            if (lobby && lobby.gameObject.activeSelf)
            {
                CoopSession.Cancel();
                lobby.gameObject.SetActive(false);
                home.gameObject.SetActive(true);
                return;
            }
            bool wasOptions = settings.gameObject.activeSelf;
            if (!wasOptions && !confirm.gameObject.activeSelf) return;
            settings.gameObject.SetActive(false);
            confirm.gameObject.SetActive(false);
            home.gameObject.SetActive(true);
            (wasOptions ? options : toTitle ? returnToTitle : quit).Select();
        }

        void Values(int quality,float score,float sound,float look)
        {
            graphics.value = quality;
            music.value = score*100;
            effects.value = sound*100;
            sensitivity.value = look*100;
        }
        void Defaults() => Values(2,1,1,1);
        void Apply()
        {
            GameOptions.Set((int)graphics.value,Music,effects.value/100f,sensitivity.value/100f);
            GameOptions.Save();
            Back();
        }
        void Confirm()
        {
            if (toTitle) { leaveRun(); return; }
#if UNITY_EDITOR
            UnityEditor.EditorApplication.ExitPlaymode();
#else
            Application.Quit();
#endif
        }
        public void Dispose() => Object.Destroy(font);

        static RectTransform Rect(Transform parent,string name,float x,float y,float w,float h)
        {
            var rt = new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent,false);
            rt.sizeDelta = new Vector2(w,h);
            rt.anchoredPosition = new Vector2(x,y);
            return rt;
        }

        static Image Tint(RectTransform rt,Color color)
        {
            var image = rt.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        RectTransform Panel(Transform parent,string name,float height)
        {
            var panel = Rect(parent,name,0,0,620,height);
            panel.anchorMin = panel.anchorMax = new Vector2(leaveRun == null ? .25f : .5f,.5f);
            Tint(panel,new Color32(7,14,15,244));
            Line(panel,0,height/2,620);
            Line(panel,0,-height/2,620);
            foreach (int side in new[]{-1,1})
            {
                Tint(Rect(panel,"Border",side*310,0,2,height),gold);
                foreach (int end in new[]{-1,1}) Diamond(panel,side*310,end*height/2,13,gold);
            }
            panel.gameObject.SetActive(false);
            return panel;
        }

        void Line(Transform p,float x,float y,float w) => Tint(Rect(p,"Rule",x,y,w,2),gold);
        void Rule(Transform p,float y)
        {
            Line(p,-137,y,230);
            Line(p,137,y,230);
            Diamond(p,0,y,14,jade);
        }
        static Image Diamond(Transform p,float x,float y,float size,Color color)
        {
            var r = Rect(p,"Jewel",x,y,size,size);
            r.localRotation = Quaternion.Euler(0,0,45);
            return Tint(r,color);
        }

        Text Label(Transform p,string name,float x,float y,float w,int size,Color color)
        {
            var text = Rect(p,name,x,y,w,64).gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.text = name;
            text.color = color;
            text.raycastTarget = false;
            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectDistance = new Vector2(1,-2);
            shadow.effectColor = new Color(0,0,0,.95f);
            return text;
        }

        static void Style(Selectable control,Graphic target)
        {
            control.targetGraphic = target;
            var colors = control.colors;
            colors.normalColor = new Color(.82f,.78f,.72f);
            colors.highlightedColor = colors.selectedColor = Color.white;
            colors.pressedColor = new Color(.5f,.95f,.9f);
            control.colors = colors;
        }
        Button Action(Transform p,string caption,float x,float y,float w,UnityAction click)
        {
            var label = Label(p,caption,x,y,w,p==settings ? 25 : 30,ivory);
            label.raycastTarget = true;
            var button = label.gameObject.AddComponent<Button>();
            Style(button,label);
            if(click!=null)button.onClick.AddListener(click);
            label.gameObject.AddComponent<ButtonHoverEffect>().hoverScale = 1.06f;
            return button;
        }

        Slider Row(string caption,float y,int min,int max,System.Func<int,string> format)
        {
            Label(settings,caption,-54,y,392,30,ivory).alignment = TextAnchor.MiddleLeft;
            var value = Label(settings,caption+" value",165,y,170,28,gold);
            value.alignment = TextAnchor.MiddleRight;
            var bar = Rect(settings,caption,0,y-43,526,50);
            Tint(bar,Color.clear).raycastTarget = true;
            var slider = bar.gameObject.AddComponent<Slider>();
            slider.wholeNumbers = true;
            slider.maxValue = max;
            slider.minValue = min;
            var track = Rect(bar,"Track",0,0,500,6);
            Tint(track,new Color32(72,67,55,255));
            var fill = Rect(track,"Fill",0,0,0,0);
            Tint(fill,jade);
            var handle = Rect(track,"Handle",0,0,30,24);
            var jewel = Diamond(handle,0,0,21,ivory);
            Diamond(handle,0,0,10,new Color32(24,89,84,255));
            slider.fillRect = fill;
            slider.handleRect = handle;
            Style(slider,jewel);
            slider.onValueChanged.AddListener(v=>value.text=format((int)v));
            value.text = format((int)slider.value);
            return slider;
        }
    }
}
