#if MURDER_BOARD
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using static MurderBoard.UI;

namespace MurderBoard;

// A face is staged separately from its card. Neither previews nor file generation
// modify card references. The editor commits all successful results as one undo.
sealed class BatchFace {
    public Card Card;
    public bool Front;
    public CardDesign Design;
    public BitmapSource Image;
    public string Key;
    public string Label=>Card.FaceName(Front)+(Front?"　表面":"　裏面");
    public string Current=>Front?Card.args["frontImage"]:Card.back;
    public void Commit() {
        if(Front)Card.args["frontImage"]=Key;
        else Card.back=Key;
    }
}

sealed class BatchDesignDialog:Window {
    readonly Project project;
    readonly Board board;
    readonly DesignStore store;
    readonly List<Card> picked;
    readonly HashSet<Card> targets=new();
    readonly Dictionary<string,CardDesign> recipes=new();
    readonly Dictionary<Card,string> locations=new();
    readonly TextBox search=Box();
    readonly StackPanel rows=new();
    readonly WrapPanel previews=new();
    readonly ScrollViewer scroll;
    readonly TextBlock summary=Text("",13,Accent,true),source=Text("",14,Ink,true),status=Note("");
    readonly ComboBox sides=Choices(new[]{"表面のみ","裏面のみ","両面"});
    readonly ComboBox saved=new(){Width=192};
    readonly CheckBox changes=Check("編集した項目だけを反映",true),convert=Check("画像のみの面も作り直す");
    readonly CheckBox motion=Check("光の演出"),decoration=Check("テーマ・装飾",true),palette=Check("配色・明るさ",true),
        nameStyle=Check("カード名の書式",true),textStyle=Check("本文の書式",true),
        layout=Check("文字位置・余白",true),stampGroup=Check("モチーフ粒子"),background=Check("持ち込み画像"),dimensions=Check("画像サイズ");
    readonly Button apply,useSaved;
    readonly FrameworkElement groups;
    readonly List<BatchFace> staged=new();
    CardDesign baseline,draft;
    BitmapSource draftImage;
    int revision;
    bool busy,customSource;
    public BatchDesignDialog(Window owner,Project project,Board board,List<Card> picked) {
        this.project=project;this.board=board;this.picked=picked;
        store=new DesignStore(project);
        Setup(this,"カードデザインの一括変更"+(project.MurderSettings?"　｜　MZMurder":""),1220,820,owner);
        MinWidth=1000;MinHeight=620;
        foreach(var card in board.cards) {
            var ids=board.items.Where(p=>p.kind=="card" && p.card==card.key).Select(p=>"#"+p.id).ToArray();
            locations[card]=ids.Length==0?"未配置":project.MurderSettings?string.Join("  ",ids):$"{ids.Length} 枚配置";
        }
        targets.UnionWith(picked);
        var selected=Btn("盤面の選択に戻す",()=>{targets.Clear();targets.UnionWith(picked);SelectionUpdated();});
        selected.IsEnabled=picked.Count>0;
        var left=Docked(Scroll(rows),Col(Text("対象カード",16,Ink,true),summary,Field(project.MurderSettings?"カード名・ピクチャ番号で検索":"カード名で検索",search),
            Cells(2,Btn("表示分を選択",()=>{targets.UnionWith(VisibleCards());SelectionUpdated();}),
                Btn("全解除",()=>{targets.Clear();SelectionUpdated();})),selected),
            Note("同じカードのすべての配置に反映します。「見本」でそのカードの書式を使えます。"));
        left.Width=293;left.Margin=new Thickness(0,0,12,0);
        saved.ItemsSource=store.Names();
        if(saved.Items.Count>0)saved.SelectedIndex=0;
        useSaved=Btn("保存書式を使う",LoadSaved);
        useSaved.IsEnabled=saved.Items.Count>0;
        var toolbar=Docked(source,left:Row(Text("対象面",12,Dim),sides),
            right:Row(Btn("書式を編集",Edit,true),saved,useSaved));
        groups=Fill(new WrapPanel(),decoration,palette,nameStyle,textStyle,layout,stampGroup,background,dimensions,motion);
        var note=Note("画像内の文字は抽出できません。作り直す場合、表はカード名と表キャプション、裏は文字なしになります。");
        var options=Col(toolbar,Docked(Text("オフの場合は下のチェック項目を見本にそろえます。",12,Dim),left:changes),
            groups,Docked(note,left:convert),Text("プレビュー　　変更前 → 変更後　　変更後の画像をクリックして拡大",13,Accent,true));
        scroll=Scroll(previews);
        previews.SizeChanged+=(_,__)=>{
            double width=previews.ActualWidth;
            if(width>340)previews.ItemWidth=Math.Floor(width/Math.Max(1,Math.Floor(width/340)));
        };
        var cancel=Btn("キャンセル",Close);cancel.IsCancel=true;
        apply=Btn("一括反映",Publish,true);
        var footer=Docked(status,right:Row(cancel,apply));footer.MinHeight=51;
        Content=Frame(Docked(Docked(Frame(scroll,Slate,6),options),bottom:footer,left:left),Paper,12);
        search.TextChanged+=(_,__)=>ListCards();
        sides.SelectionChanged+=(_,__)=>Guard(()=>{if(!customSource)DefaultSource();ListCards();Refresh();});
        foreach(var box in new[]{decoration,palette,nameStyle,textStyle,layout,stampGroup,background,dimensions,motion,convert,changes})
            box.Click+=(_,__)=>{if(box!=convert)customSource=true;Refresh();};
        Closing+=(_,e)=>e.Cancel=busy;
        Closed+=(_,__)=>revision++;
        DefaultSource();ListCards();Refresh();
    }
    IEnumerable<Card> VisibleCards()=>board.cards.Where(c=>(c.name+" "+c.backName+" "+locations[c]).IndexOf(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)>=0);
    void SelectionUpdated() {
        if(!customSource)DefaultSource();
        ListCards();Refresh();
    }
    void ListCards() {
        rows.Children.Clear();
        foreach(var card in VisibleCards()) {
            var check=Check("",targets.Contains(card),on=>{
                if(on)targets.Add(card);else targets.Remove(card);
                if(!customSource)DefaultSource();
                Refresh();
            });
            var title=Text(card.FaceName(sides.SelectedIndex!=1),13,Ink,true);var ids=Text(locations[card],12,Dim);
            var sample=Btn("見本",()=>UseCard(card,true));sample.Padding=new Thickness(5,3,5,3);
            var row=Docked(Col(title,ids),left:Row(check,Preview(project,sides.SelectedIndex==1?card.back:card.args["frontImage"],47,39)),right:sample);
            row.ToolTip=title.Text+"\n"+locations[card];
            row.Margin=new Thickness(0,2,0,2);
            row.MouseLeftButtonDown+=(_,e)=>{
                if(check.IsMouseOver || sample.IsMouseOver)return;
                check.IsChecked=check.IsChecked!=true;
                check.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));e.Handled=true;
            };
            rows.Children.Add(row);
        }
    }
    CardDesign Recipe(string key) {
        if(string.IsNullOrEmpty(key))return null;
        if(!recipes.TryGetValue(key,out var value))recipes[key]=value=store.Face(key);
        if(value!=null)store.ResolveStamp(value);
        return value;
    }
    IEnumerable<BatchFace> Faces(Card card) {
        if(sides.SelectedIndex!=1)yield return new BatchFace{Card=card,Front=true};
        if(sides.SelectedIndex!=0)yield return new BatchFace{Card=card,Front=false};
    }
    CardDesign Start(BatchFace face) {
        var d=new CardDesign{frame=0,expandedPatterns=true,seed=CardDesign.Samples[0],title=face.Front?face.Card.name:face.Card.backName??"",
            body=face.Front?face.Card.args["frontCaption"]:""};
        if(project.Images.TryGetValue(face.Current,out var asset)) {
            d.size=CardDesign.OriginalSize;d.nativeWidth=(int)Math.Round(asset.Width);d.nativeHeight=(int)Math.Round(asset.Height);
        }
        return d;
    }
    // Match defaults used when the single-face editor opens older recipes.
    internal static CardDesign Normalize(CardDesign design) {
        var copy=design.Copy();
        copy.interior=Math.Max(0,copy.interior);
        if(string.IsNullOrEmpty(copy.accent))copy.accent=CardDesign.Accent(copy.style);
        if(string.IsNullOrEmpty(copy.titleFont))copy.titleFont=CardDesign.Fonts[copy.font];
        if(string.IsNullOrEmpty(copy.bodyFont))copy.bodyFont=CardDesign.Fonts[copy.font];
        if(copy.titleSize==0)copy.titleSize=copy.frame==8 && string.IsNullOrWhiteSpace(copy.body)?
            Math.Min(58,copy.letter+17):Math.Min(41,copy.letter+12);
        return copy;
    }
    void DefaultSource() {
        var pool=picked.Concat(board.cards).Where(targets.Contains).Distinct().ToList();
        var card=pool.FirstOrDefault(c=>Faces(c).Any(f=>Recipe(f.Current)!=null))??pool.FirstOrDefault()??board.cards.First();
        UseCard(card,false);
    }
    void UseCard(Card card,bool manual) {
        var face=Faces(card).FirstOrDefault(f=>Recipe(f.Current)!=null)??Faces(card).First();
        var original=Recipe(face.Current);
        if(manual && original==null)throw new ArgumentException("この面には編集用データがありません。生成したカードか保存書式を選んでください。");
        SetSource(original??Start(face),original==null?"新しいデザイン":face.Label,manual);
    }
    void SetSource(CardDesign value,string label,bool manual) {
        store.ResolveStamp(value);baseline=Normalize(value);draft=baseline.Copy();draftImage=null;
        source.Text="見本　"+label;source.ToolTip=source.Text;
        customSource=manual;changes.IsChecked=!manual;
        if(manual)Refresh();
    }
    void LoadSaved() {
        if(saved.SelectedItem is not string name)return;
        var value=Json.Read<CardDesign>(store.Template(name));
        var face=board.cards.Where(targets.Contains).SelectMany(Faces).FirstOrDefault();
        if(face!=null) {
            var sample=Recipe(face.Current)??Start(face);
            value.title=sample.title;value.body=sample.body;
            value.titleRuns=sample.titleRuns;value.bodyRuns=sample.bodyRuns;
        }
        SetSource(value,name,true);
    }
    void Edit() {
        var dialog=new DesignDialog(this,project,draft,draftImage);
        if(dialog.ShowDialog()!=true)return;
        draft=dialog.Draft;draftImage=dialog.DraftImage;
        customSource=true;
        source.Text="編集中　"+CardDesign.Styles[draft.style];source.ToolTip=source.Text;
        saved.ItemsSource=store.Names();
        useSaved.IsEnabled=saved.Items.Count>0;
        if(saved.Items.Count>0)saved.SelectedIndex=0;
        Refresh();
    }
    bool Prepare(BatchFace face) {
        var original=Recipe(face.Current);
        if(original==null && convert.IsChecked!=true)return false;
        var a=Normalize(original??Start(face));
        var b=draft;var old=baseline;
        bool delta=changes.IsChecked==true;
        var result=a.Copy();
        T Pick<T>(CheckBox group,T was,T next,T keep)=>
            (delta?!EqualityComparer<T>.Default.Equals(was,next):group.IsChecked==true)?next:keep;
        ColorRamp Ramp(CheckBox group,ColorRamp was,ColorRamp next,ColorRamp keep)=>new() {
            kind=Pick(group,was.kind,next.kind,keep.kind),reach=Pick(group,was.reach,next.reach,keep.reach),
            x=Pick(group,was.x,next.x,keep.x),y=Pick(group,was.y,next.y,keep.y),angle=Pick(group,was.angle,next.angle,keep.angle)
        };
        TextFinish Finish(CheckBox group,TextFinish was,TextFinish next,TextFinish keep) {
            // Only the properties edited on the sample should override individual cards.
            T Part<T>(Func<TextFinish,T> get)=>Pick(group,get(was),get(next),get(keep));
            return new TextFinish {
                ramp=Ramp(group,was.ramp,next.ramp,keep.ramp),
                fill=Part(f=>f.fill),weight=Part(f=>f.weight),italic=Part(f=>f.italic),color=Part(f=>f.color),end=Part(f=>f.end),
                width=Part(f=>f.width),line=Part(f=>f.line),outerWidth=Part(f=>f.outerWidth),outer=Part(f=>f.outer),
                shadow=Part(f=>f.shadow),opacity=Part(f=>f.opacity),blur=Part(f=>f.blur),x=Part(f=>f.x),y=Part(f=>f.y),
                halo=Part(f=>f.halo),glow=Part(f=>f.glow),radius=Part(f=>f.radius)
            };
        }
        var s=result.stamp;
        int PartValue(Func<MotifLayer,int> get)=>Pick(stampGroup,get(old.stamp),get(b.stamp),get(a.stamp));
        s.source=PartValue(v=>v.source);
        s.layout=PartValue(v=>v.layout);
        s.orientation=PartValue(v=>v.orientation);
        s.angle=PartValue(v=>v.angle);
        s.cols=PartValue(v=>v.cols);
        s.rows=PartValue(v=>v.rows);
        s.scale=PartValue(v=>v.scale);
        s.opacity=PartValue(v=>v.opacity);
        s.x=PartValue(v=>v.x);
        s.y=PartValue(v=>v.y);
        s.jitter=PartValue(v=>v.jitter);
        s.variation=PartValue(v=>v.variation);
        s.inset=PartValue(v=>v.inset);
        bool replaceArt=delta?old.stamp.asset!=b.stamp.asset || old.stamp.Art!=b.stamp.Art:stampGroup.IsChecked==true;
        if(replaceArt){s.Art=b.stamp.Art;s.asset=b.stamp.asset;}
        result.style=Pick(decoration,old.style,b.style,a.style);
        result.seed=Pick(decoration,old.seed,b.seed,a.seed);
        result.expandedPatterns=Pick(decoration,old.expandedPatterns,b.expandedPatterns,a.expandedPatterns);
        result.symmetry=Pick(decoration,old.symmetry,b.symmetry,a.symmetry);
        result.symmetryChosen=Pick(decoration,old.symmetryChosen,b.symmetryChosen,a.symmetryChosen);
        result.frame=Pick(decoration,old.frame,b.frame,a.frame);
        result.motif=Pick(decoration,old.motif,b.motif,a.motif);
        result.pattern=Pick(decoration,old.pattern,b.pattern,a.pattern);
        result.surface=Pick(decoration,old.surface,b.surface,a.surface);
        result.shade=Pick(decoration,old.shade,b.shade,a.shade);
        result.rimScale=Pick(decoration,old.rimScale,b.rimScale,a.rimScale);
        result.ramp=Ramp(palette,old.ramp,b.ramp,a.ramp);
        result.placement=Pick(decoration,old.placement,b.placement,a.placement);
        result.heading=Pick(decoration,old.heading,b.heading,a.heading);
        result.interior=Pick(decoration,old.interior,b.interior,a.interior);
        result.family=Pick(decoration,old.family,b.family,a.family);
        result.complexity=Pick(decoration,old.complexity,b.complexity,a.complexity);
        result.density=Pick(decoration,old.density,b.density,a.density);
        result.strength=Pick(decoration,old.strength,b.strength,a.strength);
        result.motion=new CardMotion {
            effect=Pick(motion,old.motion.effect,b.motion.effect,a.motion.effect),
            route=Pick(motion,old.motion.route,b.motion.route,a.motion.route),
            intensity=Pick(motion,old.motion.intensity,b.motion.intensity,a.motion.intensity),
            seconds=Pick(motion,old.motion.seconds,b.motion.seconds,a.motion.seconds),
            tone=Pick(motion,old.motion.tone,b.motion.tone,a.motion.tone)
        };
        result.color=Pick(palette,old.color,b.color,a.color);
        result.accent=Pick(palette,old.accent,b.accent,a.accent);
        result.brightness=Pick(palette,old.brightness,b.brightness,a.brightness);
        result.titleFont=Pick(nameStyle,old.titleFont,b.titleFont,a.titleFont);
        result.titleSize=Pick(nameStyle,old.titleSize,b.titleSize,a.titleSize);
        result.bodyFont=Pick(textStyle,old.bodyFont,b.bodyFont,a.bodyFont);
        result.letter=Pick(textStyle,old.letter,b.letter,a.letter);
        result.titleFinish=Finish(nameStyle,old.titleFinish,b.titleFinish,a.titleFinish);
        result.bodyFinish=Finish(textStyle,old.bodyFinish,b.bodyFinish,a.bodyFinish);
        result.centered=Pick(layout,old.centered,b.centered,a.centered);
        result.manualText=Pick(layout,old.manualText,b.manualText,a.manualText);
        result.titleX=Pick(layout,old.titleX,b.titleX,a.titleX);
        result.titleY=Pick(layout,old.titleY,b.titleY,a.titleY);
        result.bodyX=Pick(layout,old.bodyX,b.bodyX,a.bodyX);
        result.lineSpacing=Pick(layout,old.lineSpacing,b.lineSpacing,a.lineSpacing);
        result.top=Pick(layout,old.top,b.top,a.top);
        result.bottom=Pick(layout,old.bottom,b.bottom,a.bottom);
        result.margin=Pick(layout,old.margin,b.margin,a.margin);
        if(delta?old.Dimensions()!=b.Dimensions():dimensions.IsChecked==true) {
            result.size=b.size;result.nativeWidth=b.nativeWidth;result.nativeHeight=b.nativeHeight;
        }
        bool shared=delta?old.image!=b.image || b.image=="" && draftImage!=null:background.IsChecked==true;
        if(shared)result.image=b.image;
        result.plain=Pick(background,old.plain,b.plain,a.plain);
        result.white=Pick(background,old.white,b.white,a.white);
        if(shared && draftImage!=null)face.Image=draftImage;
        if(string.IsNullOrEmpty(result.image) && face.Image==null)result.plain=false;
        if(result.frame==8 && (result.ramp.kind!=a.ramp.kind || result.surface!=a.surface || result.accent!=a.accent || result.motif!=a.motif || result.pattern!=a.pattern ||
            result.placement!=a.placement || result.heading!=a.heading || result.symmetry!=a.symmetry ||
            result.complexity!=a.complexity || result.density!=a.density || result.strength!=a.strength))result.frame=0;
        if(original!=null && Json.Write(result)==Json.Write(a) && s.Art==a.stamp.Art && !(shared && b.image=="" && draftImage!=null))return false;
        face.Design=result;
        return true;
    }
    BitmapSource BaseImage(BatchFace face)=>face.Image??(string.IsNullOrEmpty(face.Design.image)?null:
        DesignStore.LoadImage(store.ImageFile(face.Design.image)));
    void ShowLarge(BatchFace face) {
        var w=new Window();
        Setup(w,face.Label,900,705,this);
        var close=Btn("閉じる",w.Close);close.IsCancel=true;
        var picture=new Image{Source=CardArt.Render(face.Design,BaseImage(face)),Stretch=Stretch.Uniform};
        if(face.Design.motion.effect!=0) {
            var layer=new CardLight((BitmapSource)picture.Source,face.Design);
            var buffer=new WriteableBitmap(layer.Base());
            picture.Source=buffer;
            var before=Int32Rect.Empty;
            var clock=System.Diagnostics.Stopwatch.StartNew();
            var pulse=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(33)};
            pulse.Tick+=(_,__)=>layer.Preview(buffer,ref before,clock.Elapsed.TotalSeconds/face.Design.motion.seconds);
            w.Closed+=(_,__)=>pulse.Stop();
            pulse.Start();
        }
        w.Content=Frame(Docked(picture,
            bottom:Docked(Text(face.Label,14,Brushes.White),right:close)),Slate,16);
        w.ShowDialog();
    }
    async void Refresh() {
        int version=++revision;
        groups.IsEnabled=changes.IsChecked!=true;
        apply.IsEnabled=false;staged.Clear();previews.Children.Clear();
        int placed=board.items.Count(p=>p.kind=="card" && targets.Contains(board.Definition(p)));
        summary.Text=$"{targets.Count} / {board.cards.Count} 種類を選択　配置 {placed} 枚";
        status.Foreground=Dim;
        status.Text=targets.Count==0?"左の一覧から変更するカードを選んでください。":"プレビューを作成中…";
        if(targets.Count==0)return;
        var plan=board.cards.Where(targets.Contains).SelectMany(Faces).ToList();
        int skipped=0,unchanged=0,errors=0;
        var untouched=new List<BatchFace>();
        foreach(var face in plan) {
            await Dispatcher.Yield(DispatcherPriority.Background);
            if(version!=revision)return;
            try {
                if(!Prepare(face)) {
                    if(Recipe(face.Current)==null)skipped++;else unchanged++;
                    untouched.Add(face);
                    continue;
                }
                var thumb=CardArt.Thumbnail(face.Design,BaseImage(face));
                var button=Btn("",()=>ShowLarge(face));
                button.Content=Row(Preview(project,face.Current,80,79),Text("→",16,Dim),
                    new Image{Source=thumb,Width=216,Height=151,Stretch=Stretch.Uniform});
                button.Padding=new Thickness(3);
                var caption=Text((face.Design.motion.effect==0?"":"▶ ")+face.Label,13,Brushes.White,true);caption.Width=316;caption.ToolTip=face.Label+"\n"+locations[face.Card];
                previews.Children.Add(Col(caption,button));
                staged.Add(face);
            } catch(Exception ex) {
                errors++;
                var error=Note(face.Label+"\n"+ex.Message);error.Foreground=Gold;error.Width=315;previews.Children.Add(error);
            }
        }
        int count=staged.Count;
        string note=$"変更 {count} 面　同じ書式 {unchanged} 面　画像のみで対象外 {skipped} 面";
        if(errors>0){note+=$"　エラー {errors} 面。設定を見直してください。";status.Foreground=Brushes.Firebrick;}
        else if(count==0)note+=unchanged==0?"　「画像のみの面も作り直す」で対象にできます。":"　「書式を編集」または「見本」から変更内容を選んでください。";
        foreach(var face in untouched) {
            string reason=Recipe(face.Current)==null?"画像のみ・対象外":"変更なし";
            var caption=Text(face.Label+"　／　"+reason,13,Brushes.White);
            caption.Width=316;caption.ToolTip=face.Label+"\n"+locations[face.Card];
            var box=Frame(Preview(project,face.Current,206,134),Navy,6);
            box.Margin=new Thickness(4);
            previews.Children.Add(Col(caption,box));
        }
        status.Text=note;
        apply.Content=$"{count} 面に一括反映";
        apply.IsEnabled=count>0 && errors==0;
    }
    async void Publish() {
        if(busy || !apply.IsEnabled)return;
        busy=true;((UIElement)Content).IsEnabled=false;
        try {
            var output=new Dictionary<string,string>();
            for(int i=0;i<staged.Count;i++) {
                var face=staged[i];
                status.Text=$"画像を生成中　{i+1} / {staged.Count}　{face.Label}";
                await Dispatcher.Yield(DispatcherPriority.Background);
                if(face.Image!=null && string.IsNullOrEmpty(face.Design.image)) {
                    store.StoreImage(draft,face.Image);
                    face.Design.image=draft.image;
                }
                if(face.Design.stamp.Art!=null && face.Design.stamp.Art==draft.stamp.Art) {
                    store.StoreImage(draft,null);
                    face.Design.stamp.asset=draft.stamp.asset;
                }
                string recipe=Json.Write(face.Design);
                if(!output.TryGetValue(recipe,out var key))output[recipe]=key=store.Publish(face.Design,BaseImage(face));
                face.Key=key;
            }
            busy=false;DialogResult=true;
        } catch(Exception ex) {
            busy=false;((UIElement)Content).IsEnabled=true;
            status.Foreground=Brushes.Firebrick;status.Text="反映前に中止しました。"+ex.Message;
        }
    }
    public void Commit() {
        if(staged.Any(f=>string.IsNullOrEmpty(f.Key)))throw new InvalidOperationException("画像の生成が完了していません。");
        foreach(var face in staged)face.Commit();
    }
}
#endif
