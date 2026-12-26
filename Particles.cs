#if MURDER_BOARD
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using static MurderBoard.UI;

namespace MurderBoard;

sealed class MotifLayer {
    public string asset="";
    internal BitmapSource Art;
    public int source,layout,orientation,scale=10,opacity=55,angle,cols=7,rows=5,inset=9,x=50,y=50,jitter,variation;
    public static readonly string[] Layouts={"整列","千鳥","ランダム","四隅","上下","左右","縁を一周","円周","位置指定","斜め格子"};
    public static readonly string[] Directions={"向きを揃える","交互に左右反転","交互に半回転","中心から外向き","中心へ内向き","ランダム","四方向に回転","上下左右を鏡映"};
    public static readonly int Emblems=CardDesign.Families.Length+1,Patterns=Emblems+CardDesign.Styles.Length;
    public static readonly int Decorations=Patterns+CardDesign.Patterns.Length-2;
    static readonly int[] Extras={1,2,3,4,5,6,8,9,10,11,12,13};
    public static int OrnamentId(int id)=>Extras[id-Decorations];
    public static readonly string[] Sources=new[]{"なし","読み込んだ画像"}
        .Concat(CardDesign.Families.Skip(1)).Concat(CardDesign.Styles.Select(n=>"紋章・"+n))
        .Concat(CardDesign.Patterns.Skip(2).Select(n=>"地模様・"+n))
        .Concat(Extras.Select(i=>"飾り・"+CardDesign.Motifs[i])).ToArray();
}

