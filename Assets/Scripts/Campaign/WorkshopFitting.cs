using System.Collections;
using UnityEngine;

namespace DungeonGen
{
    internal sealed partial class CampaignWing
    {
        Material inlay;
        GameObject cacheBands;
        internal void ReinforceChest(){if(cacheBands)cacheBands.SetActive(true);}
        Material Inlay
        {
            get
            {
                if(!inlay){inlay=Restoration.ToolMaterial();finishes.Add(inlay);}
                return inlay;
            }
        }

        // The socket and its insert are siblings of the furniture until Furnish
        // applies the player's layout edit to the whole group.
        void Socket(CampaignAction action,RepairPart part,Vector3 seat,float yaw,float size,FountainFlow water=null,MeshFilter balance=null)
        {
            action.part=part;
            bool vertical=part==RepairPart.Wheel || part==RepairPart.Signet;
            var socket=Artwork("Fitting",seat,yaw,size,Inlay);
            if(part==RepairPart.Wheel)socket.GetComponentInChildren<MeshRenderer>().enabled=false;
            if(vertical)socket.localRotation*=Quaternion.Euler(90,0,0);
            if(!Application.isPlaying)return;
            var item=Artwork(part.Model(),seat+socket.localRotation*Vector3.up*(.012f*size),yaw,
                part switch { RepairPart.Hammer=>.89f,RepairPart.Signet=>size,_=>1f },Inlay);
            part.Dress(item,Inlay);
            if(vertical)item.localRotation=socket.localRotation;
            if(part==RepairPart.Hammer)
            {
                item.localPosition+=socket.localRotation*Vector3.right*.197f;
                item.localRotation*=Quaternion.Euler(90,180,0);
                var head=item.GetComponentInChildren<Renderer>();
                var bounds=head.bounds;
                item.position+=Vector3.up*(socket.position.y+.016f-bounds.min.y);
            }
            action.gameObject.AddComponent<WorkshopFitting>().Prepare(part,socket,item,water,balance);
        }
    }

    internal sealed class WorkshopFitting : MonoBehaviour
    {
        Transform socket,tool;
        internal Transform Tool=>tool;
        MeshFilter scales;
        FountainFlow spring;
        RepairPart part;

        internal void Prepare(RepairPart key,Transform plate,Transform insert,FountainFlow flow,MeshFilter balance)
        {
            scales=balance;
            socket=plate;
            tool=insert;
            part=key;
            spring=flow;
            Refresh();
        }

        void Refresh()
        {
            bool installed=part.Installed();
            tool.gameObject.SetActive(installed);
            if(spring)spring.SetState(installed?FountainFlow.State.Spring:FountainFlow.State.Dry);
            if(scales && installed)scales.sharedMesh=Resources.Load<GameObject>("Undercroft/TrueBalance")
                .GetComponentInChildren<MeshFilter>().sharedMesh;
        }

        internal void Reveal()
        {
            Refresh();
            if(part==RepairPart.Wheel)WorldCue.Gate.Play(tool.position,.38f,.77f);
            else if(part==RepairPart.Mortar)Restoration.Ceramic.Play(tool.position,.38f,.84f);
            else if(part==RepairPart.Signet)WorldCue.Latch.Play(tool.position,.32f,1.18f);
            StartCoroutine(Seat());
        }

        IEnumerator Seat()
        {
            Vector3 end=tool.localPosition;
            Quaternion face=tool.localRotation;
            bool wheel=part==RepairPart.Wheel;
            for(float t=0;t<1;t+=Time.deltaTime*2.8f)
            {
                float lift=(1-t)*(1-t);
                tool.localPosition=end+socket.localRotation*Vector3.up*(.16f*lift);
                tool.localRotation=Quaternion.AngleAxis((wheel?105:18)*lift,socket.localRotation*Vector3.up)*face;
                yield return null;
            }
            tool.SetLocalPositionAndRotation(end,face);
            var motes=BindingShrine.Sparks(tool,.68f);
            Color dust=wheel || part==RepairPart.Mortar ? new Color(.38f,1,.88f) : new Color(1,.64f,.19f);
            for(int i=0;i<36;i++)
            {
                float a=i*2.4f;
                Vector3 outwards=socket.right*Mathf.Cos(a)+socket.forward*Mathf.Sin(a);
                motes.Emit(new ParticleSystem.EmitParams {
                    position=socket.position+outwards*.09f+socket.up*.045f,
                    velocity=outwards*(.13f+.051f*(i%6))+Vector3.up*(.16f+.079f*(i%9)),
                    startSize=.038f+.007f*(i%4),startColor=dust
                },1);
            }
            Destroy(motes.gameObject,1);
        }
    }
}
