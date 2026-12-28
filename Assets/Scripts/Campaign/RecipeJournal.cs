using UnityEngine;
using UnityEngine.AI;

namespace DungeonGen
{
    // The journal shares the survey reader, including the same sight/occlusion check.
    internal sealed class RecipeJournal : MonoBehaviour
    {
        int recipes;
        Light glow;
        internal bool Learned=>(Campaign.Run.learnedTonics&recipes)==recipes;

        internal void Bind(RoomType room,int depth)
        {
            var page=gameObject.AddComponent<SurveyJournal>();
            page.recipes=this;
            page.enabled=false;
            foreach(var f in Alchemy.Book)
            {
                if(f.Depth!=depth || f.Room!=room)continue;
                recipes|=f.Bit;
                if(page.entry!=null)page.entry+="\n\n";
                page.entry+=f.name+" Tonic\n"+Portion.List(f.mix.cost);
            }
            glow=new GameObject("Reading light").AddComponent<Light>();
            glow.transform.SetParent(transform,false);
            glow.transform.localPosition=new Vector3(0,.45f,.14f);
            glow.range=1.68f;
            glow.color=new Color(.72f,1,.83f);
            glow.enabled=!Learned;
            glow.intensity=.61f;
        }

        internal bool Read(Transform user)
        {
            if(!Campaign.Active || Campaign.Run.stage!=Campaign.Stage.Expedition ||
                user.GetComponentInParent<CampaignInventory>() is not CampaignInventory bag || !bag.ReadyForRecall)return false;
            if(Learned)return true;
            var run=Campaign.Run;
            int old=run.learnedTonics;
            run.learnedTonics|=recipes;
            if(!Campaign.Save())
            {
                run.learnedTonics=old;
                PlayerMessage.Show("Could not save the recipes. Read again to retry.");
                return false;
            }
            glow.enabled=false;
            PlayerMessage.Show("Recipes learned   ·   Brew at the Sanctuary table");
            return true;
        }
    }

    internal sealed partial class PrisonAscent
    {
        void PlaceRecipes(DungeonVisualizer vis)
        {
            if(run.depth is not (2 or 3))return;
            const string scroll="Undercroft/ApothecaryScroll";
            var prefab=Resources.Load<GameObject>(scroll);
            var parchment=Resources.Load<Material>(scroll);
            var bench=Resources.Load<GameObject>("Arsenal/ArsenalBench");
            if(!prefab || !parchment || !bench)return;
            Physics.SyncTransforms();
            Place(RoomType.Library);
            Place(RoomType.Study);

            void Place(RoomType type)
            {
                int index=plan.Rooms.FindIndex(r=>r.Type==type);
                if(index<0)return;
                var room=plan.Rooms[index];
                var spot=FindMark(vis,room);
                Vector3 front=Vector3.back;
                foreach(var door in plan.Doors)
                {
                    if(door.RoomIndex!=index)continue;
                    var entry=vis.transform.position+((Vector3)door.HallwayCell+new Vector3(.5f,0,.5f))*vis.cellSize;
                    var delta=Vector3.ProjectOnPlane(entry-spot,Vector3.up);
                    if(delta.sqrMagnitude>.01f)front=delta.normalized;
                    break;
                }
                var table=WritingSurface(vis,room,spot,ref front,out var top);
                if(!table)
                    top=ReadingTable(room,vis,bench,spot,front);

                var turn=Quaternion.LookRotation(front)*Quaternion.Euler(0,type==RoomType.Library?-13:11,0);
                var roll=Instantiate(prefab,top+Vector3.up*.003f,turn,memorial);
                roll.name=type+" recipe scroll";
                roll.layer=LayerMask.NameToLayer("Props");
                roll.GetComponent<MeshRenderer>().sharedMaterial=parchment;
                var shape=roll.AddComponent<BoxCollider>();
                shape.center=Vector3.up*.065f;
                shape.size=new Vector3(.415f,.13f,.134f);
                // Keep the scroll independent so a shattered table cannot destroy a recipe.
                if(table && table.attachedRigidbody)
                    TableContents.Attach(table.attachedRigidbody.gameObject,roll,null,null);
                else shape.isTrigger=true;
                roll.AddComponent<RecipeJournal>().Bind(type,run.depth);
            }
        }

