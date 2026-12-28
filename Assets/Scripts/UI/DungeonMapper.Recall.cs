using UnityEngine;

namespace DungeonGen
{
    public partial class DungeonMapper
    {
        ExpeditionMemory.Survey waiting;
        internal ExpeditionMemory.Survey CopySurvey()
        {
            if(waiting!=null)return waiting;
            var data=new ExpeditionMemory.Survey{rooms=new(exploredRooms),floors=new(visited),cells=new(exploredCells),refuge=new(knownRefuge)};
            foreach(var pair in pins)Add(pair.Key,pair.Value.type,pair.Value.note,pair.Value.precise);
            foreach(var pair in pendingPins)Add(pair.Key,pair.Value.type,pair.Value.note,pair.Value.point);
            if(charted!=null)
                for(int i=0;i<charted.Length;i++)
                    if(charted[i]>0)data.cavern.Add(i*8+charted[i]);
            return data;
            void Add(Vector3Int cell,int type,string text,Vector2? point)
            {
                data.notes.Add(new ExpeditionMemory.Mark{cell=cell,type=type,note=text,precise=point.HasValue,point=point??default});
            }
        }

        internal void RestoreSurvey(ExpeditionMemory.Survey data)
        {
            if(data.floors==null || data.rooms==null || data.cells==null || data.notes==null || data.cavern==null)return;
            if(cachedGen==null){waiting=data;return;}
            waiting=null;
            visited.UnionWith(data.floors);
            exploredRooms.UnionWith(data.rooms);
            exploredCells.UnionWith(data.cells);
            if(data.refuge!=null)foreach(var c in data.refuge)InkRefuge(c);
            foreach(var mark in data.notes)
                ReceivePin(mark.cell,mark.type,mark.note,mark.precise?mark.point:null);
            dirty=refit=true;
            if(!grotto || data.cavern.Count==0)return;
            if(!karst)BeginSurvey();
            var sheet=karst.GetPixelData<Color32>(0);
            foreach(int patch in data.cavern)
            {
                int key=patch/8;
                if(key<0 || key>=charted.Length)continue;
                int i=key%Columns,j=key/Columns;
                byte strength=(byte)(patch%8);
                charted[key]=strength;
                ShadePatch(sheet,i,j,Sample(i,j),Sample(i+1,j),Sample(i,j+1),Sample(i+1,j+1),strength);
                var at=MapPoint((i+.5f)*Pitch-18,(j+.5f)*Pitch-grotto.PassageLength);
                caveMin=Vector2.Min(caveMin,at);
                caveMax=Vector2.Max(caveMax,at);
            }
            newInk=true;
            SurveyCavern(transform.position);
        }
        internal void MarkWell(Vector3 position)
        {
            if(!scroll || cachedGen==null)return;
            var cell=Vector3Int.FloorToInt((position-vis.transform.position+Vector3.up*.35f)/vis.cellSize);
            var site=landmarks.Find(x=>x.kind==Site.Basin || x.kind==Site.Dry);
            if(site==null){site=new Landmark();landmarks.Add(site);}
            site.cell=cell;
            site.kind=Campaign.Run.wellSpent?Site.Dry:Site.Basin;
            if(site.icon){Destroy(site.icon.gameObject);site.icon=null;}
            refit=true;
        }
    }
}
