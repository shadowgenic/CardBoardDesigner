#if MURDER_BOARD
using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MurderBoard;

sealed partial class CardArt {
    int frame,motif,placement,pattern,heading;
    Brush foil,shadow,mid,detail;
    double density,rim;
    bool LightPaper=>paper.R*.299+paper.G*.587+paper.B*.114>147;
    static Brush Wash(Color c,double a)=>Solid(Color.FromArgb((byte)(a*255),c.R,c.G,c.B));
    static Geometry Polygon(params double[] xy) {
        var path=new StreamGeometry();
        using(var ctx=path.Open()) {
            ctx.BeginFigure(new Point(xy[0],xy[1]),true,true);
            for(int i=2;i<xy.Length;i+=2)ctx.LineTo(new Point(xy[i],xy[i+1]),true,false);
        }
        return path;
    }
    void Curve(Brush pen,double width,double x,double y,double cx,double cy,double endX,double endY) {
        var path=new StreamGeometry();
        using(var ctx=path.Open()) {
            ctx.BeginFigure(new Point(x,y),false,false);
            ctx.QuadraticBezierTo(new Point(cx,cy),new Point(endX,endY),true,true);
        }
        g.DrawGeometry(null,Stroke(pen,width),path);
    }
    double Fine=>d.complexity/100d;
    static (int frame,int motif,int placement,int pattern,int heading) Resolve(CardDesign d) {
        int Style=d.style,frame,motif,placement,pattern,heading;
        // Separate choices from the individual drawing streams, so changing e.g.
        // the pattern does not change the geometry of every other layer.
        int themeMotif=Style switch {1 or 4 or 5 or 6 or 12=>1,3 or 10 or 19=>2,13 or 17 or 18=>3,
            2 or 7 or 8 or 11 or 15 or 16 or 22=>4,21=>5,_=>6};
        frame=d.frame!=0?d.frame:1+(d.seed%7+Style)%7;
        motif=d.motif!=0?d.motif:Style==21?5:(d.seed/35+Style)%3==0?themeMotif:new[]{1,2,3,4,6}[(d.seed/35+Style)%5];
        placement=d.placement!=0?d.placement:1+(d.seed/7+Style*3)%5;
        pattern=d.pattern!=0?d.pattern:2+(d.seed/350+Style*5)%6;
        heading=d.heading!=0?d.heading:1+(d.seed/2100+Style*3)%4;
        if(!d.expandedPatterns && frame>=9 && d.motif==0)motif=8+(frame-9+d.seed/43)%6;
        // Keep recipes saved before the expanded automatic choices reproducible.
        if(d.expandedPatterns && Style is 0 or 1 or 6 or 10 or 12 or 13 or 15 or 19) {
            int variety=Style==1?2:4;
            if(d.frame==0 && d.seed%variety==1)frame=9+d.seed/variety%6;
            if(d.motif==0 && d.seed/35%variety==1)motif=8+d.seed/43%6;
            if(d.pattern==0 && d.seed/350%variety==0)pattern=8+d.seed/701%6;
        }
        if(Style>=DesignCollection.Start) {
            var theme=DesignCollection.Themes[Style-DesignCollection.Start];
            bool sample=d.seed==CardDesign.Samples[Style];
            int[] alternatives=Style switch {
                48 or 49 or 45 or 46 or 69=>new[]{26,28,30,34,36,5},
                30 or 32 or 33=>new[]{24,25,29,31,32,2},
                50 or 51 or 40 or 41 or 52 or 53 or 59=>new[]{21,35,37,38,3,7},
                39 or 43 or 60 or 61 or 62 or 63=>new[]{11,12,13,14,27,29},
                >=54 and <=58=>new[]{19,21,23,24,25,32},
                _=>new[]{2,15,17,19,20,26}
            };
            if(d.frame==0)frame=sample || d.seed%3==0?theme.frame:alternatives[d.seed/3%alternatives.Length];
            if(d.motif==0)motif=theme.motif;
            if(d.pattern==0)pattern=sample || d.seed%3!=1?theme.pattern:new[]{2,7,15,19,27,37}[d.seed/31%6];
            if(d.heading==0 && sample)heading=theme.heading;
            if(d.placement==0 && sample)placement=1;
        }
        if(Style==20) {
            if(d.frame==0)frame=d.seed%2==0?2:6;
            if(d.motif==0)motif=7;
            if(d.pattern==0)pattern=1;
            if(d.heading==0)heading=d.seed/6%2==0?1:4;
        }
        return (frame,motif,placement,pattern,heading);
    }
    public static bool UsesRimScale(CardDesign d) {
        var parts=Resolve(d);
        return parts.frame!=8 && (parts.frame>=9 || parts.motif>=8);
    }
    void SetupDecoration() {
        (frame,motif,placement,pattern,heading)=Resolve(d);
        density=d.density/100d;
        rim=frame switch {1=>27,2=>12,3=>29,4=>33,5=>24,7=>35,>=9=>34,_=>0};
        foil=new RadialGradientBrush{Center=new Point(.5,.5),GradientOrigin=new Point(.5,.5),RadiusX=.69,RadiusY=.69};
        var stops=((RadialGradientBrush)foil).GradientStops;
        stops.Add(new GradientStop(shine,0));stops.Add(new GradientStop(gold,.49));
        stops.Add(new GradientStop(Mix(gold,deep,.43),.69));stops.Add(new GradientStop(shine,.84));stops.Add(new GradientStop(gold,1));
        mid=Solid(Mix(main,deep,.38));shadow=Solid(Mix(gold,deep,.52));
        detail=LightPaper?Solid(Mix(gold,deep,.49)):metal;
    }
    void Decorate(BitmapSource image) {
        SetupDecoration();
        var outer=frame>=9?new RectangleGeometry(new Rect(0,0,w,h)):Border(0);
        g.PushClip(outer);
        if(d.surface>0 || d.ramp.kind>0)Surface(outer);
        else g.DrawGeometry(new RadialGradientBrush(paper,Mix(paper,deep,.13)){RadiusX=.74,RadiusY=.74},null,outer);
        if(image!=null) {g.PushOpacity(.47);g.DrawImage(image,new Rect(0,0,w,h));Pop();}
        if(pattern>=56 && d.strength>0)Panorama();
        else if(pattern>1 && d.strength>0) {
            g.PushOpacity(pattern==51?Math.Min(1,d.strength/32d):d.strength/100d*(pattern is 2 or 5?.61:.42)*(.5+Fine));
            // Keep pictograms upright and unbroken across the horizontal and vertical axes.
            if(pattern is >=14 and <=55 && pattern is not (50 or 51))CollectionPattern(new Random(d.seed),true);
            else Quarters(BackgroundPattern);
            Pop();
        }
        if(Style==22 && frame!=6) {
            foreach(int thickness in new[]{42,26,16,8}){
                g.PushOpacity(1.5/thickness);g.DrawGeometry(null,Stroke(Solid(main),thickness),Border(rim+1));Pop();
            }
        }
        if(frame>=15)Quarters(CollectionFrame);
        else if(frame>=9)Quarters(FantasyFrame);
        else if(frame!=6) {
            if(frame!=2)g.DrawGeometry(null,Stroke(mid,rim),Border(rim/2));
            if(frame==1) {
                g.DrawGeometry(null,Stroke(foil,9),Border(9));
                g.DrawGeometry(null,Stroke(metal,3),Border(rim-4));
            }
            g.DrawGeometry(null,Stroke(foil,frame==2?1.5:2.7),Border(frame==2?7:3));
            g.DrawGeometry(null,Stroke(frame==2?detail:metal,1.2),Border(rim));
            if(frame!=2)g.DrawGeometry(null,Stroke(detail,.75),Border(rim+4));
        }
        Quarters(EdgeDetails);
        if(d.motif==0 && frame<9 && frame!=6 && Style!=20 && Style!=21 && placement!=5) {
            double center=Math.Max(15,rim*.63);
            for(int i=0;i<2;i++){
                Move(i==0?center:w-center,h/2);
                if(i!=0)Scale(-1,d.symmetry==1?-1:1);
                Dot(0,0,16,mid,foil,1.8);Dot(0,0,13.8,null,metal,.65);
                Emblem(0,0,10,glow);Pop(i==0?1:2);
            }
        }
        bool title=!string.IsNullOrWhiteSpace(d.title),body=!string.IsNullOrWhiteSpace(d.body);
        if(d.interior==4 && !body && !title) {
            Quarters(BackEngraving);
            Dot(w/2,h/2,64,mid,foil,4);
            Dot(w/2,h/2,56,null,glow,.9);
            Emblem(w/2,h/2,40,metal);
        } else Interior(title || body);
        DrawParticles();
        Pop();
        if(!title && !body)return;
        double margin=Math.Max(w*d.margin/100,Math.Max(50,rim+18));
        double top=Math.Max(h*d.top/100,rim+18),bottom=Math.Min(h*(1-d.bottom/100d),h-Math.Max(52,rim+18));
        if(title && body && d.manualText) {
            double y=h*d.titleY/100d;
            double half=Math.Max(22,d.titleSize*.66+5);
            Move(w*(d.titleX-50)/100d,0);
            if(heading!=4 && heading!=5)Heading(y-half,y+half+8,margin,false);
            Pop();
            Letter(d.title,0,h,margin,d.letter+12,true,heading is 2 or 3?glow:ink);
        } else if(title && body) {
            double start=Math.Max(Math.Max(48,rim+17),top*.16);
            if(heading==5)start=Math.Max(start,65);
            int lines=1+Array.FindAll(d.title.ToCharArray(),c=>c=='\n').Length;
            top=Math.Max(top,Math.Min(bottom-48,start+Math.Max(12,d.titleSize)*1.27*lines+16));
            Heading(start,top,margin);
        }
        if(body && !d.manualText && pattern>=56 && d.strength>0)bottom=Math.Max(top+40,Math.Min(bottom,h-162));
        if(body)Letter(d.body,top+5,bottom,margin,d.letter,false);
        else Letter(d.title,Math.Max(55,rim+25),bottom,margin,d.letter+17,true);
    }
    void Heading(double y,double end,double margin,bool drawText=true) {
        double x=w/2,cy=(y+end-8)/2,r=Math.Min(Math.Max(34,d.titleSize*.635+4),Math.Max(13,cy-y));
        double half=Math.Min(x-margin+8,w*(.26+new Random(d.seed).NextDouble()*.14));
        Brush label=ink;
        double textMargin=margin;
        if(heading==2 || heading==3) {
            Move(x,cy);
            if(heading==2) {
                foreach(int dir in new[]{-1,1}) {
                    Scale(dir,1);
                    g.DrawGeometry(shadow,Stroke(metal,1),Polygon(half-22,8-r,half+33,8-r,half+20,8,half+33,r+8,half-22,r+8));
                    g.DrawGeometry(dark,null,Polygon(half-22,r+8,half,r,half-22,r-7));
                    Pop();
                }
                g.DrawRoundedRectangle(mid,Stroke(foil,2),new Rect(-half,-r,2*half,2*r),2,2);
                Line(metal,.9,-half+3,r-4,half-3,r-4);Line(metal,.9,-half+3,4-r,half-3,4-r);
            } else {
                g.DrawGeometry(dark,Stroke(foil,2.4),Polygon(-half,0,14-half,-r,half-14,-r,half,0,half-14,r,14-half,r));
                foreach(int dir in new[]{-1,1}) {
                    Scale(dir,1);Gem(half-13,0,7,metal);
                    for(int k=-1;k<=1;k++)Line(detail,1,half+5,k*5,half+24-Math.Abs(k)*7,k*5);
                    Pop();
                }
            }
            Pop();
            label=glow;textMargin=x-half+23;
            y=cy-r+3;end=cy+r-3;
        } else {
            end-=10;
            if(heading==1) {
                Line(detail,1,margin,end+3,x-13,end+3);Line(detail,1,x+13,end+3,w-margin,end+3);
                if(Style is 16 or 21)Gem(x,end+3,6,detail);
                else Emblem(x,end+3,8,detail);
            }
        }
        if(drawText)Letter(d.title,y,end,textMargin,d.letter+12,true,label);
    }
    // Identical local coordinates and random stream for matching quadrants.
    // Diagonal pairs differ by a half-turn, never a single reflection.
    void Quarters(Action<Random> paint,int salt=0) {
        for(int q=0;q<4;q++) {
            int right=q%2,lower=q/2;
            int group=d.symmetry switch {1=>right^lower,2=>lower,3=>right,4=>q,_=>0};
            Move(right*w,lower*h);Scale(1-right*2,1-lower*2);
            g.PushClip(new RectangleGeometry(new Rect(0,0,w/2,h/2)));
            paint(new Random(unchecked(d.seed*7919+group*104729+43+salt)));
            Pop(3);
        }
    }
    void BackgroundPattern(Random random) {
        if(pattern>=14){CollectionPattern(random);return;}
        if(pattern>=8){FantasyPattern(random);return;}
        double unit=(56-30*density)*(.86+.34*random.NextDouble());
        if(pattern is 2 or 5) {
            int count=(int)(w*h/4/(unit*unit)*(pattern==5?3.4:1.35));
            for(int i=0;i<count;i++) {
                double x=random.NextDouble()*w/2,y=random.NextDouble()*h/2;
                double s=(1+random.NextDouble()*3)*(Math.Min(x,y)<65?1.9:1);
                g.PushOpacity(.12+.64*random.NextDouble());
                if(pattern==5) {
                    if(i%6==0)Star(x,y,s,detail);
                    else Dot(x,y,s*.34,detail);
                } else {
                    Move(x,y);Turn(random.Next(360));Emblem(0,0,s*1.8,detail);Pop(2);
                }
                Pop();
            }
            return;
        }
        if(pattern==7) {
            Move(w/2,h/2);
            int lobes=random.Next(6,16);
            double twist=random.NextDouble()*.8;
            var path=new StreamGeometry();
            using(var c=path.Open()) {
                for(double r=18;r<Math.Max(w,h)*.66;r+=(8-4*density)*(1.5-Fine)) {
                    for(int i=0;i<=150;i++) {
                        double a=Math.PI*i/300;
                        double length=r*(1+.093*Math.Cos(lobes*a+twist*r*.065));
                        var p=new Point(-length*Math.Cos(a),-length*Math.Sin(a));
                        if(i==0)c.BeginFigure(p,false,false);else c.LineTo(p,true,false);
                    }
                }
            }
            g.DrawGeometry(null,Stroke(detail,.68),path);Pop();return;
        }
        double pitch=pattern==4?unit*.52:unit;
        int row=0;
        for(double y=h/2;y>=-unit;y-=pitch,row++)for(double x=w/2-row%2*unit*.5;x>=-unit;x-=unit) {
            Move(x,y);Scale(unit/40,unit/40);
            if(pattern==3) {
                PathShape("M0,-19 Q-9,-11 0,-4 Q9,-11 0,-19 M-2,13 C-2,-3 -17,7 -10,-7 C-21,6 -2,10 -2,13 M2,13 C2,-3 17,7 10,-7 C21,6 2,10 2,13",detail);
                PathShape("M0,-20 C0,-10 20,-11 20,0 C20,7 9,9 0,20 C-9,9 -20,7 -20,0 C-20,-11 0,-10 0,-20",null,detail,.65);
                Gem(0,4,5,detail);
            } else if(pattern==4) {
                for(int k=4;k<=20;k+=4)Curve(detail,1.1,-k,0,0,-2*k,k,0);
            } else {
                PathShape("M-20,0 L0,-20 20,0 0,20 Z M-20,0 H20 M0,-20 V20 M-10,-10 L10,10 M-10,10 L10,-10 M-10,-10 H10 V10 H-10 Z",null,detail,.85);
                Gem(0,0,4,detail);
            }
            Pop(2);
        }
    }
    void EdgeDetails(Random random) {
        if(motif>=14)CollectionMotif(random);
        else if(motif>=8)FantasyMotif(random);
        double bias=d.symmetry==4?.12+random.NextDouble()*1.35:1;
        for(int side=0;side<2;side++) {
            if(side==1)g.PushTransform(new MatrixTransform(0,1,1,0,0,0));
            double length=(side==0?w:h)*.5;
            if(frame==7) {
                int repeats=Math.Max(2,(int)Math.Round(length/(115-density*53)));
                double pitch=length/repeats;
                for(int k=0;k<repeats;k++) {
                    Move(k*pitch,0);Scale(pitch/88,1);
                    foreach(int dir in new[]{1,-1}) {
                        Move(44,0);Scale(dir,1);
                        PathShape("M0,27 C7,10 29,2 37,14 C46,28 24,35 22,22 C21,14 34,12 32,21 C29,16 25,20 27,23 C34,28 39,18 32,14 C22,7 10,19 0,27",foil,metal,.65);
                        PathShape("M0,28 Q12,17 24,31 Q8,32 0,28 M7,14 Q15,4 25,7 Q18,7 7,14",foil,metal,.52);
                        PathShape("M0,30 C12,20 27,46 44,21 M0,10 Q17,0 36,8",null,glow,.78);
                        int pearls=(int)(12*Fine);
                        for(int n=1;n<=pearls;n++)Dot(n*30d/pearls,32+n*1.92/pearls,.65+(.7-.7*Fine),metal);
                        Pop(2);
                    }
                    Gem(44,17,12,foil);Gem(44,17,8,mid);Gem(44,17,4,glow);
                    Pop(2);
                }
            } else if(frame==3) {
                int count=(int)Math.Max(3,Math.Round(length/(47-density*24)));
                double pitch=length/count;
                for(int i=0;i<count;i++) {
                    Move(pitch*(i+.5),17);Scale(pitch/30,1);
                    for(int j=0;j<=4*Fine;j++)Curve(j==0?metal:glow,j==0?1.7:.72,-15,0,0,40-j*7,15,0);
                    for(int j=-4;j<=4;j++)Dot(j*3,22-j*j*.82,1.25,detail);
                    PathShape("M0,-8 Q-10,1 0,10 Q10,1 0,-8Z",mid,metal,1);Dot(0,1,2,glow);
                    Pop(2);
                }
            } else if(frame==4) {
                double drop=random.Next(22,46);
                for(int i=0;i<=4*Fine;i++) {
                    double a=i*4;
                    Curve(i==0?foil:metal,i==0?6:1.2,24,drop+16+a,length*.25,12+a,length,20+a);
                }
            } else if(frame==5) {
                for(int i=0;i<=6*Fine;i++) {
                    int p=i*5+6;
                    Line(metal,1.6,70-i*8,p,length*.77,p);
                    Line(metal,1.6,length*.77,p,length*.77+16,p+13);
                    Line(metal,1.6,length*.77+16,p+13,length,p+13);
                }
            } else if(frame==1) {
                for(double i=18;i<length;i+=(16-7*density)*(1.5-Fine))Dot(i,18,1.4,glow);
            }
            if(motif<7 && (placement==4 || placement==2+side || placement==5)) {
                double offset=frame==7?28:Math.Max(13,rim*.68);
                BorderRun(random,length,offset,bias);
            }
            if(side==1)Pop();
        }
        if(motif>=7)return;
        if(motif==5) {
            if(placement is 1 or 4)Cracks(random,88,94*bias);
            if(d.symmetry==4 && bias>.56) {
                double x=random.Next(18,55),y=random.Next(15,57);
                int count=(int)(80*density*bias);
                for(int j=0;j<count;j++){
                    double angle=random.NextDouble()*Math.PI*2;
                    double distance=Math.Pow(random.NextDouble(),2)*53;
                    g.PushOpacity(.3+random.NextDouble()*.54);
                    Dot(x+distance*Math.Cos(angle),y+distance*Math.Sin(angle),Math.Max(1,(55-distance)*random.NextDouble()*.22),metal);
                    Pop();
                }
            }
            return;
        }
        double r=(placement==1?46:placement==5?13:26)*(.68+random.NextDouble()*.49)*Math.Min(1.22,bias);
        double pos=Math.Min(36,r*.54+10);
        if(placement==1 || placement==4) {
            for(int j=0;j<2;j++) {
                if(j==1)g.PushTransform(new MatrixTransform(0,1,1,0,0,0));
                double end=Math.Min((j==0?w:h)*.45,92+random.Next(45,144)*density);
                if(motif==1)Branch(random,pos,31,end,18,11+random.Next(13));
                else {
                    Curve(detail,1,pos,pos,end*.42,60,end,17);
                    Curve(metal,.9,pos,pos,end*.42,45,end,17);
                    for(int k=0;k<3;k++)Gem(end-k*12,18+k*4,5-k,detail);
                }
                if(j==1)Pop();
            }
        }
        if(placement!=5)Ornament(random,pos,pos,r);
    }
    void BorderRun(Random random,double length,double y,double bias) {
        int count=Math.Max(2,(int)((2+8*density)*length/290*bias));
        if(motif==5) {Cracks(random,length,70*bias);return;}
        if(placement==5) {
            for(int i=0;i<count*3;i++) {
                double x=random.NextDouble()*length,dy=random.NextDouble()*65;
                double r=(2+random.NextDouble()*9)*(1.15-dy/96);
                g.PushOpacity(.25+.74*(1-dy/74));
                if(i%5==0)Ornament(random,x,dy,r);
                else if(i%3==0)Star(x,dy,r,detail);
                else Dot(x,dy,r*.21,detail);
                Pop();
            }
            return;
        }
        double pitch=length/count;
        if(motif==1) {
            int sections=Math.Max(1,count/3);
            for(int i=0;i<sections;i++) {
                double x=i*length/sections;
                Branch(random,x,y+3,x+length/sections,y+3,random.Next(12,25));
                Flower(random,x+length/sections*.68,y+10,random.Next(6,13));
            }
            return;
        }
        for(int i=0;i<count;i++) {
            double x=i*pitch;
            int drop=random.Next(6,21);
            if(motif==2) {
                Curve(metal,1,x,y,x+pitch/2,y+drop*2,x+pitch,y);
                for(int j=1;j<9;j++) {
                    double t=j/9d;
                    Dot(x+t*pitch,y+drop*4*t*(1-t),1.65,glow,shadow,.6);
                }
                Gem(x,y+4,9,foil);
            } else if(motif==3) {
                Star(x,y+drop,random.Next(5,11),detail);
                Line(detail,.65,x,y+drop,x+pitch/2,y-2);Dot(x+pitch/2,y-2,2,glow);
            } else if(motif==4) {
                g.DrawGeometry(i%2==0?mid:shadow,Stroke(metal,1.2),Polygon(x,y-6,x+pitch/2,y+drop,x+pitch,y-6));
                Line(glow,1,x+pitch/2,y-4,x+pitch/2,y+drop);
            } else Emblem(x+pitch/2,y+4,Math.Min(12,pitch/3),detail);
        }
    }
    void Ornament(Random r,double x,double y,double radius) {
        if(motif==1){Flower(r,x,y,radius);return;}
        Move(x,y);Scale(radius/40,radius/40);
        switch(motif) {
            case 2:
                Dot(0,0,37,dark,foil,3);
                Ring(18,0,0,_=>Dot(0,34,2.1,glow));
                Ring(8,0,0,i=>g.DrawGeometry(i%2==0?mid:shadow,Stroke(metal,1.4),Polygon(0,0,-11,25,0,30,11,25)));
                Gem(0,0,18,metal);Gem(0,0,13,mid);Gem(-2,-4,5,glow);break;
            case 3:
                for(int j=0;j<3;j++){
                    Turn(j*60);g.DrawEllipse(null,Stroke(detail,1.2),new Point(),18,48);Pop();
                }
                Dot(0,0,23,mid,metal,1.5);Star(0,0,18,glow);
                Ring(8,0,0,i=>Dot(0,32,i%2==0?3:1.7,metal));break;
            case 4:
                Turn(-45);
                int rays=r.Next(4,8);
                for(int i=-rays;i<=rays;i++){
                    Turn(i*61d/rays);
                    double end=62-Math.Abs(i)*28d/rays;
                    g.DrawGeometry(i%2==0?mid:shadow,Stroke(metal,1.3),Polygon(0,0,-4,end-7,0,end,4,end-7));
                    Pop();
                }
                Dot(0,0,12,dark,metal,2);Pop();break;
            default:
                Dot(0,0,35,mid,foil,3);Dot(0,0,29,null,glow,1);
                Emblem(0,0,23,metal);break;
        }
        Pop(2);
    }
    void Star(double x,double y,double size,Brush brush) {
        Move(x,y);Scale(size,size);
        PathShape("M0,-1 Q.07,-.1 .78,0 Q.08,.08 0,1 Q-.07,.1 -.78,0 Q-.08,-.08 0,-1",brush);Pop(2);
    }
    void Branch(Random r,double x,double y,double ex,double ey,double height) {
        double midX=(x+ex)/2,midY=(y+ey)/2+height;
        Curve(detail,1.8,x,y,midX,midY,ex,ey);
        int n=3+(int)(10*density*(.5+Fine));
        for(int i=1;i<n;i++) {
            double t=(double)i/n,a=1-t;
            Move(x*a+ex*t,y*a*a+2*midY*a*t+ey*t*t);
            Turn((i%2==0?1:-1)*r.Next(22,65));
            double k=.55+r.NextDouble()*.68;
            Scale(k,k);
            PathShape("M0,0 C8,-10 13,-7 21,-6 Q11,5 0,0",i%2==0?foil:mid,detail,.8);
            Curve(glow,.66,0,0,10,-4,17,-5);
            Pop(3);
        }
    }
    void Flower(Random r,double x,double y,double radius) {
        Move(x,y);Scale(radius/30,radius/30);
        int petals=r.Next(6,11);
        Ring(petals,0,0,i=>{
            PathShape("M0,0 C-21,16 -4,30 0,33 C4,30 21,16 0,0",i%2==0?mid:shadow,metal,1.24);
            PathShape("M0,5 Q-12,18 0,28 Q12,18 0,5",foil);
            Line(mid,.8,0,8,0,25);
        });
        Dot(0,0,11,mid,metal,1.6);
        Ring(9,0,0,_=>Dot(0,8,1.25,glow));Dot(0,0,4,foil);Pop(2);
    }
    void Cracks(Random r,double length,double depth) {
        int n=(int)(2+length*density/20);
        for(int i=0;i<n;i++) {
            double x=r.NextDouble()*length,y=0;
            int segments=4+(int)(10*Fine);
            for(int j=0;j<segments;j++) {
                double dx=x+r.NextDouble()*22-11,dy=y+r.NextDouble()*depth*1.5/segments;
                Line(metal,Math.Max(.45,4-j*4.23/segments),x,y,dx,dy);
                if(r.Next(3)==0)Line(metal,.85,dx,dy,dx+r.Next(-27,27),dy+8);
                x=dx;y=dy;
            }
        }
        for(int i=0;i<n*(4+30*Fine);i++) {
            g.PushOpacity(r.NextDouble()*.85+.15);
            Dot(r.NextDouble()*length,Math.Pow(r.NextDouble(),2)*depth*.7,Math.Pow(r.NextDouble(),4)*5+.35,metal);
            Pop();
        }
    }
    // Interior ornaments have their own random stream. A change in the
    // complexity of one symbol must not reshuffle all the other symbols.
    void Interior(bool hasText) {
        if(d.interior is <1 or >3)return;
        int family=d.family==0?1+(d.seed/13+Style)%5:d.family;
        bool center=d.interior!=2;
        g.PushClip(Border(Math.Max(36,rim+7)));
        if(d.interior!=1) {
            g.PushOpacity(hasText?.16:.83);
            Quarters(r=>{
                double gap=136-81*density;
                int cols=Math.Max(1,(int)Math.Round((w/2-38)/gap));
                int rows=Math.Max(1,(int)Math.Round((h/2-38)/gap));
                double dx=(w/2-38)/cols,dy=(h/2-38)/rows;
                for(int j=0;j<rows;j++)for(int i=0;i<cols;i++) {
                    double radius=Math.Min(dx,dy)*(.08+.21*r.NextDouble());
                    double x=38+i*dx+radius+(dx-2*radius)*r.NextDouble();
                    double y=38+j*dy+radius+(dy-2*radius)*r.NextDouble();
                    double angle=r.Next(360),alpha=.36+.64*r.NextDouble();
                    var mark=new Random(r.Next());
                    if(center && (w/2-x)*(w/2-x)+(h/2-y)*(h/2-y)<Math.Pow(130+radius,2))continue;
                    g.PushOpacity(alpha);
                    Move(x,y);Turn(angle);
                    Symbol(mark,family,radius);
                    Pop(3);
                }
            },17891);
            Pop();
        }
        if(center) {
            g.PushOpacity(hasText?.14:1);
            void DrawCenter(Random _) {
                Move(w/2,h/2);
                Symbol(new Random(unchecked(d.seed*101+219)),family,122);
                Pop();
            }
            if(d.symmetry==4 || family>=6)DrawCenter(null);
            else Quarters(DrawCenter);
            Pop();
        }
        Pop();
    }
    void Symbol(Random r,int family,double radius) {
        if(family>=7){Mark(family-7,0,0,radius,detail);return;}
        Scale(radius/100,radius/100);
        int facets=r.Next(3,7)*2;
        double stroke=radius<40?5:1.65;
        switch(family) {
            case 1: // Radiating clusters of sparks and dust
                if(radius<40) {
                    Star(0,0,55,detail);
                    for(int j=0;j<3+(int)(Fine*23);j++) {
                        Turn(r.Next(360));
                        Dot(0,r.Next(28,98),r.Next(3,11),j%4==0?glow:detail);
                        Pop();
                    }
                    break;
                }
                int rays=facets+(int)(density*6)*2;
                Ring(rays,0,0,i=>{
                    double length=i%2==0?96:66;
                    Star(0,-length*.59,length*.22,detail);
                    for(int j=0;j<1+(int)(Fine*12);j++){
                        double dist=length*(.15+.85*r.NextDouble());
                        double spread=dist*2.5/rays;
                        Dot((r.NextDouble()-.5)*spread, -dist, .6+2.4*r.NextDouble(),j%3==0?glow:detail);
                    }
                });
                Star(0,0,25,glow);
                break;
            case 2: // Interlocking, clipped-corner frames
                int layers=1+(int)(Fine*6);
                double step=r.Next(1,4)*7.5;
                for(int i=0;i<layers;i++) {
                    Turn(i*step);
                    double k=1-i*.089;
                    Scale(k,k);
                    g.DrawGeometry(null,Stroke(i%2==0?detail:glow,stroke/k),
                        Polygon(-50,-74,50,-74,74,-50,74,50,50,74,-50,74,-74,50,-74,-50));
                    if(Fine>.32)Ring(4,0,0,j=>Gem(0,-74,6,metal));
                    Pop(2);
                }
                if(Fine>.64)Ring(4,0,0,i=>PathShape("M-34,-85 H-10 L0,-98 10,-85 H34 M-23,-90 H-12 M12,-90 H23",null,detail,stroke));
                break;
            case 3: // Each strand crosses over the previous strand.
                int loops=radius<40?3+(int)(Fine*3):facets/2+1+(int)(Fine*4);
                const string loop="M-36,-16 C-102,-93 59,-126 26,-47 C12,-13 -46,24 -36,-16";
                Ring(loops,0,0,i=>{
                    PathShape(loop,null,dark,stroke+9);
                    PathShape(loop,null,i%2==0?detail:metal,stroke+(radius<40?9:5));
                    if(Fine>.25 && radius>=40)PathShape(loop,null,mid,stroke+1);
                    if(Fine>.58)PathShape(loop,null,glow,stroke*.63);
                    if(Fine>.78)Gem(0,-97,5,detail);
                });
                break;
            case 4:
                Ring(facets,0,0,i=>{
                    PathShape("M0,-42 Q-28,-71 0,-99 Q28,-71 0,-42",mid,detail,stroke);
                    if(Fine>=.2)Line(detail,stroke*.65,0,-42,0,-94);
                    for(int j=1;j<=Fine*5;j++) {
                        double y=-52-j*7;
                        Line(detail,stroke*.65,0,y,-9,y-10);Line(detail,stroke*.65,0,y,9,y-10);
                    }
                });
                Flower(r,0,0,49);
                break;
            case 5:
                Ring(facets,0,0,i=>{
                    Line(detail,stroke+1,0,0,0,-92);
                    for(int j=0;j<(int)(Fine*6);j++) {
                        double y=-76+j*9;
                        Line(detail,stroke,-13,y-11,0,y);Line(detail,stroke,13,y-11,0,y);
                    }
                    Gem(0,-92,8,metal);
                });
                Star(0,0,34,glow);
                break;
            case 6:
                if(Fine>.16)Ring(facets,0,0,i=>Gem(0,-88,4+8*Fine,detail));
                if(Fine>.6)Ring(facets*3,0,0,i=>Dot(0,-76,1.8,glow));
                Emblem(0,0,67,detail);
                break;
        }
        Pop();
    }
    void BackEngraving(Random r) {
        Move(w/2,h/2);
        int petals=3+d.seed%6;
        for(int j=0;j<petals;j++) {
            Turn(90d*(j+.5)/petals);
            double length=123+r.Next(38);
            for(int k=0;k<3+(int)(density*6);k++){
                double width=(length-6*k)*.62/petals;
                g.DrawEllipse(null,Stroke(k==0?detail:metal,k==0?2:.7),new Point(0,-91),width,length/2-6*k);
            }
            Gem(0,-132,9,detail);Star(0,-179,7,detail);Pop();
        }
        Dot(0,0,147,null,detail,1.2);Dot(0,0,153,null,detail,.8);
        for(int i=0;i<32;i++){Turn(i*90d/32);Dot(0,-150,1.3,detail);Pop();}
        Pop();
    }
}
#endif
