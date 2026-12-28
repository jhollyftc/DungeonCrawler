using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DungeonGen
{
    public partial class DungeonMapper
    {
        // The atlas borrows the corner scroll and its projection. Never change
        // CurrentFloor, which is also read by gameplay and exploration logic.
        readonly SortedSet<int> visited = new();
        readonly Dictionary<Vector3Int,Pin> pins = new();
        internal bool Expanded { get; private set; }
        int page, oldOrder;
        int DisplayFloor => Expanded ? page : CurrentFloor;
        bool cornerWasOpen;
        RawImage veil;
        Text lower, upper, hint, close, here;
        Font atlasFont;
        readonly Color ink = new Color32(64,29,16,255);
        readonly Color crimson = new Color32(137,25,14,255);

        Text Inscription(string label, float x, float y, float w, int size)
        {
            if (!atlasFont) atlasFont=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var item=new GameObject("Survey "+label,typeof(RectTransform),typeof(Text)).GetComponent<Text>();
            item.transform.SetParent(sheet,false);
            item.font=atlasFont;
            item.fontSize=size;
            item.fontStyle=FontStyle.Bold;
            item.alignment=TextAnchor.MiddleCenter;
            item.color=ink;
            item.text=label;
            item.raycastTarget=false;
            Place(item.rectTransform,x,y,w,52);
            return item;
        }

        void BuildAtlas()
        {
            veil=Layer("Shadow beneath chart",mapCanvas,Texture2D.whiteTexture,new Rect(0,0,1,1));
            veil.color=new Color32(5,7,10,194);
            veil.transform.SetAsFirstSibling();
            var r=veil.rectTransform;
            r.anchorMin=Vector2.zero; r.anchorMax=Vector2.one;
            r.offsetMin=r.offsetMax=Vector2.zero;
            lower=Inscription("< LOWER",-412,348,174,25);
            upper=Inscription("HIGHER >",412,348,174,25);
            here=Inscription("",0,286,625,22);
            hint=Inscription("",-38,-372,820,23);
            close=Inscription("[ TAB ]  CLOSE",410,286,200,21);
            BuildPalette();
        }

        internal bool OpenAtlas()
        {
            if (!scroll || !GeneratorIsCurrent || !visited.Contains(CurrentFloor)) return false;
            if (Expanded) return true;
            if (!veil) BuildAtlas();
            page=CurrentFloor;
            cornerWasOpen=visible;
            oldOrder=targetCanvas.sortingOrder;
            targetCanvas.sortingOrder=29900;
            Expanded=visible=target.enabled=targetCanvas.enabled=true;
            canvasSize=Vector2.zero;
            veil.gameObject.SetActive(true);
            paperSound.ignoreListenerPause=true;
            if (wasOpen && unroll) paperSound.PlayOneShot(unroll,.55f);
            Redraw();
            foreach(var p in pendingPins)ReceivePin(p.Key,p.Value.type,p.Value.note,p.Value.point);
            pendingPins.Clear();
            if(below) FocusCave();
            return true;
        }

        bool GeneratorIsCurrent => vis && cachedGen!=null && ReferenceEquals(cachedGen,vis.Generator);

        internal void CloseAtlas()
        {
            if (!Expanded) return;
            ResetView();
            Expanded=false;
            visible=cornerWasOpen;
            if (!scroll) return;
            targetCanvas.sortingOrder=oldOrder;
            canvasSize=Vector2.zero;
            veil.gameObject.SetActive(false);
            foreach(var item in new[]{lower,upper,here,hint,close,reset,save}) item.enabled=false;
            foreach(var item in samples) item.enabled=false;
            foreach(var item in choices) item.enabled=false;
            if (visible && rollUp) paperSound.PlayOneShot(rollUp,.5f);
            paperSound.ignoreListenerPause=false;
            if (GeneratorIsCurrent) Redraw();
        }

        int AdjacentPage(int direction)
        {
            int result=page;
            foreach(int floor in visited)
            {
                if (direction>0 && floor>page) return floor;
                if (direction<0 && floor<page) result=floor;
            }
            return result;
        }

        internal void Browse(int direction)
        {
            int next=AdjacentPage(direction);
            if (!Expanded || next==page) return;
            ResetView();
            page=next;
            Redraw();
            if (unroll) paperSound.PlayOneShot(unroll,.34f);
        }

        sealed class Pin
        {
            public RawImage icon;
            public Vector2? precise;
            public int type;
            public string note="";
        }

        readonly string[] labels={"Mark","Danger","Loot","Key","Return","Mystery"};
        readonly Color32[] dyes={new(140,24,12,255),new(121,31,6,255),new(10,77,60,255),
            new(102,57,5,255),new(19,57,91,255),new(85,30,74,255)};
        Texture2D[] symbols;
        Text[] choices;
        RawImage[] samples;
        Text reset,save;
        RectTransform viewport;
        Vector2 fitCenter,extent,center,down,dragCenter;
        float fitScale,zoom=1;
        float Scale=>fitScale*zoom;
        int brush,caret;
        Pin selected,preview;
        string draft="";
        bool held,dragging;

        void BuildPalette()
        {
            symbols=new Texture2D[labels.Length];
            samples=new RawImage[labels.Length];
            choices=new Text[labels.Length];
            for(int i=0;i<labels.Length;i++)
            {
                symbols[i]=Symbol(i);
                float x=-425+i*140;
                samples[i]=Layer(labels[i],sheet,symbols[i],new Rect(0,0,1,1));
                samples[i].color=dyes[i];
                Place(samples[i].rectTransform,x,-282,34,34);
                choices[i]=Inscription(labels[i],x+60,-282,102,21);
            }
            reset=Inscription("",-407,286,205,21);
            save=Inscription("[ SAVE ]",324,-360,110,22);
            hint.supportRichText=false;
            hint.fontSize=21;
            hint.fontStyle=FontStyle.Italic;
            hint.horizontalOverflow=HorizontalWrapMode.Wrap;
            hint.resizeTextForBestFit=true;
            hint.resizeTextMinSize=15;
            hint.resizeTextMaxSize=22;
        }

        void ResetView()
        {
            FinishNote(true);
            held=dragging=false;
            zoom=1;
        }

        void ProjectChart()
        {
            if(zoom==1) center=fitCenter;
            float h=Expanded?484:620;
            Place(viewport,0,Expanded?-4:-41,890,h);
            Vector2 half=viewport.rect.size/(2*Scale);
            var limit=Vector2.Max(Vector2.zero,extent*.5f+Vector2.one-half);
            // A cave at the edge of a long floor needs room to centre in
            // the parchment even when one axis fits entirely in view.
            if(CavePage && zoom>1) limit=extent*.5f;
            center=Vector2.Min(fitCenter+limit,Vector2.Max(fitCenter-limit,center));
            var grid=new Vector2(cachedGen.Grid.Width,cachedGen.Grid.Depth);
            var min=Vector2.Min(grid,Vector2.Max(Vector2.zero,center-half));
            var max=Vector2.Max(Vector2.zero,Vector2.Min(grid,center+half));
            var span=max-min;
            target.uvRect=new Rect(min/grid,span/grid);
            var offset=((min+max)*.5f-center)*Scale;
            Place(target.rectTransform,offset.x,offset.y,span.x*Scale,span.y*Scale);
            Vector2 Pos(Vector3Int c)=>(new Vector2(c.x+.5f,c.z+.5f)-center)*Scale;
            ProjectSurvey();
            ProjectRefuge();
            var arrow=below && CavePage ? (undergroundPosition-center)*Scale : Pos(lastPlayerCell);
            float size=Expanded?Mathf.Clamp(Scale*1.18f,32,74):Mathf.Max(66,Scale*1.24f);
            Place(heading,arrow.x,arrow.y,size,size);
            foreach(var pair in pins)
            {
                var c=pair.Key;
                var icon=pair.Value.icon;
                icon.enabled=c.y==DisplayFloor && (Expanded || c!=lastPlayerCell);
                if(!icon.enabled) continue;
                var pos=pair.Value.precise is Vector2 xy ? (xy-center)*Scale : Pos(c);
                float side=Mathf.Clamp(Scale*.94f,Expanded?24:36,55);
                if(selected==pair.Value) side*=1.17f;
                Place(icon.rectTransform,pos.x,pos.y,side,side);
            }
            PositionLandmarks();
            if(!Expanded) return;
            lower.enabled=AdjacentPage(-1)!=page;
            upper.enabled=AdjacentPage(1)!=page;
            here.enabled=hint.enabled=close.enabled=reset.enabled=true;
            here.text=CavePage ? "[ C ]  CAVERN" : page==CurrentFloor ? "CURRENT FLOOR" : "[ HOME ]  RETURN TO PLAYER";
            reset.text=zoom==1 ? "100%" : "[ FIT ]  "+Mathf.RoundToInt(zoom*100)+"%";
            for(int i=0;i<labels.Length;i++)
            {
                samples[i].enabled=choices[i].enabled=true;
                choices[i].text=i==brush ? "[ "+labels[i]+" ]" : labels[i];
                choices[i].color=i==brush ? crimson : ink;
            }
            hoveredSite=null;
            preview=null;
            Caption();
        }

        void ZoomAt(Vector2 point,float factor)
        {
            float oldScale=Scale;
            zoom=Mathf.Clamp(zoom*factor,1,5);
            center+=point*(1/oldScale-1/Scale);
            ProjectChart();
        }

        void Caption()
        {
            save.enabled=selected!=null;
            if(selected==null)
            {
                Place(hint.rectTransform,-32,-359,846,62);
                if(preview!=null)
                {
                    hint.text=labels[preview.type]+"   —   "+(preview.note.Length==0 ? "Click to add a note" : preview.note);
                    return;
                }
                if(hoveredSite!=null)
                {
                    hint.text=(hoveredSite.underground && hoveredSite.kind==Site.Chest ? "Unopened chest inside cavern" : SiteName(hoveredSite.kind))+
                        "    /    Click to add a personal note";
                    return;
                }
                hint.text="Wheel to zoom    /    Drag to pan    /    Click to mark or edit    /    Right-click to erase";
                return;
            }
            Place(hint.rectTransform,-97,-359,704,74);
            hint.text=labels[selected.type]+"   —   "+(draft.Length==0?"Type a note…":draft.Insert(caret,"|"));
        }

        readonly Dictionary<Vector3Int,(int type,string note,Vector2? point)> pendingPins=new();
        internal void ReceivePin(Vector3Int cell,int type,string note,Vector2? point)
        {
            if(!Expanded){pendingPins[cell]=(type,note,point);return;}
            if(!viewport || symbols==null || type>=symbols.Length)return;
            if(pins.Remove(cell,out var old))
            {
                if(selected==old)selected=null;
                if(preview==old)preview=null;
                Destroy(old.icon.gameObject);
            }
            if(type>=0)
            {
                var icon=Layer("Companion ink",viewport,symbols[type],new Rect(0,0,1,1));
                icon.color=dyes[type];
                pins[cell]=new Pin{icon=icon,type=type,note=note,precise=point};
            }
            ProjectChart();
        }
        void FinishNote(bool commit)
        {
            if(selected==null) return;
            if(commit)
            {
                selected.type=brush;
                selected.note=draft.Trim();
                foreach(var p in pins)if(p.Value==selected)CoopSession.Mark(p.Key,brush,selected.note,selected.precise);
            }
            selected.icon.texture=symbols[selected.type];
            selected.icon.color=dyes[selected.type];
            selected=null;
        }

        void EditNote()
        {
            int prior=caret;
            string before=draft;
            if(Input.GetKeyDown(KeyCode.Home)) caret=0;
            if(Input.GetKeyDown(KeyCode.End)) caret=draft.Length;
            if(Input.GetKeyDown(KeyCode.LeftArrow)) caret=Mathf.Max(0,caret-1);
            if(Input.GetKeyDown(KeyCode.RightArrow)) caret=Mathf.Min(draft.Length,caret+1);
            if(Input.GetKeyDown(KeyCode.Delete) && caret<draft.Length) draft=draft.Remove(caret,1);
            bool paste=(Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightControl)) && Input.GetKeyDown(KeyCode.V);
            foreach(char c in (paste ? GUIUtility.systemCopyBuffer : Input.inputString))
            {
                if(!paste && c=='\b' && caret>0) draft=draft.Remove(--caret,1);
                else if(draft.Length<88 && !char.IsControl(c) && !char.IsSurrogate(c))
                    draft=draft.Insert(caret++,c.ToString());
            }
            if(prior!=caret || before!=draft) Caption();
        }

        Vector3Int CellAt(Vector2 point)
        {
            var uv=center+point/Scale;
            var cell=new Vector3Int(Mathf.FloorToInt(uv.x),page,Mathf.FloorToInt(uv.y));
            if(!pins.ContainsKey(cell))
            {
                float best=Mathf.Min(12,Scale*.6f);
                foreach(var pair in pins)
                {
                    if(pair.Key.y!=page) continue;
                    float distance=Vector2.Distance(point,pair.Value.icon.rectTransform.anchoredPosition);
                    if(distance>=best) continue;
                    best=distance;
                    cell=pair.Key;
                }
            }
            return cell;
        }

        void PreviewAt(Vector2 point)
        {
            if(selected!=null) return;
            Pin next=null;
            if(!held && viewport.rect.Contains(point))
                pins.TryGetValue(CellAt(point),out next);
            var site=next==null && !held && viewport.rect.Contains(point) ? LandmarkAt(point) : null;
            if(next==preview && site==hoveredSite) return;
            hoveredSite=site;
            preview=next;
            Caption();
        }

        bool MarkAt(Vector2 point,bool erase)
        {
            if(!Expanded || open<.98f || !viewport.rect.Contains(point)) return false;
            var cell=CellAt(point);
            var xy=center+point/Scale;
            if(!erase && !pins.ContainsKey(cell) && LandmarkAt(point) is Landmark site)
            {
                if(site.underground)
                {
                    xy=site.position;
                    cell=new Vector3Int(Mathf.FloorToInt(xy.x),page,Mathf.FloorToInt(xy.y));
                }
                else cell=Known(site.cell) ? site.cell : site.cell+site.direction;
            }
            bool onSurvey=CavePage && Surveyed(xy);
            bool editing=selected!=null;
            FinishNote(true);
            if(erase)
            {
                if(pins.Remove(cell,out var removed)){Destroy(removed.icon.gameObject);CoopSession.Mark(cell,-1,"",null);}
                ProjectChart();
                return removed!=null;
            }
            if(!pins.TryGetValue(cell,out var pin))
            {
                if(editing || (!onSurvey && !knownRefuge.Contains(cell) && (!floorCells.Contains(cell) || !IsCellExplored(cachedGen,cell))))
                {
                    ProjectChart();
                    return false;
                }
                var icon=Layer("Ink mark",viewport,symbols[brush],new Rect(0,0,1,1));
                icon.color=dyes[brush];
                var rim=icon.gameObject.AddComponent<Outline>();
                rim.effectColor=new Color32(249,213,149,210);
                rim.effectDistance=new Vector2(1.5f,-1.5f);
                pin=new Pin{icon=icon,type=brush};
                if(onSurvey) pin.precise=xy;
                pins.Add(cell,pin);
            }
            selected=pin;
            brush=pin.type;
            draft=pin.note;
            caret=draft.Length;
            ProjectChart();
            return true;
        }

        internal bool AtlasInput()
        {
            if(!GeneratorIsCurrent || Input.GetKeyDown(KeyCode.Tab)) return false;
            bool escape=Input.GetKeyDown(KeyCode.Escape);
            if(selected!=null)
            {
                if(escape || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                {
                    FinishNote(!escape);
                    ProjectChart();
                    return true;
                }
                EditNote();
            }
            else if(escape || Input.GetKeyDown(toggleKey)) return false;

            var mouse=Input.mousePosition;
            var camera=targetCanvas.renderMode==RenderMode.ScreenSpaceOverlay ? null : targetCanvas.worldCamera;
            bool Over(Graphic g)=>g.enabled && RectTransformUtility.RectangleContainsScreenPoint(g.rectTransform,mouse,camera);
            bool left=Input.GetMouseButtonDown(0);
            bool Click(Text t)
            {
                bool over=Over(t);
                t.color=over ? crimson : ink;
                return over && left;
            }
            if(Click(close)) return false;
            if(Click(save)) { FinishNote(true); ProjectChart(); return true; }
            if(Click(reset)) { zoom=1; ProjectChart(); return true; }
            for(int i=0;i<labels.Length;i++)
            {
                bool over=Over(choices[i]) || Over(samples[i]);
                choices[i].color=over || brush==i ? crimson : ink;
                if(!over || !left) continue;
                brush=i;
                if(selected!=null)
                {
                    selected.icon.texture=symbols[i];
                    selected.icon.color=dyes[i];
                }
                ProjectChart();
                return true;
            }
            RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport,mouse,camera,out var point);
            PreviewAt(point);
            float wheel=Input.mouseScrollDelta.y;
            bool shift=Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift);
            if(Click(upper) || (shift && wheel>0) || Input.GetKeyDown(KeyCode.UpArrow)) Browse(1);
            else if(Click(lower) || (shift && wheel<0) || Input.GetKeyDown(KeyCode.DownArrow)) Browse(-1);
            else if(CavePage && (Click(here) || (selected==null && Input.GetKeyDown(KeyCode.C)))) FocusCave();
            else if((!CavePage && Click(here)) || (selected==null && Input.GetKeyDown(KeyCode.Home)))
            { ResetView(); page=CurrentFloor; Redraw(); if(below) FocusCave(); }
            else if(!held && wheel!=0) ZoomAt(viewport.rect.Contains(point)?point:Vector2.zero,Mathf.Pow(1.25f,Mathf.Clamp(wheel,-3,3)));
            else if(left && viewport.rect.Contains(point))
            {
                held=true;
                dragging=false;
                down=point;
                dragCenter=center;
            }
            else if(held)
            {
                dragging|=(point-down).sqrMagnitude>25;
                if(dragging)
                {
                    center=dragCenter-(point-down)/Scale;
                    ProjectChart();
                }
                if(!Input.GetMouseButton(0))
                {
                    held=false;
                    if(!dragging) MarkAt(point,false);
                }
            }
            else if(Input.GetMouseButtonDown(1)) MarkAt(point,true);
            return true;
        }
    }
}