sealed partial class CardArt {
    Drawing Particle(MotifLayer s) {
        if(s.source==1) {
            var art=s.Art??throw new ArgumentException("モチーフに使う画像を読み込んでください。");
            double z=100d/Math.Max(art.PixelWidth,art.PixelHeight);
            return new ImageDrawing(art,new Rect(-art.PixelWidth*z/2,-art.PixelHeight*z/2,art.PixelWidth*z,art.PixelHeight*z));
        }
        var tile=new DrawingGroup();
        using(var dc=tile.Open()) {
            var basis=d.Copy();
            if(s.source>=MotifLayer.Emblems && s.source<MotifLayer.Patterns)basis.style=s.source-MotifLayer.Emblems;
            var brush=new CardArt(basis,dc,200,200);
            brush.SetupDecoration();
            if(s.source<MotifLayer.Emblems)brush.Symbol(new Random(d.seed),s.source-1,49);
            else if(s.source<MotifLayer.Patterns)brush.Emblem(0,0,49,detail);
            else if(s.source>=MotifLayer.Decorations) {
                int kind=MotifLayer.OrnamentId(s.source);
                brush.motif=kind;
                if(kind>=8)brush.OrnateLeaf(kind,brush.detail);
                else if(kind==5)brush.Cracks(new Random(d.seed),90,90);
                else brush.Ornament(new Random(d.seed),0,0,40);
            } else {
                brush.pattern=s.source-MotifLayer.Patterns+2;
                dc.PushClip(new EllipseGeometry(new Point(),50,50));
                brush.Move(-50,-50);
                if(brush.pattern>=56) {
                    brush.Scale(.5,.5);
                    brush.Panorama();
                    brush.Pop();
                } else brush.BackgroundPattern(new Random(d.seed));
                brush.Pop(2);
            }
        }
        if(s.source>=MotifLayer.Decorations && !tile.Bounds.IsEmpty) {
            var b=tile.Bounds;
            var fit=Matrix.Identity;
            fit.Translate(-b.X-b.Width/2,-b.Y-b.Height/2);
            double z=100/Math.Max(b.Width,b.Height);
            fit.Scale(z,z);
            tile.Transform=new MatrixTransform(fit);
        }
        tile.Freeze();
        return tile;
    }
    void DrawParticles() {
        var s=d.stamp;
        if(s.source==0)return;
        if(s.source==1 && s.Art==null)throw new ArgumentException("モチーフに使う画像を読み込んでください。");
        if(s.opacity==0)return;
        var tile=Particle(s);
        var random=new Random(unchecked(d.seed*103+179));
        int n=0;
        double inset=s.inset*4.8,l=w-inset*2,b=h-inset*2;
        double dx=l/Math.Max(1,s.cols-1),dy=b/Math.Max(1,s.rows-1);
        g.PushOpacity(s.opacity*.01);
        void Place(double x,double y,int parity) {
            double Rand()=>random.NextDouble()*2-1;
            if(s.layout!=8) {
                x+=Rand()*s.jitter*.005*Math.Min(dx,100);
                y+=Rand()*s.jitter*.005*Math.Min(dy,100);
            }
            double rotation=Rand()*180;
            double z=s.scale*.048*(s.layout==8?1:1+Rand()*s.variation*.01);
            double a=s.orientation switch {
                2=>180*(parity%2),3 or 4=>Math.Atan2(y-h*.5,x-w*.5)*180/Math.PI+(s.orientation==3?90:-90),
                5=>rotation,6=>90*(n%4),_=>0
            };
            Move(x,y);
            bool flip=s.orientation==1 && parity%2==1 || s.orientation==7 && x>w/2;
            Scale(flip?-z:z,s.orientation==7 && y>h/2?-z:z);
            Turn(s.angle+a);
            g.DrawDrawing(tile);Pop(3);
            n++;
        }
        double X(int i)=>s.cols==1?w/2:inset+i*dx;
        double Y(int j)=>s.rows==1?h/2:inset+j*dy;
        switch(s.layout) {
            case 3:Place(inset,inset,0);Place(w-inset,inset,1);Place(w-inset,h-inset,0);Place(inset,h-inset,1);break;
            case 4:case 5:case 6:
                if(s.layout!=5)for(int i=0;i<s.cols;i++){Place(X(i),inset,i);Place(X(i),h-inset,i+1);}
                if(s.layout!=4)for(int j=0;j<s.rows;j++){
                    if(s.layout==6 && s.cols>1 && s.rows>1 && (j==0 || j==s.rows-1))continue;
                    Place(inset,Y(j),j);Place(w-inset,Y(j),j+1);
                }
                break;
            case 7:
                for(int i=0;i<s.cols;i++){
                    double r=i*2*Math.PI/s.cols;
                    Place(w/2+Math.Sin(r)*l/2,h/2-Math.Cos(r)*b/2,i);
                }
                break;
            case 8:Place(w*s.x/100,h*s.y/100,0);break;
            default:
                for(int j=0;j<s.rows;j++)for(int i=0;i<s.cols;i++) {
                    if(s.layout==2)Place(inset+random.NextDouble()*l,inset+random.NextDouble()*b,i+j);
                    else {
                        double shift=s.layout==1?j%2*.5:s.layout==9?(j%4)*.25:0;
                        if(shift>0 && s.cols>1 && i==s.cols-1)continue;
                        Place(X(i)+(s.cols>1?shift*dx:0),Y(j),i+j);
                    }
                }
                break;
        }
        Pop();
    }
}

