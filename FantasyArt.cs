#if MURDER_BOARD
using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MurderBoard;

sealed partial class CardArt {
    static LinearGradientBrush Silk(Color a,Color b,double angle=90) {
        var brush=new LinearGradientBrush(a,b,angle);
        brush.GradientStops.Add(new GradientStop(Mix(a,b,.8),.32));
        brush.GradientStops.Add(new GradientStop(Mix(b,Colors.White,.68),.48));
        brush.GradientStops.Add(new GradientStop(Mix(a,b,.25),.6));
        return brush;
    }
    void Surface(Geometry outer) {
        double shade=d.shade/100d;
        Color low=Mix(paper,Colors.Black,shade*.89),high=Mix(paper,Colors.White,shade*.38);
        // Standard keeps the baked-in lighting of older textures. An explicit
        // gradient takes over the lighting without changing the grain or mist.
        var ramp=d.ramp;
        bool custom=ramp.kind>=3;
        int light=custom?ramp.kind-2:d.surface;
        double reach=custom?ramp.reach/75d:1;
        var focus=custom?new Point(ramp.x/100d,ramp.y/100d):new Point(.5,light==2?.19:light==6?.28:.45);
        var field=new RadialGradientBrush {Center=focus,GradientOrigin=focus,RadiusX=.65*reach,RadiusY=(light==2?1.03:.77)*reach};
        field.GradientStops.Add(new GradientStop(light==2?high:paper,0));
        field.GradientStops.Add(new GradientStop(Mix(paper,low,light==2?.28:.23),.5));
        field.GradientStops.Add(new GradientStop(low,1));
        Brush fill=field;
        if(light==4)fill=new RadialGradientBrush(high,Mix(low,Hex("985325"),.32)){
            Center=custom?focus:new Point(.5,.5),GradientOrigin=custom?focus:new Point(.5,.5),RadiusX=.72*reach,RadiusY=.74*reach};
        if(light is 3 or 5) {
            var linear=new LinearGradientBrush(light==3?Mix(paper,gold,.57):low,light==3?low:Mix(paper,gold,.32),
                custom?ramp.angle:light==3?75:32);
            if(custom) {
                var center=new Point(.5,.5);
                linear.StartPoint=focus+(linear.StartPoint-center)*reach;
                linear.EndPoint=focus+(linear.EndPoint-center)*reach;
            }
            fill=linear;
        }
        if(ramp.kind is 1 or 2) {
            var gradient=ramp.Brush(w,h);
            gradient.GradientStops.Add(new GradientStop(paper,0));
            gradient.GradientStops.Add(new GradientStop(gold,1));
            fill=gradient;
        }
        g.DrawGeometry(fill,null,outer);
        if(d.surface==4 || d.surface==1)g.DrawGeometry(Grain(shine,d.surface==4?.14:.033),null,outer);
        if(d.surface==5 || d.surface==6) {
            var r=new Random(d.seed);
            int n=d.surface==6?1:10;
            for(int i=0;i<n;i++) {
                var center=d.surface==6?new Point(.72,.23):new Point(r.NextDouble(),r.NextDouble());
                var mist=new RadialGradientBrush(Color.FromArgb((byte)(d.surface==6?158:36),shine.R,shine.G,shine.B),Color.FromArgb(0,shine.R,shine.G,shine.B)){
                    Center=center,GradientOrigin=center,RadiusX=.22,RadiusY=d.surface==6?.31:.13};
                g.DrawGeometry(mist,null,outer);
            }
        }
    }
    ImageBrush Grain(Color tint,double strength) {
        const int n=127;
        var bytes=new byte[n*n*4];var r=new Random(d.seed);
        for(int i=0;i<bytes.Length;i+=4) {
            bytes[i]=tint.B;bytes[i+1]=tint.G;bytes[i+2]=tint.R;
            bytes[i+3]=(byte)(255*strength*Math.Pow(r.NextDouble(),3));
        }
        var tile=BitmapSource.Create(n,n,96,96,PixelFormats.Bgra32,null,bytes,4*n);
        return new ImageBrush(tile){TileMode=TileMode.Tile,ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,n*.8,n*.8)};
    }
    // Each edge is drawn in local coordinates, from one corner to its midpoint.
    void FantasyFrame(Random r) {
        var black=Mix(gold,Hex("0A0311"),.78);
        var baseColor=Mix(gold,black,.4);
        var silver=Mix(shine,Colors.White,.42);
        var trim=Silk(baseColor,silver,12);
        var fabric=new LinearGradientBrush(black,baseColor,23);
        var grain=Grain(shine,.13+.23*Fine);
        double thickness=d.rimScale/100d;
        for(int i=0;i<2;i++) {
            if(i==1)g.PushTransform(new MatrixTransform(0,1,1,0,0,0));
            double span=(i==0?w:h)/2;
            Scale(span/358,thickness);
            if(frame is 9 or 10) {
                bool drape=frame==10;
                const string wave="M0,0 H360 V61 C346,58 348,24 318,23 C292,22 284,51 258,44 C223,33 207,52 155,28 C133,18 124,10 108,23 C81,46 99,61 68,64 C42,66 48,88 0,85 Z";
                const string curtain="M0,0 H360 V39 Q340,25 324,45 C297,91 281,51 256,44 C231,73 168,89 119,48 C101,38 89,67 52,59 L0,83Z";
                string path=drape?curtain:wave;
                Scale(1,(.93+r.NextDouble()*.13)*(i==1?(drape?.78:1.04):1));
                Move(0,4);PathShape(path,Wash(black,.22),Wash(black,.18),4);Pop();
                PathShape(path,fabric);
                if(!drape)PathShape(path,grain);
                if(!drape) {
                    PathShape(wave,null,trim,3.1);
                    Move(0,3);PathShape(wave,null,Wash(shine,.6),.9);Pop();
                    PathShape("M358,60 C337,59 345,27 319,25 C304,24 303,43 314,37 C311,46 292,37 306,27 C335,10 348,45 358,60 M150,27 Q130,9 145,0 Q137,13 165,28 Q182,36 201,37 Q167,40 150,27",trim);
                    PathShape("M195,38 Q246,45 261,38 Q253,24 270,31 Q257,30 271,41 Q251,51 195,38",trim);
                    Gem(358,56,11,glow);Dot(328,42,4,glow);Dot(321,47,1.8,metal);
                } else {
                    PathShape("M85,0 Q162,71 231,46 Q192,96 133,53 C169,77 169,13 85,0 M176,0 C230,31 262,34 294,0 C292,57 270,77 246,61 Q270,64 275,31 Q216,58 176,0",Silk(black,gold,37));
                    PathShape("M89,0 C166,42 243,9 226,0 M223,25 Q208,60 189,67 M266,0 Q274,23 297,33",null,trim,2.2);
                    PathShape("M358,5 C336,8 329,34 308,19 Q325,37 345,18 Q324,55 309,43 Q335,54 351,21 C329,52 351,62 358,49 Q341,45 358,27",trim);
                    Dot(358,28,4,glow);
                }
                if(Fine>.48)for(int j=0;j<18*density;j++)Dot(124+j*8,11+14*Math.Sin(j*.24),1.1,trim);
                Pop();
            } else if(frame==11) {
                PathShape("M0,0 H360 V43 Q344,19 266,26 Q142,12 85,85 H0 Z",fabric,trim,2);
                for(int j=0;j<=4*Fine;j++)Curve(trim,1.7,74,80-j*5,138,-9,358,35-j*5);
                PathShape("M358,64 Q345,24 286,22 Q328,18 358,37 M358,58 L346,42 358,14Z",trim);
            } else if(frame==12) {
                int count=4+(int)(density*7);
                double pitch=358d/count;
                for(int j=0;j<count;j++){
                    double x=j*pitch,drop=25+r.Next(20);
                    g.DrawGeometry(Silk(black,gold,r.Next(180)),Stroke(glow,.8),Polygon(x,0,x+pitch,0,x+pitch,25,x+pitch/2,drop,x,25));
                    g.DrawGeometry(Wash(shine,.43),null,Polygon(x,0,x+pitch/2,drop,x,25));
                    if(Fine>.3)Line(glow,1,x+pitch,0,x+pitch/2,drop);
                }
            } else if(frame==13) {
                PathShape("M0,0 H360 V12 Q135,9 0,52Z",fabric,trim,1);
                int count=4+(int)(density*9);
                for(int j=0;j<count;j++) {
                    Move(22+291d*j/count,10);Scale(1,.9-j*.42/count);Feather(trim);Pop(2);
                }
            } else {
                g.DrawRectangle(fabric,null,new Rect(0,0,360,32));
                g.DrawRectangle(grain,null,new Rect(0,0,360,32));
                foreach(int k in new[]{3,7,23,29})Line(trim,k==7?3:1,0,k,358,k);
                for(int j=0;j<358;j+=16) {
                    Gem(j,16,4,foil);
                    if(Fine>.3)Dot(j+8,16,1.4,glow);
                }
            }
            Pop(i==0?1:2);
        }
        Scale(thickness,thickness);
        if(frame==9) {
            PathShape("M0,0 H114 Q53,-2 45,20 Q31,10 24,35 Q16,65 0,110Z",Silk(black,gold,30));
            PathShape("M0,98 Q7,73 23,64 Q-4,8 44,16 Q71,25 100,0 H0Z",new LinearGradientBrush(gold,black,115));
        }
        if(frame==10)PathShape("M0,96 Q18,71 7,34 Q41,45 95,0 H0Z",Silk(black,gold,36));
        Pop();
    }
    void Feather(Brush bright) {
        PathShape("M0,0 Q12,47 75,43 Q56,39 55,26 Q45,30 33,19 Q19,3 0,0",bright,shadow,.9);
        PathShape("M0,0 Q31,32 69,40",null,shadow,1.4);
        for(int j=0;j<8*Fine;j++)Line(shadow,.7,24+4*j,21+j*2.3,35+4*j,20+j*1.8);
    }
    void FantasyMotif(Random random) {
        var trim=Silk(Mix(gold,deep,.32),shine,35);
        double k=(.75+.36*random.NextDouble())*d.rimScale/100d;
        if(placement!=5) {
            Move(4,4);Scale(k,k);OrnateLeaf(motif,trim);Pop(2);
        }
        for(int side=0;side<2;side++) {
            if(placement==2+1-side)continue;
            if(side==1)g.PushTransform(new MatrixTransform(0,1,1,0,0,0));
            double span=(side==0?w:h)*.5;
            if(placement!=5) {
                Scale(k,k);
                PathShape("M23,72 C64,70 59,32 100,23 Q85,16 92,4 C64,34 98,6 65,39 Q50,63 23,72 M60,47 C52,19 80,15 72,34 C87,24 71,9 60,28 Q54,37 60,47",trim);
                if(Fine>.26)PathShape("M29,70 Q57,66 68,49 T122,18",null,glow,1);
                Pop();
            }
            if(placement!=1) {
                int count=(int)Math.Max(1,span/110*(1+density));
                for(int j=0;j<count;j++) {
                    double x=(j+.56)*span/count;
                    double scale=placement==5?.08+random.NextDouble()*.25:.2+.09*random.NextDouble();
                    Move(x,placement==5?random.Next(4,49):14);Turn(placement==5?random.Next(360):45);
                    Scale(scale,scale);OrnateLeaf(motif,trim);Pop(3);
                }
            }
            if(side==1)Pop();
        }
    }
    void OrnateLeaf(int kind,Brush trim) {
        switch(kind) {
            case 8:
                PathShape("M0,47 C10,40 0,14 23,13 C53,20 44,7 60,0 C53,30 20,5 15,30 Q19,17 37,23 C64,30 23,53 28,67 Q3,64 0,47",trim);
                PathShape("M18,48 C36,63 69,47 67,26 Q90,53 40,61 Q15,66 18,48 M26,67 C68,70 52,100 68,91 C60,109 49,97 50,85 Q47,74 26,67",glow);
                break;
            case 9:
                PathShape("M4,39 Q2,4 39,4 Q60,1 61,32 Q89,39 77,66 Q52,95 34,66 Q-4,79 4,39Z",mid,glow,3);
                Move(43,43);Turn(-45);
                PathShape("M0,31 C-5,9 -27,-21 0,-40 C27,-21 5,9 0,31 M-6,6 Q-25,-25 -36,-4 C-27,-12 -20,18 -6,6 M6,6 Q25,-25 36,-4 C27,-12 20,18 6,6",glow);
                Gem(0,14,8,trim);Pop(2);break;
            case 10:
                Move(32,32);
                Ring(6,0,0,i=>PathShape("M0,0 Q-15,-38 0,-54 Q22,-36 0,0",foil,shadow,1));
                for(int j=0;j<4+Fine*6;j++) {
                    Turn(j*137);double s=1-j*.078;Scale(s,s);
                    PathShape("M-20,17 C-70,-35 42,-45 25,-2 Q8,-17 -20,17",mid,trim,2.6);Pop(2);
                }
                Pop();break;
            case 11:
                for(int j=0;j<4;j++){Turn(j*17);Feather(trim);Pop();}break;
            case 12:
                Move(33,33);Turn(-45);
                PathShape("M0,-42 C-6,-25 -49,23 0,39 C49,23 6,-25 0,-42Z",foil,glow,2);
                PathShape("M0,-29 L-12,12 0,33 12,12Z",mid,glow,1);Dot(-9,1,4,glow);Pop(2);break;
            case 13:
                Ring(3,37,37,i=>{
                    const string knot="M0,18 C-42,8 -18,-24 0,-36 C26,-21 34,25 -7,10";
                    PathShape(knot,null,dark,9);PathShape(knot,null,trim,5);PathShape(knot,null,glow,.8);
                });break;
        }
    }
    void FantasyPattern(Random r) {
        if(pattern==8) {
            g.DrawRectangle(Grain(shine,.9),null,new Rect(0,0,w/2,h/2));return;
        }
        double step=94-46*density;
        int row=0;
        for(double y=h/2;y>=-step;y-=step,row++)for(double x=w/2-row%2*step*.5;x>=-step;x-=step) {
            Move(x,y);Scale(step/80,step/80);
            if(pattern==9) {
                Ring(5,0,0,i=>PathShape("M0,0 C-43,-4 -14,-36 9,-29 C-1,-16 15,-10 0,0Z",null,detail,1.5));
                PathShape("M0,28 Q-7,45 -40,40 Q-18,19 0,28 M0,28 Q10,45 40,40 Q26,15 0,28",detail);
            } else if(pattern==10) {
                foreach(int i in new[]{1,-1}) {
                    Scale(i,1);
                    PathShape("M-40,-40 C-15,-15 15,-15 40,40 M-40,-34 C-15,-9 15,-9 40,46",null,detail,1.7);
                    Pop();
                }
                Gem(0,22,10,detail);
            } else if(pattern==11) {
                Turn(r.Next(360));Star(0,0,r.Next(4,14),detail);
                PathShape("M-18,-17 A15,15 0 1 1 -28,9 A17,17 0 0 0 -18,-17",detail);
                for(int i=0;i<12;i++)Dot(r.Next(-38,39),r.Next(-38,39),r.NextDouble()*2,detail);Pop();
            } else if(pattern==12) {
                Move(-34,-18);Feather(detail);Pop();
            } else {
                double v=r.Next(-25,26);
                g.DrawGeometry(Wash(gold,r.NextDouble()*.65),Stroke(detail,1),Polygon(-40,-40,40,-40,v,8,-40,40));
                Line(detail,1,v,8,40,40);
            }
            Pop(2);
        }
    }
}
#endif
