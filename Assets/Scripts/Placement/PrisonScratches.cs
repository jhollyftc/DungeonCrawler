using UnityEngine;
using System.Collections.Generic;

namespace DungeonGen
{
    // RGB stores exposed stone, recessed cuts and dried blood. All three
    // modulate the already lit wall, including its joints and worn relief.
    internal static class PrisonScratches
    {
        const int W=576,H=256,Columns=4;
        static Material material;
        static Mesh cube;
        static readonly string[] lines={
            "THE WALLS ARE|LISTENING","I CAN STILL HEAR|THEM SCREAMING",
            "SLEEP IS THE|ONLY ESCAPE","I HAVE FORGOTTEN|MY OWN NAME",
            "SOMETHING MOVES|BENEATH","THE DARKNESS|KNOWS MY NAME","IT NEVER STOPS",
            "DO NOT FOLLOW|THE WHISPERS","THE DEAD DO NOT|STAY DEAD.",
            "NOT EVERY CHEST|HOLDS TREASURE.","IF YOU HEAR YOUR|NAME, DO NOT|ANSWER.",
            "DO NOT DRINK|FROM THE WELL.","TURN BACK...",
            "IMPRISONED FOR|A CRIME I DID|NOT COMMIT.","MAY THE GODS|FORGIVE ME.",
            "REMEMBER ME.","NO ONE IS COMING.","THE RATS EAT|BETTER THAN WE DO.",
            "MY CELLMATE IS|DEAD. MUCH|QUIETER NOW."
        };
        enum Drawing { Days, Beast, Map, Names, Runes, Blood, Stone, Unfinished }
        static readonly int Count=lines.Length+System.Enum.GetNames(typeof(Drawing)).Length;
        static readonly int Rows=(Count+Columns)/Columns;

        // Irregular capitals cut with a point. Each pair is a point on a
        // four by six grid. Spaces lift the tool.
        static readonly Dictionary<char,string> strokes=new(){
            ['A']="002640 1343",['B']="000636452303 23424000",['C']="4536160501103041",
            ['D']="00062645412000",['E']="46060040 0333",['F']="000646 0333",
            ['G']="45361605011030414323",['H']="0006 4640 0343",['I']="0646 2620 0040",
            ['J']="064641301001",['K']="0600 460340",['L']="060040",['M']="0006224640",
            ['N']="00064046",['O']="0116364541301001",['P']="00063645433303",
            ['Q']="0116364541301001 2240",['R']="00063645433303 2340",
            ['S']="4536160504234241301001",['T']="0646 2620",['U']="060110304146",
            ['V']="062046",['W']="0610233046",['X']="0640 0046",['Y']="062346 2320",
            ['Z']="06460040",['.']="2021",[',']="2110",['\'']="2625"
        };