sealed partial class DesignDialog {
    readonly ComboBox particle=Choices(Array.Empty<string>()),category=Choices(new[]{"なし・画像","模様・マーク","テーマの紋章","地模様","飾り"}),gridMode=Choices(MotifLayer.Layouts),direction=Choices(MotifLayer.Directions);
    readonly Slider stampScale=Range(1,100),stampOpacity=Range(0,100),stampAngle=Range(-180,180),
        cols=Range(1,32),rows=Range(1,32),inset=Range(0,45),posX=Range(0,100),posY=Range(0,100),
        jitter=Range(0,100),variation=Range(0,95);
    readonly Image particleImage=new(){Width=36,Height=36,Stretch=Stretch.Uniform};
    readonly Expander particles=new(){Header=Text("モチーフを粒子として配置",14,Accent,true)};
    static readonly int[] Starts={0,2,MotifLayer.Emblems,MotifLayer.Patterns,MotifLayer.Decorations,MotifLayer.Sources.Length};
    int ParticleId=>Starts[Math.Max(0,category.SelectedIndex)]+Math.Max(0,particle.SelectedIndex);
    void ChooseParticle(int id) {
        int group=Array.FindLastIndex(Starts,start=>start<=id);
        category.SelectedIndex=group;
        particle.SelectedIndex=id-Starts[group];
    }
    FrameworkElement ParticleControls(){
        void Set(BitmapSource art) {
            particleImage.Source=d.stamp.Art=art;
            d.stamp.asset="";
            ChooseParticle(art==null?0:1);
            Queue();
        }
        void ProjectImage() {
            var key=Dialogs.Pick(this,project,"粒子に使うモチーフ");
            if(key!=null)Set(project.Images[key].Original());
        }
        void Import() {
            var dlg=new OpenFileDialog{Filter="画像|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff"};
            if(dlg.ShowDialog(this)==true)Set(DesignStore.LoadImage(dlg.FileName));
        }
        var cx=SliderLabel("列数・個数",cols);var cy=SliderLabel("行数",rows);
        var ix=SliderLabel("中心 X %",posX);var iy=SliderLabel("中心 Y %",posY);
        var edge=SliderLabel("縁の余白 %",inset);
        var offset=SliderLabel("位置の揺れ",jitter);var resize=SliderLabel("大小の差",variation);
        var settings=Col(Field("並べ方",gridMode),Field("向き",direction),cx,cy,ix,iy,edge,
            SliderLabel("サイズ %",stampScale),SliderLabel("濃さ %",stampOpacity),SliderLabel("角度 °",stampAngle),offset,resize);
        void RefreshLayer() {
            int m=gridMode.SelectedIndex;
            void Show(UIElement control,bool visible)=>control.Visibility=visible?Visibility.Visible:Visibility.Collapsed;
            Show(settings,ParticleId>0);
            Show(cx,m is not (3 or 5 or 8));Show(cy,m is not (3 or 4 or 7 or 8));
            Show(ix,m==8);Show(iy,m==8);Show(edge,m!=8);Show(offset,m!=8);Show(resize,m!=8);
            Queue();
        }
        void Group() {
            int i=category.SelectedIndex;
            if(i<0)return;
            particle.ItemsSource=MotifLayer.Sources.Skip(Starts[i]).Take(Starts[i+1]-Starts[i]).ToArray();
            particle.SelectedIndex=0;
        }
        Group();
        category.SelectionChanged+=(_,__)=>Group();
        foreach(var combo in new[]{particle,gridMode,direction})combo.SelectionChanged+=(_,__)=>RefreshLayer();
        particles.Content=Col(category,particle,Docked(Cells(2,Btn(project.Standalone?"制作フォルダ":"プロジェクト",ProjectImage),Btn("画像読込",Import)),
            left:particleImage,right:Btn("解除",()=>Set(null))),settings);
        RefreshLayer();
        return particles;
    }
    void LoadParticles(MotifLayer s) {
        d.stamp=s;particleImage.Source=s.Art;ChooseParticle(s.source);
        gridMode.SelectedIndex=s.layout;direction.SelectedIndex=s.orientation;
        stampScale.Value=s.scale;stampOpacity.Value=s.opacity;stampAngle.Value=s.angle;
        cols.Value=s.cols;rows.Value=s.rows;inset.Value=s.inset;posX.Value=s.x;posY.Value=s.y;
        jitter.Value=s.jitter;variation.Value=s.variation;particles.IsExpanded=s.source!=0;
    }
    void ReadParticles() {
        var s=d.stamp;
        s.source=ParticleId;s.layout=gridMode.SelectedIndex;s.orientation=direction.SelectedIndex;
        s.scale=(int)stampScale.Value;s.opacity=(int)stampOpacity.Value;s.angle=(int)stampAngle.Value;
        s.cols=(int)cols.Value;s.rows=(int)rows.Value;s.inset=(int)inset.Value;s.x=(int)posX.Value;s.y=(int)posY.Value;
        s.jitter=(int)jitter.Value;s.variation=(int)variation.Value;
    }
}
#endif
