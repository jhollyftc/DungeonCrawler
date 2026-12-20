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
            scroll.anchorMin=scroll.anchorMax=scroll.pivot=Vector2.up;
            scroll.sizeDelta=new Vector2(1536,1024);
            scroll.anchoredPosition=new Vector2(10,-10);
            centre=Layer("Vellum",scroll,paper,new Rect(.14f,0,.72f,1));
            leftRoll=Layer("West roll",scroll,paper,new Rect(0,0,.14f,1));
            rightRoll=Layer("East roll",scroll,paper,new Rect(.86f,0,.14f,1));
            sheet=new GameObject("Survey",typeof(RectTransform),typeof(CanvasGroup)).GetComponent<RectTransform>();
            sheet.SetParent(scroll,false);
            Place(sheet,0,0,1536,1024);
            drawing=sheet.GetComponent<CanvasGroup>();
            sheet.gameObject.AddComponent<RectMask2D>();
            drawing.blocksRaycasts=false;
            target.transform.SetParent(sheet,false);
            target.transform.localScale=Vector3.one;
            target.color=Color.white;
            target.maskable=true;
            target.raycastTarget=false;
            var compass=Layer("North",sheet,inks,new Rect(0,.25f,.375f,.75f));
            Place(compass.rectTransform,469,-319,162,162);
            heading=Layer("Bearing",sheet,inks,new Rect(.390625f,.484375f,.25f,.5f)).rectTransform;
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
                scroll.localScale=Vector3.one*Mathf.Min(canvasSize.x*.62f/1536,canvasSize.y*.75f/1024);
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
            string text="FLOOR "+CurrentFloorNumber+(showFloorTotal ? " / "+FloorCount : "");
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
            int x0=lastPlayerCell.x,x1=x0,z0=lastPlayerCell.z,z1=z0;
            foreach(var c in floorCells)
            {
                x0=Mathf.Min(x0,c.x); x1=Mathf.Max(x1,c.x);
                z0=Mathf.Min(z0,c.z); z1=Mathf.Max(z1,c.z);
            }
            float cx=(x1+x0+1)*.5f, cz=(z1+z0+1)*.5f;
            float scale=Mathf.Min(62,Mathf.Min(890f/(x1-x0+2),620f/(z1-z0+2)));
            if (showFloorAbove || showFloorBelow)
            {
                cx=width*.5f; cz=depth*.5f;
                scale=Mathf.Min(890f/width,620f/depth);
            }
            // Crop the transparent outskirts so the first room never draws a screen-sized quad.
            float spanX=Mathf.Min(cx,Mathf.Min(width-cx,445/scale));
            float spanZ=Mathf.Min(cz,Mathf.Min(depth-cz,310/scale));
            var view=new Rect((cx-spanX)/width,(cz-spanZ)/depth,2*spanX/width,2*spanZ/depth);
            target.uvRect=view;
            Place(target.rectTransform,0,-41,2*spanX*scale,2*spanZ*scale);
            float size=Mathf.Max(48,scale*1.13f);
            Place(heading,(lastPlayerCell.x+.5f-cx)*scale,(lastPlayerCell.z+.5f-cz)*scale-41,size,size);
            // Short diagonal pen strokes only outside known walls. Never consult hidden cells.
            int n=pixelsPerCell;
            // Survey lines follow cell boundaries. Let them disappear into the paper
            // before the title and compass, and omit subpixel rules on large levels.
            if (scale>=32)
            {
                int rangeX=Mathf.CeilToInt(spanX*n),rangeZ=Mathf.CeilToInt(spanZ*n);
                int midX=Mathf.RoundToInt(cx*n),midZ=Mathf.RoundToInt(cz*n);
                for(int y=Mathf.Max(0,midZ-rangeZ);y<Mathf.Min(texH,midZ+rangeZ);y++)
                for(int x=Mathf.Max(0,midX-rangeX);x<Mathf.Min(texW,midX+rangeX);x++)
                {
                    if (x%n!=0 && y%n!=0) continue;
                    int i=y*texW+x;
                    if (pixels[i].a!=0) continue;
                    float edge=Mathf.Max(Mathf.Abs(x-midX)/(float)rangeX,Mathf.Abs(y-midZ)/(float)rangeZ);
                    pixels[i]=new Color32(84,44,20,(byte)(32*Mathf.Clamp01((1-edge)*4)));
                }
            }
            Color32 wall=wallColor;
            for(int y=Mathf.Max(0,z0*n);y<Mathf.Min(texH,(z1+1)*n);y++)
            for(int x=Mathf.Max(0,x0*n);x<Mathf.Min(texW,(x1+1)*n);x++)
            {
                int i=y*texW+x;
                if (pixels[i].a!=wall.a || (x-y+texH)%6!=0) continue;
                for(int j=-n/3;j<=n/3;j++)
                {
                    if (x+j<0 || x+j>=texW || y+j<0 || y+j>=texH) continue;
                    int k=i+j*(texW+1);
                    if (pixels[k].a<=32) pixels[k]=new Color32(77,39,14,102);
                }
            }
        }

        void OnDestroy()
        {
            if (paperSound) Destroy(paperSound);
            if (tex) Destroy(tex);
            if (scroll) Destroy(scroll.gameObject);
        }
    }
}