        static Material Ink(DungeonGenerator plan=null)
        {
            if(plan==null && material)return material;
            var random=new System.Random(593);
            float J(float amount)=>((float)random.NextDouble()*2-1)*amount;
            int stride=plan==null?W*Columns:W;
            int heightPixels=plan==null?H*Rows:H;
            var pix=new Color32[stride*heightPixels];
            int mapRow=lines.Length+(int)Drawing.Map;
            for(int row=plan==null?0:mapRow;row<(plan==null?Count+1:mapRow+1);row++){
                if(plan==null && row==mapRow)continue;
                int offset=plan==null?(row/Columns*H)*stride+row%Columns*W:0;
                void Line(float x,float y,float u,float v,float radius=3.15f,bool blood=false){
                    int steps=Mathf.Max(1,Mathf.CeilToInt(Mathf.Max(Mathf.Abs(u-x),Mathf.Abs(v-y))));
                    float pressure=1+J(.22f);
                    for(int i=0;i<=steps;i++){
                        float t=i/(float)steps;
                        float px=Mathf.Lerp(x,u,t)+J(.31f),py=Mathf.Lerp(y,v,t)+J(.31f);
                        int a=Mathf.RoundToInt(px),b=Mathf.RoundToInt(py);
                        float r=radius*pressure*(.58f+.42f*Mathf.Sin(t*Mathf.PI))+J(.27f);
                        int limit=Mathf.CeilToInt(r+1);
                        for(int j=-limit;j<=limit;j++)for(int k=-limit;k<=limit;k++){
                            if(a+j<7||a+j>=W-7||b+k<8||b+k>=H-8)continue;
                            float edge=r-Vector2.Distance(new Vector2(a+j,b+k),new Vector2(px,py));
                            if(edge < -1)continue;
                            int at=offset+a+j+(b+k)*stride;
                            if(blood)pix[at].b=220;
                            else {
                                int lip=at+2*stride-1;
                                pix[lip].g=(byte)Mathf.Max(pix[lip].g,235*Mathf.Clamp01((edge+1)*.78f));
                                pix[at].r=(byte)Mathf.Max(pix[at].r,255*Mathf.Clamp01(.46f+edge*.65f));
                            }
                        }
                    }
                }
                void Path(params int[] points){
                    for(int i=2;i<points.Length;i+=2)Line(points[i-2],points[i-1],points[i],points[i+1]);
                }
                void Text(string word,float y,float scale,float height){
                    float x=(W-(word.Length*6-2)*scale)*.5f+J(9);
                    float slant=J(1.45f),slope=J(.028f);
                    foreach(char ch in word){
                        float baseline=y+J(3)+(x-W*.5f)*slope,lean=slant+J(.7f),rise=height*(1+J(.07f))/6;
                        if(strokes.TryGetValue(ch,out var glyph))
                            foreach(var stroke in glyph.Split(' ')){
                                Vector2 last=default;
                                for(int j=0;j<stroke.Length;j+=2){
                                    int h=stroke[j+1]-'0';
                                    Vector2 p=new(x+(stroke[j]-'0')*scale+h*lean+J(1.35f),baseline+h*rise+J(1.6f));
                                    if(j>0)Line(last.x,last.y,p.x,p.y,3.45f);
                                    last=p;
                                }
                            }
                        x+=6*scale;
                    }
                }
                if(row==Count){
                    Text("I'VE FORGOTTEN",144,5.97f,58);
                    Text("MY NAME",49,6.5f,66);
                    continue;
                }
                if(row<lines.Length){
                    var parts=lines[row].Split('|');
                    int longest=0;
                    foreach(var part in parts)longest=Mathf.Max(longest,part.Length);
                    float scale=Mathf.Min(9,510f/(longest*6-2));
                    float height=Mathf.Min(scale*10,parts.Length==3?47:76);
                    for(int n=0;n<parts.Length;n++)
                        Text(parts[n],H*.5f-height*.5f+((parts.Length-1)*.5f-n)*(height+25),scale,height);
                    continue;
                }
                switch((Drawing)(row-lines.Length)){
                    case Drawing.Days:
                        for(int g=0;g<7;g++){
                            float x=76+g%4*111,y=g<4?147:43;
                            for(int i=0;i<(g==6?2:4);i++)Line(x+i*21+J(4),y+J(9),x+i*21+6+J(5),y+68+J(9),4);
                            if(g<6)Line(x-12,y+10,x+80,y+55+J(9),3.7f);
                        }
                        Line(341,108,340,93);
                        break;
                    case Drawing.Beast:
                        Path(237,164,205,225,268,187,301,188,364,230,339,157,308,112,261,109,237,164);
                        Path(251,169,277,151,257,154,251,169);Path(323,169,297,151,317,154,323,169);
                        Path(256,140,271,124,280,139,290,127,298,140,307,128,321,143);
                        Path(250,128,211,97,171,125,112,70,165,151,242,162);
                        Path(329,128,365,94,409,129,473,63,414,151,336,156);
                        Path(264,108,213,36,238,46,285,92,336,38,359,31,310,111);
                        for(int i=0;i<3;i++){Line(113,72,93+i*12,48-i*6);Line(471,65,464+i*13,38+i*5);}
                        break;
                    case Drawing.Map:
                        var door=plan.SecretDoor;
                        var host=plan.RoomAt(door.HallwayCell);
                        var vault=plan.Rooms[door.RoomIndex];
                        var min=Vector3Int.Min(host.Bounds.min,vault.Bounds.min);
                        var max=Vector3Int.Max(host.Bounds.max,vault.Bounds.max);
                        float step=Mathf.Min(348f/(max.x-min.x),209f/(max.z-min.z));
                        Vector2 Plot(Vector3 p)=>new(211+(p.x+.5f-(min.x+max.x)*.5f)*step,
                            128+(p.z+.5f-(min.z+max.z)*.5f)*step);
                        foreach(var room in new[]{host,vault})
                            foreach(var cell in room.Cells){
                                if(cell.y!=door.HallwayCell.y)continue;
                                foreach(var d in new[]{Vector3Int.left,Vector3Int.right,Vector3Int.forward,Vector3Int.back}){
                                    if(room.Contains(cell+d))continue;
                                    Vector2 mid=Plot(cell+(Vector3)d*.5f);
                                    Vector2 side=new Vector2(d.z,-d.x)*step*.5f;
                                    Line(mid.x-side.x,mid.y-side.y,mid.x+side.x,mid.y+side.y,3.3f);
                                }
                            }
                        Vector2 xMark=Plot(door.HallwayCell+door.Direction);
                        Line(xMark.x-12,xMark.y-13,xMark.x+13,xMark.y+14,4);
                        Line(xMark.x+14,xMark.y-12,xMark.x-13,xMark.y+14,4);
                        // The prisoner's mnemonic for the latch.
                        Path(431,135,420,159,429,191,456,206,494,201,518,172,515,145,498,123,492,94,444,96,441,124,431,135);
                        Path(439,166,457,160,451,144,437,148,439,166);
                        Path(479,159,501,165,501,149,486,142,479,159);
                        Path(460,126,468,140,476,125);
                        for(int i=0;i<4;i++)Line(451+i*11,111,452+i*11,93);
                        Path(413,83,438,57,493,53,531,80,509,76);
                        Line(531,80,528,56);
                        break;
                    case Drawing.Names:
                        Text("MARA",179,8,46); Text("ORIN",106,8,46); Text("ELIAS",33,8,46);
                        Line(147,186,439,223,4);Line(175,220,408,182);
                        Line(176,145,423,107,4);Line(150,42,410,71,3);
                        break;
                    case Drawing.Runes:
                        for(int i=0;i<7;i++){
                            int x=64+i*73,y=119+(int)J(17);
                            Path(x,y-66,x+4,y+66,x+27,y+19,x-23,y-19,x-24,y+32,x,y+15);
                            Line(x-18,y-47,x+24,y-20);
                        }
                        break;
                    case Drawing.Blood:
                        // A broken palm impression, separated finger pads and dragged residue.
                        for(int i=-40;i<=40;i++){
                            float h=Mathf.Sqrt(1600-i*i);
                            Line(290+i,104-h+J(4),290+i,105+h+J(4),2,true);
                        }
                        for(int i=0;i<4;i++){
                            float x=257+i*21,y=226-Mathf.Abs(i-1)*14;
                            Line(x,140,x+6*(i-2),y-26,8,true);
                            Line(x+6*(i-2),y-17,x+7*(i-2),y,7,true);
                        }
                        Line(255,98,226,145,11,true);Line(223,150,217,162,7,true);
                        for(int i=0;i<8;i++)Line(263+i*8,84,256+i*8,45+J(27),1.8f,true);
                        for(int i=0;i<360;i++){
                            int x=290+(int)J(39),y=105+(int)J(36);
                            for(int j=0;j<5;j++)pix[offset+x+j+(y+j/2)*stride].b=36;
                        }
                        break;
                    case Drawing.Stone:
                        Path(181,180,364,186,389,171,383,79,198,70,180,84,183,143);
                        for(int i=0;i<9;i++){
                            Line(166+J(18),92+i*9,105+J(30),44+i*12);
                            Line(393+J(14),97+i*9,468+J(26),55+i*17);
                            Line(215+i*18,67+J(6),189+i*19,33+J(14));
                        }
                        break;
                    case Drawing.Unfinished:
                        Text("THE KEY IS",144,8,60); Text("HIDDEN IN",58,8,60);
                        Path(514,122,513,86,530,54,555,35);
                        break;
                }
            }
            var atlas=new Texture2D(stride,heightPixels,TextureFormat.RGBA32,true,true){name="Prison etchings",wrapMode=TextureWrapMode.Clamp};
            atlas.SetPixels32(pix);
            atlas.Apply(true,true);
            var ink=new Material(Resources.Load<Shader>("CellScratches")){mainTexture=atlas};
            if(plan==null)material=ink;
            return ink;
        }

