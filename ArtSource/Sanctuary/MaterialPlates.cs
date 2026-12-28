// Compile with System.Drawing in Windows PowerShell using Add-Type, then call MaterialPlates.Paint from project root.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
public static class MaterialPlates
{
 static Graphics g;
 static Random rng=new Random(6327);
 static Color C(string c){return ColorTranslator.FromHtml("#"+c);}
 static void Fill(string c,params int[] v)
 {
  var points=new Point[v.Length/2];for(int i=0;i<points.Length;i++)points[i]=new Point(v[2*i],v[2*i+1]);
  using(var b=new SolidBrush(C(c)))g.FillPolygon(b,points);
 }
 static void Dot(string c,int x,int y,int r)
 {using(var b=new SolidBrush(C(c)))g.FillEllipse(b,x-r,y-r,r*2,r*2);}
 static void Line(string c,float width,params int[] v)
 {
  using(var pen=new Pen(C(c),width)){pen.LineJoin=LineJoin.Round;for(int i=0;i<v.Length-2;i+=2)g.DrawLine(pen,v[i],v[i+1],v[i+2],v[i+3]);}
 }
 const string ink="080f17",cream="fff3cc";
 static void Chip(int x,int y,int angle,float scale,string c)
 {
  var a=c.Split(' ');var s=g.Save();g.TranslateTransform(x,y);g.RotateTransform(angle);g.ScaleTransform(scale,scale);
  Fill(ink,-23,-16,17,-16,19,-11,24,-7,24,15,-23,15,-23,2,-19,-2);
  Fill(a[0],-19,-12,15,-12,21,-5,21,11,-20,11,-16,2);
  Fill(a[1],-20,-12,14,-12,10,-6,18,1,-12,4,-17,-3);
  Fill(a[2],-20,-12,15,-12,9,-8,-5,-8,-12,-5);
  Line(a[2],1,-15,3,0,0);Line(ink,2,7,-10,3,-7,4,-4);
  Fill(a[2],14,5,21,-4,19,7);
  g.Restore(s);
 }
 static void Jewel(int x,int y,int angle,float scale,string c)
 {
  var s=g.Save();g.TranslateTransform(x,y);g.RotateTransform(angle);g.ScaleTransform(scale,scale);
  var a=c.Split(' ');
  Fill(ink,-18,-17,-4,-41,15,-26,19,14,7,34,-15,31);
  Fill(a[0],-14,-16,-4,-36,11,-25,15,14,5,30,-12,27);
  Fill(a[1],-14,-16,-4,-36,5,-12,3,25,-9,17);
  Fill(a[2],-14,-16,-4,-36,11,-25,6,-13);
  Fill(cream,-14,-16,-4,-36,-6,-22);
  Fill(a[2],-14,-16,-8,-14,-10,14,-12,20);
  Fill(a[2],4,-11,9,-17,7,13,3,25);
  Line(cream,1.6f,-14,-16,4,-12,10,-23);
  Fill(a[1],-8,25,3,12,14,8,6,29);g.Restore(s);
 }
 static void Heap(string low,string mid,string light)
 {
  Fill(ink,4,71,13,56,29,47,33,35,51,23,61,36,76,42,80,56,93,60,95,74,62,83,23,80);
  Fill(low,9,68,19,55,34,45,50,27,73,45,87,64,89,71,52,79,21,76);
  Fill(mid,13,66,38,37,50,27,68,43,55,68,29,64);
  Fill(light,22,55,50,27,58,42,48,41,42,51,35,48);
  for(int i=0;i<110;i++){
   int h=rng.Next(39,80),w=(h-22)*4/5;
   Dot(i%3==0?light:i%3==1?low:mid,50+rng.Next(-w,w),h,rng.Next(1,3));
  }
 }
 static void Star(int x,int y,int r)
 {Fill(cream,x-r,y,x-2,y-2,x,y-r-2,x+2,y-2,x+r,y,x+2,y+2,x,y+r+2,x-2,y+2);}
 public static void Paint()
 {
  using(var bmp=new Bitmap(768,576))using(g=Graphics.FromImage(bmp)){
   g.SmoothingMode=SmoothingMode.AntiAlias;
   g.ScaleTransform(1.92f,1.92f);
   for(int i=0;i<12;i++){
    var s=g.Save();g.TranslateTransform(i%4*100,i/4*100);
    switch(i){
     case 0:
     string metal="573527 a1704f e2bc85";
     Chip(45,33,-28,1.1f,metal);Chip(68,55,66,1.16f,"443a35 957561 c9ae8d");Chip(31,64,13,1.08f,metal);
     Dot(ink,23,63,4);Dot("e9d097",22,61,2);break;
     case 1:
     string coal="141523 333847 777e8c";
     Chip(33,48,54,1.28f,coal);Chip(61,42,-64,1.27f,coal);Chip(53,68,-27,1.36f,coal);Line("d77c44",2,47,59,54,62,51,67);break;
     case 2:
     Fill(ink,7,49,55,19,82,24,94,47,92,56,46,82,6,68);
     Fill("354550",11,49,57,23,80,28,90,53,46,78,11,65);
     Fill("8caaba",13,48,56,23,78,28,41,58);Fill("5f7480",13,48,41,58,46,76,10,64);
     Line("e1f6f5",3,13,48,41,57,78,28);Line("a9cedc",2,41,57,46,74);
     Fill("c4dbdf",29,38,41,32,52,42,43,51);Star(66,38,6);break;
     case 3:
     Chip(49,49,-39,1.62f,"4f4841 908d7d d6cdaf");
     Line("583726",7,34,39,57,68);Line("cc9256",2,32,38,56,69);
     Line("36251a",6,44,32,66,59);Line("efc974",2,43,32,65,59);break;
     case 4:case 5:
     string crystal=i==4?"983025 ef6124 ffc54e":"225b8b 44b4d7 c7ffff";
     Jewel(30,56,-34,.82f,crystal); Jewel(66,59,43,.77f,crystal); Jewel(49,45,9,1,crystal);Star(43,32,7);break;
     case 6:
     Fill(ink,10,53,26,19,57,10,85,31,90,63,58,90,22,77);
     Fill("621225",15,50,30,21,57,15,81,34,86,61,57,85,25,75);
     Fill("d5323c",15,50,30,21,57,15,71,42,51,67,29,61);Fill("ff7e65",30,21,54,15,46,32,15,50);
     Fill("9c2333",51,67,71,42,85,61,58,84);Line("ffb283",2,27,48,45,34,67,39);Star(38,33,8);break;
     case 7:
     Fill(ink,18,19,53,8,81,21,84,52,69,81,48,94,22,72,15,51);
     Fill("745332",22,22,54,13,78,25,78,54,65,77,48,89,26,68,19,49);
     Fill("283638",28,27,53,18,72,28,72,51,62,71,48,81,31,64,25,48);
     Line("eec985",3,23,22,53,13,77,24);Line("f2c068",5,36,34,63,34,36,55,48,66,64,49);Line(cream,3,50,25,49,69);break;
     case 8:Heap("494343","91827b","bca693");Line("ad6642",3,38,54,61,62);break;
     case 9:Heap("4b6269","899dad","dbfaff");Star(55,32,10);Star(25,51,7);Star(77,55,6);break;
     case 10:
     Fill(ink,19,72,14,52,38,21,28,8,57,18,70,36,85,27,81,62,61,86,33,89);
     Fill("154664",21,70,18,53,43,23,34,12,55,23,71,43,82,33,75,62,55,85,36,83);
     Fill("259b9d",26,64,26,47,48,23,64,44,54,59,75,44,62,74,42,81);
     Fill("7dffdb",45,76,33,53,52,36,48,64,63,53,55,70);
     Star(47,62,9);Dot("57d6dc",72,20,4);Dot("72fce2",23,29,3);break;
     case 11:
     Fill(ink,32,11,63,11,65,25,60,30,80,56,76,78,53,91,25,83,16,61,34,37);
     Fill("476047",39,20,57,20,57,41,75,57,71,74,54,85,29,78,21,61,39,38);
     Fill("91bd41",23,58,40,49,70,57,57,74,32,75);Fill("dbe65f",24,58,41,47,71,57,53,60);
     Chip(48,19,0,.7f,"55331c b48044 f4ce89");Line("aed9aa",3,39,29,36,41,24,59,30,70);
     Dot(cream,39,60,4);Dot(cream,49,68,2);break;
    }
    g.Restore(s);
   }
   bmp.Save("Assets/Resources/WorkshopPlates.png",ImageFormat.Png);
  }
 }
}