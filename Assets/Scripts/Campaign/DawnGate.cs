using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    internal sealed partial class CampaignWing
    {
        static readonly Vector3 Sill=new(15,3,77.23f);
        readonly Dictionary<int,Transform> sockets=new();
        readonly Transform[] hinges=new Transform[2];
        CampaignAction gateAction;
        Material daybreak;
        Light skylight;
        bool placing;

        void Surface()
        {
            var basePoint=Sill;
            Artwork("Crown",basePoint+Vector3.back*.07f,180,1,Finish("Crown"));
            var door=Artwork("Porta",basePoint,180,6.65f,Finish("Porta"));
            // The pilasters flare to a 5.06 m throat above the plinth.
            door.localScale=Vector3.Scale(door.localScale,new Vector3(1.055f,1,1));
            var garden=Finish("Garden");
            for(int i=0;i<2;i++)
            {
                int side=i*2-1;
                var pivot=new GameObject("Gate hinge").transform;
                pivot.SetParent(transform,false);
                pivot.localPosition=basePoint+Vector3.right*(side*2.56f);
                hinges[i]=pivot;
                Block("Portal jamb",basePoint+new Vector3(3.33f*side,3.4f,-.04f),new Vector3(2.48f,6.8f,2));
                for(int k=0;k<5;k++)
                    Artwork(k%2==0?"Bracken":"Sedge",basePoint+new Vector3(side*(1.78f+.29f*k),.02f,2.45f+.82f*k),
                        side*47*k,.94f+.18f*k,garden);
            }
            foreach(var r in door.GetComponentsInChildren<MeshRenderer>())
            {
                var t=r.transform;
                if(t==door)continue;
                bool right=transform.InverseTransformPoint(r.bounds.center).x>basePoint.x;
                t.position+=transform.right*(right?.017f:-.017f);
                t.SetParent(hinges[right?1:0],true);
            }
            gateAction=Target("The Gate of Dawn",basePoint+Vector3.up*3.35f+Vector3.back*.24f,
                new Vector3(4.5f,6.82f,.82f),CampaignAction.Kind.Gate);
            var seals=Artwork("Seals",basePoint,180,1,Finish("Seals",.83f));
            int placed=Campaign.Run.gear?.placedSeals??0;
            foreach(var r in seals.GetComponentsInChildren<MeshRenderer>())
            {
                int bit=DawnSeals.Id(r.name);
                bool sun=bit==DawnSeals.Sun, low=bit==DawnSeals.Key||bit==DawnSeals.Flame;
                float x=sun?0:r.name=="Tree"||r.name=="Flame"?-1.44f:1.44f;
                var t=r.transform;
                t.localPosition=new Vector3(-x,sun?5.01f:low?1f:4.58f,sun?.18f:low?.411f:.318f);
                t.localScale*=sun?.977f:.67f;
                t.SetParent(hinges[x>0?1:0],true);
                sockets.Add(bit,t);
                t.gameObject.SetActive((placed&bit)!=0);
            }
            Lamp(basePoint+new Vector3(-1.5f,4.21f,-2.74f),new Color(1,.73f,.38f),5,7);
            Lamp(basePoint+new Vector3(.53f,1.24f,-1.78f),Gold,2.4f,4.4f);
            Sunlight(basePoint);
            skylight=Lamp(basePoint+new Vector3(-.43f,3.92f,2.57f),new Color(1,.82f,.56f),12,9);
            // A second stone arch frames the view. Stop at a parapet until
            // the journey beyond the gate is ready.
            Artwork("Crown",new Vector3(15,2.93f,83.62f),180,1,Finish("Crown"));
            for(int i=-1;i<=1;i++)
            {
                Put("Wall_Basic_P",15+i*3,2.31f,83.75f,180);
                Put("Wall_Basic_P",15+i*3,11.82f,84.41f,180);
                var coping=Place(kit.floorPrefabs[0],new Vector3(15+i*3,3.86f,83.72f)+kit.floorOffset+kit.globalVisualOffset);
                coping.transform.localScale=Vector3.Scale(coping.transform.localScale,new Vector3(1,1,.24f));
            }
            for(int i=-1;i<=1;i+=2)
            {
                Block("Lookout pier",new Vector3(15+3.24f*i,6,83.64f),new Vector3(2.38f,6,1.99f));
                Put("Ivy_Vines_02",15+2.44f*i,8.64f,82.74f,180);
                Lamp(new Vector3(15+i*1.81f,5.83f,82.02f),new Color(1,.81f,.47f),13,5);
            }
            var horizon=GameObject.CreatePrimitive(PrimitiveType.Quad);
            horizon.name="The far morning";
            horizon.GetComponent<Collider>().enabled=false;
            horizon.transform.SetParent(transform,false);
            horizon.transform.localPosition=new Vector3(15,7.48f,85.04f);
            horizon.transform.localScale=new Vector3(9.2f,9.16f,9.2f);
            var sky=new Material(Resources.Load<Shader>("Undercroft/Morning"));
            finishes.Add(sky);
            horizon.GetComponent<MeshRenderer>().sharedMaterial=sky;
            Block("High overlook",new Vector3(15,7,83.72f),new Vector3(9,8,.75f));
            SetOpening(DawnSeals.Open?1:0);
            OfferSun();
        }

        void OfferSun()
        {
            if(Campaign.GateDemo && Campaign.Run.gear?.placedSeals==DawnSeals.Minor)
                DawnSeals.Offer(DawnSeals.Sun,transform,ShrinePoint(new Vector3(0,1.52f,-1.68f)),-(shrineMount?shrineMount:transform).forward);
        }

        void SetOpening(float t)
        {
            float brightness=.2f*DawnSeals.Count(Campaign.Run.gear?.placedSeals??0);
            daybreak.SetFloat("_Installed",brightness);
            daybreak.SetFloat("_Opening",t);
            skylight.intensity=Mathf.Lerp(0,17,t);
            hinges[0].localRotation=Quaternion.Euler(0,-84*t,0);
            hinges[1].localRotation=Quaternion.Euler(0,84*t,0);
            gateAction.gameObject.SetActive(t<.92f);
        }

        internal void PlaceSeal(CampaignPlayer player)
        {
            if(placing||!player.HandsFree||Campaign.Run.stage!=Campaign.Stage.Sanctuary)return;
            int bit=DawnSeals.Next;
            if(bit==0){PlayerMessage.Show(DawnSeals.Clue);return;}
            var ledger=Campaign.Run.gear;
            ledger.placedSeals|=bit;
            // Commit first. Reloading during the animation restores the final pose.
            if(!DawnSeals.Valid(ledger)||!Campaign.Save()){ledger.placedSeals&=~bit;return;}
            placing=true;
            StartCoroutine(Seat(player.GetComponent<FirstPersonController>().cam,bit,ledger.placedSeals));
        }

        IEnumerator Seat(Transform eye,int bit,int placed)
        {
            var piece=sockets[bit];
            var target=piece.position;
            var size=piece.localScale;
            var finish=piece.rotation;
            var start=eye.position+eye.forward*.67f-eye.up*.17f;
            piece.gameObject.SetActive(true);
            for(float time=0;time<1;time+=Time.deltaTime*.9f)
            {
                float reach=Mathf.SmoothStep(0,1,time/.81f);
                float lockIn=Mathf.SmoothStep(0,1,(time-.81f)/.19f);
                piece.position=Vector3.Lerp(start,target,reach)-transform.forward*(reach-lockIn)*.49f
                    +Vector3.up*(Mathf.Sin(reach*Mathf.PI)*.42f);
                piece.rotation=finish*Quaternion.Euler(0,0,-52*(1-reach)+14*(1-lockIn));
                piece.localScale=size*Mathf.Lerp(.23f,1,reach);
                yield return null;
            }
            piece.SetPositionAndRotation(target,finish);
            piece.localScale=size;
            BindingShrine.Scatter(transform,target-transform.forward*.16f,new Color(1,.64f,.16f));
            DawnSeals.Sound(target,"Undercroft/Seat",.76f,bit==DawnSeals.Sun?.78f:1.08f-.044f*DawnSeals.Count(placed));
            SetOpening(0);
            OfferSun();
            var next=DawnSeals.Next;
            string hint=next==0?DawnSeals.Clue:"E   ·   Place the "+DawnSeals.Title(next)+" seal";
            PlayerMessage.Show(DawnSeals.Count(placed)+"/5 placed   ·   "+hint);
            if(DawnSeals.Open)
            {
                yield return new WaitForSeconds(.68f);
                var at=transform.TransformPoint(Sill+Vector3.up*1.45f);
                DawnSeals.Sound(at,"Undercroft/Turning",.91f,.86f);
                DawnSeals.Sound(at,"Undercroft/Masonry",.79f,1);
                for(float t=0;t<1;t+=Time.deltaTime/4.3f)
                {
                    SetOpening(Mathf.SmoothStep(0,1,t));
                    yield return null;
                }
                SetOpening(1);
            }
            placing=false;
        }
    }
}
