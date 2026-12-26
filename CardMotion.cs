#if MURDER_BOARD
using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MurderBoard;

sealed class CardMotion {
    public static readonly string[] Effects={"なし","枠を伝う光","宝石のきらめき","枠と宝石","彗星の尾","光の連珠","スキャン光","宝石の波紋","蛍の舞","舞い上がる火の粉"};
    public static readonly string[] Routes={"上下の辺","左右の辺","時計回りに一周","反時計回りに一周","上辺のみ","下辺のみ"};
    public static readonly string[] Tones={"サブカラー","白銀","淡い金","氷青","桜色","翡翠","藤色","琥珀"};
    public int effect,route,tone,intensity=48,seconds=6;
    public void Check() {
        if(effect<0 || effect>=Effects.Length || route<0 || route>=Routes.Length || tone<0 || tone>=Tones.Length ||
            seconds is <4 or >12 || intensity is <1 or >100)throw new ArgumentException("光のアニメーション設定を確認してください。");
    }
}

// Keep the card fixed. Only one highlight is active at a time, separated
// by a resting frame so different sides never require a full-frame update.
sealed class CardLight {
    public readonly int W,H;
    readonly double unit;
    readonly byte[] source;
    readonly CardMotion motion;
    readonly Color tint;
    readonly int[][] ridges=new int[4][];
    readonly (int x,int y)[] jewels=new (int,int)[4];
    public CardLight(BitmapSource image,CardDesign d) {
        motion=d.motion;motion.Check();
        W=image.PixelWidth;H=image.PixelHeight;
        unit=Math.Min(W,H)/480d;
        source=new byte[checked(W*H*4)];
        var bmp=image.Format==PixelFormats.Bgra32?image:new FormatConvertedBitmap(image,PixelFormats.Bgra32,null,0);
        bmp.CopyPixels(source,W*4,0);
        var hex=motion.tone switch {1=>"F9FAFF",2=>"FFDB87",3=>"93E6FF",4=>"FF719F",5=>"46FFBA",6=>"B691FF",7=>"FF752E",_=>string.IsNullOrEmpty(d.accent)?CardDesign.Accent(d.style):d.accent};
        var a=(Color)ColorConverter.ConvertFromString("#"+hex);
        tint=Color.FromRgb((byte)(166+.35*a.R),(byte)(166+.35*a.G),(byte)(166+.35*a.B));
        for(int i=0;i<4;i++) {
            if(motion.effect is 1 or 3 or 4 or 5 or 6)ridges[i]=Trace(i);
            if(motion.effect is 2 or 3 or >=7)jewels[i]=Jewel(i);
        }
    }
    double Light(int x,int y) {
        if(x<0 || x>=W || y<0 || y>=H)return 0;
        int k=(y*W+x)*4;
        return (source[k]*.12+source[k+1]*.62+source[k+2]*.26)*source[k+3]/65025d;
    }
    // Follow a continuous metallic ridge using local contrast and a penalty
    // for lateral movement. Works on imported artwork as well as drawn frames.
    int[] Trace(int edge) {
        int length=edge%2==0?W:H,depth=Math.Max(1,(int)(unit*37));
        int step=Math.Max(1,(int)Math.Round(unit*2));
        double L(int pos,int v)=>edge switch {
            0=>Light(pos,v),1=>Light(W-1-v,pos),2=>Light(pos,H-1-v),_=>Light(v,pos)
        };
        var parent=new sbyte[length*depth];
        var last=new double[depth];var next=new double[depth];
        for(int u=0;u<length;u++) {
            for(int v=0;v<depth;v++) {
                double l=L(u,v);
                double ridge=l-.5*(L(u,Math.Max(0,v-step))+L(u,v+step));
                double best=last[v];int delta=0;
                for(int j=-1;j<=1;j+=2) {
                    if(v+j<0 || v+j>=depth)continue;
                    if(last[v+j]-.19>best){best=last[v+j]-.19;delta=j;}
                }
                parent[u*depth+v]=(sbyte)delta;
                next[v]=best+ridge*.84+l*.16-.032*Math.Abs(v/unit-8)/27-(v<2*unit?.4:0);
            }
            (last,next)=(next,last);
        }
        int y=Array.IndexOf(last,last.Max());
        var path=new int[length];
        for(int u=length-1;u>=0;u--){path[u]=y;y+=parent[u*depth+y];}
        return path;
    }
    (int x,int y) Jewel(int corner) {
        double best=double.NegativeInfinity;
        var point=(0,0);
        int step=Math.Max(1,(int)unit),r=Math.Max(1,(int)(unit*5));
        int start=Math.Max(0,(int)(unit*8)),end=Math.Max(1,(int)(unit*68));
        for(int v=start;v<end;v+=step)for(int u=start;u<end;u+=step) {
            int x=corner is 1 or 2?W-1-u:u,y=corner>=2?H-1-v:v;
            double l=Light(x,y);
            double contrast=l-(Light(x-r,y)+Light(x+r,y)+Light(x,y-r)+Light(x,y+r))*.25;
            double score=l*.6+contrast*.4-.005*(Math.Abs(u/unit-26)+Math.Abs(v/unit-26));
            if(score>best){best=score;point=(x,y);}
        }
        return point;
    }
    public BitmapSource Base()=>BitmapSource.Create(W,H,96,96,PixelFormats.Bgra32,null,source,W*4);
    static double Smooth(double x)=>x<=0?0:x>=1?1:x*x*(3-2*x);
    public sealed class Patch {
        public Int32Rect area;
        public byte[] pixels;
        public BitmapSource Image()=>BitmapSource.Create(area.Width,area.Height,96,96,PixelFormats.Bgra32,null,pixels,area.Width*4);
    }
    Patch Copy(int left,int top,int right,int bottom) {
        left=Math.Max(0,left)&~1;top=Math.Max(0,top)&~1;
        int w=Math.Min(W,right)-left,h=Math.Min(H,bottom)-top;
        var patch=new Patch{area=new Int32Rect(left,top,w,h),pixels=new byte[w*h*4]};
        for(int y=0;y<h;y++)Buffer.BlockCopy(source,((top+y)*W+left)*4,patch.pixels,y*w*4,w*4);
        return patch;
    }
    // Replacement tiles include the previous location so a moving light
    // never trails or accumulates opacity over translucent parts of the card.
    public Patch Delta(Int32Rect before,Patch now) {
        if(before.IsEmpty)return now;
        var b=now?.area??before;
        var p=Copy(Math.Min(before.X,b.X),Math.Min(before.Y,b.Y),Math.Max(before.X+before.Width,b.X+b.Width),
            Math.Max(before.Y+before.Height,b.Y+b.Height));
        if(now!=null)for(int i=0;i<b.Height;i++)Buffer.BlockCopy(now.pixels,i*b.Width*4,p.pixels,
            ((b.Y-p.area.Y+i)*p.area.Width+b.X-p.area.X)*4,b.Width*4);
        return p;
    }
    void Illuminate(byte[] pixels,int i,double amount) {
        if(amount<.001 || pixels[i+3]==0)return;
        double a=amount*motion.intensity*.01;
        byte Glow(byte original,byte color)=>(byte)Math.Min(255,original+(255-original)*a*color/255+.5);
        pixels[i]=Glow(pixels[i],tint.B);
        pixels[i+1]=Glow(pixels[i+1],tint.G);
        pixels[i+2]=Glow(pixels[i+2],tint.R);
    }
    Patch Spark(int corner,double t) {
        var (x,y)=jewels[corner];
        int r=Math.Max(2,(int)Math.Ceiling(unit*22));
        var patch=Copy(x-r,y-r,x+r+1,y+r+1);
        var b=patch.area;
        double envelope=Math.Pow(Math.Sin(t*Math.PI),2);
        double angle=.23+.28*t,cos=Math.Cos(angle),sin=Math.Sin(angle);
        for(int j=0;j<b.Height;j++)for(int i=0;i<b.Width;i++) {
            double dx=(b.X+i-x)/unit,dy=(b.Y+j-y)/unit;
            double u=Math.Abs(dx*cos+dy*sin),v=Math.Abs(dy*cos-dx*sin),rr=dx*dx+dy*dy;
            double star=Math.Exp(-Math.Min(u,v)*1.85-Math.Max(u,v)/(2+envelope*3));
            double light=.22*Math.Exp(-rr/85)+.74*Math.Exp(-rr/4)+star*1.4;
            Illuminate(patch.pixels,(j*b.Width+i)*4,light*envelope);
        }
        return patch;
    }
    Patch Corner(int corner,double t) {
        var (x,y)=jewels[corner];
        int r=Math.Max(2,(int)Math.Ceiling(unit*44));
        var p=Copy(x-r,y-r,x+r+1,y+r+1);
        double fade=Math.Pow(Math.Sin(Math.PI*t),2);
        int n=motion.effect==7?1:motion.effect==8?5:9;
        for(int k=0;k<n;k++) {
            double a=k*2.4+t*2.8;
            double u=(t+k*.39)%1;
            double cx=motion.effect==8?Math.Cos(a)*(6+3*k):Math.Sin(a)*14;
            double cy=motion.effect==8?Math.Sin(a)*(6+3*k):17-u*46;
            double radius=motion.effect==8?2.8:1.5;
            double pulse=Math.Pow(Math.Sin(Math.PI*u),2);
            for(int j=0;j<p.area.Height;j++)for(int i=0;i<p.area.Width;i++) {
                double dx=(p.area.X+i-x)/unit,dy=(p.area.Y+j-y)/unit;
                double light;
                if(motion.effect==7) {
                    double ring=Math.Sqrt(dx*dx+dy*dy)-t*32;
                    light=.66*Math.Exp(-ring*ring*.37)+.24*Math.Exp(-ring*ring*.045);
                } else {
                    double dist=((dx-cx)*(dx-cx)+(dy-cy)*(dy-cy))/(radius*radius);
                    if(dist>80)continue;
                    light=pulse*(1.24*Math.Exp(-dist)+.32*Math.Exp(-dist*.08));
                }
                Illuminate(p.pixels,(j*p.area.Width+i)*4,light*fade);
            }
        }
        return p;
    }
    Patch Sweep(int edge,double t) {
        bool horizontal=edge%2==0;
        var path=ridges[edge];
        int n=path.Length;
        double span=Math.Max(3,n*.125);
        double center=(.05+.9*(.74*t+.26*Smooth(t)))*(n-1);
        bool reverse=(edge>=2)^(motion.route==3);
        if(reverse)center=n-1-center;
        int first=Math.Max(0,(int)(center-span)),last=Math.Min(n-1,(int)(center+span));
        int min=int.MaxValue,max=0;
        for(int i=first;i<=last;i++){min=Math.Min(min,path[i]);max=Math.Max(max,path[i]);}
        int radius=Math.Max(1,(int)Math.Ceiling(unit*(motion.effect==6?15:5)));
        int left=min-radius,right=max+radius+1;
        if(edge is 1 or 2) {
            int length=horizontal?H:W;
            (left,right)=(length-right,length-left);
        }
        var p=horizontal?Copy(first,left,last+1,right):Copy(left,first,right,last+1);
        var b=p.area;
        double fade=Smooth(t/.15)*Smooth((1-t)/.15);
        for(int pos=first;pos<=last;pos++) {
            double along=(pos-center)/span;
            double beam=fade*Math.Pow(.5+.5*Math.Cos(Math.PI*along),1.25);
            double v=reverse?-along:along;
            if(motion.effect==4)beam=fade*(v>0?Math.Exp(-v*v*115):Math.Exp(v*3)) * 1.45;
            if(motion.effect==5)beam*=Math.Pow(.5+.5*Math.Cos(v*6*Math.PI),5)*1.65;
            if(motion.effect==6)beam=fade*Math.Exp(-v*v*124);
            int cross=edge is 0 or 3?path[pos]:(horizontal?H:W)-1-path[pos];
            for(int j=-radius;j<=radius;j++) {
                int x=horizontal?pos:cross+j,y=horizontal?cross+j:pos;
                if(x<0||y<0||x>=W||y>=H)continue;
                double d=j/Math.Max(.7,unit);
                double shine=.84*Math.Exp(-d*d*.78)+.20*Math.Exp(-d*d*.115);
                if(motion.effect==6)shine=.82*Math.Exp(-d*d*.015);
                Illuminate(p.pixels,((y-b.Y)*b.Width+x-b.X)*4,beam*shine);
            }
        }
        return p;
    }
    public Patch At(double phase) {
        double t=(phase-Math.Floor(phase))*(motion.route switch {2 or 3=>4,4 or 5=>1,_=>2});
        int side=(int)t;
        t-=side;
        if(motion.route<2)side=side*2+motion.route;
        else if(motion.route==3)side=3-side;
        else if(motion.route>=4)side=(motion.route-4)*2;
        int corner=motion.route==3?side:(side+1)%4;
        if(motion.effect>=7)return t>.04 && t<.96?Corner(corner,(t-.04)/.92):null;
        if(motion.effect==2)return t>.10 && t<.65?Spark(corner,(t-.10)/.55):null;
        double end=motion.effect==3?.68:.79;
        if(t>.05 && t<end)return Sweep(side,(t-.05)/(end-.05));
        if(motion.effect==3 && t>.73 && t<.96)return Spark(corner,(t-.73)/.23);
        return null;
    }
    public void Preview(WriteableBitmap buffer,ref Int32Rect previous,double phase) {
        var patch=At(phase);
        if(!previous.IsEmpty)buffer.WritePixels(previous,source,W*4,4*(previous.Y*W+previous.X));
        if(patch!=null)buffer.WritePixels(patch.area,patch.pixels,patch.area.Width*4,0);
        previous=patch?.area??Int32Rect.Empty;
    }
}
#endif