        // Library furniture can include a second collider over a raised cabinet.
        // Check the entire footprint and keep a clear approach to the seal.
        static Collider WritingSurface(DungeonVisualizer vis, Room room, Vector3 spot,
            ref Vector3 front, out Vector3 top)
        {
            top=spot;
            float size=vis.cellSize;
            var bounds=room.Bounds;
            var centre=vis.transform.position+bounds.center*size;
            centre.y=spot.y+1;
            int mask=LayerMask.GetMask("Props","Default","Destructible","Doors");
            Collider best=null;
            float bestScore=float.MaxValue;
            var halves=new Vector3(bounds.size.x*size*.5f,.63f,bounds.size.z*size*.5f);
            foreach(var support in Physics.OverlapBox(centre,halves,Quaternion.identity,mask,QueryTriggerInteraction.Ignore))
            {
                if(support is not BoxCollider box || !support.name.Contains("StudyDesk") &&
                   !support.name.Contains("Table_square") && !support.name.Contains("WoodenTable"))continue;
                var surface=box.bounds;
                if(surface.max.y-spot.y is <.6f or >1.23f)continue;
                var tile=Vector3Int.FloorToInt((surface.center-vis.transform.position)/size);
                if(!room.Contains(tile))continue;
                var middle=new Vector3(surface.center.x,surface.max.y,surface.center.z);
                var axis=Vector3.ProjectOnPlane(box.transform.right,Vector3.up).normalized;
                if(axis.sqrMagnitude<.9f)continue;
                var edge=Vector3.Cross(axis,Vector3.up);
                // The quill and stacked books are baked into the desk with no
                // colliders. Only the writing strip by the chair is bare.
                var seat=box.transform.Find("Socket_Chair");
                for(int face=-1;face<=1;face+=2)
                for(int slot=-2;slot<=2;slot++)
                {
                    var normal=edge*face;
                    if(seat && (Mathf.Abs(slot)>1 || Vector3.Dot(normal,seat.position-middle)<=0))continue;
                    var pos=middle+normal*(seat ? .34f : .36f)+axis*(slot*.41f);
                    float score=(pos-spot).sqrMagnitude;
                    if(score>=bestScore)continue;
                    var chair=pos+normal*.84f;
                    chair.y=spot.y;
                    if(!NavMesh.SamplePosition(chair,out _,.51f,NavMesh.AllAreas))continue;
                    if(Physics.CheckBox(pos+Vector3.up*.119f,new Vector3(.253f,.11f,.149f),
                        Quaternion.LookRotation(normal),mask,QueryTriggerInteraction.Collide))continue;
                    bool fits=true;
                    for(int corner=0;corner<4;corner++)
                    {
                        var pt=pos+axis*((corner&1)==0?.224f:-.224f)+edge*(corner<2?.122f:-.122f);
                        if(!box.Raycast(new Ray(pt+Vector3.up*.04f,Vector3.down),out var hit,.055f) ||
                            hit.normal.y<.99f){fits=false;break;}
                    }
                    if(!fits)continue;
                    bestScore=score;
                    top=pos;
                    front=normal;
                    best=box;
                }
            }
            return best;
        }

        // When no writing surface is clear, reuse the armoury trestle and
        // keep the player and navigation lanes clear in narrow studies.
        Vector3 ReadingTable(Room room,DungeonVisualizer vis,GameObject bench,Vector3 spot,Vector3 front)
        {
            int mask=LayerMask.GetMask("Default","Props","Doors","DoorBarred","Destructible");
            int creatures=LayerMask.GetMask("NPC");
            var zones=RoomPropPlacer.ComputeZones(plan,room);
            float best=float.NegativeInfinity;
            Vector3 at=spot;
            foreach(var cell in zones.Floor)
            {
                if(plan.Grid[cell]!=CellType.Room || !plan.NeedsSlabBetween(cell+Vector3Int.down,cell)
                    || PropSnap.NearStair(plan.Grid,cell) || plan.IsCrawlwayMouth(cell))continue;
                var centre=vis.transform.position+((Vector3)cell+new Vector3(.5f,0,.5f))*vis.cellSize;
                for(int sample=0;sample<9;sample++)
                {
                    var p=centre-front*(.21f+.32f*(sample/3))+Vector3.Cross(Vector3.up,front)*(.64f*(sample%3-1));
                    if(Physics.CheckBox(p+Vector3.up*.55f,new Vector3(.665f,.48f,.48f),
                        Quaternion.LookRotation(front),mask,QueryTriggerInteraction.Ignore))continue;
                    float score=-Vector3.SqrMagnitude(p-spot);
                    if(score<=best)continue;
                    if(zones.Reserved.Contains(cell))score-=300;
                    if(!NavMesh.SamplePosition(p,out _,.38f,NavMesh.AllAreas) ||
                       !NavMesh.SamplePosition(p+front*1.18f,out _,.52f,NavMesh.AllAreas))score-=600;
                    if(Physics.CheckSphere(p+Vector3.up*.75f,.91f,creatures,QueryTriggerInteraction.Collide))score-=1500;
                    if(score>best){best=score;at=p;}
                }
            }
            if(Physics.Raycast(at+Vector3.up*.44f,Vector3.down,out var ground,.78f,1,QueryTriggerInteraction.Ignore))
                at.y=ground.point.y;
            var stand=Instantiate(bench,at,Quaternion.LookRotation(front),memorial);
            stand.name="Reading table";
            stand.transform.localScale=new Vector3(.43f,.97f,.54f);
            var obstacle=stand.AddComponent<NavMeshObstacle>();
            obstacle.shape=NavMeshObstacleShape.Box;
            obstacle.center=Vector3.up*.41f;
            obstacle.size=new Vector3(2.82f,.82f,1.58f);
            obstacle.carving=true;
            Physics.SyncTransforms();
            var point=at+front*.087f;
            foreach(var box in stand.GetComponentsInChildren<BoxCollider>())
                point.y=Mathf.Max(point.y,box.bounds.max.y);
            return point;
        }
    }
}
