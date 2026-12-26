#if MURDER_BOARD
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MurderBoard;

// Only measured properties are transferred to the recipe. The sampled image
// is never used as an art layer and does not need to ship with the project.
sealed class CardReference {
    public static readonly string[] Names={"夜会の表紙","花の緞帳","月夜の聖堂","水晶宮","天使の羽衣","古い魔導書"};
    static readonly string[] Base={"755254","D79DCE","293355","5D94AA","CAD8EE","DFBB85"};
    static readonly string[] Trim={"A80D37","952158","E5C586","9AF9FF","CE984C","704631"};
    readonly int w,h;
    readonly Color[] pixels;
    readonly int width,height;
    readonly string field,edge;
    readonly bool light,plain,thin,starry;
    readonly int fade,seed,symmetry;
    readonly List<(int top,int bottom,int left,int right)> rows=new();
    static double L(Color c)=>.299*c.R+.587*c.G+.114*c.B;
    static int Sat(Color c)=>Math.Max(c.R,Math.Max(c.G,c.B))-Math.Min(c.R,Math.Min(c.G,c.B));
    static string Code(Color c)=>$"{c.R:X2}{c.G:X2}{c.B:X2}";
    static int Limit(double n,int a,int b)=>Math.Max(a,Math.Min(b,(int)Math.Round(n)));
    Color At(int x,int y)=>pixels[y*w+x];
    static Color Typical(IEnumerable<Color> source) {
        var a=source.OrderBy(L).ToArray();
        return a.Length==0?Colors.Gray:a[a.Length/2];
    }
    public string Summary=>"#"+this.field+"  /  #"+edge+"　"+(rows.Count==0?"文字位置は手動":rows.Count+" 行を推定");
    public CardReference(BitmapSource input) {
        width=input.PixelWidth;height=input.PixelHeight;
        if(Math.Min(width,height)<16 || Math.Max(width,height)>6*Math.Min(width,height))
            throw new ArgumentException("縦横比が6倍以内で、各辺16px以上の画像を選んでください。");
        double factor=240d/Math.Min(width,height);
        var scaled=new TransformedBitmap(input,new ScaleTransform(factor,factor));
        var bmp=new FormatConvertedBitmap(scaled,PixelFormats.Bgra32,null,0);
        w=bmp.PixelWidth;h=bmp.PixelHeight;
        var bytes=new byte[w*h*4];bmp.CopyPixels(bytes,w*4,0);
        pixels=new Color[w*h];
        for(int i=0;i<pixels.Length;i++)pixels[i]=bytes[i*4+3]<50?Colors.White:Color.FromRgb(bytes[4*i+2],bytes[4*i+1],bytes[4*i]);
        var center=new List<Color>();var border=new List<Color>();var middle=new List<Color>();
        double texture=0,lr=0,tb=0,turn=0;
        int count=0,s=0;
        for(int y=2;y<h-2;y++)for(int x=2;x<w-2;x++) {
            var c=At(x,y);
            int dist=Math.Min(Math.Min(x,w-1-x),Math.Min(y,h-1-y));
            double diff=Math.Abs(L(c)-L(At(x-2,y)))+Math.Abs(L(c)-L(At(x,y-2)));
            if(dist<16) {
                border.Add(c);texture+=diff;lr+=Math.Abs(L(c)-L(At(w-1-x,y)));
                tb+=Math.Abs(L(c)-L(At(x,h-1-y)));turn+=Math.Abs(L(c)-L(At(w-1-x,h-1-y)));
                s=unchecked(s*31+c.R+c.B);
            } else if(diff<22) {
                if(dist>45 && Math.Abs(2*x-w)<w*.6)center.Add(c);
                if(dist>22 && dist<34)middle.Add(c);
            }
            if(dist>45 && diff>6 && diff<22)count++;
        }
        seed=s&0x7fffffff;
        var bg=Typical(center);
        light=L(bg)>146;field=Code(bg);
        var vivid=border.OrderByDescending(Sat).Take(Math.Max(10,border.Count/4));
        var rim=Typical(vivid);
        edge=Code(Sat(rim)<16?Typical(border.OrderByDescending(c=>Math.Abs(L(c)-L(bg))).Take(border.Count/4)):rim);
        fade=Limit((L(bg)-L(Typical(middle)))*120/Math.Max(36,L(bg))+18,12,94);
        texture/=border.Count;
        plain=texture<6;thin=texture<15;starry=count>center.Count*.3;
        double err=Math.Min(turn,Math.Min(lr,tb));
        symmetry=err/border.Count>43?4:Math.Max(lr,tb)<err*1.65?0:err==lr?2:err==tb?3:1;
        FindRows();
    }
    // Detect lines by high-contrast strokes, ignoring the outer ornamental band.
    void FindRows() {
        int start=-1,last=-1,left=w,right=0;
        var strokes=new int[h];
        for(int y=h/7;y<=h-h/9;y++) {
            int first=w,end=0,hits=0;
            for(int x=w/10;x<w-w/10;x++) {
                double mid=L(At(x,y));
                if(Math.Max(Math.Abs(mid-L(At(x-2,y))),Math.Abs(mid-L(At(x+2,y))))<64)continue;
                first=Math.Min(first,x);end=x;hits++;
            }
            strokes[y]=hits;
            if(hits>=Math.Max(5,w/50) && end-first>=w/18) {
                if(start<0)start=y;
                left=Math.Min(left,first);right=Math.Max(right,end);last=y;
            }
            if(start>=0 && (y>last || y==h-h/9)) {
                if(last-start>=4 && last-start<h/3) {
                    // Thick outlines can bridge a narrow gap between two large lines.
                    int height=last-start+1;
                    if(height>41) {
                        int cut=Enumerable.Range(start+height*2/5,height/5).OrderBy(i=>strokes[i]).First();
                        if(strokes[cut]<.45*strokes.Skip(start).Take(height).Average()) {
                            rows.Add((start,cut-1,left,right));start=cut+1;
                        }
                    }
                    rows.Add((start,last,left,right));
                }
                start=-1;left=w;right=0;
            }
        }
    }
    static TextFinish Ink(bool bright,string tone) {
        var c=(Color)ColorConverter.ConvertFromString("#"+tone);
        string dark=$"{c.R/3:X2}{c.G/3:X2}{c.B/3:X2}";
        return new TextFinish{fill=1,weight=3,color=bright?"210F18":"FFF4E9",line=bright?"FFF5EE":dark,width=bright?2.75:5};
    }
    public static void Palette(CardDesign d,int index) {
        d.color=Base[index];d.accent=Trim[index];d.brightness=50;
    }
    public static CardDesign Fantasy(CardDesign basis,int index,int seed) {
        var d=basis.Copy();
        d.style=1;d.seed=seed;d.frame=9+index;d.motif=8+index;d.placement=1;
        d.surface=new[]{1,2,6,5,2,4}[index];d.shade=new[]{81,56,68,45,61,58}[index];
        d.pattern=new[]{1,1,11,13,12,10}[index];d.strength=12;d.heading=5;
        d.interior=0;d.symmetry=0;d.symmetryChosen=true;Palette(d,index);
        d.ramp=new ColorRamp();d.plain=false;d.image="";
        d.titleFont=d.bodyFont="Yu Mincho";d.manualText=true;d.centered=false;
        bool bright=index is 1 or 4 or 5;
        d.titleFinish=Ink(bright,d.accent);d.bodyFinish=Ink(bright,d.accent);
        d.bodyFinish.width=2;
        d.titleX=50;d.bodyX=11;d.margin=10;d.bottom=9;d.lineSpacing=120;
        bool cover=string.IsNullOrWhiteSpace(d.body);
        d.titleY=cover?50:23;d.titleSize=cover?56:36;d.letter=27;d.top=cover?34:33;
        d.size=8;
        return d;
    }
    public static CardDesign Cover(CardDesign basis,string backName="") {
        var d=Fantasy(basis,0,basis.seed);
        d.title=basis.title;d.body="";d.titleY=50;d.titleSize=56;
        d.bodyRuns=Array.Empty<LetterRun>();
        d.labels=Array.Empty<FreeLabel>();
        if(!string.IsNullOrWhiteSpace(backName))d.Rename(backName);
        d.size=basis.size;d.nativeWidth=basis.nativeWidth;d.nativeHeight=basis.nativeHeight;
        d.titleFont=basis.titleFont;d.accent=basis.accent;d.titleFinish=Ink(false,d.accent);
        var c=(Color)ColorConverter.ConvertFromString("#"+basis.color);
        d.color=$"{(int)(c.R*.45+20):X2}{(int)(c.G*.45+12):X2}{(int)(c.B*.45+17):X2}";
        return d;
    }
    public CardDesign Match(CardDesign basis,int variant,int offset) {
        int first=plain?5:thin?4:light?1:0;
        int index=(first+variant)%6;
        var d=Fantasy(basis,index,unchecked(seed+offset+variant*4717)&0x7fffffff);
        d.color=field;d.accent=edge;d.symmetry=symmetry;d.shade=fade;
        d.surface=light?2:1;
        if(variant==0 && (plain || thin)) {
            d.frame=plain?6:2;d.motif=7;d.surface=0;
        }
        if(variant==0 && !plain && !thin)d.motif=light?9:8;
        d.pattern=variant==0?(starry?8:1):d.pattern;
        d.titleFinish=Ink(light,edge);d.bodyFinish=Ink(light,edge);d.bodyFinish.width=2;
        double scale=Math.Min(1,4096d/Math.Max(width,height));
        d.nativeWidth=(int)Math.Round(width*scale);d.nativeHeight=(int)Math.Round(height*scale);
        d.size=Array.IndexOf(CardDesign.Sizes,(d.nativeWidth,d.nativeHeight));
        if(d.size<0)d.size=CardDesign.OriginalSize;
        ApplyText(d);
        return d;
    }
    void ApplyText(CardDesign d) {
        if(rows.Count==0)return;
        double unit=480d/Math.Min(w,h);
        var first=rows[0];
        int high=first.bottom-first.top+1;
        bool hasTitle=Math.Abs(first.right+first.left-w)<w*.14 && (rows.Count==1 ||
            high>1.12*(rows.Last().bottom-rows.Last().top) || rows[1].top-first.bottom>high*.6);
        int count=hasTitle?1:0;
        while(count>0 && count<rows.Count && count<4) {
            var r=rows[count];
            if(Math.Abs(r.right+r.left-w)>w*.14 || r.bottom-r.top+1<high*.83 || r.top-rows[count-1].bottom>high*.65)break;
            count++;
        }
        bool bodyOnly=string.IsNullOrWhiteSpace(d.title) && !string.IsNullOrWhiteSpace(d.body);
        if(count>0 && !bodyOnly) {
            d.titleX=Limit((first.right+first.left)*50d/w,5,95);
            d.titleY=Limit((first.top+rows[count-1].bottom)*50d/h,4,96);
            d.titleSize=Limit(high*unit*.99,9,80);
        }
        var body=rows.Skip(bodyOnly?0:count).ToArray();
        if(body.Length==0) {
            if(!string.IsNullOrWhiteSpace(d.body) && d.titleY>=32) {
                d.titleY=22;d.titleSize=Math.Min(38,d.titleSize);d.top=34;
            }
            return;
        }
        var heights=body.Select(r=>r.bottom-r.top+1).OrderBy(v=>v).ToArray();
        double em=heights[heights.Length/2]*unit;
        d.letter=Limit(em,12,45);
        d.bodyX=Limit(body.Min(r=>r.left)*100d/w,1,75);
        d.top=Limit(body[0].top*100d/h-1,1,90);
        d.margin=Limit(99-body.Max(r=>r.right)*100d/w,1,15);
        d.bottom=Limit(98-body.Last().bottom*100d/h,2,12);
        if(body.Length>1) {
            var gaps=body.Zip(body.Skip(1),(a,b)=>b.top-a.top).OrderBy(v=>v).ToArray();
            d.lineSpacing=Limit(gaps[(gaps.Length-1)/3]*unit*100/d.letter,105,180);
        }
    }
}
#endif
