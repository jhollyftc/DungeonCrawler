using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    public sealed partial class Veilwalker
    {
        internal PlayerLoadout.Slot Slot;
        internal float Draw,Sip=-1;
        internal bool Blue,Picking;
        internal Rigidbody Cargo;
        MoonstringRig bow;
        Transform torch;
        Quaternion upright;
        PotionDrinkPose bottle;

        internal void PrepareKit(PlayerLoadout kit)
        {
            var model=Resources.Load<WeaponDefinition>("Arsenal/Moonstring").worldPrefab.GetComponentInChildren<MeshFilter>(true);
            bow=Gear(model,1.25f).gameObject.AddComponent<MoonstringRig>();
            bow.Bind(null,null);
            bow.gameObject.SetActive(false);
            if(kit && kit.torchViewmodels!=null)
                foreach(var root in kit.torchViewmodels)
                {
                    if(!root)continue;
                    var mesh=root.GetComponentInChildren<MeshFilter>(true);
                    if(!mesh || !mesh.sharedMesh || !mesh.GetComponent<MeshRenderer>())continue;
                    var size=mesh.sharedMesh.bounds.size;
                    var axis=size.y>size.x && size.y>size.z?Vector3.up:size.z>size.x?Vector3.forward:Vector3.right;
                    torch=Gear(mesh,.8f);
                    torch.localScale=Vector3.one*(.8f/Max(.01f,size.x,size.y,size.z));
                    upright=Quaternion.FromToRotation(axis,Vector3.up);
                    var glow=Pivot("Torch glow",torch).gameObject.AddComponent<Light>();
                    glow.transform.localPosition=mesh.sharedMesh.bounds.center+axis*.5f*size.magnitude;
                    glow.color=new Color(1,.52f,.22f);
                    glow.range=4;glow.intensity=1.4f;glow.shadows=LightShadows.None;
                    torch.gameObject.SetActive(false);
                    break;
                }
        }
        internal void TossBottle(int index,UnityEngine.Audio.AudioMixerGroup group)
        {
            if(!bottle || index<0)return;
            var impact=bottle.breaks.Length==0?null:bottle.breaks[index%bottle.breaks.Length];
            TossedFlask.Spawn(bottle.flask,bottle.flask.position,transform,impact,bottle.clink,group,true);
        }
        void PoseKit(ref Vector3 hand,ref Vector3 grip,float sway,float cut)
        {
            bool drink=Sip>=0 && Sip<=PotionDrinkPose.Lowered;
            bool free=!Cargo && !drink && !Picking;
            bool archery=free && Slot==PlayerLoadout.Slot.Bow;
            bool lit=free && Slot==PlayerLoadout.Slot.Torch && torch;
            blade.gameObject.SetActive(free && !archery && !lit);
            guard.gameObject.SetActive(free && !archery);
            bow.gameObject.SetActive(archery);
            if(torch)torch.gameObject.SetActive(lit);
            if(bottle)bottle.gameObject.SetActive(drink);
            if(Cargo)
            {
                var centre=transform.InverseTransformPoint(Cargo.worldCenterOfMass);
                centre=Vector3.ClampMagnitude(centre-Vector3.up*1.22f,.68f)+Vector3.up*1.22f;
                hand=centre+Vector3.right*.24f;grip=centre-Vector3.right*.24f;
            }
            else if(drink)
            {
                if(!bottle)
                {
                    bottle=Instantiate(Resources.Load<GameObject>("CombatProps/Drink"),transform,false).GetComponent<PotionDrinkPose>();
                    foreach(var t in bottle.GetComponentsInChildren<Transform>(true))t.gameObject.layer=gameObject.layer;
                }
                bottle.gameObject.SetActive(true);
                bottle.IsMana=Blue;
                bottle.Pose(Sip,null);
                float lift=SmoothStep(0,1,InverseLerp(.51f,.94f,Sip))-SmoothStep(0,1,InverseLerp(1.23f,1.6f,Sip));
                var lip=Vector3.Lerp(new Vector3(.24f,1.18f,.44f),new Vector3(.025f,1.535f,.26f),lift);
                bottle.transform.localScale=Vector3.one*1.55f;
                var rim=bottle.flask.localPosition+bottle.flask.localRotation*(Vector3.up*.075f);
                bottle.transform.localPosition=lip-rim*1.55f;
                hand=transform.InverseTransformPoint(bottle.flask.position);
                grip=Vector3.Lerp(lip,new Vector3(-.29f,1.04f,.32f),SmoothStep(0,1,InverseLerp(.48f,.8f,Sip)));
                mask.localRotation*=Quaternion.Euler(-16*lift,0,0);
            }
            else if(Picking)
            {
                hand=new Vector3(.074f,1.03f,.63f+.03f*Sin(Time.time*15));
                grip=new Vector3(-.11f,1.02f,.57f);
            }
            else if(archery)
            {
                float pull=Clamp01(Draw);
                bow.RemoteDraw=pull;
                grip=Vector3.Lerp(new Vector3(-.32f,1.06f+sway,.49f),new Vector3(-.1f,1.44f,.69f),pull);
                bow.transform.localPosition=grip;
                bow.transform.localRotation=Quaternion.Euler(0,0,-23+17*pull)*Quaternion.LookRotation(Vector3.up,Vector3.back)*
                    Quaternion.Inverse(Quaternion.LookRotation(Vector3.forward,new Vector3(1,-1,0)));
                hand=Vector3.Lerp(hand,transform.InverseTransformPoint(bow.Nock),Clamp01(pull*5));
            }
            else if(lit)
            {
                torch.localPosition=hand;
                torch.localRotation=Quaternion.Euler(18+54*cut,0,-12)*upright;
            }
        }
    }
}
