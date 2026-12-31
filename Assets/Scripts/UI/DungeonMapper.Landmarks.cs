using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DungeonGen
{
    public partial class DungeonMapper
    {
        enum Site { Lock, Chest, Shrine, Cavern, Falls, Crystal, Caps, Camp, Journal, Basin, Dry, Office }
        sealed class Landmark
        {
            public Site kind;
            public Vector3Int cell,direction;
            public PhysicsDoor door;
            public HingedDoor hinge;
            public ChestHinge chest;
            public RawImage icon;
            public bool underground,approached;
            public Vector2 position;
            public bool Present => kind switch
            {
                Site.Lock => door ? door.IsLocked : hinge && hinge.locked,
                Site.Chest => chest && chest.Unopened,
                _ => true
            };
        }

        readonly List<Landmark> landmarks=new();
        Texture2D[] landmarkArt;
        Landmark hoveredSite;

        static string SiteName(Site kind) => kind switch
        {
            Site.Lock => "Locked door",
            Site.Chest => "Unopened chest",
            Site.Shrine => "Shrine",
            Site.Falls => "Waterfall",
            Site.Crystal => "Crystal outcrop",
            Site.Caps => "Luminous mushrooms",
            Site.Camp => "Abandoned camp",
            Site.Journal => "Survey journal",
            Site.Office => "Warden’s office   ·   Cell XVII",
            Site.Basin => "Well of Souls",
            Site.Dry => "Spent well",
            _ => "Cavern entrance"
        };

        // The generation passes have finished by the first map update. Cache
        // identities once, including culled rooms. Visibility is explored ink only.
        void IndexLandmarks()
        {
            foreach(var site in landmarks) if(site.icon) Destroy(site.icon.gameObject);
            landmarks.Clear();
            hoveredSite=null;
            if(!scroll) return;
            if(landmarkArt==null)
            {
                landmarkArt=new Texture2D[(int)Site.Office+1];
                for(int i=0;i<landmarkArt.Length;i++) landmarkArt[i]=DrawSite((Site)i);
            }
            foreach(var room in cachedGen.Rooms)
                if(room.Type==RoomType.Shrine)
                    landmarks.Add(new Landmark{kind=Site.Shrine,cell=room.InteriorFloorCell});
            if(cachedGen.Office is {} records)
                landmarks.Add(new Landmark{kind=Site.Office,cell=records.cell,direction=records.direction});
            var cave=cachedGen.Cavern;
            if(cave!=null) landmarks.Add(new Landmark{kind=Site.Cavern,cell=cave.Cell,direction=cave.Direction});

            if(grotto)
            {
                foreach(var (position,kind) in grotto.surveySites)
                {
                    var symbol=kind switch
                    {
                        LimestoneGrotto.Feature.Falls => Site.Falls,
                        LimestoneGrotto.Feature.Crystal => Site.Crystal,
                        LimestoneGrotto.Feature.Caps => Site.Caps,
                        LimestoneGrotto.Feature.Camp => Site.Camp,
                        _ => Site.Journal
                    };
                    var xy=MapPoint(position.x,position.z);
                    if((symbol==Site.Caps || symbol==Site.Crystal) &&
                        landmarks.Exists(l=>l.kind==symbol && (xy-l.position).sqrMagnitude<(symbol==Site.Caps?7.8f:4.4f))) continue;
                    landmarks.Add(new Landmark{kind=symbol,cell=cave.Cell,underground=true,position=xy});
                }
            }
            foreach(var chest in vis.GetComponentsInChildren<ChestHinge>(true))
            {
                if(!chest.Unopened) continue;
                if(cave!=null && chest.GetComponentInParent<LimestoneGrotto>(true))
                {
                    landmarks.Add(new Landmark{kind=Site.Chest,cell=cave.Cell,chest=chest,underground=true,position=ToGrid(chest.transform.position)});
                    continue;
                }
                var cell=Vector3Int.FloorToInt((chest.transform.position-vis.transform.position+Vector3.up*.25f)/vis.cellSize);
                if(cachedGen.Grid.InBounds(cell) && cachedGen.Grid[cell]!=CellType.Empty)
                    landmarks.Add(new Landmark{kind=Site.Chest,cell=cell,chest=chest});
            }
            void Door(Component marker,Vector3Int hall,Vector3Int dir)
            {
                var door=marker.GetComponentInChildren<PhysicsDoor>(true);
                var hinge=door ? null : marker.GetComponentInChildren<HingedDoor>(true);
                if(door || hinge)
                    landmarks.Add(new Landmark{kind=Site.Lock,cell=hall,direction=dir,door=door,hinge=hinge});
            }
            foreach(var marker in vis.GetComponentsInChildren<DungeonDoorMarker>(true))
                Door(marker,marker.hallwayCell,marker.direction);
            foreach(var marker in vis.GetComponentsInChildren<PrisonDoorMarker>(true))
                if(marker.prison!=null) Door(marker,marker.prison.HallCell,marker.prison.Direction);
        }

        bool Known(Vector3Int cell) => cachedGen.Grid.InBounds(cell) &&
            (revealAll || IsCellExplored(cachedGen,cell));

        bool Discovered(Landmark site) => site.cell.y==DisplayFloor &&
            (!site.underground || site.approached) && (Known(site.cell) ||
            (site.kind==Site.Office && Campaign.Active && Campaign.Run.gear?.wardenSlain==true) ||
            (site.kind==Site.Lock && Known(site.cell+site.direction)));

        void SurveyCavern(Vector3 player)
        {
            if(!grotto)return;
            foreach(var site in landmarks)
            {
                if(!site.underground || site.approached || !site.Present) continue;
                if(site.kind==Site.Chest)
                {
                    if((player-site.chest.transform.position).sqrMagnitude>2.6f*2.6f) continue;
                }
                else if(!Surveyed(site.position)) continue;
                site.approached=true;
                refit=true;
            }
        }

        // Unlocking and opening often happen without crossing a cell boundary.
        // Only changed icons need layout. The parchment texture stays untouched.
        void CheckLandmarkChanges()
        {
            foreach(var site in landmarks)
            {
                if(site.cell.y!=DisplayFloor || (site.kind!=Site.Lock && site.kind!=Site.Chest && site.kind!=Site.Office)) continue;
                if((site.icon && site.icon.enabled)!=(site.Present && Discovered(site)))
                {
                    PositionLandmarks();
                    break;
                }
            }
        }

        readonly List<Vector2> occupiedSites=new();

        Vector2 SeparateIcons(Vector2 pos,float side)
        {
            // Test in parchment coordinates so the symbols return to their
            // exact locations as soon as there is space at higher zoom.
            float gap=side*.93f;
            float half=side*.5f;
            var bounds=viewport.rect;
            if(!bounds.Contains(pos)) return pos;
            Vector2 Bound(Vector2 v)=>new Vector2(Mathf.Clamp(v.x,bounds.xMin+half,bounds.xMax-half),
                Mathf.Clamp(v.y,bounds.yMin+half,bounds.yMax-half));
            var best=Bound(pos);
            float bestScore=float.PositiveInfinity;
            for(int i=0;i<25;i++)
            {
                float angle=i*Mathf.PI/4;
                var candidate=Bound(pos+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*gap*((i+7)/8)*.5f);
                float score=(candidate-pos).sqrMagnitude;
                foreach(var other in occupiedSites)
                    score+=Mathf.Max(0,gap*gap-(candidate-other).sqrMagnitude)*4;
                if(score<bestScore){bestScore=score;best=candidate;}
                if(score==0) break;
            }
            occupiedSites.Add(best);
            return best;
        }

        void PositionLandmarks()
        {
            occupiedSites.Clear();
            if(heading.gameObject.activeSelf) occupiedSites.Add(heading.anchoredPosition);
            foreach(var pin in pins.Values)
                if(pin.icon.enabled) occupiedSites.Add(pin.icon.rectTransform.anchoredPosition);
            float side=Expanded ? Mathf.Clamp(Scale*1.28f,32,62) : Mathf.Clamp(Scale*1.35f,48,72);
            foreach(var site in landmarks)
            {
                if(!site.Present || !Discovered(site))
                {
                    if(site.icon) site.icon.enabled=false;
                    continue;
                }
                if(!site.icon)
                {
                    site.icon=Layer(SiteName(site.kind),viewport,landmarkArt[(int)site.kind],new Rect(0,0,1,1));
                    site.icon.rectTransform.SetSiblingIndex(1); // above the map, below player and notes
                }
                site.icon.enabled=true;
                var cell=site.cell;
                var p=new Vector2(cell.x+.5f,cell.z+.5f);
                if(site.direction!=Vector3Int.zero)
                    p+=new Vector2(site.direction.x,site.direction.z)*.5f;
                if(site.underground) p=site.position;
                var pos=(p-center)*Scale;
                bool flora=site.kind is Site.Caps or Site.Crystal;
                bool detail=site.kind is Site.Camp or Site.Journal;
                if((flora && (!Expanded || Scale<22)) || (detail && Scale<18))
                {
                    site.icon.enabled=false;
                    continue;
                }
                float size=site.underground ? (Expanded? (flora?28:33) : 41) : side;
                if(site.kind==Site.Falls) size*=1.32f;
                if(Expanded && site.underground) size*=Mathf.Lerp(.55f,1,Mathf.InverseLerp(10,23,Scale));
                pos=SeparateIcons(pos,size);
                Place(site.icon.rectTransform,pos.x,pos.y,size,size);
            }
        }

        Landmark LandmarkAt(Vector2 point)
        {
            float best=float.PositiveInfinity;
            Landmark nearest=null;
            foreach(var site in landmarks)
            {
                if(!site.icon || !site.icon.enabled) continue;
                var r=site.icon.rectTransform;
                float d=Vector2.Distance(point,r.anchoredPosition);
                if(d<best && d<r.rect.width*.48f) { best=d; nearest=site; }
            }
            return nearest;
        }

        static Texture2D DrawSite(Site kind)
        {
            const int n=96;
            var paper=new Color32[n*n];
            Color32 brown=new(54,25,12,255), ochre=new(242,191,111,255), red=new(127,29,12,255);
            Color32 teal=new(19,63,62,255), violet=new(76,35,65,255);
            // Draw in two passes. A narrow vellum reserve separates each contour
            // from the darker wall strokes, including at low zoom.
            for(int pass=0;pass<2;pass++)
            {
                void Stroke(Color32 color,float radius,params int[] path)
                {
                    for(int i=2;i<path.Length;i+=2)
                    {
                        var a=new Vector2(path[i-2],path[i-1]);
                        var b=new Vector2(path[i],path[i+1]);
                        float width=radius*(1+.09f*Mathf.Sin(i*3.7f));
                        Pen(paper,n,a,b,width+(pass==0?4:0),pass==0 ? new Color32(243,201,137,244) : color);
                    }
                }
                switch(kind)
                {
                    case Site.Basin:
                    case Site.Dry:
                        var ink=kind==Site.Dry?brown:teal;
                        Stroke(ink,4,9,48,86,48,74,26,56,19,40,19,22,25,9,48);
                        Stroke(ink,4,38,19,32,11,64,11,57,19);
                        Stroke(ink,3,19,39,77,39);
                        if(kind==Site.Basin)
                        {
                            Stroke(teal,5,48,86,36,68,39,59,48,56,57,61,60,68,48,86);
                            Stroke(ochre,3,48,67,48,64);
                            Stroke(teal,3,18,58,22,69,17,77);
                            Stroke(teal,3,75,59,80,68,76,76);
                        }
                        else Stroke(red,4,22,67,72,22);
                        break;
                    case Site.Lock:
                        Stroke(red,5,26,51,27,68,34,79,45,83,58,82,68,72,69,51);
                        Stroke(ochre,16,33,33,63,33);
                        Stroke(red,4,17,53,77,55,76,14,18,12,17,53);
                        Stroke(red,8,47,38,48,38);
                        Stroke(red,4,48,36,47,24);
                        break;
                    case Site.Chest:
                        Stroke(ochre,18,28,42,68,42);
                        Stroke(brown,4,11,18,10,56,16,67,26,72,68,73,80,68,85,57,84,19,11,18);
                        Stroke(brown,3,11,48,85,50);
                        Stroke(brown,3,25,19,24,53,28,71);
                        Stroke(brown,3,71,19,72,56,67,71);
                        Stroke(red,7,48,50,48,42);
                        Stroke(brown,2,33,27,63,28);
                        break;
                    case Site.Shrine:
                        Stroke(violet,4,11,13,85,14);
                        Stroke(violet,4,28,16,32,33,64,33,69,15);
                        Stroke(violet,4,18,40,79,41);
                        Stroke(violet,4,23,42,23,56);
                        Stroke(violet,4,73,42,73,56);
                        Stroke(red,4,47,45,34,60,48,84,61,62,47,45);
                        Stroke(red,3,17,70,25,66);
                        Stroke(red,3,70,67,79,73);
                        break;
                    case Site.Falls:
                        Stroke(teal,4,9,69,32,72,69,70,85,74);
                        Stroke(teal,4,27,70,25,46,16,30);
                        Stroke(teal,3,42,68,40,47,35,36);
                        Stroke(teal,4,56,70,58,48,64,30);
                        Stroke(teal,3,69,71,72,49,81,35);
                        Stroke(teal,4,8,22,20,27,32,21,45,27,60,22,74,27,87,22);
                        Stroke(teal,3,21,12,45,15,67,12);
                        break;
                    case Site.Crystal:
                        Stroke(violet,4,35,13,23,60,43,85,58,62,51,15,35,13,10,51,25,47);
                        Stroke(violet,3,44,81,40,55,46,16);
                        Stroke(violet,4,56,43,81,65,77,39,53,14);
                        break;
                    case Site.Caps:
                        Stroke(teal,4,9,49,20,71,36,77,53,72,66,51,37,47,9,49);
                        Stroke(teal,4,31,45,28,15,46,15,42,47);
                        Stroke(teal,4,53,34,62,47,76,46,86,33,53,34,67,33,64,16);
                        Stroke(teal,3,27,60,29,62);
                        Stroke(teal,3,42,67,44,65);
                        break;
                    case Site.Camp:
                        Stroke(brown,4,7,18,44,78,79,18,7,18);
                        Stroke(red,4,28,19,43,49,56,18);
                        Stroke(brown,3,43,63,44,88,76,80,46,73);
                        break;
                    case Site.Office:
                    case Site.Journal:
                        Stroke(brown,4,9,20,9,72,32,76,48,69,67,76,86,72,86,19,67,23,48,15,26,23,9,20);
                        Stroke(brown,3,48,17,48,69);
                        Stroke(red,3,20,57,36,54);
                        Stroke(red,3,20,44,35,41);
                        Stroke(red,3,59,54,75,58);
                        break;
                    case Site.Cavern:
                        Stroke(teal,4,8,20,20,52,31,60,41,76,60,71,68,54,78,48,89,20);
                        Stroke(teal,4,9,19,84,18);
                        Stroke(teal,5,29,20,35,37,46,49,56,46,68,20);
                        Stroke(teal,6,41,22,48,37,56,22);
                        Stroke(teal,2,34,53,45,67);
                        Stroke(teal,2,24,42,29,46);
                        break;
                }
            }
            var texture=new Texture2D(n,n,TextureFormat.RGBA32,true){name=SiteName(kind),wrapMode=TextureWrapMode.Clamp};
            texture.SetPixels32(paper);
            texture.Apply(true,true);
            return texture;
        }
    }
}
