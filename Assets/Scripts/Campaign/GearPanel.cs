using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace DungeonGen
{
    // Rebuilt only on selection and transfers. Everything lives on the same
    // paused, screen-space canvas, including the departure decision.
    internal sealed partial class GearPanel : IDisposable
    {
        const int PageSize=8;
        static readonly string[] Supplies={"HealingFlask","ManaFlask","Lockpick"};
        static readonly Color Gold=C(241,199,129), Ivory=C(255,241,213), Muted=C(195,201,198), Sea=C(149,235,212),
            Line=C(120,100,68), Ink=C(14,21,25), Brass=C(152,121,72), Copper=C(235,146,89);
        readonly Font serif=DungeonGen.DungeonType.Face(38);
        readonly Font sans=Font.CreateDynamicFontFromOSFont(new[]{"Segoe UI","Arial","DejaVu Sans"},24);
        readonly GameObject canvas;
        readonly Transform root;
        readonly Image shade;
        readonly CampaignInventory bag;
        readonly Dictionary<string,int> icons=new();
        readonly Texture2D atlas, grain, halo;
        GameObject sheet;
        RectTransform page;
        Possession chosen;
        string fixedKey, feedback;
        int number;
        bool confirm;
        Equipment items=>bag.Items;
        GearLedger ledger=>bag.Ledger;
        bool stash=>bag.AtStash;

        internal GearPanel(CampaignInventory owner)
        {
            bag=owner;
            canvas=new GameObject("Pilgrim's inventory",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            var layer=canvas.GetComponent<Canvas>();
            layer.renderMode=RenderMode.ScreenSpaceOverlay;
            layer.sortingOrder=31000;
            var scaler=canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            scaler.referenceResolution=new Vector2(1600,900);
            shade=new GameObject("Darkness",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
            shade.rectTransform.SetParent(canvas.transform,false);
            shade.rectTransform.anchorMin=Vector2.zero;
            shade.rectTransform.anchorMax=Vector2.one;
            shade.rectTransform.sizeDelta=Vector2.zero;
            shade.color=C(2,7,11,221);
            var anchor=new GameObject("Open case",typeof(RectTransform)).GetComponent<RectTransform>();
            anchor.SetParent(canvas.transform,false);
            anchor.sizeDelta=new Vector2(1600,900);
            root=anchor;
            atlas=Resources.Load<Texture2D>("GearPortraits");
            var keys=Resources.Load<TextAsset>("GearIndex").text.Trim().Split('\n');
            for(int i=0;i<keys.Length;i++)icons[keys[i].Trim()]=i;
            grain=Backing();
            halo=Medallion();
            chosen=crafting?FirstOffer():stash && ledger.stored.Count>0 ? ledger.stored[0] : items.main;
            if(bag.Station || bag.Altar)
            {
                chosen=default;
                int index=0;
                foreach(var weapon in bag.Weapons())
                {
                    if(chosen.Empty)chosen=weapon;
                    if(!bag.Altar)break;
                    if(weapon.Weapon.form==WeaponDefinition.Form.Staff){chosen=weapon;number=index/WorkshopPage;break;}
                    index++;
                }
                if(!chosen.Empty)job=Suggest(ledger.Mark(chosen),chosen.Weapon);
            }
            Redraw();
        }

        static Color C(byte r,byte g,byte b,byte alpha=255)=>new Color32(r,g,b,alpha);

        static Texture2D Backing()
        {
            const int n=256;
            var image=new Texture2D(n,n,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color32[n*n];
            var rng=new System.Random(12);
            for(int j=0;j<n;j++)
            for(int i=0;i<n;i++)
            {
                float x=(i-128)/128f,y=(j-128)/128f;
                float f=Mathf.Clamp01(.88f-x*x*.43f-y*y*.26f+.29f*Mathf.PerlinNoise(i*.05f,j*.06f)+(float)rng.NextDouble()*.12f-.18f);
                pixels[j*n+i]=Color.Lerp(C(6,10,14),C(32,44,47),f);
            }
            image.SetPixels32(pixels);
            image.Apply(false,true);
            return image;
        }

        RectTransform Rect(string name,float x,float y,float w,float h)
        {
            var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(page,false);
            r.anchorMin=r.anchorMax=new Vector2(0,1);
            r.sizeDelta=new Vector2(w,h);
            r.anchoredPosition=new Vector2(x+w*.5f,-y-h*.5f);
            return r;
        }

        Image Box(float x,float y,float w,float h,Color color,float angle=0)
        {
            var r=Rect("Inlay",x,y,w,h);
            if(angle!=0)r.localRotation=Quaternion.Euler(0,0,angle);
            var img=r.gameObject.AddComponent<Image>();
            img.color=color;img.raycastTarget=false;
            return img;
        }

        void Picture(float x,float y,float w,float h,Texture2D map,Rect uv,Color color)
        {
            var art=Rect("Portrait",x,y,w,h).gameObject.AddComponent<RawImage>();
            art.texture=map;
            art.uvRect=uv;
            art.color=color;
            art.raycastTarget=false;
        }

        Text Type(string words,float x,float y,float width,float height,int size,Color color,bool heading=false,
            TextAnchor align=TextAnchor.MiddleLeft)
        {
            var label=Rect(words,x,y,width,height).gameObject.AddComponent<Text>();
            label.font=heading ? serif : sans;
            label.alignment=align;
            label.fontSize=size;
            label.text=words;
            label.raycastTarget=false;
            label.supportRichText=false;
            // Keep long names and localized number formats inside their cell.
            if(size>=17)
            {
                label.resizeTextForBestFit=true;
                label.resizeTextMinSize=Mathf.Max(16,size-4);
                label.resizeTextMaxSize=size;
            }
            label.color=color;
            return label;
        }

        void Centre(string words,float x,float y,float width,float height,int size,Color color,bool heading=false) =>
            Type(words,x,y,width,height,size,color,heading,TextAnchor.MiddleCenter);

        void Frame(float x,float y,float w,float h)
        {
            Box(x-4,y-4,w+8,h+8,C(5,8,10));
            Box(x,y,w,h,Brass);
            Picture(x+1.5f,y+1.5f,w-3,h-3,grain,new Rect(0,0,1,1),Color.white);
            foreach(float dx in new[]{x+7,x+w-7})
            foreach(float dy in new[]{y+7,y+h-7})
                Box(dx-3,dy-3,6,6,Gold,45);
        }

        void Rule(float x,float y,float w)
        {
            Box(x,y,w,1.5f,Line);
            Box(x+w*.5f-7,y-3,14,7,Ink);
            Box(x+w*.5f-3,y-3,6,6,Brass,45);
        }

        UnityEngine.UI.Button Button(string name,float x,float y,float w,float h,Action call,bool primary=false,bool selected=false)
        {
            Box(x,y,w,h,selected ? Gold : primary?Brass:Line);
            var bg=Box(x+1.5f,y+1.5f,w-3,h-3,Color.white);
            bg.raycastTarget=true;
            var btn=bg.gameObject.AddComponent<Button>();
            btn.name=name;
            btn.targetGraphic=bg;
            btn.navigation=new Navigation{mode=Navigation.Mode.None};
            var colors=btn.colors;
            colors.normalColor=selected?C(61,63,51):primary?C(33,68,65):C(15,23,28);
            colors.highlightedColor=primary?C(52,95,86):C(68,61,47);
            colors.pressedColor=C(88,75,51);
            colors.fadeDuration=.08f;
            btn.colors=colors;
            // Apply the initial tint synchronously. The game is paused and
            // selection may rebuild the sheet before a transition finishes.
            bg.CrossFadeColor(colors.normalColor,0,true,true);
            btn.onClick.AddListener(()=>call());
            return btn;
        }

        void Command(string label,float x,float y,float w,Action call,bool primary=false)
        {
            Button(label,x,y,w,48,call,primary);
            Centre(label,x,y,w,47,21,primary?Ivory:Gold,true);
        }

        void Badge(PilgrimIcon icon,float x,float y,float size)
        {
            var sheet=PilgrimArt.Sheet(icon);
            var region=PilgrimArt.Region(icon);
            Picture(x+2,y+3,size,size,sheet,region,C(0,0,0,166));
            Picture(x,y,size,size,sheet,region,Color.white);
        }

        void Icon(string key,float x,float y,float size)
        {
            if(string.IsNullOrEmpty(key))return;
            int supply=Array.IndexOf(Supplies,key);
            if(supply>=0)
            {
                Badge(PilgrimIcon.HealthPotion+supply,x,y,size);
                return;
            }
            var model=TradeGoods.Model(key);
            if(model!=null)
            {
                Picture(x+3,y+4,size,size,Resources.Load<Texture2D>("Trade/"+model+"Icon"),new Rect(0,0,1,1),new Color(0,0,0,.72f));
                Picture(x,y,size,size,Resources.Load<Texture2D>("Trade/"+model+"Icon"),new Rect(0,0,1,1),Color.white);
                return;
            }
            if(GearBook.Relic(key))
            {
                Badge(key switch {
                    GearBook.Heart=>PilgrimIcon.RedVotive,
                    GearBook.Cloister=>PilgrimIcon.Guardian,
                    GearBook.Hour=>PilgrimIcon.SilverDust,
                    GearBook.Censer=>PilgrimIcon.Ember,
                    GearBook.Spring=>PilgrimIcon.Wellglass,
                    GearBook.Thorn=>PilgrimIcon.BriarSeal,
                    _=>throw new ArgumentOutOfRangeException(nameof(key))
                },x,y,size);
                return;
            }
            if(!icons.TryGetValue(key,out var index))return;
            float row=atlas.width/(6f*atlas.height);
            var uv=new Rect(index%6/6f,1-(1+index/6)*row,1/6f,row);
            Picture(x+3,y+4,size,size,atlas,uv,new Color(0,0,0,.77f));
            Picture(x,y,size,size,atlas,uv,Color.white);
        }

        void Select(Possession item,string key=null)
        {
            confirm=false;
            chosen=item;
            fixedKey=key;
            feedback=null;
            Redraw();
        }

        void Redraw()
        {
            if(origin)Cancel(origin);
            targets.Clear();
            bag.Arrange();
            if(sheet){sheet.SetActive(false);Object.Destroy(sheet);}
            page=new GameObject("Inventory",typeof(RectTransform)).GetComponent<RectTransform>();
            page.SetParent(root,false);
            page.sizeDelta=new Vector2(1600,900);
            sheet=page.gameObject;
            help=null;
            if(bag.Brewing || bag.Ritual || bag.BowSequence || (bag.Station && bag.Station.Sequence)){SmithingView();return;}
            shade.color=C(2,7,11,221);
            if(bag.Shrine){ShrinePage();return;}
            if(showRoll){Journal();return;}
            if(!bag.Routes && !bag.Retiring)Box(66,23,1467,84,C(4,10,13,205));
            if(showRepairs){Repairs();return;}
            if(showStock){Materials();return;}
            if(bag.Apothecary){BrewPage();return;}
            if(bag.Station || bag.Altar){Workshop();return;}
            if(bag.Routes){Landings();return;}
            if(bag.Retiring)
            {
                Frame(357,165,886,570);
                Centre("Return passage   ·   Depth "+Campaign.Run.depth,400,225,800,76,44,Ivory,true);
                Rule(437,325,726);
                Centre("The portal leads back to your expedition. Closing it abandons this layout. You can start again from any unlocked landing. Your secured items are safe.",446,350,708,152,24,Ivory);
                Command("Close portal and abandon expedition",457,527,686,bag.RetireLink);
                Command("Keep the passage",575,608,450,bag.Close,true);
                return;
            }
            Box(66,816,1467,61,C(4,10,13,219));
            Header();
            if(crafting && bowPage){BowcraftView();return;}
            if(crafting)Workbench();
            else { Worn(); Storage(); }
            Inspect();
            var current=Alchemy.Find(Campaign.Run.tonic);
            help=Type(feedback ?? Hint(),88,824,current==null?1094:836,42,21,feedback==null?Muted:Gold);
            if(current!=null)Type(current.name+"  "+Alchemy.Remaining(Campaign.Run),934,824,234,42,21,Sea,false,TextAnchor.MiddleRight);
            if(!crafting)
            {
                Box(1202,840,9,9,Sea,45);
                Type("Bound",1224,824,100,42,19,Sea);
                Box(1335,840,9,9,Gold,45);
                Type("Unsecured",1357,824,169,42,19,Gold);
            }
        }

        public void Dispose()
        {
            // The scene may have disposed the overlay before the player's OnDisable.
            if(canvas)
            {
                canvas.SetActive(false);
                Object.Destroy(canvas);
            }
            Object.Destroy(grain);
            Object.Destroy(halo);
            Object.Destroy(serif);
            Object.Destroy(sans);
        }
    }
}
