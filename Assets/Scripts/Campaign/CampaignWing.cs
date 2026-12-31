using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    // Build in cathedral coordinates and align with the port before baking.
    internal sealed partial class CampaignWing : MonoBehaviour
    {
        CampaignKit art;
        DungeonKit kit;
        GameObject ward, guards;
        readonly List<Mesh> remains = new();
        Light glint, warmth, wayUp;
        internal BindingShrine shrine;
        internal PhysicsDoor Gate { get; private set; }
        internal Vector3 WakePoint => transform.TransformPoint(Campaign.Run.Bound ?
            new Vector3(3,0,61.2f) : Campaign.Run.arrived ? new Vector3(3,0,Campaign.Run.collapsed?49:36) : new Vector3(-.18f,0,-.82f));
        const float ShrineZ=65.22f;
        internal Vector3 Altar => ShrinePoint(new Vector3(0,2.36f,-.55f));
        const float Threshold = 46.5f;
        internal bool Inside(Vector3 p)
        {
            var q = transform.InverseTransformPoint(p);
            return !Campaign.Run.Prison && q.z>Threshold && q.x<19.5f && q.x>-4.5f && q.z<85 && Mathf.Abs(q.y)<12;
        }

        // Later depths have no connected nave. Assemble the same built Sanctuary, away
        // from physics and play, and retain only its inactive hierarchy for the view.
        internal static CampaignWing PortalNave(DungeonVisualizer dungeon)
        {
            var root=new GameObject("Sanctuary through the veil");
            root.transform.SetParent(dungeon.transform,false);
            root.transform.position=Vector3.right*1200;
            var wing=root.AddComponent<CampaignWing>();
            wing.kit=dungeon.kit;
            wing.art=Resources.Load<CampaignKit>("CampaignKit");
            int first=dungeon.windowSites.Count;
            var state=Random.state;
            try{
                wing.Cathedral(dungeon);
            }
            finally{
                root.SetActive(false);
                dungeon.windowSites.RemoveRange(first,dungeon.windowSites.Count-first);
                Random.state=state;
            }
            return wing;
        }

        internal static CampaignWing Build(DungeonVisualizer dungeon)
        {
            var root = new GameObject("Prison undercroft");
            root.transform.SetParent(dungeon.transform, false);
            var link=dungeon.Generator.Refuge;
            int first=dungeon.windowSites.Count;
            root.transform.localPosition=link?.Origin ?? new Vector3(12,-24,12);
            var wing = root.AddComponent<CampaignWing>();
            wing.kit = dungeon.kit;
            wing.art = Resources.Load<CampaignKit>("CampaignKit");
            if(Campaign.Run.Prison)
            {
                wing.Layout(dungeon.roomStyle);
                wing.LowerCells(link);
            }
            else
            {
                wing.Landing();
                wing.Cathedral(dungeon);
                wing.Crossing(link);
            }
            wing.Air(dungeon);
            if(link!=null)
            {
                var tr=root.transform;
                tr.rotation=link.Rotation;
                for(int i=first;i<dungeon.windowSites.Count;i++)
                {
                    var site=dungeon.windowSites[i];
                    dungeon.windowSites[i]=(tr.TransformPoint(site.pos-tr.position),tr.rotation*site.inward,site.kind);
                }
            }
            if(Campaign.Run.Prison)
            {
                wing.FitPrisonDoors(dungeon.roomStyle);
                if(dungeon.Generator.Road is SanctuaryRoad road)
                    wing.destination=BuildDestination(dungeon,road);
            }
            Physics.SyncTransforms();
            return wing;
        }

        GameObject Place(GameObject prefab, Vector3 point, float angle = 0, bool solid = false)
        {
            var go = Instantiate(prefab, transform.position + point,
                Quaternion.Euler(0, angle, 0) * prefab.transform.rotation, transform);
            if (!solid)
                foreach (var c in go.GetComponentsInChildren<Collider>()) c.enabled = false;
            return go;
        }

        GameObject Put(string piece, float x, float y, float z, float angle = 0, bool solid = false) =>
            Place(art[piece], new Vector3(x,y,z), angle, solid);

        GameObject Block(string label, Vector3 p, Vector3 size)
        {
            var obj = new GameObject(label);
            obj.transform.SetParent(transform, false);
            obj.transform.localPosition = p;
            obj.AddComponent<BoxCollider>().size = size;
            return obj;
        }

        Light Lamp(Vector3 p, Color tint, float power, float range)
        {
            var lamp = new GameObject("Light").AddComponent<Light>();
            lamp.transform.SetParent(transform, false);
            lamp.transform.localPosition = p;
            lamp.range = range;
            lamp.color = tint;
            lamp.intensity = power*4;
            return lamp;
        }

        void Sconce(float x, float z, float yaw,float y=0)
        {
            var torch = Put("Torch_Wall_Prefab",x,1.89f+y,z,yaw);
            var lamp = torch.GetComponentInChildren<Light>();
            var flame = torch.GetComponentInChildren<UnityEngine.VFX.VisualEffect>();
            lamp.color = new Color(1,.59f,.25f);
            lamp.intensity = 8.6f;
            lamp.range = 5.1f;
            var flicker = lamp.gameObject.AddComponent<TorchFlicker>();
            flicker.SetBaseIntensity(lamp.intensity);
            flicker.amount = .09f;
            if (flame)
            {
                if (flame.HasVector4("Color")) flame.SetVector4("Color",new Vector4(4.6f,1.85f,.31f,1));
                lamp.gameObject.AddComponent<WallEmber>().Bind(lamp,flame,flicker);
            }
            PlayerExposure.Register(lamp,true);
        }

        void FitPrisonDoors(RoomStyle style)
        {
            // Awake records the closed angle and world hinge anchor. Install only
            // after the generator has rotated the entire wing to its final bearing.
            var prefab=System.Array.Find(kit.prisonDoorPrefabs,p=>p && p.GetComponentInChildren<PhysicsDoor>());
            PhysicsDoor Fit(float x,float z,float yaw)
            {
                var turn=transform.rotation*Quaternion.Euler(0,yaw,0);
                var p=transform.TransformPoint(new Vector3(x,0,z)+kit.globalVisualOffset+kit.prisonDoorOffset);
                var door=Instantiate(prefab,p,turn*prefab.transform.rotation,transform);
                door.AddComponent<PrisonDoorMarker>().direction=Vector3Int.RoundToInt(turn*Vector3.forward);
                return door.GetComponentInChildren<PhysicsDoor>();
            }
            Gate=Fit(1.5f,0,90);
            FitKeyhole();
            if(Campaign.Run.stage<Campaign.Stage.Escape)
            {
                Gate.Lock();
                Gate.gameObject.AddComponent<PrisonLock>();
            }
            Fit(4.5f,0,-90);
            Fit(1.5f,6,90);
            Fit(4.5f,6,-90);
            Fit(1.5f,12,90);
            Fit(4.5f,12,-90);
            // Fit physics hinges after the entire wing has its final rotation.
            // Facing into the barracks, the pivot is on the right (+X).
            var wood=System.Array.Find(style.DoorsFor(RoomType.Generic) ?? kit.doorPrefabs,
                p=>p && p.GetComponentInChildren<PhysicsDoor>());
            var threshold=transform.TransformPoint(new Vector3(15,0,31.5f)+kit.globalVisualOffset+kit.doorOffset);
            Instantiate(wood,threshold,transform.rotation*wood.transform.rotation,transform);
            var far=Fit(15,40.5f,180);
            far.Lock();
            var barred=far.gameObject.AddComponent<CampaignAction>();
            barred.kind=CampaignAction.Kind.Ruin;
            barred.label="Inspect the door";
            barred.detail="Barred from the far side";
        }

        void Cell()
        {
            Put("Chain_P",-.16f,3.04f,-.14f);
            Lamp(new Vector3(-.27f,1.23f,-.3f),new Color(.46f,.61f,.76f),1.77f,3.5f);
            Lamp(new Vector3(2.61f,1.74f,.25f),new Color(1,.63f,.3f),2.4f,4.3f);
            PrisonScratches.Cell(transform);
            var hand = Remains(new Vector3(-.12f,.04f,1.01f),167,false,true);
            BuildFinger();
            if (Campaign.Run.stage != Campaign.Stage.Cell) return;
            var pick = Block("Loose finger bone",hand,new Vector3(.36f,.28f,.34f));
            pick.layer = LayerMask.NameToLayer("Props");
            pick.GetComponent<BoxCollider>().isTrigger = true;
            pick.AddComponent<CampaignAction>().kind = CampaignAction.Kind.Bone;
            pick.transform.localRotation = Quaternion.Euler(0,53,5);
            if(fingerBone)fingerBone.transform.SetParent(pick.transform,true);
            glint = Lamp(hand + Vector3.up*.19f, new Color(1,.62f,.18f), .74f, .89f);
        }

        // The lock's pivot is the round opening the bone turns in. Attach
        // after the wing rotates, preserving metre scale on the imported door.
        Transform cellLock;
        internal Vector3 Keyway => cellLock.position;

        void FitKeyhole()
        {
            var socket = transform.TransformPoint(1.231f,1.032f,.574f);
            cellLock = Instantiate(art["TreasuryLock"],socket,
                transform.rotation*Quaternion.Euler(0,-90,0)).transform;
            cellLock.SetParent(Gate.transform,true);
        }

        GameObject fingerBone;

        internal Vector3 RememberBody(Vector3 at,bool missingFinger=true)
        {
            art=Resources.Load<CampaignKit>("CampaignKit");
            return Remains(at,167,false,true,true,missingFinger);
        }

        Vector3 Remains(Vector3 at,float facing,bool pinned,bool own=false,bool memory=false,bool missingFinger=true)
        {
            // Bake the seated mesh once without enabling AI, physics or resurrection.
            var staging = new GameObject("Seat prisoner");
            staging.SetActive(false);
            var rig = Instantiate(art["Skeleton_Character"], staging.transform);
            rig.transform.SetPositionAndRotation(transform.position + at,Quaternion.Euler(0,facing,0));
            rig.AddComponent<SkeletonAmbush>().SeatRemains();
            var hands = rig.GetComponent<SkeletonFingers>();
            var wrist = System.Array.Find(rig.GetComponentsInChildren<Transform>(true), t=>t.name=="mixamorig:LeftHand");
            var index = hands.joints[hands.joints[0].IsChildOf(wrist) ? 0 : 15];
            if(own)
            {
                // Lay the forearm across the raised leg. Aim in the seated rig's
                // coordinates before baking, leaving all finger joints intact.
                var fore=wrist.parent;
                var upper=fore.parent;
                void Point(Transform joint, Transform tip,Vector3 axis)
                {
                    var direction=rig.transform.TransformDirection(axis);
                    joint.rotation=Quaternion.FromToRotation(tip.position-joint.position,direction)*joint.rotation;
                }
                // Rest the forearm on the raised knee. Use both outside knuckles
                // to set the palm's roll, keeping the loose index visible.
                Point(upper,fore,new Vector3(-.43f,-.86f,.25f));
                Point(fore,wrist,new Vector3(.24f,-.26f,1));
                var little=hands.joints[(index==hands.joints[0]?0:15)+9];
                var palm=Quaternion.LookRotation((index.position+little.position)*.5f-wrist.position,
                    index.position-little.position);
                var laid=Quaternion.LookRotation(new Vector3(.32f,-.56f,1),new Vector3(1,.26f,-.16f));
                wrist.rotation=rig.transform.rotation*laid*Quaternion.Inverse(palm)*wrist.rotation;
            }
            Vector3 grip=index.position-transform.position;
            void Bake(SkinnedMeshRenderer skin, string title)
            {
                var mesh = new Mesh { name = title };
                skin.BakeMesh(mesh, false);
                if(skin!=hands.hands && !own)
                    SeparateRemains(skin,mesh,pinned);
                if (skin == hands.hands)
                {
                    // Bake twice to identify the rigid phalanges even on non-readable imports.
                    var lifted = new Mesh();
                    var start = index.position;
                    index.position += Vector3.up;
                    skin.BakeMesh(lifted,false);
                    index.position = start;
                    var a = mesh.vertices;
                    var b = lifted.vertices;
                    Destroy(lifted);
                    Mesh loose=own && missingFinger && (memory || Campaign.Run.stage==Campaign.Stage.Cell)?Instantiate(mesh):null;
                    for (int j=0;j<mesh.subMeshCount;j++)
                    {
                        var tris = mesh.GetTriangles(j);
                        // The hand asset's final index run exceeds its vertex buffer.
                        // Discard incomplete triangles in this static copy only.
                        var selected=new List<int>();
                        int end = 0;
                        for (int k=0;k<tris.Length;k+=3)
                        {
                            if (tris[k]>=a.Length || tris[k+1]>=a.Length || tris[k+2]>=a.Length) continue;
                            if (own && missingFinger && (a[tris[k]]-b[tris[k]]).sqrMagnitude>.05f)
                            {
                                selected.Add(tris[k]);selected.Add(tris[k+1]);selected.Add(tris[k+2]);
                                continue;
                            }
                            tris[end++] = tris[k];
                            tris[end++] = tris[k+1];
                            tris[end++] = tris[k+2];
                        }
                        mesh.SetTriangles(tris,0,end,j);
                        if(loose)loose.SetTriangles(selected,j);
                    }
                    if(loose)
                    {
                        remains.Add(loose);
                        fingerBone=new GameObject("Index finger");
                        if(memory)fingerBone.SetActive(false);
                        fingerBone.transform.SetParent(transform,false);
                        fingerBone.transform.SetPositionAndRotation(skin.transform.position,skin.transform.rotation);
                        fingerBone.AddComponent<MeshFilter>().sharedMesh=loose;
                        fingerBone.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;
                        var indices=loose.triangles;
                        if(indices.Length>0)
                        {
                            Vector3 sum=Vector3.zero;
                            foreach(int v in indices)sum+=a[v];
                            grip=fingerBone.transform.TransformPoint(sum/indices.Length)-transform.position;
                        }
                    }
                }
                remains.Add(mesh);
                var body = new GameObject(title);
                body.transform.SetParent(transform,false);
                body.transform.SetPositionAndRotation(skin.transform.position,skin.transform.rotation);
                body.AddComponent<MeshFilter>().sharedMesh = mesh;
                body.AddComponent<MeshRenderer>().sharedMaterials = skin.sharedMaterials;
            }
            Bake(rig.GetComponent<SkeletonBreakup>().body, "Nameless prisoner");
            Bake(hands.hands, "Prisoner hands");
            Destroy(staging);
            return grip;
        }

        internal void Ignite()
        {
            if(!shrine)return;
            shrine.Restore();
            wayUp.enabled = true;
            Unseal();
            if (guards) guards.SetActive(false);
        }

        internal void Shine(float t)
        {
            warmth.intensity = Mathf.Lerp(1.35f,4,t)+Mathf.Sin(t*Mathf.PI)*4.8f;
            seal.SetFloat("_Lit",t);
        }
        internal void FoundPick()
        {
            if (glint) glint.enabled = false;
        }
        void OnDestroy() { if(!Application.isPlaying)return; foreach (var mesh in remains) Destroy(mesh); foreach(var m in finishes)if(m)Destroy(m); Destroy(window); Destroy(seal); Destroy(stone); }
    }
}
