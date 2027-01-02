using UnityEngine;

namespace DungeonGen
{
    // Standalone depth rehearsals only. The future campaign encounter on 12
    // needs a guardian victory event before it can expose this interaction.
    internal sealed class FuneralEcho : MonoBehaviour,IInteractable
    {
        internal const string RootName="Chapel of the Unnamed";
        int depth;
        Material paper;
        void OnDestroy(){if(paper)Destroy(paper);}
        public string Prompt=>depth switch {10=>"Enter the princess’s playroom",11=>"Read the royal order",14=>"Remember the Lower Cells",16=>"Read Eleanor’s entry",_=>"Examine the burial roll"};
        public void Interact(Transform actor)
        {
            if(actor && (actor.position-transform.position).sqrMagnitude<25)
                MemorySession.VisitChapel(actor.gameObject,depth);
        }
        internal static void Place(DungeonVisualizer vis)
        {
            int d=vis.config.depth;
            if(d is not (10 or 11 or 12 or 14 or 16) || Campaign.Active || CoopSession.Live)return;
            var g=vis.Generator;
            var start=g.Ascent?.cell ?? g.Rooms.Find(r=>r.Type==RoomType.Start)?.InteriorFloorCell;
            var end=g.Descent?.cell ?? g.Rooms.Find(r=>r.Type==RoomType.Exit)?.InteriorFloorCell;
            if(!start.HasValue || !end.HasValue)return;
            var from=g.OpenDistancesFrom(start.Value);
            var to=g.OpenDistancesFrom(end.Value);
            var dirs=new[]{Vector3Int.forward,Vector3Int.right,Vector3Int.back,Vector3Int.left};
            int mask=LayerMask.GetMask("Default","Props","Doors","DoorBarred","Destructible");
            int best=int.MaxValue;
            Vector3 foot=default,facing=default;
            Physics.SyncTransforms();
            foreach(var pair in from)
            {
                var c=pair.Key;
                if(!to.TryGetValue(c,out int left) || g.Grid[c]!=CellType.Hallway && g.Grid[c]!=CellType.Room)continue;
                int cost=100*(left+pair.Value)+Mathf.Abs((d==12?left:pair.Value)-5);
                if(cost>=best || g.NearStair(c,1) || g.IsCrawlwayMouth(c) ||
                    !g.NeedsSlabBetween(c+Vector3Int.down,c) || g.Gates.Exists(q=>q.Cell==c))continue;
                var center=vis.transform.position+((Vector3)c+new Vector3(.5f,0,.5f))*vis.cellSize;
                foreach(var dir in dirs)
                {
                    if(!AnsweringKnock.ClearWall(vis,c,center,dir,mask,out var mount))continue;
                    var at=mount-(Vector3)dir*.63f;
                    if(Physics.CheckBox(at+Vector3.up*1.57f,new Vector3(.52f,.68f,.53f),Quaternion.identity,mask))continue;
                    if(!UnityEngine.AI.NavMesh.SamplePosition(at-(Vector3)dir*1.34f,out var ground,.32f,UnityEngine.AI.NavMesh.AllAreas) ||
                        Physics.CheckCapsule(ground.position+Vector3.up*.46f,ground.position+Vector3.up*1.55f,
                            .37f,mask,QueryTriggerInteraction.Ignore))continue;
                    best=cost;foot=at;facing=-dir;break;
                }
            }
            if(best==int.MaxValue){Debug.LogWarning("No memory site on "+vis.seed);return;}
            var root=new GameObject(RootName){layer=LayerMask.NameToLayer("Props")};
            root.transform.SetParent(vis.transform,false);
            root.transform.SetPositionAndRotation(foot,Quaternion.LookRotation(facing));
            root.AddComponent<FuneralEcho>().depth=d;
            var bronze=Resources.Load<GameObject>("Memories/FuneralBell").GetComponentInChildren<MeshRenderer>().sharedMaterial;
            void Block(Vector3 p,Vector3 size,Material mat)
            {
                var piece=GameObject.CreatePrimitive(PrimitiveType.Cube);
                piece.GetComponent<Collider>().enabled=false;
                piece.GetComponent<Renderer>().sharedMaterial=mat;
                piece.transform.SetParent(root.transform,false);
                piece.transform.localPosition=p;
                piece.transform.localScale=size;
            }
            Block(new(0,1.27f,-.21f),new(.86f,.075f,.83f),bronze);
            Block(new(0,1.04f,-.54f),new(.21f,.42f,.17f),bronze);
            if(d==10){
                var toy=Instantiate(Resources.Load<GameObject>("Memories/RockingHorse"),root.transform,false).transform;
                toy.localScale*=.54f;
                toy.SetLocalPositionAndRotation(new(0,1.31f,-.11f),Quaternion.Euler(0,64,0));
            }else{
                var page=new Material(Shader.Find("Dungeon/ToonLit"));
                root.GetComponent<FuneralEcho>().paper=page;
                if(page.HasProperty("_BaseColor"))page.SetColor("_BaseColor",new Color(.69f,.48f,.26f));
                else page.color=new Color(.69f,.48f,.26f);
                Block(new(0,1.63f,-.34f),new(.57f,.65f,.05f),bronze);
                Block(new(0,1.63f,-.309f),new(.505f,.59f,.018f),page);
                for(int row=0;row<6;row++)Block(new(0,1.82f-.052f*row,-.297f),new(row==0?.23f:.39f,.012f,.008f),bronze);
                if(d==11 || d==14)Block(new(.12f,1.43f,-.28f),new(.08f,.085f,.03f),bronze);
                else foreach(int side in new[]{-1,1})Block(new(side*.25f,1.63f,-.28f),new(.055f,.65f,.07f),page);
            }
            var hit=root.AddComponent<BoxCollider>();
            hit.center=new(0,1.64f,0);hit.size=new(.72f,.93f,.72f);
            var light=new GameObject("Vigil").AddComponent<Light>();
            light.transform.SetParent(root.transform,false);
            light.transform.localPosition=new(.36f,1.66f,.81f);
            light.type=LightType.Point;light.color=new(1,.6f,.3f);light.intensity=2;light.range=3;
        }
    }
}
