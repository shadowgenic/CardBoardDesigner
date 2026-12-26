#if MURDER_BOARD
using System;
using System.Windows;
using System.Windows.Media;

namespace MurderBoard;

static class DesignCollection {
    public const int Start=23;
    public static readonly (string name,string color,string accent,int light,int font,int frame,int motif,int pattern,int heading)[] Themes={
        ("捜査資料","3A5263","D45B39",95,2,15,14,14,5),
        ("鑑識・指紋","16405C","8BEEE0",16,3,26,15,15,1),
        ("機密ファイル","332F30","FF6256",22,2,16,16,16,3),
        ("号外新聞","493B32","A78A5C",97,7,19,14,17,1),
        ("航空郵便","32638D","CE484A",96,0,18,17,14,4),
        ("怪盗の予告状","32255C","F6C55D",12,0,29,18,28,2),
        ("カジノ","125339","FFD57A",26,0,22,19,20,3),
        ("大正浪漫","8E2759","FFDB98",89,6,25,20,21,2),
        ("昭和喫茶","8B492C","FFE895",87,0,30,28,22,3),
        ("和風怪談","263544","E35E46",8,7,24,21,23,4),
        ("陰陽道","39366B","FFDC95",89,0,27,22,24,1),
        ("学園","226354","EFEAC1",28,4,15,23,15,1),
        ("病院・カルテ","276C81","25A39B",98,2,26,24,16,5),
        ("実験室","123E50","75F2BF",24,1,28,25,25,1),
        ("豪華客船","17325B","FEDC95",18,0,22,26,26,3),
        ("寝台列車","5C2437","F3D297",31,6,23,27,22,3),
        ("洋館の鍵","562F41","F6D193",15,0,29,28,27,1),
        ("仮面舞踏会","692147","F2B95B",19,0,31,29,28,2),
        ("結婚式","BF7583","B29448",99,0,21,20,27,4),
        ("植物標本","527251","AD823E",96,0,19,30,29,5),
        ("錬金術","423472","F8B85D",16,0,27,25,24,1),
        ("海賊の古地図","8B5736","CA863F",82,7,32,26,23,4),
        ("宇宙船","243C6A","91CAFF",10,8,28,31,30,3),
        ("サイバー捜査","06304E","27F6DC",12,3,26,15,31,1),
        ("終末世界","584936","F2AE43",25,3,16,24,18,5),
        ("VTuber","794FD2","6AFFF4",68,2,36,32,60,2),
        ("ゲーミング","272253","80FF43",9,2,34,33,61,3),
        ("セクシー","871136","F4B79C",16,0,21,34,34,4),
        ("えっち","F04688","FFABD6",91,1,37,35,35,2),
        ("ネコ","905578","F7CFAD",94,4,38,38,38,2),
        ("犬","A76633","FFDF93",94,4,20,39,39,1),
        ("動物","467950","F5BF55",84,4,24,40,40,3),
        ("牧場","4D9362","FFF4B8",91,4,25,41,59,4),
        ("山","345A79","E2EAF0",33,1,29,42,56,4),
        ("森","205944","C2D986",22,0,24,43,57,1),
        ("山荘","723F32","FFC584",74,6,23,44,58,3),
        ("月うさぎ","595498","FCE39B",28,0,32,45,45,4),
        ("天使","7CAAD5","D3A846",98,0,13,46,46,4),
        ("教会","37418C","F8DA90",26,6,11,47,47,1),
        ("地獄・悪魔","620E20","FF633D",9,7,31,48,48,3),
        ("地獄・儀式","402036","DC985E",14,0,27,49,49,1),
        ("サッカー","127942","F7FFF1",38,2,15,50,50,4),
        ("ロッソネロ","C3162E","FFFFFF",51,2,34,50,51,3),
        ("野球","245694","F45D52",95,2,19,52,52,1),
        ("バスケットボール","B64A18","FFCF82",34,2,26,53,53,3),
        ("遊園地","DF6D6A","FCDB84",93,4,18,54,54,2),
        ("音楽ライブ","5A209B","FF61DD",13,2,36,55,55,3)
    };
    public static readonly (string name,int[] ids)[] Groups={
        ("捜査・資料",new[]{14,23,24,25,26,27,35,36}),
        ("舞台・日常",new[]{34,31,37,38,39,40,41,28,29}),
        ("幻想・魔法",new[]{0,1,18,43,6,10,15,3,19}),
        ("和風・歴史",new[]{4,30,32,33,8,16,44}),
        ("自然・天体",new[]{56,57,58,12,42,9,17,13}),
        ("動物・牧場",new[]{52,53,54,55,59}),
        ("神聖・地獄",new[]{60,61,62,63}),
        ("スポーツ",new[]{64,65,66,67,68,69}),
        ("配信・ポップ",new[]{48,49,7,22,5,50,51}),
        ("近未来・怪異",new[]{2,45,46,47,21}),
        ("シンプル・装飾",new[]{20,11})
    };
}

