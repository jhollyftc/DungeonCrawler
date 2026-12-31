using UnityEngine;
using UnityEngine.UI;

namespace DungeonGen
{
    internal sealed partial class PrisonAscent
    {
        CanvasGroup heading, battle;
        Canvas layer;
        Text title, line, detail, warning;
        RectTransform life;
        Font type;
        float remaining,duration,mapOffset;
        string region;
        bool discovery,mapOffered;
        static readonly Color Parchment=new(1,.925f,.78f), Amber=new(.99f,.73f,.38f), Mist=new(.61f,.93f,.85f);

        void BuildDisplay()
        {
            var canvas=new GameObject("Prison objectives",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
            canvas.transform.SetParent(transform,false);
            layer=canvas.GetComponent<Canvas>();
            layer.renderMode=RenderMode.ScreenSpaceOverlay;
            layer.sortingOrder=15;
            var scale=canvas.GetComponent<CanvasScaler>();
            scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution=new Vector2(1600,900);
            scale.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            type=Font.CreateDynamicFontFromOSFont(new[]{"Georgia","Times New Roman","DejaVu Serif","Arial"},30);

            RectTransform Part(Transform parent,string name,float y,float w,float h)
            {
                var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
                r.SetParent(parent,false);
                r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,1);
                r.anchoredPosition=Vector2.down*y;
                r.sizeDelta=new Vector2(w,h);
                return r;
            }
            Text Label(CanvasGroup group,float y,int size,Color color)
            {
                var t=Part(group.transform,"Title",y,856,size+16).gameObject.AddComponent<Text>();
                t.font=type;
                t.fontSize=size;
                t.color=color;
                t.alignment=TextAnchor.MiddleCenter;
                t.raycastTarget=false;
                var shadow=t.gameObject.AddComponent<Outline>();
                shadow.effectColor=new Color(0,0,0,.95f);
                shadow.effectDistance=new Vector2(1.3f,-1.3f);
                return t;
            }
            RectTransform Bar(Transform parent,float y,float w,float h,Color color)
            {
                var r=Part(parent,"Rule",y,w,h);
                var image=r.gameObject.AddComponent<Image>();
                image.color=color;
                image.raycastTarget=false;
                return r;
            }
            heading=Part(canvas.transform,"Discovery",35,870,166).gameObject.AddComponent<CanvasGroup>();
            title=Label(heading,0,36,Parchment);
            Bar(heading.transform,59,368,2,Amber);
            Bar(heading.transform,55,9,9,Amber).localEulerAngles=new Vector3(0,0,45);
            line=Label(heading,67,29,Mist);
            detail=Label(heading,112,25,Parchment);
            detail.rectTransform.sizeDelta=new Vector2(895,84);
            detail.alignment=TextAnchor.UpperCenter;
            battle=Part(canvas.transform,"Warden",28,600,107).gameObject.AddComponent<CanvasGroup>();
            Label(battle,0,26,Parchment).text="WARDEN RUSK";
            Bar(battle.transform,49,456,11,Amber);
            Bar(battle.transform,50,454,9,new Color(.08f,.04f,.05f));
            life=Bar(battle.transform,51,452,7,new Color(.79f,.22f,.083f));
            life.pivot=new Vector2(0,1);
            life.anchoredPosition+=Vector2.left*226;
            warning=Label(battle,67,21,Amber);
            heading.alpha=battle.alpha=0;
        }

        void Notice(string text,string main,string sub,float seconds)
        {
            // Leave the depth introduction in place long enough to read, then keep a
            // smaller assignment beneath the scroll. Other notices are temporary.
            discovery=region==null;
            if(discovery)region=text;
            var card=(RectTransform)heading.transform;
            card.anchoredPosition=Vector2.down*35;
            card.localScale=Vector3.one;
            detail.color=Parchment;
            remaining=duration=Mathf.Max(seconds,FieldHUD.ReadingTime(sub)+1.7f);
            title.text=text;
            line.text=main;
            detail.text=sub;
            heading.alpha=0;
        }

        void ReserveHeading()
        {
            var card=(RectTransform)heading.transform;
            float bottom=-detail.rectTransform.anchoredPosition.y+detail.preferredHeight;
            FieldHUD.ReserveHeader((-card.anchoredPosition.y+bottom*card.localScale.y)*layer.scaleFactor);
        }

        void Display(float dt)
        {
            if(region==null)return;
            bool threat=Warden && !Warden.IsDead && (engaged>0 || cast>0);
            battle.alpha=Mathf.MoveTowards(battle.alpha,threat?1:0,dt*5);
            if(threat)
            {
                life.localScale=new Vector3(Warden.Health01,1,1);
                warning.text=cast>0?"Break away from the chains!":"Keeper of the Lower Prison";
                remaining=0;
            }
            remaining=Mathf.Max(0,remaining-dt);
            var inset=map && map.visible ? ((RectTransform)layer.transform).rect.height*.37f : 28;
            mapOffset=Mathf.MoveTowards(mapOffset,inset,1200*dt);
            if(!discovery)
            {
                heading.alpha=Mathf.SmoothStep(0,1,Mathf.Min(remaining,duration-remaining)*1.5f);
                if(remaining>0 || threat){if(!threat)ReserveHeading();return;}
                // Return to the current assignment after a one-off event.
                discovery=true;
                title.text=region;
                line.text=Objective;
                detail.text="";
            }
            if(!threat && remaining<=0 && run.depth==DepthAtlas.WardenDepth &&
                (line.text.StartsWith("Search the register") && run.Saw(StoryBeat.WetInk) ||
                 line.text.StartsWith(KeysPrompt) && run.gear.OfficeKey))line.text=Objective;
            float slide=Mathf.SmoothStep(0,1,1-remaining/1.1f);
            if(!mapOffered && run.trial && !threat && slide>=1 && map)
            {
                mapOffered=true;
                GetComponentInChildren<PlayerInteractor>()?.Remind(Lesson.Atlas);
            }
            float width=((RectTransform)layer.transform).rect.width;
            float targetScale=Mathf.Clamp(.57f+210f/Screen.height,.71f,1f);
            // Fit the actual type instead of guessing how wide a depth title is.
            float half=Mathf.Max(190,Mathf.Max(title.preferredWidth,line.preferredWidth)*.5f);
            targetScale=Mathf.Min(targetScale,(width*.43f-28)/(half*2));
            float outset=half*targetScale+30;
            var card=(RectTransform)heading.transform;
            card.anchoredPosition=new Vector2((width*.5f-outset)*slide,-Mathf.Lerp(Screen.height<690?100:45,mapOffset,slide));
            card.localScale=Vector3.one*Mathf.Lerp(Mathf.Clamp(750f/Screen.height,1f,1.18f),targetScale,slide);
            if(slide<.65f)ReserveHeading();
            detail.color=new Color(Parchment.r,Parchment.g,Parchment.b,1-slide);
            heading.alpha=threat?0:Mathf.SmoothStep(0,1,(duration-remaining)*1.5f);
        }

        void OnDisable(){if(layer)layer.enabled=false;}

        void OnDestroy()
        {
            if(Warden)Warden.OnDied-=Defeated;
            if(toolSurface)Destroy(toolSurface);
            if(type)Destroy(type);
            if(crown)Destroy(crown.gameObject);
            if(circle)Destroy(circle.gameObject);
        }
    }
}
