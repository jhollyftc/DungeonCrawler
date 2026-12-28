using UnityEngine;

namespace DungeonGen
{
    // The prison and Sanctuary are authored outside the generated room grid.
    // Their local axes can point in different directions on the same depth.
    internal sealed class CampaignFog
    {
        readonly SanctuaryLink link;
        readonly SanctuaryRoad road;
        readonly Color passage, nave, dawn;

        internal CampaignFog(DungeonGenerator gen, RoomStyle style)
        {
            link = gen.Refuge;
            road = gen.Road;
            // Both MixFog and the mist shader expect the room palette before grading.
            float light = style.DefaultFogIntensity;
            passage = DungeonFogController.FogColor(new Color(.64f,.78f,1), light*.91f);
            nave = DungeonFogController.FogColor(new Color(.51f,.83f,1), light*.85f);
            dawn = DungeonFogController.FogColor(new Color(1,.79f,.57f), light*.87f);
        }

        // Return true where the camera needs the cathedral's long sightline.
        internal bool Sample(Vector3 position, ref Color tint, ref float density)
        {
            Vector3 p;
            float presence;
            bool cells, cathedral;
            if (road != null && road.Contains(position, out p))
            {
                presence = Mathf.SmoothStep(0,1,(p.z-road.Start)/5);
                cells = false;
                cathedral = p.z > 32;
            }
            else if (link != null && link.InWing(position, out _))
            {
                p = Quaternion.Inverse(link.Rotation)*(position-link.Origin);
                presence = Mathf.SmoothStep(0,1,(link.End-p.x)/7);
                cells = link.prison;
                cathedral = !cells && p.x < 20;
            }
            else return false;

            float hall = cells ? 0 : Mathf.SmoothStep(0,1,(p.z-40)/8) * Mathf.SmoothStep(0,1,(23-p.x)/6);
            float gate = hall * Mathf.InverseLerp(11,14,p.x) * Mathf.InverseLerp(64,74,p.z);
            tint = Color.Lerp(tint, Color.Lerp(Color.Lerp(passage,nave,hall),dawn,gate),presence);
            // Short prison views need more separation than the long view of the rose window.
            float corridor = cells ? 1.66f : 1.44f;
            density = Mathf.Lerp(1,Mathf.Lerp(corridor,1.17f,hall),presence);
            return cathedral;
        }

        internal void AddBanks(Vector3 origin, System.Action<Vector3,Vector3,Color,float> bank)
        {
            void Low(Vector3 offset, Quaternion rotation, Vector3 point, Vector3 radius, Color tint, float opacity)
            {
                // These are quarter turns. Swap the footprint as well as the center.
                Vector3 extent = rotation*radius;
                bank(origin+offset+rotation*point,
                    new Vector3(Mathf.Abs(extent.x),radius.y,Mathf.Abs(extent.z)),tint,opacity);
            }

            void Sanctuary(Vector3 offset, Quaternion rotation, float start)
            {
                void Drift(Vector3 point, Vector3 radius, float opacity) =>
                    Low(offset,rotation,point,radius,nave,opacity);

                // The first approach may extend several bays behind the entrance.
                for (float z=42; z>start+1; z-=6)
                    Drift(new(3,.16f,z),new(1.64f,.61f,2.82f),.71f);
                Drift(new(3,.17f,47.7f),new(3.15f,.72f,2.65f),.77f);
                Drift(new(2.2f,.12f,54.6f),new(3.9f,.48f,2.22f),.58f);
                Drift(new(4.8f,.18f,60.6f),new(4.3f,.62f,1.87f),.64f);
                Drift(new(3,.23f,65.7f),new(5.6f,.96f,3.09f),.77f);
                for (int side=-1; side<=1; side+=2)
                {
                    float x = 3+side*5.14f;
                    Drift(new(x,.17f,52.4f+side),new(2.5f,.77f,3.68f),.72f);
                    Drift(new(x,.24f,60.4f-side),new(2.76f,1.02f,3.69f),.6f);
                }
                Drift(new(11,.19f,63),new(3.16f,.74f,1.63f),.79f);
                Drift(new(16.4f,.12f,62),new(2.87f,.59f,2.64f),.58f);
                Low(offset,rotation,new(15,3.17f,74),new(4.87f,.7f,2.71f),dawn,.6f);
            }

            if (road != null) Sanctuary(road.Origin,road.Rotation,road.Start);
            if (link == null) return;
            var root = link.Origin;
            var turn = link.Rotation;
            void Pool(Vector3 point, Vector3 radius, float opacity) =>
                Low(root,turn,point,radius,passage,opacity);

            if (link.prison)
            {
                // Let the cold air come through the bars. Keep the finger and lock in clear view.
                Pool(new(.5f,.14f,.19f),new(1.39f,.58f,1.27f),.87f);
                Pool(new(1.87f,.38f,-.24f),new(1.28f,.56f,.92f),.68f);
                for (int row=0; row<3; row++)
                {
                    float z = row*6;
                    Pool(new(3,.19f,z+.32f),new(1.72f,.76f,2.4f),.84f);
                    Pool(new(5.7f,.11f,z),new(1.96f,.57f,1.36f),.66f);
                    if (row!=0) Pool(new(.42f,.15f,z),new(1.95f,.69f,1.39f),.75f);
                }
                Pool(new(3,.18f,16.65f),new(1.58f,.86f,2.36f),.89f);
                Pool(new(3.17f,.12f,22.32f),new(1.34f,.6f,2.65f),.64f);
                Pool(new(10,.13f,24),new(3.12f,.72f,1.39f),.68f);
                Pool(new(15,.22f,29.6f),new(1.47f,.82f,2.8f),.81f);
                Pool(new(11,.13f,36),new(3.38f,.63f,2.12f),.64f);
                Pool(new(7.52f,.11f,36),new(1.66f,.34f,.83f),.58f);
                Pool(new(-3,.08f,31.55f),new(.7f,.29f,1.49f),.55f);
                Pool(new(-6,.14f,36),new(3.67f,.72f,2.36f),.65f);
                Pool(new(-3,.16f,45),new(3.07f,.74f,1.43f),.77f);
                Pool(new(3,.17f,51),new(1.42f,.8f,3.26f),.81f);
                Pool(new(4.26f,.16f,56.8f),new(2.13f,.66f,1.38f),.71f);
                Pool(new(10,.13f,57),new(3.6f,.67f,1.53f),.76f);
                Pool(new(16.8f,.16f,57),new(2.92f,.58f,1.44f),.65f);
            }
            else
            {
                Sanctuary(root,turn,34.5f);
                Pool(new(20.72f,.17f,62.31f),new(1.5f,.73f,2.58f),.78f);
            }

            // Each flight in SanctuaryApproach descends three metres over two
            // bays. Seat wisps on the treads and in the lee of each landing.
            const float lane = SanctuaryLink.Lane;
            Pool(new(21,.2f,lane),new(1.83f,.69f,1.42f),.74f);
            for (int i=0; i<link.FlightCount; i++)
            {
                float x=21+9*i, y=-3*i;
                Pool(new(x+4.6f,y-1.24f,lane),new(1.28f,.64f,1.48f),.62f);
                Pool(new(x+8.76f,y-2.77f,lane),new(2.16f,.93f,1.53f),.86f);
            }
            // Extra straight corridor length depends on the generated start room.
            for (float x=27+9*link.FlightCount; x<link.End-1; x+=6)
                Pool(new(x,.17f-link.Drop,lane),new(2.95f,.75f,1.51f),.76f);
        }
    }
}
