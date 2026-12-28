using System.IO;
using UnityEngine;

namespace DungeonGen
{
    // BakeChapel.py exports four strokes. Each sample is the swivel position,
    // the handle axis and five unit directions, all in view space.
    internal sealed class FlailMotion
    {
        const int Columns=7, Contact=24, Last=36;
        const float EyeDistance=.3116f;
        static Vector3[] keys;
        readonly int first;
        readonly Vector3 rest, grip;
        readonly Quaternion inverseGrip;

        FlailMotion(int index, ViewmodelSway sway, Vector3 position, Quaternion rotation)
        {
            first=index*(Last+1)*Columns;
            rest=sway.RestPosition;
            grip=sway.RestRotation*position;
            inverseGrip=Quaternion.Inverse(sway.RestRotation*rotation);
        }

        internal static void Bind(SwingDefinition s, int index, ViewmodelSway sway, Vector3 position, Quaternion rotation)
        {
            if(keys==null)
            {
                var clip=Resources.Load<TextAsset>("Armoury/ChapelMotion");
                const int count=4*(Last+1)*Columns;
                if(!clip || clip.dataSize!=count*12)
                {
                    Debug.LogError("Missing or invalid Chapel motion. Rebuild with BakeChapel.py.");
                    return;
                }
                using var reader=new BinaryReader(new MemoryStream(clip.bytes));
                keys=new Vector3[count];
                for(int i=0;i<count;i++)
                    keys[i]=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
            }
            s.flail=new FlailMotion(index,sway,position,rotation);
            s.slashEnd=s.windupEnd+(s.impactT-s.windupEnd)*Last/Contact;
            s.flail.Pose(0,out s.windupPosition,out s.windupEuler);
            s.flail.Pose(Last,out s.slashPosition,out s.slashEuler);
        }

        internal static float Frame(SwingDefinition s,float time) =>
            Last*Mathf.InverseLerp(s.windupEnd,s.slashEnd,time);

        Vector3 Sample(float frame,int column)
        {
            int i=Mathf.Min(Last-1,Mathf.FloorToInt(frame));
            int start=first+i*Columns+column;
            return Vector3.Lerp(keys[start],keys[start+Columns],frame-i);
        }

        internal Vector3 Direction(float frame,int joint) => Sample(frame,joint+1).normalized;

        internal void Pose(float frame,out Vector3 position,out Vector3 euler)
        {
            var axis=Sample(frame,1).normalized;
            var turn=Quaternion.LookRotation(-axis,Vector3.left)*inverseGrip;
            position=Sample(frame,0)-axis*EyeDistance-rest-turn*grip;
            var a=turn.eulerAngles;
            euler=new Vector3(Mathf.DeltaAngle(0,a.x),Mathf.DeltaAngle(0,a.y),Mathf.DeltaAngle(0,a.z));
        }
    }
}
