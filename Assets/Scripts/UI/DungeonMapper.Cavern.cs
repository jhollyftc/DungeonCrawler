using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    public partial class DungeonMapper
    {
        // The survey is a separate transparent layer. Dungeon grid coordinates
        // (including negative coordinates outside the walls) remain north-up.
        const int Columns=96, Nib=6, MapWidth=Columns*Nib;
        const float Pitch=.375f;
        LimestoneGrotto grotto;
        Texture2D karst;
        RawImage survey;
        int rows;
        Vector2[] caveField;
        bool[] sampled;
        byte[] charted;
        Vector2 lastSurvey, partnerSurvey, undergroundPosition, caveMin, caveMax;
        bool below, newInk, refit;
        bool CavePage=>karst && DisplayFloor==cachedGen.Cavern.Cell.y;
        Vector2 ToGrid(Vector3 world)
        {
            var p=(world-vis.transform.position)/vis.cellSize;
            return new Vector2(p.x,p.z);
        }
        Vector2 MapPoint(float x,float z)=>ToGrid(grotto.transform.TransformPoint(new Vector3(x,0,z)));
        Vector2 Raster(Vector3 p)=>new Vector2(p.x+18,p.z+grotto.PassageLength)/Pitch;

        void ResetSurvey()
        {
            if(karst) Destroy(karst);
            karst=null;
            if(survey) survey.enabled=false;
            charted=null;
            sampled=null;
            caveField=null;
            below=refit=newInk=false;
            grotto=null;
            if(!scroll || cachedGen.Cavern==null)return;
            foreach(var site in vis.GetComponentsInChildren<LimestoneGrotto>(true))
                if(site.Matches(cachedGen.Cavern)){grotto=site;break;}
        }

        void BeginSurvey()
        {
            rows=CeilToInt((grotto.PassageLength+38)/Pitch);
            caveField=new Vector2[(Columns+1)*(rows+1)];
            sampled=new bool[caveField.Length];
            charted=new byte[Columns*rows];
            karst=new Texture2D(MapWidth,rows*Nib,TextureFormat.RGBA32,false)
                {name="Underground survey",wrapMode=TextureWrapMode.Clamp};
            karst.SetPixels32(new Color32[MapWidth*rows*Nib]);
            if(!survey)
            {
                survey=Layer("Limestone survey",viewport,karst,new Rect(0,0,1,1));
                survey.rectTransform.SetSiblingIndex(1);
            }
            survey.texture=karst;
            survey.rectTransform.localRotation=Quaternion.Euler(0,0,-grotto.transform.localEulerAngles.y);
            caveMin=caveMax=MapPoint(0,-grotto.PassageLength);
            lastSurvey=partnerSurvey=new Vector2(-100,-100);
        }

        Vector2 Sample(int i,int j)
        {
            int key=j*(Columns+1)+i;
            if(!sampled[key])
            {
                sampled[key]=true;
                caveField[key]=grotto.SurveySection(i*Pitch-18,j*Pitch-grotto.PassageLength);
            }
            return caveField[key];
        }

        bool Surveyed(Vector2 grid)
        {
            if(!karst) return false;
            var p=grotto.transform.InverseTransformPoint(vis.transform.position+
                new Vector3(grid.x,0,grid.y)*vis.cellSize);
            var q=Raster(p);
            int i=FloorToInt(q.x),j=FloorToInt(q.y);
            return i>=0 && i<Columns && j>=0 && j<rows && charted[j*Columns+i]>=2;
        }

        void TraceGallery(Vector3 world,bool companion=false)
        {
            if(!grotto) return;
            if(!karst) BeginSurvey();
            if(!companion)undergroundPosition=ToGrid(world);
            Vector2 from=Raster(grotto.transform.InverseTransformPoint(world));
            if((from-(companion?partnerSurvey:lastSurvey)).sqrMagnitude<1) return;
            if(companion)partnerSurvey=from;
            else lastSurvey=from;
            // Stop each sight line at rock. Overlapping rays also reach the
            // shoreline and the exposed face of piers, but never draw behind them.
            var paper=karst.GetPixelData<Color32>(0);
            for(int k=0;k<192;k++)
            {
                float a=k*PI/96;
                var dir=new Vector2(Cos(a),Sin(a));
                float range=20+Sin(a*7)*.85f;
                for(float d=0;d<=range;d+=.68f)
                {
                    Vector2 p=from+dir*d;
                    int i=FloorToInt(p.x),j=FloorToInt(p.y);
                    if(i<0 || j<0 || i>=Columns || j>=rows)break;
                    int key=j*Columns+i;
                    var sw=Sample(i,j);var se=Sample(i+1,j);
                    var nw=Sample(i,j+1);var ne=Sample(i+1,j+1);
                    // Feather the farthest two metres. Subsequent passes can
                    // only darken a patch, never erase an earlier discovery.
                    byte strength=(byte)Clamp(CeilToInt((range-d)*.72f),1,5);
                    if(charted[key]<strength)
                    {
                        charted[key]=strength;
                        ShadePatch(paper,i,j,sw,se,nw,ne,strength);
                        Vector2 at=MapPoint((i+.5f)*Pitch-18,(j+.5f)*Pitch-grotto.PassageLength);
                        caveMin=Vector2.Min(caveMin,at);
                        caveMax=Vector2.Max(caveMax,at);
                        refit=newInk=true;
                    }
                    if(d>2 && sw.x+nw.x+se.x+ne.x<0) break;
                }
            }
        }

        // Bilinear contour bands keep the ink independent of the reveal lattice.
        // Water gets a second fine bank line and broken, parallel ripple strokes.
        static void ShadePatch(Unity.Collections.NativeArray<Color32> paper,int i,int j,Vector2 sw,Vector2 se,Vector2 nw,Vector2 ne,byte strength)
        {
            for(int y=j*Nib;y<(j+1)*Nib;y++)
            for(int x=i*Nib;x<(i+1)*Nib;x++)
            {
                float u=(x%Nib+.5f)/Nib,v=(y%Nib+.5f)/Nib;
                var f=Vector2.Lerp(Vector2.Lerp(sw,se,u),Vector2.Lerp(nw,ne,u),v);
                float grain=PerlinNoise(x*.19f,y*.19f)-.5f;
                float rock=f.x+.126f*grain;
                float bank=f.y+.043f*grain;
                Color32 color;
                if(rock<-.096f)
                {
                    float hatch=Repeat(x+.71f*y+grain*2,5.8f);
                    color=new Color32(71,36,15,(byte)((hatch<1.95f?175:63)*Clamp01(1+rock*2.7f)));
                }
                else if(rock<.105f) color=new Color32(57,29,15,237);
                else if(Abs(bank)<.082f) color=new Color32(16,63,67,240);
                else if(bank>0)
                {
                    float wave=Repeat(y+Sin(x*.29f+y*.05f)*1.16f+grain,7.5f);
                    bool ripple=wave<1.6f && Sin(x*.19f+Floor(y/7.5f)*9)>.04f;
                    color=ripple || Abs(bank-.22f)<.035f ? new Color32(18,71,78,215) :
                        new Color32(23,113,128,(byte)(157+grain*38+36*Clamp01(bank)));
                }
                else color=Abs(rock-.235f)<.046f ? new Color32(86,44,20,148) :
                    new Color32(147,86,31,(byte)(68+grain*42+40*Clamp01(1-rock*2)));
                if(strength<5) color.a=(byte)(color.a*SmoothStep(0,1,strength*.2f+grain*.27f));
                paper[x+y*MapWidth]=color;
            }
        }

        void FrameSurvey()
        {
            if(!CavePage) return;
            var lo=caveMin-Vector2.one*.6f;
            var hi=caveMax+Vector2.one*.6f;
            if(Expanded || !below)
            {
                lo=Vector2.Min(lo,fitCenter-extent*.5f);
                hi=Vector2.Max(hi,fitCenter+extent*.5f);
            }
            else
            {
                // Leave the doorway in frame even just after crossing the sill.
                var entry=cachedGen.Cavern.Cell;
                lo=Vector2.Min(lo,new Vector2(entry.x,entry.z));
                hi=Vector2.Max(hi,new Vector2(entry.x+1,entry.z+1));
            }
            fitCenter=(lo+hi)*.5f;
            extent=hi-lo;
            fitScale=Min(62,Min(890/(extent.x+1),(Expanded?484:620)/(extent.y+1)));
        }

        void ProjectSurvey()
        {
            if(!survey)return;
            survey.enabled=CavePage;
            if(!survey.enabled) return;
            if(newInk){karst.Apply(false);newInk=false;}
            Vector2 pos=(MapPoint(0,rows*Pitch*.5f-grotto.PassageLength)-center)*Scale;
            float unit=Pitch*Scale/vis.cellSize;
            Place(survey.rectTransform,pos.x,pos.y,Columns*unit,rows*unit);
        }

        void FocusCave()
        {
            if(!CavePage)return;
            Vector2 size=caveMax-caveMin;
            zoom=Clamp(Min(830/(size.x+2),438/(size.y+2))/fitScale,1,5);
            center=(caveMin+caveMax)*.5f;
            ProjectChart();
        }
    }
}
