using UnityEngine;

namespace DungeonGen
{
    // Read the final sword/guard pose, including any hit reaction. Independent
    // pivots let the metal plates ride the shoulders without twisting the trim.
    [DefaultExecutionOrder(115),DisallowMultipleComponent]
    public sealed partial class RuskMantle : MonoBehaviour
    {
        public Transform left,right,keys;
        public Transform[] folds;
        Transform armL,armR,elbowL,elbowR;
        Quaternion leftRest,rightRest,keyRest,topRest;
        Vector3 previous;
        Vector3[] rest;
        Quaternion[] drape;
        float lastYaw,sway,pace,turn;
        Health life;
        void Awake()
        {
            life=GetComponent<Health>();
            var animator=GetComponent<Animator>();
            Hips=animator.GetBoneTransform(HumanBodyBones.Hips);
            foreach(var mesh in GetComponentsInChildren<MeshRenderer>(true))
            {
                if(mesh.name=="Sword")
                {
                    Sword=mesh.transform;
                    RuskBlade.Fit(mesh);
                }
                if(mesh.name=="Shield")shield=mesh.transform;
            }
            armL=animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            armR=animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            elbowL=animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            elbowR=animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            leftRest=left.localRotation;
            rightRest=right.localRotation;
            keyRest=keys.localRotation;
            topRest=folds[0].localRotation;
            rest=System.Array.ConvertAll(folds,t=>t.localPosition);
            drape=System.Array.ConvertAll(folds,t=>t.rotation);
            previous=transform.position;
            lastYaw=transform.eulerAngles.y;
        }

        static void Shoulder(Transform plate,Transform arm,Transform elbow,Quaternion rest,int side)
        {
            var basePose=plate.parent.rotation*rest;
            var line=Quaternion.Inverse(basePose)*(elbow.position-arm.position);
            // Let the overlapping lames pivot partway with the swing. The
            // shoulder cap itself remains close to the gorget at all times.
            var tilt=Quaternion.FromToRotation(new Vector3(side,-.13f,0),line);
            plate.rotation=basePose*Quaternion.RotateTowards(Quaternion.identity,tilt,30);
        }

        void LateUpdate()=>Pose(Time.deltaTime);

        void Pose(float dt,bool snap=false)
        {
            if(dt<=0)return;
            Shoulder(left,armL,elbowL,leftRest,-1);
            Shoulder(right,armR,elbowR,rightRest,1);
            var pos=transform.position;
            var yaw=transform.eulerAngles.y;
            bool fallen=life.IsDead;
            float follow=1-Mathf.Exp(-dt*6);
            pace=Mathf.Lerp(pace,fallen?0:Mathf.Clamp01((pos-previous).magnitude/(3.4f*dt)),follow);
            turn=Mathf.Lerp(turn,fallen?0:Mathf.Clamp(Mathf.DeltaAngle(lastYaw,yaw)/(220*dt),-1,1),follow);
            previous=pos;
            lastYaw=yaw;
            sway+=dt*(1.6f+6.5f*pace);
            keys.localRotation=keyRest*Quaternion.Euler(-pace*(12+9*Mathf.Sin(sway)),0,turn*17+pace*5*Mathf.Cos(sway));

            // Each column trails the last chest pose. The hem catches up later
            // than the shoulders. Keep its lower edge above the floor on death.
            for(int col=0;col<3;col++)
            {
                var top=folds[col*5];
                var chest=top.parent.rotation*topRest;
                var basePose=fallen?chest:Quaternion.Slerp(chest,transform.rotation,.78f);
                for(int row=0;row<5;row++)
                {
                    int index=col*5+row;
                    var link=folds[index];
                    link.localPosition=rest[index];
                    float h=(row+1)*.2f;
                    float wave=Mathf.Sin(sway-2*h+col*.68f);
                    float trail=3+pace*26+wave*(2+6*pace);
                    var goal=basePose*Quaternion.Euler(trail*h,-turn*20*h,(col-1)*2+turn*16*h+wave*h*3);
                    if(fallen)
                    {
                        var across=Vector3.ProjectOnPlane(chest*Vector3.down,Vector3.up);
                        if(across.sqrMagnitude<.01f)across=-transform.forward;
                        var drop=Vector3.Lerp(across.normalized,Vector3.down,Mathf.InverseLerp(.14f,.62f,link.position.y-pos.y));
                        goal=Quaternion.FromToRotation(chest*Vector3.down,drop)*chest;
                    }
                    // Use the previous world rotation. Reading the child's rotation
                    // here would include motion the parent has just applied.
                    drape[index]=snap?goal:Quaternion.Slerp(drape[index],goal,1-Mathf.Exp(-dt*(20-10*h)));
                    link.rotation=drape[index];
                    if(fallen && link.position.y<pos.y+.09f)
                        link.position+=Vector3.up*(pos.y+.09f-link.position.y);
                }
            }
        }
    }
}