sealed partial class CardArt {
    // Paths are in a common 40-unit cell so the same marks work at the rim
    // and as independently rotated, repeated particles.
    static readonly string[] Marks={
        "M-12,7 L2,-13 C11,-26 24,-15 15,-3 L2,15 C-6,25 -20,16 -12,5 L1,-12 C6,-18 13,-13 9,-7 L-3,9",
        "M-17,0 C-16,-23 17,-24 17,-1 M-16,9 C-9,3 -18,-10 -2,-12 C16,-13 15,8 9,15 M-12,14 C-3,6 -12,-7 0,-7 C12,-6 8,12 3,18 M-6,17 Q1,11 0,-1 M4,1 Q5,12 -1,19",
        "M-15,-3 H15 V16 H-15 Z M-10,-3 V-10 A10,10 0 0 1 10,-10 V-3 M0,3 V11 M-2,5 H2",
        "M-19,-13 H19 V13 H-19 Z M-19,-13 L0,3 19,-13 M-19,13 L-5,-1 M19,13 L5,-1",
        "M-19,10 Q0,19 19,10 L12,10 15,-14 Q0,-19 -15,-14 L-12,10 Z M-12,4 Q0,9 12,4 M-12,10 Q0,14 12,10",
        "M0,-19 C-6,-9 -23,-3 -14,8 Q-8,14 -2,6 L-6,17 H6 L2,6 Q8,14 14,8 C23,-3 6,-9 0,-19 Z",
        "M0,-2 Q-10,-10 -3,-18 L0,-15 3,-18 Q10,-10 0,-2 Z",
        "M-6,-17 H6 V-13 C17,-8 17,9 6,13 H-6 C-17,9 -17,-8 -6,-13 Z M-6,-13 H6 M-12,-6 H12 M-13,0 H13 M-12,6 H12 M0,13 V20",
        "M-19,-14 Q0,-9 19,-14 L15,-9 H-15 Z M-16,-2 H16 M-9,-9 L-11,17 M9,-9 L11,17 M0,-9 V-2",
        "M-20,-5 L0,-15 20,-5 0,5 Z M-12,0 V9 Q0,17 12,9 V0 M18,-4 V11",
        "M-20,1 H-11 L-7,-7 -3,13 3,-16 7,6 11,1 H20",
        "M-7,-17 H7 M-4,-17 V-5 L-16,14 Q-16,17 -13,17 H13 Q16,17 16,14 L4,-5 V-17 M-10,4 Q-5,1 0,4 T10,4 M-3,10 H0 M3,8 H5",
        "M0,-19 L5,-4 19,0 5,4 0,19 -5,4 -19,0 -5,-4 Z M0,-19 V19 M-19,0 H19 M-12,-8 A15,15 0 0 1 -8,-12 M8,12 A15,15 0 0 1 12,8",
        "M-9,6 L-16,17 M9,6 L16,17 M-13,13 H13 M-10,8 H10 M-14,-12 Q0,-21 14,-12 V5 H-14 Z M-10,-9 H10 V-2 H-10 Z M-10,2 H-6 M6,2 H10",
        "M-3,-4 A9,9 0 1 1 3,2 L-12,17 -17,12 -13,8 -10,11 -7,8 -10,5 Z M6,-8 A3,3 0 1 1 12,-8 A3,3 0 1 1 6,-8",
        "M-19,-12 Q-6,-7 0,-3 Q6,-7 19,-12 Q18,14 6,10 L0,5 -6,10 Q-18,14 -19,-12 Z M-14,-4 Q-5,-4 -4,3 Q-12,4 -14,-4 M14,-4 Q5,-4 4,3 Q12,4 14,-4",
        "M-11,11 Q-20,-9 14,-17 Q19,15 -11,11 L-17,18 M-11,11 L10,-12 M-6,5 L-7,-5 M-1,0 L9,0 M4,-6 V-12",
        "M-12,-12 H12 V12 H-12 Z M-6,-6 H6 V6 H-6 Z M-6,-19 V-12 M0,-19 V-12 M6,-19 V-12",
        "M-7,-11 A7,7 0 0 1 7,-11 V-2 A7,7 0 0 1 -7,-2 Z M-13,-4 A13,13 0 0 0 13,-4 M0,9 V17 M-7,17 H7 M-7,-9 H-2 M-7,-4 H-2",
        "M-10,-10 H10 Q17,-10 19,9 Q17,16 9,6 H-9 Q-17,16 -19,9 Q-17,-10 -10,-10 Z M-13,-2 H-5 M-9,-6 V2 M6,0 H9 M10,-4 H13",
        "M0,0 Q-22,-23 -17,-1 Q-15,6 0,0 Q22,-23 17,-1 Q15,6 0,0 M-3,0 L-13,15 -7,12 -4,17 0,1 4,17 7,12 13,15 3,0",
        "M-8,-1 C-14,-9 -17,-12 -10,-16 C-4,-20 4,-12 10,-16 M-8,-1 C-22,11 -6,24 4,14 C11,7 4,-5 -8,-1 Z M-12,6 Q-10,2 -7,2 M6,-14 C-4,-22 8,-22 9,-18 C15,-22 20,-16 10,-10 Z",
        "M0,17 C-35,-6 -8,-26 0,-10 C8,-26 35,-6 0,17 Z",
        "M-9,10 V-12 L12,-17 V6 M-9,-6 L12,-11 M-9,10 A5,4 0 1 1 -19,10 A5,4 0 1 1 -9,10 M12,6 A5,4 0 1 1 2,6 A5,4 0 1 1 12,6",
        "M-16,-5 L-15,-18 -6,-12 Q0,-14 6,-12 L15,-18 16,-5 C24,22 -24,22 -16,-5 Z M-9,-2 V2 M9,-2 V2 M-4,4 Q-2,8 0,4 Q2,8 4,4 M-20,2 L-12,4 M20,2 L12,4",
        "M-11,7 C-12,20 12,20 11,7 L13,-8 Q0,-20 -13,-8 Z M-12,-10 Q-25,2 -12,8 M12,-10 Q25,2 12,8 M-6,-3 V0 M6,-3 V0 M-3,5 H3 L0,8 Z M0,8 V13",
        "M-11,14 Q-18,8 -6,1 Q0,-9 6,1 Q18,8 11,14 Q0,9 -11,14 Z M-13,-8 A3,4 0 1 1 -14,-8 Z M-5,-15 A3,4 0 1 1 -6,-15 Z M6,-15 A3,4 0 1 1 5,-15 Z M15,-8 A3,4 0 1 1 14,-8 Z",
        "M-14,-5 L-9,-14 H9 L14,-5 V6 Q0,22 -14,6 Z M-12,-9 Q-21,-5 -19,-15 Z M12,-9 Q21,-5 19,-15 Z M-6,-5 V-3 M6,-5 V-3 M-12,8 Q0,-6 12,8 M-5,7 V9 M5,7 V9",
        "M-19,13 L-4,-14 4,0 10,-8 19,13 Z M-10,-3 L-5,0 -2,-4 2,-2 M4,0 L-3,13",
        "M0,-19 L-10,-5 H-6 L-14,4 H-8 L-17,13 H17 L8,4 H14 L6,-5 H10 Z M0,13 V19",
        "M-19,0 L0,-17 19,0 M-14,-4 V15 H14 V-4 M-5,15 V3 H5 V15 M8,-10 V-16 H13 V-5",
        "M-9,-3 C-25,-24 -7,-27 -4,-5 H4 C7,-27 25,-24 9,-3 C26,22 -26,22 -9,-3 Z M-6,4 V7 M6,4 V7 M-2,10 H2",
        "M0,10 Q-3,-9 -20,-7 Q-18,9 0,10 Q3,-9 20,-7 Q18,9 0,10 M-18,0 L-7,5 M18,0 L7,5 M-10,-13 A10,3 0 1 1 10,-13 A10,3 0 1 1 -10,-13",
        "M0,-19 V-8 M-5,-15 H5 M-12,5 L0,-8 12,5 V16 H-12 Z M-4,16 V8 Q0,0 4,8 V16 M-18,0 V16 H18 V0",
        "M-12,-4 Q-20,-7 -16,-18 Q-10,-7 -3,-9 H3 Q10,-7 16,-18 Q20,-7 12,-4 L15,4 0,17 -15,4 Z M-9,-2 L-3,2 M9,-2 L3,2 M-4,8 H4",
        "M-5,-4 H5 V12 H-5 Z M0,-8 Q-8,-10 1,-19 Q0,-14 4,-12 Q6,-8 0,-8 M-17,-7 V7 H17 V-7 M-10,16 H10 M0,12 V16 M-13,-5 V3 M13,-5 V3",
        "M0,-18 A18,18 0 1 1 -.1,-18 Z M0,-8 L8,-2 5,7 -5,7 -8,-2 Z M0,-8 V-15 L-6,-17 M0,-15 L6,-17 M8,-2 L17,-5 M-8,-2 L-17,-5 M5,7 L10,15 M-5,7 L-10,15",
        "M-17,0 Q-12,-15 0,-18 Q12,-15 17,0 Q12,15 0,18 Q-12,15 -17,0 Z M-10,0 H10 M-6,-5 V5 M0,-6 V6 M6,-5 V5",
        "M0,-18 A18,18 0 1 1 -.1,-18 Z M-13,-12 Q1,0 -13,12 M13,-12 Q-1,0 13,12 M-11,-4 L-6,-6 M6,6 L11,4 M-11,4 L-6,6 M6,-6 L11,-4",
        "M0,-18 A18,18 0 1 1 -.1,-18 Z M0,-18 V18 M-18,0 H18 M-13,-12 Q1,0 -13,12 M13,-12 Q-1,0 13,12",
        "M0,-18 A15,15 0 1 1 -.1,-18 Z M0,-18 V-3 L-8,17 H8 L0,-3 M-15,-3 H15 M-10,-14 L11,7 M10,-14 L-11,7",
        "M-17,12 V-6 H-11 V12 Z M-3,12 V-16 H3 V12 Z M11,12 V-1 H17 V12 Z"
    };
    void Mark(int index,double x,double y,double r,Brush brush) {
        Move(x,y);Scale(r/20,r/20);
        void Draw()=>PathShape(Marks[index],null,brush,r<24?2.35:1.4);
        if(index==6 || index==17)Ring(index==6?5:4,0,0,_=>Draw());
        else Draw();
        Pop(2);
    }
    void CollectionMotif(Random random) {
        double z=d.rimScale*.01, a=16*z, start=30*z;
        void Place(double x,double y,double angle,double size) {
            Move(x,y);Turn(angle);
            Dot(0,0,size*1.29,mid,foil,1.6);
            if(Fine>.32)Dot(0,0,size*1.1,null,metal,.6);
            Mark(motif-14,0,0,size,glow);
            Pop(2);
        }
        Place(start,start,placement==5?random.Next(-35,36):0,a);
        if(placement==1)return;
        for(int side=0;side<2;side++) {
            if(placement==3-side)continue;
            double end=(side==0?w:h)/2;
            int n=(int)((end-start-12)*density/(65*z));
            for(int i=0;i<n;i++) {
                double x=start+(end-start)*(i+1)/(n+.55);
                double y=(placement==5?random.Next(14,48):17)*z;
                Place(side==0?x:y,side==0?y:x,placement==5?random.Next(360):side*90,a*.57);
            }
        }
    }
    void CollectionFrame(Random random) {
        for(int side=0;side<2;side++) {
            if(side==1)g.PushTransform(new MatrixTransform(0,1,1,0,0,0));
            double span=(side==0?w:h)/2;
            Scale(1,d.rimScale*.01);
            void Rail(double y,double t,Brush b)=>Line(b,t,0,y,span,y);
            Rail(12,24,mid);Rail(2,1,metal);Rail(24,2,foil);
            int n=Math.Max(2,(int)Math.Round(span/(48-23*Fine)));
            double p=span/n;
            for(int i=0;i<n;i++) {
                Move(i*p,0);Scale(p/36,1);
                switch(frame) {
                    case 15:Line(metal,1,1,8,25,8);Line(glow,2,1,15,14,15);Dot(31,12,2,metal);break;
                    case 16:g.DrawGeometry(metal,null,Polygon(0,4,17,4,30,22,13,22));break;
                    case 17:for(int j=0;j<3;j++)g.DrawRoundedRectangle(glow,null,new Rect(j*12,8,8,9),2,2);break;
                    case 18:g.DrawGeometry(glow,null,Polygon(0,4,18,4,31,22,13,22));g.DrawGeometry(metal,null,Polygon(0,4,9,4,22,22,13,22));break;
                    case 19:for(int j=0;j<4;j++)Dot(4+j*9,12,2.4,glow);break;
                    case 20:Line(metal,1,0,12,27,12);Dot(31,12,3,null,glow);break;
                    case 21:for(int j=0;j<3;j++)Dot(18,22,11-j*3,null,metal,1.1);Dot(18,33,2,detail);break;
                    case 22:for(int j=0;j<2;j++)g.DrawRoundedRectangle(null,Stroke(j==0?metal:glow,2),new Rect(j*18,7,24,11),6,6);break;
                    case 23:for(int j=0;j<3;j++)Line(metal,3,j*12,5,j*12,20);Line(glow,1,0,9,36,9);Line(glow,1,0,16,36,16);break;
                    case 24:Line(metal,6,0,12,31,12);Line(glow,1,0,11,29,11);Line(metal,2,31,6,31,18);break;
                    case 25:PathShape("M0,12 L9,4 27,20 36,12 M0,12 L9,20 27,4 36,12",null,metal,2);break;
                    case 26:for(int j=0;j<6;j++)Line(metal,j==0?2:1,j*6,6,j*6,j==0?20:12);break;
                    case 27:PathShape("M0,5 C18,5 18,20 36,20 M0,20 C18,20 18,5 36,5",null,foil,2);Gem(18,12,4,glow);break;
                    case 28:PathShape("M0,18 H9 L18,8 H36 M0,8 H6 M29,18 H36",null,metal,2);Dot(24,18,2,glow);break;
                    case 29:PathShape("M0,21 Q18,-12 36,21 M5,21 Q18,1 31,21",null,foil,1.5);Gem(18,17,5,glow);break;
                    case 30:for(int j=0;j<2;j++)g.DrawGeometry(j==0?metal:glow,null,Polygon(j*18,12,9+j*18,4,18+j*18,12,9+j*18,20));break;
                    case 31:for(int j=0;j<=6;j++)Line(j%2==0?metal:glow,1,18,22,j*6,4+Math.Abs(j-3)*2);break;
                    case 32:for(int j=0;j<3;j++)Curve(metal,1.4,0,18-j*5,18,4-j*5,36,18-j*5);break;
                    case 33:Mark(18,18,12,10,glow);break;
                    case 34:PathShape("M0,4 L12,12 0,20 M12,4 L24,12 12,20 M24,4 L36,12 24,20",null,metal,3);break;
                    case 35:Mark(22,18,13,10,glow);Dot(1,12,2,metal);break;
                    case 36:for(int j=0;j<9;j++)Line(j%2==0?metal:glow,2,j*4,12-j%5*2,j*4,12+j%5*2);break;
                    case 37:Mark(20,18,12,11,glow);break;
                    case 38:for(int j=0;j<4;j++)Dot(5+9*j,12,4,foil);break;
                }
                Pop(2);
            }
            Pop(side+1);
        }
    }
    // Continuous silhouettes span the whole bottom edge. Keep the writing area calm.
    void Panorama() {
        var random=new Random(d.seed);
        double edge=h-22;
        g.PushOpacity(Math.Min(1,d.strength/32d));
        if(pattern>=60) {
            int total=(int)(w/(16-8*density));
            for(int i=0;i<total;i++) {
                double x=w*i/total,t=2*Math.PI*i/total;
                double peak=15+Math.Pow(Math.Cos(t*2.5),2)*(28+random.Next(57));
                if(pattern==60) {
                    Line(i%3==0?glow:metal,4,x,edge,x,edge-peak);
                    if(i%7==0)Mark(23,x,edge-peak-18,11,detail);
                    else if(i%4==0)Star(x,edge-peak-15,6,detail);
                } else {
                    Move(x,edge);Scale(1,peak/90);
                    PathShape("M-4,0 L26,-90 32,-90 2,0Z",i%3==0?glow:metal);
                    Pop(2);
                }
            }
            Dot(w*.5,edge-59,40,mid,glow,2);
            Mark(pattern==60?18:19,w*.5,edge-59,32,glow);
        } else {
            Dot(w*.76,edge-118,35,Wash(gold,.48));
            for(int layer=0;layer<2;layer++) {
                var range=Solid(Mix(paper,LightPaper?main:gold,layer==0?.26:.46));
                int count=(int)(w/115);
                for(int j=-1;j<=count;j++){
                    double x=w*j/count+random.Next(90),y=edge-random.Next(60,151)+layer*35;
                    if(pattern==59) {
                        g.DrawEllipse(range,null,new Point(x,edge+77),250,random.Next(123,160)-layer*25);
                        continue;
                    }
                    g.DrawGeometry(range,null,Polygon(x-147,edge+10,x,y,x+138,edge+10));
                    if(pattern==56 && layer==0)g.DrawGeometry(glow,null,Polygon(x,y,x+31,y+29,x+7,y+20,x-5,y+31,x-8,y+19,x-29,y+26));
                }
            }
            if(pattern==59) {
                for(double x=15;x<w;x+=54)Line(mid,7,x,edge,x,edge-56);
                for(int j=0;j<2;j++)Line(mid,5,0,edge-17-j*24,w,edge-17-j*24);
                Move(w*.7,edge-42);Scale(1.35,1.35);
                PathShape("M-54,0 V-41 L-37,-65 0,-80 37,-65 54,-41 V0 Z",mid,glow,2);
                PathShape("M-18,0 V-36 H18 V0 M-18,-36 L18,0 M-18,0 L18,-36 M-6,-48 V-60 H6 V-48 Z",null,glow,2);
                Pop(2);
            } else {
                for(double x=10;x<w;x+=random.Next(9,25)) {
                    double y=(pattern==56?45:115)*(.32+.68*random.NextDouble());
                    Move(x,edge);Scale(y/100,y/100);
                    PathShape("M-4,0 V-12 H-28 L-10,-42 H-21 L-8,-66 H-15 L0,-100 15,-66 H8 L21,-42 H10 L28,-12 H4 V0Z",mid);
                    Pop(2);
                }
                if(pattern==58) {
                    Move(w*.72,edge-2);
                    PathShape("M-69,0 V-54 L-31,-98 H33 L72,-54 V0 Z",dark,metal,2);
                    PathShape("M-82,-50 L-31,-104 H40 L82,-50 H14 L-31,-97 -74,-50Z",glow);
                    PathShape("M-44,0 V-31 H-21 V0 M-40,-48 V-65 H-23 V-48 Z M22,-21 V-39 H35 V-21 Z M42,-21 V-39 H55 V-21 Z",Solid(Hex("FFD590")));
                    Pop();
                }
            }
        }
        Pop();
    }
    void CollectionPattern(Random random,bool full=false) {
        if(pattern==50 || pattern==51) {
            double band=w/(pattern==50?12:10);
            for(int i=0;i<6;i+=2)g.DrawRectangle(pattern==50?glow:Solid(Colors.Black),null,new Rect(i*band,0,band,h/2));
            if(pattern==50){
                g.DrawRectangle(null,Stroke(glow,3),new Rect(35,35,w-70,h-70));
                Dot(w/2,h/2,72,null,glow,3);Line(glow,3,w/2,35,w/2,h/2);
                g.DrawRectangle(null,Stroke(glow,3),new Rect(35,h/2-100,85,200));
            }
            return;
        }
        double step=(76-36*density)*(1.2-.48*Fine);
        double width=full?w:w/2,height=full?h:h/2;
        for(int j=0;j*step<height+step;j++)for(int i=0;i*step<width+step;i++) {
            Move(i*step,j*step);Scale(step/40,step/40);
            void Trace(string path,double width=1)=>PathShape(path,null,detail,width);
            switch(pattern) {
                case 14:Line(detail,1,0,0,40,0);if(i==1)Line(detail,2,0,0,0,40);break;
                case 15:for(int a=0;a<2;a++)for(int b=0;b<2;b++)Dot(10+a*20,10+b*20,1.6,detail);break;
                case 16:Trace("M0,40 V0 H40 M20,0 V40 M0,20 H40");Trace("M0,5 V0 H5",3);break;
                case 17:for(int k=0;k<7;k++)Line(detail,1.4,2,4+k*5,random.Next(21,38),4+k*5);Line(detail,.7,0,0,0,40);break;
                case 18:for(int k=0;k<7;k++){double a=random.Next(40),b=random.Next(40);Line(detail,1,a,b,a+random.Next(-10,11),b+random.Next(2,20));}break;
                case 19:Trace("M0,20 L20,0 40,20 20,40 Z M10,20 L20,10 30,20 20,30 Z");Gem(20,20,6,detail);break;
                case 20:Mark((i+j)%2==0?5:12,20,20,13,detail);break;
                case 21:Trace("M0,0 H40 V40 H0 Z M0,0 L40,40 M40,0 L0,40 M20,0 V40 M0,20 H40 M0,20 L20,0 40,20 20,40 Z");break;
                case 22:Trace("M8,0 V40 M0,8 H40",5);Trace("M15,0 V40 M0,15 H40 M31,0 V40 M0,31 H40");break;
                case 23:for(int k=0;k<4;k++){Move(0,k*10);Trace("M0,0 C12,-14 28,14 40,0");Pop();}break;
                case 24:Dot(20,20,19,null,detail);Trace("M20,1 L37,30 H3 Z M20,39 L3,10 H37 Z");Dot(20,20,6,null,detail);break;
                case 25:Trace("M0,7 L10,0 20,7 V20 L10,27 0,20 Z M20,7 L30,0 40,7 M20,20 L30,27 40,20 M10,27 V40 M30,27 V40");break;
                case 26:for(int k=0;k<3;k++){Move(0,k*13);Trace("M0,0 Q10,-10 20,0 T40,0",1.8);Pop();}break;
                case 27:Trace("M0,0 Q40,0 40,40 Q0,40 0,0 M40,0 Q0,0 0,40 Q40,40 40,0");Dot(20,20,4,detail);break;
                case 28:Trace("M0,0 L20,20 40,0 M0,20 L20,40 40,20 M0,7 L20,27 40,7",1.6);break;
                case 29:Mark(16,10,12,11,detail);Turn(180,30,30);Mark(16,30,30,10,detail);Pop();break;
                case 30:Dot(20,20,2,detail);for(int k=0;k<5;k++)Dot(random.Next(40),random.Next(40),random.NextDouble()+.5,detail);if(random.Next(4)==0)Line(detail,1,20,20,60,20);break;
                case 31:Trace("M0,10 H12 L22,20 V40 M22,0 V9 M40,10 H30 V30 H40 M0,30 H10");Dot(22,9,2,detail);Dot(10,30,2,detail);break;
                case 32:Mark(23,10,12,9,detail);Star(32,31,7,detail);break;
                case 33:Trace("M0,0 H12 V12 H0 Z M20,20 H35 V35 H20 Z",2);Trace("M20,6 H34 M27,0 V13 M1,21 L13,33 M13,21 L1,33",3);break;
                case 34:Trace("M0,0 L40,40 M0,40 L40,0",2);Mark(20,20,20,14,dark);break;
                case 35:Turn((i+j)%2==0?-22:22,20,20);Mark((i+j)%2==0?21:22,20,20,14,Solid(main));Pop();break;
                case 36:Trace("M0,10 H40 M0,15 H40 M0,20 H40 M0,25 H40 M0,30 H40");Mark(23,20,20,12,detail);break;
                case 38:Mark(24,20,20,13,detail);break;
                case 39:Trace("M9,14 C-4,10 0,25 8,23 C6,35 18,35 15,26 L31,17 C42,21 42,8 34,10 C34,1 23,3 25,12 Z",1.6);break;
                case 40:Turn((i+j)%2==0?-24:24,20,20);Mark(26,20,20,13,detail);Pop();break;
                case 41:Trace("M0,30 H40 M10,30 V15 H15 V30 M0,20 H40 M25,30 L31,19 M25,30 L23,23",1.5);break;
                case 42:Trace("M0,32 L16,7 33,32 M25,20 L33,11 40,21 M10,16 L16,18 20,14");break;
                case 43:Mark(29,9,12,10,detail);Mark(29,29,28,14,detail);break;
                case 44:Trace("M0,0 H40 M0,13 H40 M0,26 H40 M10,0 V13 M30,13 V26 M0,26 V40");break;
                case 45:Trace("M23,7 A14,14 0 1 0 33,30 Q10,29 23,7",2);Star(31,10,5,detail);break;
                case 46:Mark(32,20,20,16,detail);break;
                case 47:Trace("M0,40 V20 Q0,10 20,0 Q40,10 40,20 V40 M8,40 V20 Q8,15 20,8 Q32,15 32,20 V40 M20,8 V40");break;
                case 48:Trace("M20,38 Q1,31 15,12 Q15,20 19,21 Q28,9 23,1 Q45,26 20,38 Z M20,38 Q14,33 24,24 Q29,31 20,38");break;
                case 49:Dot(20,20,19,null,detail);Trace("M20,37 L10,6 36,24 4,24 30,6 Z",1.4);break;
                case 52:Trace("M0,20 C10,5 30,35 40,20 M3,13 L10,21 M13,14 L17,23 M23,18 L26,28 M31,18 L37,26");break;
                case 53:Trace("M0,0 Q20,8 40,0 M0,20 H40 M0,40 Q20,32 40,40 M20,0 V40",2);break;
                case 54:Trace("M0,6 H40 L30,25 20,6 10,25 Z",2);break;
                case 55:for(int k=0;k<6;k++)Line(detail,4,k*7,38,k*7,random.Next(3,34));break;
                case 37:Star(12,12,11,detail);Gem(31,31,8,detail);Dot(13,30,2,detail);break;
            }
            Pop(2);
        }
    }
}
#endif
