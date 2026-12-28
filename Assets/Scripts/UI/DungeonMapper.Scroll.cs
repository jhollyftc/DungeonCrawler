using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DungeonGen
{
    public partial class DungeonMapper
    {
        [Tooltip("Dress the dedicated map canvas as a rolled field chart.")]
        public bool parchment = true;
        RectTransform scroll, sheet, heading;
        RawImage leftRoll, rightRoll, centre;
        Texture2D inks;
        readonly List<RawImage> letters = new();
        CanvasGroup drawing;
        float open;
        RectTransform mapCanvas;
        Vector2 canvasSize;
        bool wasOpen;
        CanvasGroup paperOpacity;
        AudioSource paperSound;
        AudioClip unroll, rollUp;
        [Range(0,1)] public float scrollVolume=.34f;

        static RawImage Layer(string name, Transform parent, Texture texture, Rect uv)
        {
            var image=new GameObject(name,typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
            image.transform.SetParent(parent,false);
            image.raycastTarget=false;
            image.texture=texture;
            image.uvRect=uv;
            return image;
        }

        static void Place(RectTransform r,float x,float y,float w,float h)
        {
            r.anchorMin=r.anchorMax=new Vector2(.5f,.5f);
            r.pivot=new Vector2(.5f,.5f);
            r.anchoredPosition=new Vector2(x,y);
            r.sizeDelta=new Vector2(w,h);
        }

        void PrepareScroll()
        {
            if (!parchment || !target || !targetCanvas) return;
            var paper=Resources.Load<Texture2D>("CartographersScroll");
            inks=Resources.Load<Texture2D>("MapInks");
            if (!paper || !inks) return;

            mapCanvas=targetCanvas.GetComponent<RectTransform>();
            var old=target.transform.parent;
            if (old!=mapCanvas && old.TryGetComponent<Graphic>(out var frame)) frame.enabled=false;
            if (floorLabel) floorLabel.enabled=false;
            scroll=new GameObject("Cartographer's scroll",typeof(RectTransform)).GetComponent<RectTransform>();
            scroll.SetParent(mapCanvas,false);
            scroll.anchorMin=scroll.anchorMax=scroll.pivot=Vector2.one;
            scroll.sizeDelta=new Vector2(1536,1024);
            scroll.anchoredPosition=new Vector2(-10,-10);
            centre=Layer("Vellum",scroll,paper,new Rect(.14f,0,.72f,1));
            leftRoll=Layer("West roll",scroll,paper,new Rect(0,0,.14f,1));
            rightRoll=Layer("East roll",scroll,paper,new Rect(.86f,0,.14f,1));
            sheet=new GameObject("Survey",typeof(RectTransform),typeof(CanvasGroup)).GetComponent<RectTransform>();
            sheet.SetParent(scroll,false);
            Place(sheet,0,0,1536,1024);
            drawing=sheet.GetComponent<CanvasGroup>();
            sheet.gameObject.AddComponent<RectMask2D>();
            drawing.blocksRaycasts=false;
            viewport=new GameObject("Ink window",typeof(RectTransform),typeof(RectMask2D)).GetComponent<RectTransform>();
            viewport.SetParent(sheet,false);
            Place(viewport,0,-41,892,622);
            target.transform.SetParent(viewport,false);
            target.transform.localScale=Vector3.one;
            target.color=Color.white;
            target.maskable=true;
            target.raycastTarget=false;
            var compass=Layer("North",sheet,inks,new Rect(0,.25f,.375f,.75f));
            Place(compass.rectTransform,469,-319,162,162);
            heading=Layer("Bearing",viewport,inks,new Rect(.390625f,.484375f,.25f,.5f)).rectTransform;
            wallColor=new Color32(56,28,14,246);
            roomColor=new Color32(163,99,47,101);
            hallwayColor=new Color32(116,64,31,136);
            prisonColor=new Color32(122,57,43,151);
            roomGlyphColor=new Color32(67,31,15,255);
            doorColor=new Color32(153,48,21,255);
            stairColor=new Color32(121,32,13,255);
            ladderColor=new Color32(23,65,66,255);
            oneWayDropColor=new Color32(173,26,12,255);
            unexploredColor=Color.clear;
            paperOpacity=scroll.gameObject.AddComponent<CanvasGroup>();
            paperOpacity.blocksRaycasts=false;
            unroll=Resources.Load<AudioClip>("ScrollOpen");
            rollUp=Resources.Load<AudioClip>("ScrollClose");
            // A single voice outside the folding sheet can finish its short tail after it disappears.
            paperSound=gameObject.AddComponent<AudioSource>();
            paperSound.playOnAwake=false;
            paperSound.spatialBlend=0;
            paperSound.bypassReverbZones=true;
            if (TryGetComponent<AmbientDirector>(out var ambience) && ambience.baseGroup)
            {
                var groups=ambience.baseGroup.audioMixer.FindMatchingGroups("UI");
                if (groups.Length>0) AudioBus.Route(paperSound,groups[0]);
            }
            wasOpen=visible;
            scroll.gameObject.SetActive(false);
        }

        void UpdateScroll()
        {
            if (visible!=wasOpen)
            {
                wasOpen=visible;
                paperSound.Stop();
                paperSound.clip=visible ? unroll : rollUp;
                if (paperSound.clip)
                {
                    float remaining=visible ? 1-open : open;
                    paperSound.volume=scrollVolume*Mathf.Sqrt(remaining);
                    paperSound.time=(1-remaining)*(visible ? .27f : .23f);
                    paperSound.Play();
                }
            }
            if (!visible && open<=0) return;
            if (!scroll.gameObject.activeSelf) scroll.gameObject.SetActive(true);
            if (canvasSize!=mapCanvas.rect.size)
            {
                canvasSize=mapCanvas.rect.size;
                float margin=canvasSize.y*.016f;
                scroll.anchorMin=scroll.anchorMax=scroll.pivot=Expanded ? new Vector2(.5f,.5f) : Vector2.one;
                scroll.anchoredPosition=Expanded ? Vector2.zero : new Vector2(-margin,-margin);
                scroll.localScale=Vector3.one*Mathf.Min(canvasSize.x*(Expanded?.98f:.31f)/1536,canvasSize.y*(Expanded?.97f:.34f)/1024);
            }
            float goal=visible ? 1 : 0;
            if (open!=goal)
            {
                open=Mathf.MoveTowards(open,goal,Time.unscaledDeltaTime/(visible ? .27f : .23f));
                paperOpacity.alpha=Mathf.SmoothStep(0,1,Mathf.Clamp01(open*6));
                float width=1106*Mathf.SmoothStep(.015f,1,open);
                // Uncover the sheet at its native scale so its tears and grain stay still.
                centre.uvRect=new Rect(.5f-width/3072,0,width/1536,1);
                Place(centre.rectTransform,0,0,width+2,1024);
                Place(leftRoll.rectTransform,-width*.5f-107.5f,0,215,1024);
                Place(rightRoll.rectTransform,width*.5f+107.5f,0,215,1024);
                // Centred child anchors keep the print stationary as the mask narrows.
                sheet.sizeDelta=new Vector2(width,1024);
                drawing.alpha=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.04f,.22f,open));
            }
            if (open<=0) scroll.gameObject.SetActive(false);
        }

        void Title()
        {
            foreach (var letter in letters) letter.enabled=false;
            if (!showFloorLabel) return;
            string text="FLOOR "+(DisplayFloor-lowestOccupiedY+1)+(showFloorTotal ? " / "+FloorCount : "");
            int index=0;
            void Stamp(Rect uv,float x,float w,float h)
            {
                if (index==letters.Count) letters.Add(Layer("Folio",sheet,inks,uv));
                var glyph=letters[index++];
                glyph.enabled=true;
                glyph.uvRect=uv;
                Place(glyph.rectTransform,x,351,w,h);
            }
            float advance=36;
            float half=(text.Length-1)*advance*.5f;
            for(int i=0;i<text.Length;i++)
            {
                int col="FLOOR0123456789/".IndexOf(text[i]);
                if (col>=0) Stamp(new Rect(col/16f,0,1/16f,.25f),i*advance-half,37,74);
            }
            foreach (int side in new[]{-1,1})
                Stamp(new Rect(.625f,.75f,.375f,.25f),side*(half+128),182,60);
        }

        void EngraveFloor(int width,int depth)
        {
            Title();
            // Frame only known ink. Keep each grid cell square, including on rectangular levels.
            bool onPage=DisplayFloor==CurrentFloor;
            heading.gameObject.SetActive(onPage);
            var origin=onPage || floorCells.Count==0 ? lastPlayerCell : floorCells[0];
            int x0=origin.x,x1=x0,z0=origin.z,z1=z0;
            foreach(var c in floorCells)
            {
                x0=Mathf.Min(x0,c.x); x1=Mathf.Max(x1,c.x);
                z0=Mathf.Min(z0,c.z); z1=Mathf.Max(z1,c.z);
            }
            foreach(var c in knownRefuge)
            {
                if(c.y!=DisplayFloor)continue;
                x0=Mathf.Min(x0,c.x); x1=Mathf.Max(x1,c.x);
                z0=Mathf.Min(z0,c.z); z1=Mathf.Max(z1,c.z);
            }
            float cx=(x1+x0+1)*.5f, cz=(z1+z0+1)*.5f;
            float vertical=Expanded ? 484f : 620f;
            float scale=Mathf.Min(62,Mathf.Min(890f/(x1-x0+2),vertical/(z1-z0+2)));
            if (!Expanded && (showFloorAbove || showFloorBelow))
            {
                cx=width*.5f; cz=depth*.5f;
                scale=Mathf.Min(890f/width,620f/depth);
            }
            fitScale=scale;
            fitCenter=new Vector2(cx,cz);
            extent=new Vector2(x1-x0+1,z1-z0+1);
            FrameSurvey();
            ProjectChart();
        }

        void OnDestroy()
        {
            if (symbols!=null) foreach(var icon in symbols) if(icon) Destroy(icon);
            if (landmarkArt!=null) foreach(var art in landmarkArt) if(art) Destroy(art);
            if (paperSound) Destroy(paperSound);
            if (karst) Destroy(karst);
            if(refugeInk) Destroy(refugeInk);
            if (tex) Destroy(tex);
            if (scroll) Destroy(scroll.gameObject);
        }
    }
}