        // The last slot is reserved for the opening. Existing spoken indices stay stable.
        internal static void Cell(Transform root)
        {
            var mark=new GameObject("The forgotten name");
            mark.transform.SetParent(root,false);
            mark.transform.localPosition=new Vector3(-.13f,1.51f,1.38f);
            mark.transform.localRotation=Quaternion.Euler(0,0,-3);
            mark.transform.localScale=new Vector3(2.04f,2.04f*H/W,.6f);
            if(!cube)cube=Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            mark.AddComponent<MeshFilter>().sharedMesh=cube;
            var renderer=mark.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=Ink();
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            var block=new MaterialPropertyBlock();
            block.SetVector("_Strip",new Vector4(1f/Columns,1f/Rows,(float)(Count%Columns)/Columns,(float)(Count/Columns)/Rows));
            renderer.SetPropertyBlock(block);
            mark.AddComponent<PrisonReading>().Bind(-1,"I've forgotten my name");
        }

        internal static void Build(DungeonGenerator gen,Transform root,float size,WallFaceRegistry faces)
        {
            var rng=new System.Random(gen.DecorSalt(28119));
            Material chart=null;
            int copies=0;
            int message=rng.Next(lines.Length),drawing=rng.Next(Count-lines.Length);
            foreach(var prison in gen.Prisons){
                var across=new Vector3Int(prison.Direction.z,0,-prison.Direction.x);
                int wanted=rng.Next(1,3);
                var options=new List<(Vector3Int cell,Vector3Int direction)>();
                void Consider(Vector3Int c){
                    foreach(var d in new[]{prison.Direction,across,-across})
                        if(!prison.Contains(c+d) && faces.WallPropsAllowed(gen.Grid.Index(c),d))options.Add((c,d));
                }
                foreach(var c in prison.Interior(gen))Consider(c);
                Consider(prison.MouthCell);
                bool first=true;
                while(wanted>0 && options.Count>0){
                    int index=rng.Next(options.Count);
                    var (cell,d)=options[index];
                    options.RemoveAt(index);
                    Vector3 dir=d;
                    var center=root.position+size*(new Vector3(cell.x+.5f,cell.y,cell.z+.5f));
                    float height=faces.IsClaimed(gen.Grid.Index(cell),d)?.86f:1.05f+.57f*(float)rng.NextDouble();
                    center+=Vector3.up*height+Vector3.Cross(Vector3.up,dir)*((float)rng.NextDouble()-.5f)*.66f;
                    if(!Physics.Raycast(center,dir,out var hit,size*.61f,1,QueryTriggerInteraction.Ignore)
                        || hit.distance<size*.35f || Vector3.Dot(hit.normal,-dir)<.84f)continue;
                    bool text=first && rng.Next(4)!=0;
                    int row=text?message++%lines.Length:lines.Length+drawing++%(Count-lines.Length);
                    int mapRow=lines.Length+(int)Drawing.Map;
                    if(row==mapRow && (gen.SecretDoor==null || copies>=3))row++;
                    if(gen.SecretDoor!=null && copies==0 && (!first || Campaign.Active)) { row=mapRow; text=false; }
                    bool isMap=row==mapRow;
                    first=false;
                    var mark=new GameObject("Etching "+(text?lines[row]:((Drawing)(row-lines.Length)).ToString()));
                    mark.transform.SetParent(root,false);
                    mark.transform.SetPositionAndRotation(hit.point,Quaternion.LookRotation(dir)*Quaternion.Euler(0,0,rng.Next(-5,6)));
                    float width=(isMap?1.94f:text?1.62f:1.30f)+.33f*(float)rng.NextDouble();
                    mark.transform.localScale=new Vector3(width,width*H/W,.48f);
                    if(!cube)cube=Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                    mark.AddComponent<MeshFilter>().sharedMesh=cube;
                    var renderer=mark.AddComponent<MeshRenderer>();
                    if(text || row==lines.Length+(int)Drawing.Unfinished || row==lines.Length+(int)Drawing.Names)
                    {
                        int readingId=text?row:row==lines.Length+(int)Drawing.Unfinished?lines.Length:lines.Length+1;
                        mark.AddComponent<PrisonReading>().Bind(readingId,text?lines[row].Replace('|',' '):
                            readingId==lines.Length?"THE KEY IS HIDDEN IN...":"MARA   /   ORIN   /   ELIAS");
                    }
                    if(isMap){
                        var clue=mark.AddComponent<PrisonMapClue>();
                        clue.dungeon=gen;
                        if(!chart)clue.ownedChart=chart=Ink(gen);
                        renderer.sharedMaterial=chart;
                        copies++;
                    }else renderer.sharedMaterial=Ink();
                    renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                    var block=new MaterialPropertyBlock();
                    block.SetVector("_Strip",isMap?new Vector4(1,1,0,0):new Vector4(1f/Columns,1f/Rows,(float)(row%Columns)/Columns,(float)(row/Columns)/Rows));
                    renderer.SetPropertyBlock(block);
                    wanted--;
                }
            }
        }
    }
}


