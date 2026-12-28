using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DungeonGen
{
    public partial class DungeonMapper
    {
        // The undercroft extends outside the generator bounds, but shares its
        // north, tile pitch and floor number. Keep it on a second ink layer.
        readonly Dictionary<Vector3Int,Vector2Int> refugeTiles=new();
        readonly HashSet<Vector3Int> knownRefuge=new();
        Texture2D refugeInk;
        RawImage refugeLayer;
        Vector2Int refugeMin;
        const int TilePitch=20;
        bool wet,inkedCollapse;

        void ResetRefuge()
        {
            if(refugeInk)Destroy(refugeInk);
            if(refugeLayer)refugeLayer.enabled=false;
            refugeTiles.Clear();
            knownRefuge.Clear();
            inkedCollapse=false;
            var port=cachedGen.Refuge;
            if(!scroll || port==null)return;
            var wing=vis.GetComponentInChildren<CampaignWing>();
            if(!wing)return;
            Vector2Int lo=new(int.MaxValue,int.MaxValue),hi=new(int.MinValue,int.MinValue);
            void Tile(int x,int z)
            {
                var at=Vector2Int.FloorToInt(ToGrid(wing.transform.TransformPoint(x*3,0,z*3)));
                refugeTiles[new Vector3Int(at.x,port.cell.y,at.y)]=new Vector2Int(x,z);
                lo=Vector2Int.Min(lo,at);hi=Vector2Int.Max(hi,at);
            }
            foreach(var p in wing.openingCells)Tile(p.x,p.y);
            if(port.prison)
            {
                for(int z=10;z<=12;z++)for(int x=-1;x<=2;x++)
                    if(CampaignWing.PipeTile(new Vector2Int(x,z)))Tile(x,z);
            }
            else
            {
                for(int z=16;z<=23;z++)for(int x=-1;x<=3;x++)Tile(x,z);
                for(int z=20;z<=26;z++)for(int x=4;x<=6;x++)Tile(x,z);
                Tile(7,21);Tile(7,20);
            }
            for(int i=0;i<port.length;i++)Tile(i+7,SanctuaryLink.Lane/3);
            refugeMin=lo;
            var size=(hi-lo+Vector2Int.one)*TilePitch;
            refugeInk=new Texture2D(size.x,size.y,TextureFormat.RGBA32,false)
                {name="Sanctuary ink",wrapMode=TextureWrapMode.Clamp};
            refugeInk.SetPixels32(new Color32[size.x*size.y]);
            if(!refugeLayer)
            {
                refugeLayer=Layer("Undercroft",viewport,refugeInk,new Rect(0,0,1,1));
                refugeLayer.rectTransform.SetSiblingIndex(1);
            }
            refugeLayer.texture=refugeInk;
            foreach(var entry in refugeTiles)
            {
                var p=entry.Value;
                if(Campaign.Run.Bound && (p.x<=3 || p.y<16 || Campaign.Run.sawGate && p.x<=6))
                    InkRefuge(entry.Key);
            }
        }

        void TraceRefuge(ref Vector3Int cell)
        {
            if(!refugeInk || !tracker.player || cachedGen.Refuge==null)return;
            var pos=tracker.player.position;
            var q=Vector2Int.FloorToInt(ToGrid(pos));
            int y=cachedGen.Refuge.cell.y;
            var here=new Vector3Int(q.x,y,q.y);
            if(!refugeTiles.TryGetValue(here,out var local))return;
            float h=pos.y-vis.transform.position.y-y*vis.cellSize-cachedGen.Refuge.Drop;
            if(local.x<7 && (h<-.1f || h>(local.y>=22 && local.x>=4?6:2.95f)))return;
            cell=here;
            if(here==lastPlayerCell)return;
            visited.Add(y);
            foreach(var entry in refugeTiles)
            {
                var p=entry.Value;
                bool cathedral=!cachedGen.Refuge.prison && local.y>=16 && local.x<=3 && p.y>=16 && p.x<=3;
                bool stair=local.y>=20 && local.x>=4 && local.x<=6 && p.y>=20 && p.x>=4 && p.x<=6;
                if(cachedGen.Refuge.prison && p.x< -3 && local.x>=-3)continue;
                if(cathedral || stair || (p-local).sqrMagnitude<=2)InkRefuge(entry.Key);
            }
        }

        void InkRefuge(Vector3Int c)
        {
            if(!refugeTiles.TryGetValue(c,out var tile) || !knownRefuge.Add(c))return;
            wet=true;
            var port=cachedGen.Refuge;
            int x=(c.x-refugeMin.x)*TilePitch,z=(c.z-refugeMin.y)*TilePitch;
            Color32 edge=new(67,39,20,237), line=new(99,51,23,158),gold=new(147,67,18,224);
            var east=Vector3Int.RoundToInt(port.Rotation*Vector3.right);
            var north=Vector3Int.RoundToInt(port.Rotation*Vector3.forward);
            void Dot(int i,int j,Color32 ink)=>refugeInk.SetPixel(x+i,z+j,ink);
            for(int i=0;i<TilePitch;i++)
            for(int j=0;j<TilePitch;j++)
            {
                int u=east.x*i+east.z*j+(east.x+east.z<0?TilePitch-1:0);
                int v=north.x*i+north.z*j+(north.x+north.z<0?TilePitch-1:0);
                var shade=new Color32(142,86,35,(byte)(44+(i+j)%5));
                if(port.prison && CampaignWing.PipeTile(tile) && (u+v)%9==0)shade=line;
                if(port.Drop>0 && tile.y==19 && tile.x>7 && tile.x<7+port.Drop && (tile.x-7)%3!=0 && u%5<2)shade=line;
                if(tile.x==5 && (tile.y==22 || tile.y==23) && v%5<2)shade=line;
                if(tile.x==5 && tile.y==25)
                {
                    float arc=Vector2.Distance(new Vector2(u,v),new Vector2(10,8));
                    if((v>=8 && arc>6 && arc<9) || (v<=8 && u>=2 && u<=18 && (u<=4 || u>=16 || u==10 || v<2)))shade=edge;
                }
                // Paired lozenges mark the two protected thresholds.
                if(!port.prison && (tile.x==1 && tile.y==16 || tile.x==6 && tile.y==21))
                {
                    int ring=Mathf.Abs(u-10)+Mathf.Abs(v-10);
                    if(ring<=2 || ring==7 || ring==8)shade=new Color32(33,81,74,255);
                }
                if(!port.prison && (tile.x==0 || tile.x==2) && tile.y>=17 && tile.y<=19)
                {
                    if(v>=8 && v<=11 && u>=3 && u<=16)shade=line;
                }
                if(tile.x==1 && tile.y==21)
                {
                    float radius=Vector2.Distance(new Vector2(u,v),Vector2.one*10);
                    if(radius<3 || radius>5 && radius<8 || v==10 || u==10)shade=gold;
                }
                Dot(i,j,shade);
            }
            foreach(var d in CompassEdges)
            {
                if(c+d==port.cell)continue;
                bool shared=refugeTiles.TryGetValue(c+d,out var other);
                if(shared && port.prison)
                {
                    bool cells=tile.y==other.y && tile.y<=4;
                    bool gate=tile.x==other.x && (tile.x==1 && tile.y+other.y==11 || tile.x==5 && tile.y+other.y==27);
                    if(cells || gate)
                    {
                        for(int k=2;k<TilePitch-2;k++)
                        {
                            int i=d.x==0?k:d.x>0?TilePitch-1:0;
                            int j=d.z==0?k:d.z>0?TilePitch-1:0;
                            Dot(i,j,k%3==0?edge:line);
                            if(k%3==0)Dot(i-d.x,j-d.z,edge);
                        }
                    }
                }
                if(shared && !port.prison && tile.x+other.x==13 && tile.y!=21)shared=false;
                if(shared && (port.prison || !((tile.x==3 && other.x==4 || tile.x==4 && other.x==3) && tile.y!=21)))continue;
                for(int k=0;k<TilePitch;k++)
                {
                    int i=d.x==0?k:d.x>0?TilePitch-1:0;
                    int j=d.z==0?k:d.z>0?TilePitch-1:0;
                    Dot(i,j,edge);
                    Dot(i-d.x,j-d.z,(k+c.x+c.z)%7==0?line:edge);
                    if((k+z)%4<2)Dot(i-2*d.x,j-2*d.z,line);
                }
            }
        }

        void ProjectRefuge()
        {
            if(!refugeLayer)return;
            refugeLayer.enabled=refugeInk && knownRefuge.Count>0 && DisplayFloor==cachedGen.Refuge?.cell.y;
            if(!refugeLayer.enabled)return;
            if(!inkedCollapse && Campaign.Run.collapsed)
            {
                foreach(var item in refugeTiles)
                {
                    if(item.Value!=new Vector2Int(1,15) || !knownRefuge.Contains(item.Key))continue;
                    var wall=new Color32(105,50,21,245);
                    int x=(item.Key.x-refugeMin.x)*TilePitch,z=(item.Key.z-refugeMin.y)*TilePitch;
                    for(int i=2;i<TilePitch-2;i++)
                    {
                        refugeInk.SetPixel(x+i,z+i,wall);
                        refugeInk.SetPixel(x+i,z+TilePitch-1-i,wall);
                    }
                    inkedCollapse=wet=true;
                    break;
                }
            }
            if(wet){refugeInk.Apply(false);wet=false;}
            var size=new Vector2(refugeInk.width,refugeInk.height)/TilePitch;
            var pos=((Vector2)refugeMin+.5f*size-center)*Scale;
            Place(refugeLayer.rectTransform,pos.x,pos.y,size.x*Scale,size.y*Scale);
        }
    }
}
