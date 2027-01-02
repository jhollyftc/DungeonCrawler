#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace DungeonGen
{
    internal sealed partial class DepthReviewProbe
    {
        IEnumerator FallReview()
        {
            Application.runInBackground=true;
            AudioListener.volume=0;
            yield return new WaitForSecondsRealtime(1);
            FindAnyObjectByType<MainMenuController>().playButton.onClick.Invoke();
            Button("TEST DUNGEON").onClick.Invoke();
            yield return null;
            FindAnyObjectByType<UnityEngine.UI.InputField>().text="13037";
            Button("ENTER DUNGEON").onClick.Invoke();
            yield return new WaitForSecondsRealtime(3);
            bool audit=System.Environment.GetCommandLineArgs().Contains("-jointAudit");
            var dir=Directory.CreateDirectory(Path.Combine(Root,"Balance",audit?"JointFit":"FallVariants")).FullName;
            var source=FindAnyObjectByType<DungeonNavBaker>().npcPrefab.GetComponent<GoblinBodyLanguage>();
            var stage=new GameObject("Stage");
            stage.SetActive(false);
            var view=new GameObject("Falls").AddComponent<Camera>();
            view.enabled=false;
            view.targetTexture=new RenderTexture(864,576,24);
            view.farClipPlane=9;
            view.fieldOfView=36;
            view.clearFlags=CameraClearFlags.SolidColor;
            view.backgroundColor=new Color(.1f,.11f,.14f);
            RenderSettings.fog=false;
            var key=new GameObject("Key").AddComponent<Light>();
            key.type=LightType.Point;
            key.intensity=21;
            key.range=6;
            key.shadows=LightShadows.Soft;
            var rim=new GameObject("Rim").AddComponent<Light>();
            rim.type=LightType.Point;
            rim.color=new Color(.55f,.74f,1);
            rim.intensity=8;
            rim.range=4;
            Time.captureFramerate=30;
            int index=0;
            var kit=FindAnyObjectByType<DungeonVisualizer>().kit;
            var props=Resources.Load<GameObject>("Memories/Furnishings").transform;
            var details=Resources.Load<GameObject>("Memories/OfficeDetails").transform;
            int failures=0;
            var scenarios=new[]{"Descent","Stairs","Wall","Chair","Front","Rear","Left","Right","Overhead"};
            if(audit)scenarios=new[]{"Rear","Front","Left","Right","Overhead"};
            foreach(var scenario in scenarios)
            for(int trial=0;trial<3;trial++)
            {
                string kind=scenario=="Descent" || scenario=="Stairs" || scenario=="Wall" || scenario=="Chair" ? "Front" : scenario;
                var origin=new Vector3(16*(index%6),35,16*(index/6));
                index++;
                Transform Piece(string id,Vector3 offset)
                {
                    var piece=Instantiate(props.Find(id)??details.Find(id),origin+offset,Quaternion.identity);
                    piece.gameObject.SetActive(true);
                    return piece;
                }
                var stair=scenario=="Stairs" || scenario=="Descent";
                float edge=stair ? -.26f : -7.5f;
                var ground=GameObject.CreatePrimitive(PrimitiveType.Cube);
                ground.transform.position=origin+new Vector3(0,-.10f,7.5f+edge);
                ground.GetComponent<Renderer>().enabled=false;
                for(int row=0;row<2;row++)
                for(int col=-1;col<=1;col++)
                    Piece("HallFloor",new Vector3(3*col,-.079f,stair?1.5f+edge+3*row:3*row-2));
                if(stair)
                {
                    var flight=kit.stairPrefabs.First(p=>p);
                    var stairs=Instantiate(flight,origin+new Vector3(0,-3,edge-6)+kit.stairOffset+kit.globalVisualOffset,flight.transform.rotation);
                    Physics.SyncTransforms();
                    var bounds=stairs.GetComponentsInChildren<Collider>().First(c=>!c.isTrigger).bounds;
                    Debug.Log($"Flight {flight.name} center {bounds.center-origin} size {bounds.size}");
                    var landing=Instantiate(ground);
                    landing.transform.localScale=new Vector3(15,.2f,15);
                    landing.transform.position=origin+new Vector3(0,-3.1f,-7.5f);
                    Piece("HallFloor",new Vector3(0,-3.079f,edge-7.5f));
                    if(scenario=="Descent")
                    {
                        var ray=new Ray(origin+new Vector3(0,1,-3.1f), Vector3.down);
                        Check(Physics.Raycast(ray,out var hit,4f) && hit.transform.IsChildOf(stairs.transform),"middle tread");
                        origin=hit.point+Vector3.up*.055f;
                    }
                }
                if(scenario=="Wall")
                {
                    for(int x=-1;x<=1;x++)Piece("Stone",new Vector3(3*x,0,-.81f));
                    var wall=ground.AddComponent<BoxCollider>();
                    wall.center=new Vector3(0,8,-.81f/15);
                    wall.size=new Vector3(1,15,.32f/15);
                }
                if(scenario=="Chair")
                {
                    var chair=Resources.Load<CampaignKit>("CampaignKit")["WoodenChair_P"];
                    Instantiate(chair,origin+new Vector3(.04f,0,-.74f),chair.transform.localRotation);
                }
                ground.transform.localScale=new Vector3(15,.2f,15);
                UnityEngine.Random.InitState(8137);
                var g=Instantiate(source,origin,Quaternion.identity,stage.transform);
                g.GetComponent<NpcBrain>().enabled=false;
                g.GetComponent<NpcLocomotion>().enabled=false;
                var nav=g.GetComponent<UnityEngine.AI.NavMeshAgent>();
                if(nav)nav.enabled=false;
                g.transform.SetParent(null,true);
                g.gameObject.SetActive(true);
                g.GetComponentInChildren<Animator>().cullingMode=AnimatorCullingMode.AlwaysAnimate;
                foreach(var skin in g.GetComponentsInChildren<SkinnedMeshRenderer>())skin.updateWhenOffscreen=true;
                var bones=g.GetComponentsInChildren<Rigidbody>().Where(b=>b.GetComponent<CharacterJoint>()).ToArray();
                var shapes=g.GetComponentsInChildren<Rigidbody>().Where(b=>b.GetComponent<CharacterJoint>() || b.name.EndsWith("Hips")).Select(b=>b.GetComponent<Collider>()).Where(c=>c).ToArray();
                var maxDepth=new float[3];
                var contacts=new string[3];
                var head=g.GetComponentInChildren<Animator>().GetBoneTransform(HumanBodyBones.Head);
                var ribs=head.parent.GetComponentInParent<Rigidbody>().transform;
                var startNeck=Quaternion.identity;
                float neck=0;
                var raw=(Quaternion[])bones.Select(b=>b.transform.localRotation).ToArray();
                var trace=new System.Text.StringBuilder();
                var health=g.GetComponent<Health>();
                var previous=bones.Select(b=>b.transform.localRotation).ToArray();
                var positions=bones.Select(b=>b.position).ToArray();
                float angle=0, distance=0;
                string joint="";
                int spike=0;
                var d=kind=="Front"?Vector3.back:kind=="Rear"?Vector3.forward:
                    kind=="Left"?Vector3.right:kind=="Right"?Vector3.left:Vector3.down;
                key.transform.position=origin+new Vector3(-1,2.1f,1.6f);
                rim.transform.position=origin+new Vector3(1,1.6f,-1.4f);
                int release=-1;
                string take=null;
                float peak=0, minZ=0, minY=0, lateSpeed=0;
                var focus=origin+Vector3.up*.58f;
                for(int i=0;i<(scenario=="Descent"?210:135);i++)
                {
                    yield return null;
                    if(i==12)
                    {
                        Check(g.CanReact && bones.Length==12,"ready");
                        health.TakeDamage(new DamageInfo{amount=10000,impulse=4,type=DamageType.Melee,
                            point=origin+Vector3.up*.92f-d*.19f,direction=d});
                        Check(health.IsDead,kind+" lethal hit");
                        take=scenario+g.FallVariation;
                    }
                    if(release<0 && bones.Any(b=>!b.isKinematic))release=i;
                    // Measure non-adjacent contacts before release, at release and in free fall.
                    if (i>13)
                    {
                        int phase=release<0?0:i==release?1:2;
                        var relative=Quaternion.Inverse(ribs.rotation)*head.rotation;
                        if(phase==1) startNeck=relative;
                        if(phase==2) neck=Mathf.Max(neck,Quaternion.Angle(startNeck,relative));
                        for(int a=0;a<shapes.Length;a++)
                        for(int b=0;b<a;b++)
                        {
                            var ca=shapes[a];
                            var cb=shapes[b];
                            if (ca is BoxCollider && cb is BoxCollider) continue;
                            if (ca.transform.parent.GetComponentInParent<Rigidbody>()==cb.attachedRigidbody ||
                                cb.transform.parent.GetComponentInParent<Rigidbody>()==ca.attachedRigidbody) continue;
                            var ta=ca.transform;
                            var tb=cb.transform;
                            if(Physics.ComputePenetration(ca,ta.position,ta.rotation,cb,tb.position,tb.rotation,
                                out _,out float depth) && depth>maxDepth[phase])
                            {
                                maxDepth[phase]=depth;
                                contacts[phase]=$"{ta.name}/{tb.name}@{i}";
                            }
                        }
                    }
                    for(int k=0;k<bones.Length;k++)
                    {
                        var sourceBone=bones[k].transform;
                        var bone=sourceBone;
                        if(audit && i>=12 && i<56)
                        {
                            var j=sourceBone.GetComponent<CharacterJoint>();
                            trace.AppendLine($"{i},{release},{sourceBone.name},{Quaternion.Angle(raw[k],sourceBone.localRotation):F2},{Quaternion.Angle(previous[k],bone.localRotation):F2},{Vector3.Distance(positions[k],bone.position):F4},{(bone==sourceBone?1:0)},{j.lowTwistLimit.limit},{j.highTwistLimit.limit},{j.swing1Limit.limit},{j.swing2Limit.limit}");
                        }
                        raw[k]=sourceBone.localRotation;
                        if(release>=0 && i<=release+17)
                        {
                            float turn=Quaternion.Angle(previous[k],bone.localRotation);
                            if(turn>angle){angle=turn;joint=bone.name;spike=i-release;}
                            distance=Mathf.Max(distance,Vector3.Distance(positions[k],bone.position));
                        }
                        previous[k]=bone.localRotation;
                        positions[k]=bone.position;
                    }
                    var center=bones.Aggregate(Vector3.zero,(p,b)=>p+b.position)/bones.Length;
                    if(i>=90 && !stair)lateSpeed=Mathf.Max(lateSpeed,bones.Max(b=>b.linearVelocity.magnitude));
                    peak=Mathf.Max(peak,center.y-origin.y);
                    minZ=Mathf.Min(minZ,bones.Min(b=>b.position.z-origin.z));
                    minY=Mathf.Min(minY,center.y-origin.y);
                    focus=Vector3.Lerp(focus,new Vector3(center.x,Mathf.Max(origin.y+(stair?-2.8f:.26f),center.y),center.z),.15f);
                    view.transform.position=focus+(stair?new Vector3(2.3f,2.65f,-1.65f):new Vector3(kind=="Rear"?-2.4f:1.42f,1.55f,kind=="Rear"?1.4f:2.36f));
                    view.transform.LookAt(focus);
                    foreach(var r in g.GetComponentsInChildren<Renderer>())r.forceRenderingOff=false;
                    if(!audit || (i>=12 && i<56))
                    {
                        view.Render();
                        Capture(view,Path.Combine(dir,audit?$"{take}0_{i:D3}":$"{scenario}{trial}_{i:D3}"));
                    }

                }
                if(audit)
                {
                    File.WriteAllText(Path.Combine(dir,$"{take}0.csv"),trace.ToString());
                }
                Debug.Log($"Clearance {take} pose {maxDepth[0]:F4} {contacts[0]} release {maxDepth[1]:F4} {contacts[1]} fall {maxDepth[2]:F4} {contacts[2]} neck {neck:F1}");
                float speed=bones.Max(b=>b.linearVelocity.magnitude);
                bool ok=release>12 && release<32 && peak<1.45f && minY>(stair?-3.1f:-.1f) &&
                    (scenario!="Wall" || minZ>-.83f) && lateSpeed<2 && speed<.5f && (focus-origin).magnitude<(stair?9:3);
                Debug.Log($"Handoff {take} {angle:F1} {distance:F3} {joint} +{spike}");
                Debug.Log($"Fall {scenario}{trial} {take} release {release} end {focus-origin} speed {speed:F2} late {lateSpeed:F2} peak {peak:F2} minZ {minZ:F2} ok {ok}");
                if(!ok)failures++;
            }
            Time.captureFramerate=0;
            Check(failures==0,"fall tests failed "+failures);
        }
    }
}
#endif
