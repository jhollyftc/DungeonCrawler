using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using DungeonGen;
using Entry = DungeonGen.PropSet.PropEntry;

// Rebuild after RoomKit.py --scholars. All placement data lives in the prop sets.
public static partial class OrganicRoomBuilder
{
    static void UpdateSet(string name,Action<List<Entry>> edit)
    {
        var set=Load<PropSet>(Sets+name+".asset");
        edit(set.entries);
        EditorUtility.SetDirty(set);
        AssetDatabase.SaveAssetIfDirty(set);
    }

    static void Stretch(Transform t,float x,float y,float z)
    {
        t.localScale=Vector3.Scale(t.localScale,new Vector3(x,y,z));
        PrefabUtility.RecordPrefabInstancePropertyModifications(t);
    }

    static void LibraryBay(GameObject r)
    {
        for(int row=0;row<2;row++)
            Stretch(Mesh(r,"AisleShelf",0,row*1.248f,0),1,.87f,1);
        Box(r,new Vector3(0,1.25f,0),new Vector3(2.18f,2.5f,.41f));
        // Original ladder. The upper rails lean back onto the front lip.
        var ladder=(GameObject)PrefabUtility.InstantiatePrefab(
            Load<GameObject>("Assets/Art/Models/Props/Ladder.fbx"),r.transform);
        var t=ladder.transform;
        t.localRotation=Quaternion.Euler(-12,0,0)*Quaternion.Euler(0,90,0)*t.localRotation;
        t.localScale*=.86f;
        var rails=ladder.GetComponentInChildren<MeshRenderer>();
        t.position+=new Vector3(.49f,0,.257f)-new Vector3(rails.bounds.center.x,rails.bounds.min.y,rails.bounds.min.z);
        PrefabUtility.RecordPrefabInstancePropertyModifications(t);
        // Determine handedness after FBX conversion from the long shank.
        foreach(int side in new[]{-1,1})
        {
            var hook=Mesh(r,"LibraryHook",.49f+side*.346f,2.166f,.30f,90);
            var m=hook.GetComponentInChildren<MeshFilter>();
            // The origin sits under the curl. Centre the straight shank on the
            // timber instead and carry the rail's lean through the mounting plate.
            var shaft=m.sharedMesh.vertices.Select(v=>m.transform.TransformPoint(v)-hook.position)
                .Where(p=>p.y<.27f).ToArray();
            float sign=shaft.Average(p=>p.z)<0?-1:1;
            if(sign<0)hook.Rotate(Vector3.up,180,Space.World);
            hook.position-=Vector3.right*(sign*shaft.Average(p=>p.x));
            hook.rotation=Quaternion.Euler(-12,0,0)*hook.rotation;
            PrefabUtility.RecordPrefabInstancePropertyModifications(hook);
        }
        var lean=new GameObject("Ladder rails");
        lean.transform.SetParent(r.transform,false);
        lean.transform.localPosition=new Vector3(.49f,1.23f,.70f);
        lean.transform.localRotation=Quaternion.Euler(-12,0,0);
        Box(lean,Vector3.zero,new Vector3(.84f,2.41f,.29f));
        if(rails.bounds.min.y<-.01f || rails.bounds.max.y>2.54f)throw new InvalidOperationException("Ladder fit");
    }

    public static void BuildScholars()
    {
        RoomKitBuilder.Dress("LibraryHook",.0015f,512);
        var bay=Make("LibraryBay",LibraryBay);
        foreach(var id in new[]{"ReadingRoom","Apothecary"})
            UpdateSet(id,list=>{
                list.RemoveAll(e=>e.label=="Archive ladder");
                var archive=new Entry{label="Archive ladder"};
                Link(archive,id=="ReadingRoom"?"Writing desk":"Notes",bay,.525f);
                list.Insert(id=="ReadingRoom"?2:3,archive);
                var shelves=list.First(e=>e.label=="Shelving");
                shelves.maxPerRoom=id=="ReadingRoom"?4:2;
                shelves.wallRun=true;
                if(id=="ReadingRoom")
                {
                    var wheel=list.First(e=>e.label=="Book wheel");
                    Link(wheel,"Writing desk",Load<GameObject>(Kit+"BookWheel.prefab"),1.02f);
                    wheel.tier=PropTier.InstancedMeshWithLight;
                    wheel.needsClearWall=false;
                    var stacks=list.First(e=>e.label=="Open stacks");
                    stacks.anchor=PropAnchor.NearPropAsset;
                    stacks.hostLabel="Writing desk";
                    stacks.companionLayout=CompanionLayout.Aisle;
                    stacks.chancePerHost=1;
                    stacks.maxPerRoom=4;
                    var sky=list.First(e=>e.label=="Celestial sphere");
                    Link(sky,"Writing desk",Load<GameObject>(Kit+"LibraryArmillary.prefab"),.85f);
                    sky.needsClearWall=false;
                    list.First(e=>e.label=="Mess").maxPerRoom=1;
                }
                else
                {
                    var samples=list.First(e=>e.label=="Cabinets");
                    Link(samples,"Workbench",samples.prefabs[0],.86f);
                    samples.needsClearWall=false;
                }
            });
        UpdateSet("PrivateStudy",list=>{
            var table=list.First(e=>e.label=="Survey table");
            Link(table,"Writing desk",Load<GameObject>(Kit+"SurveyTable.prefab"),.86f);
            var map=list.First(e=>e.label=="Abbey map");
            map.hostLabel="Survey table";
            map.mountHeight=1.53f;
            map.wallGap=.315f;
            map.subCellJitter=0;
            map.mountHeightJitter=0;
            var sphere=list.First(e=>e.label=="Astronomer's sphere");
            Link(sphere,"Writing desk",Load<GameObject>(Kit+"StudyArmillary.prefab"),.84f);
            sphere.needsClearWall=false;
            sphere.yawRange=new Vector2(-20,20);
            var shelf=list.First(e=>e.label=="Scholar's shelf");
            Link(shelf,"Writing desk",Load<GameObject>(Kit+"ScholarsShelf.prefab"),.57f);
            shelf.needsClearWall=false;
            list.First(e=>e.label=="Shelving").maxPerRoom=1;
        });
    }
}
