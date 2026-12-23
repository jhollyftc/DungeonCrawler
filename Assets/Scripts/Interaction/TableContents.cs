using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    // Socket props are independent siblings. Remember the actual supporting
    // table so removing its colliders cannot strand a sleeping cup or candle.
    public sealed class TableContents : MonoBehaviour
    {
        readonly List<Rigidbody> items=new();
        Rigidbody support;
        Vector3 start;
        Quaternion rotation;
        Health hp;

        internal static void Attach(GameObject table,GameObject item,Material from,Material to)
        {
            if(!table.TryGetComponent<TableContents>(out var contents))
                contents=table.AddComponent<TableContents>();
            var renderers=item.GetComponentsInChildren<MeshRenderer>();
            if(from && to)foreach(var r in renderers){
                var mats=r.sharedMaterials;
                for(int i=0;i<mats.Length;i++)if(mats[i]==from)mats[i]=to;
                r.sharedMaterials=mats;
            }
            if(!item.TryGetComponent<Rigidbody>(out var body)){
                if(renderers.Length==0)return;
                if(!item.GetComponentInChildren<Collider>()){
                    var box=item.AddComponent<BoxCollider>();
                    var mesh=renderers[0].GetComponent<MeshFilter>().sharedMesh;
                    var bounds=mesh.bounds;
                    box.center=bounds.center;
                    box.size=bounds.size*.89f;
                }
                body=item.AddComponent<Rigidbody>();
                body.mass=.24f;
                body.isKinematic=true;
            }
            body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
            body.maxDepenetrationVelocity=1.8f;
            contents.items.Add(body);
        }

        void Awake()
        {
            support=GetComponent<Rigidbody>();
            start=transform.position;
            rotation=transform.rotation;
            hp=GetComponent<Health>();
            if(hp)hp.OnDied+=Broken;
        }
        void FixedUpdate()
        {
            if(!support || (transform.position-start).sqrMagnitude>.000025f ||
                Quaternion.Angle(rotation,transform.rotation)>.4f)Release();
        }
        void Broken(DamageInfo hit)=>Release();
        void OnDestroy(){if(hp)hp.OnDied-=Broken;}
        void Release()
        {
            foreach(var body in items){
                if(!body)continue;
                if(body.TryGetComponent<PropPhysicsSleep>(out var sleep))sleep.Wake();
                body.isKinematic=false;
                body.useGravity=true;
                body.WakeUp();
            }
            items.Clear();
            enabled=false;
        }
    }
}
