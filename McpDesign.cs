#if MURDER_BOARD
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using D=System.Collections.Generic.Dictionary<string,object>;

namespace MurderBoard;

sealed partial class Editor {
    void EditFields(Card c,D a,bool incomplete=false) {
        c.name=a.Get("name",c.name).Trim();
        c.backName=a.Get("backName",c.backName??"").Trim();
        c.scale=a.Num("scale",c.scale);c.back=a.Get("back",c.back);
        PatchArgs(c.args,a.Obj("args"));
        if(c.name.Length==0)throw new ArgumentException("カード名を指定してください。");
        if(!incomplete || c.args["frontImage"]!="")AssetFor(c.args["frontImage"]);
        if(!incomplete && !project.Standalone || c.back!="")AssetFor(c.back);
        foreach(string k in new[]{"seToFront","seToBack"}) {
            var se=Json.Parse<Dictionary<string,string>>(c.args[k]);
            if(!project.Standalone && !project.Sounds.Contains(se["name"]))throw new ArgumentException("SEがありません　"+se["name"]);
        }
    }
    object CardTool(D a) {
        var b=Json.Copy(board);
        var op=a.Need("action");
        Card c;
        if(op=="create") {
            c=new Card();
            if(a.ContainsKey("template")) {
                c=project.ReadTemplates().FirstOrDefault(x=>x.name==a.Get("template"))?.Independent(a.Get("name",a.Get("template")))
                    ??throw new ArgumentException("カードテンプレートがありません。");
            }
            b.cards.Add(c);
        } else {
            c=CardFor(b,a.Need("key"));
            if(op=="get")return new{card=c,editableArgs=McpSchema.EditableArgs(c.args),ids=b.items.Where(p=>p.card==c.key).Select(p=>p.id).ToArray()};
            if(op=="delete") {
                if(b.items.Any(p=>p.card==c.key))throw new ArgumentException("先に配置を外してください。");
                b.cards.Remove(c);Commit(b);return Summary();
            }
            if(op=="swap"){
                if(string.IsNullOrEmpty(c.back))throw new ArgumentException("裏面が未設定です。");
                (c.back,c.args["frontImage"])=(c.args["frontImage"],c.back);
                if(project.MurderSettings)(c.args["frontCaption"],c.args["backCaption"])=(c.args["backCaption"],c.args["frontCaption"]);
                if(!string.IsNullOrEmpty(c.backName))(c.name,c.backName)=(c.backName,c.name);
            }
            if(op=="duplicate")c=b.DuplicateCard(c);
        }
        string oldName=c.name,oldBack=c.FaceName(false);
        EditFields(c,a);
        if(op=="update") {
            var store=new DesignStore(project);
            if(!a.Obj("args").ContainsKey("frontImage"))store.RenameFace(c,true,oldName,c.name,project.MurderSettings && !a.Obj("args").ContainsKey("frontCaption"));
            if(!a.ContainsKey("back"))store.RenameFace(c,false,oldBack,c.FaceName(false),project.MurderSettings && !a.Obj("args").ContainsKey("backCaption"));
        }
        Commit(b);return new{card=c};
    }
    object TemplatesTool(D a) {
        var store=new DesignStore(project);
        string action=a.Need("action");
        if(action=="list")return new{cards=project.ReadTemplates().Select(c=>new{c.key,c.name}),designs=store.Names()};
        string name=a.Need("name");
        if(a.Get("type")=="design") {
            if(action=="rename")throw new ArgumentException("rename はカードテンプレート専用です。");
            string path=store.Template(name);
            if(action=="save")throw new ArgumentException("design の save_template を使用してください。");
            if(!File.Exists(path))throw new FileNotFoundException("書式がありません。");
            if(action=="delete"){File.Delete(path);return new{deleted=name};}
            return new{design=Json.Read<CardDesign>(path)};
        }
        var original=project.ReadTemplates().FirstOrDefault(c=>c.name==name);
        if(action!="save" && original==null)throw new ArgumentException("カードテンプレートがありません。");
        if(action=="get")return new{template=original,editableArgs=McpSchema.EditableArgs(original.args)};
        if(action=="delete")project.UpdateTemplate(original,null);
        else if(action=="rename") {
            var updated=Json.Copy(original);
            updated.name=a.Need("newName").Trim();
            project.UpdateTemplate(original,updated);
            name=updated.name;
        }
        else {
            if(original!=null && !a.On("overwrite"))throw new IOException("同名のテンプレートがあります。");
            var c=a.ContainsKey("key")?CardFor(board,a.Need("key")).Independent(name):original==null?new Card():Json.Copy(original);
            if(original!=null)c.key=original.key;
            EditFields(c,a,true);project.UpdateTemplate(original,c);
        }
        if(tab==LibraryTab.Templates)Tab(tab);
        return new{action,name};
    }
    static BitmapSource BaseBitmap(DesignStore store,CardDesign d)=>string.IsNullOrEmpty(d.image)?null:DesignStore.LoadImage(store.ImageFile(d.image));
    static CardDesign WithTemplate(CardDesign d,CardDesign t,D a) {
        var groups=a.List<string>("templateGroups");
        bool All(string k)=>!a.ContainsKey("templateGroups") || groups.Contains(k);
        if(All("decoration")) {
            d.style=t.style;d.seed=t.seed;d.symmetry=t.symmetry;d.symmetryChosen=t.symmetryChosen;
            d.expandedPatterns=t.expandedPatterns;
            d.frame=t.frame;d.motif=t.motif;d.pattern=t.pattern;d.surface=t.surface;d.shade=t.shade;d.rimScale=t.rimScale;
            d.placement=t.placement;d.heading=t.heading;d.interior=t.interior;d.family=t.family;d.complexity=t.complexity;
            d.density=t.density;d.strength=t.strength;
        }
        if(All("palette")){d.color=t.color;d.accent=t.accent;d.brightness=t.brightness;d.ramp=t.ramp;}
        if(All("title")){d.titleFont=t.titleFont;d.titleSize=t.titleSize;d.titleFinish=t.titleFinish;}
        if(All("body")){d.bodyFont=t.bodyFont;d.letter=t.letter;d.bodyFinish=t.bodyFinish;}
        if(All("layout")) {
            d.centered=t.centered;d.manualText=t.manualText;d.titleX=t.titleX;d.titleY=t.titleY;d.bodyX=t.bodyX;
            d.lineSpacing=t.lineSpacing;d.top=t.top;d.bottom=t.bottom;d.margin=t.margin;
        }
        if(All("size")){d.size=t.size;d.nativeWidth=t.nativeWidth;d.nativeHeight=t.nativeHeight;}
        if(All("stamp"))d.stamp=t.stamp;
        if(All("motion"))d.motion=t.motion;
        if(All("image")){d.image=t.image;d.plain=t.plain;d.white=t.white;}
        if(a.On("includeText")){d.title=t.title;d.body=t.body;d.titleRuns=t.titleRuns;d.bodyRuns=t.bodyRuns;d.labels=t.labels;d.captionStyle=t.captionStyle;}
        return d;
    }
    static void Theme(CardDesign d,int i) {
        d.style=i;d.color=CardDesign.Colors[i];d.accent=CardDesign.Accent(i);d.brightness=CardDesign.Light[i];
        d.seed=CardDesign.Samples[i];d.plain=false;d.expandedPatterns=true;
        string family=CardDesign.Fonts[CardDesign.Type[i]];
        if(CardFontBox.Previous(CardFontBox.FieldKind.Title)==null)d.titleFont=CardFontBox.Initial(CardFontBox.FieldKind.Title,family);
        if(CardFontBox.Previous(CardFontBox.FieldKind.Body)==null)d.bodyFont=CardFontBox.Initial(CardFontBox.FieldKind.Body,family);
        if(!d.symmetryChosen)d.symmetry=i==21?4:0;
    }
    sealed class DraftFace {
        public Card card;
        public bool front;
        public CardDesign recipe;
        public BitmapSource bitmap;
        public string key;
    }
    object DesignTool(D a) {
        var store=new DesignStore(project);
        string op=a.Need("action"),side=a.Get("side","front"),pair=a.Get("pair","none"),proposal=a.Get("proposal","compare");
        if(op=="samples") {
            var visual=new DrawingVisual();
            using(var dc=visual.RenderOpen()) {
                for(int i=0;i<CardDesign.Styles.Length;i++)dc.DrawImage(CardArt.Sample(i),new Rect(i%5*245,i/5*185,240,180));
            }
            var sheet=new RenderTargetBitmap(1225,185*((CardDesign.Styles.Length+4)/5),96,96,PixelFormats.Pbgra32);
            sheet.Render(visual);replyImage=sheet;
            return new{columns=5,themes=CardDesign.Styles};
        }
        bool create=op=="create",apply=op=="apply",writing=create || apply;
        bool objectMode=a.Get("target")=="object" || a.ContainsKey("objectId");
        if(objectMode && (a.Get("target")=="card" || a.ContainsKey("key") || a.ContainsKey("keys") || side!="front" ||
            pair!="none" || a.ContainsKey("backName") || create && a.ContainsKey("objectId")))
            throw new ArgumentException("オブジェクトの新規作成はtarget=object、既存の編集はobjectIdのみで指定してください。");
        bool multiPreview=op=="preview" && (a.ContainsKey("keys") || side=="both");
        if(side=="both" && !apply && !multiPreview || create && side!="front" || pair!="none" && (!writing || side!="front"))
            throw new ArgumentException("both は apply または preview で使います。create と pair は front で使います。");
        if(a.ContainsKey("keys") && (!apply && !multiPreview || a.ContainsKey("key")))throw new ArgumentException("一括編集は apply または preview と keys を指定します。");
        var b=Json.Copy(board);
        Piece piece=null;
        if(objectMode && create) {
            int id=b.AvailableIds(1)[0];
            piece=new Piece{id=id,x=Snap(project.Width*.5),y=Snap(project.Height*.5),objectName="オブジェクト "+id};
            b.items.Add(piece);
        } else if(a.ContainsKey("objectId") || objectMode && apply) {
            piece=PieceFor(b,a.Int("objectId"));
            if(piece.kind is not ("picture" or "floating" or "token") || piece.sequence!=null)
                throw new ArgumentException("連番以外のオブジェクト・フローティング・トークンを指定してください。");
        }
        var keys=a.ContainsKey("keys")?a.List<string>("keys").Distinct().ToList():
            a.ContainsKey("key")?new List<string>{a.Need("key")}:new List<string>();
        if(multiPreview && keys.Count*(side=="both"?2:1)>36)throw new ArgumentException("一括プレビューは36面ずつ指定してください。");
        string templateTarget=a.ContainsKey("cardTemplate")?a.Need("cardTemplate").Trim():null;
        if(templateTarget!=null && (objectMode || a.ContainsKey("key") || a.ContainsKey("keys") || a.On("syncName")))
            throw new ArgumentException("cardTemplate には key、keys、objectId、syncName を併用できません。");
        if(!objectMode && templateTarget==null && (apply || multiPreview) && keys.Count==0)throw new ArgumentException("適用先の key または keys が必要です。");
        if(create && keys.Count>0)throw new ArgumentException("既存カードの編集は apply を使ってください。");
        var cardsToEdit=keys.Select(k=>CardFor(b,k)).ToList();
        Card originalTemplate=null;
        if(templateTarget!=null) {
            originalTemplate=project.ReadTemplates().FirstOrDefault(c=>c.name==templateTarget);
            if(create && originalTemplate!=null)throw new IOException("同名のカードテンプレートがあります。");
            if(!create && originalTemplate==null)throw new ArgumentException("カードテンプレートがありません。");
            if(apply && !a.On("overwrite"))throw new IOException("テンプレートの直接更新には overwrite=true が必要です。");
            cardsToEdit.Add(create?new Card{name=templateTarget,backName=a.Get("backName").Trim()}:Json.Copy(originalTemplate));
        } else if(create && !objectMode) {
            var card=new Card{name=a.Get("name"),backName=a.Get("backName").Trim()};
            cardsToEdit.Add(card);b.cards.Add(card);
            if(pair=="none" && !project.Standalone)pair="blank";
        }
        if(cardsToEdit.Count==0)cardsToEdit.Add(null);
        var patch=a.Obj("patch");
        var textEdits=a.List<D>("textEdits");
        var labelEdits=a.List<D>("labelEdits");
        bool autoCaption=a.On("autoCaption",project.MurderSettings || a.On("forceCaption"));
        if(a.On("forceCaption") && !autoCaption)throw new ArgumentException("forceCaption と autoCaption=false は併用できません。");
        if(a.On("skipUneditable") && a.On("convert"))throw new ArgumentException("skipUneditable と convert はどちらか一つを指定してください。");
        var skipped=new List<object>();
        bool FromCaption(Card c,CardDesign recipe,bool front)=>front && !patch.ContainsKey("body") && !a.On("includeText") &&
            recipe.body==c.args["frontCaption"];
        var faces=new List<DraftFace>();
        var previews=new List<(string key,bool front,BitmapSource picture,string caption)>();
        var template=a.ContainsKey("template")?BatchDesignDialog.Normalize(Json.Read<CardDesign>(store.Template(a.Need("template")))):null;
        if(a.ContainsKey("sourceKey")) {
            if(template!=null)throw new ArgumentException("template と sourceKey はどちらか一つを指定してください。");
            var source=CardFor(board,a.Need("sourceKey"));
            template=BatchDesignDialog.Normalize(store.Face(a.Get("sourceSide")=="back"?source.back:source.args["frontImage"])
                ??throw new ArgumentException("見本の面に編集データがありません。"));
        }
        BitmapSource Picture(string file,string key)=>a.ContainsKey(file)?SourceFile(a.Need(file)):
            a.ContainsKey(key)?AssetFor(a.Need(key)).Original():null;
        if(a.ContainsKey("motifPath") && a.ContainsKey("motifKey") || a.On("clearMotif") && (a.ContainsKey("motifPath") || a.ContainsKey("motifKey")))
            throw new ArgumentException("モチーフの読み込み元または解除を一つ指定してください。");
        var motifImage=Picture("motifPath","motifKey");
        var imported=Picture("imagePath","imageKey");
        var guide=proposal=="reference"?new CardReference(Picture("referencePath","referenceKey")??
            throw new ArgumentException("referencePath または referenceKey が必要です。")):null;
        var keep=a.List<string>("keep");
        int offset=a.Int("offset",proposal=="compare" && a.Int("section")==0?new Random().Next(160000):0);
        CardDesign Option(CardDesign d,int i,out string label) {
            if(proposal=="compare")return DesignOptions.Compare(d,a.Int("section"),i,offset,out label);
            label=guide==null?CardReference.Names[i]:i==0?"推定した書式":"アレンジ "+i;
            return DesignOptions.Suggest(d,guide,i,offset,keep.Contains("palette"),keep.Contains("border"),
                keep.Contains("font"),keep.Contains("layout"),keep.Contains("size"));
        }
        foreach(var card in cardsToEdit)foreach(bool isFront in side=="both"?new[]{true,false}:new[]{side=="front"}) {
            string key=card==null?piece?.image??"":isFront?card.args["frontImage"]:card.back;
            var existing=store.Face(key);
            if(existing==null && !objectMode && (apply || multiPreview) && a.On("skipUneditable")) {
                skipped.Add(new{card.key,side=isFront?"front":"back"});continue;
            }
            if(objectMode && existing==null && key!="" && imported==null && !a.On("clearImage"))imported=AssetFor(key).Original();
            if(!objectMode && existing==null && !string.IsNullOrEmpty(key) && apply && !a.On("convert"))
                throw new ArgumentException("元画像のみのカードです。作り直す場合は convert=true。");
            if(existing==null && op=="read" && card!=null && template==null)
                return new{editable=false,image=key};
            var d=existing??new CardDesign{frame=0,interior=0,seed=CardDesign.Samples[0],expandedPatterns=true,
                titleFont=CardFontBox.Initial(CardFontBox.FieldKind.Title),bodyFont=CardFontBox.Initial(CardFontBox.FieldKind.Body),
                title=isFront?(templateTarget==null?card?.name??"":""):card?.backName??"",body=isFront && autoCaption && (apply || op=="preview")?card?.args["frontCaption"]??"":""};
            if(card!=null && apply && a.ContainsKey("backName")) {
                if(isFront && side=="front" && pair=="none")throw new ArgumentException("裏面名だけの変更には card update を使用してください。");
                if(!isFront) {
                    var old=card.FaceName(false);card.backName=a.Get("backName").Trim();
                    if(d.title==old || existing==null)d.Rename(card.backName==""?card.name:card.backName);
                } else if(pair!="none")card.backName=a.Get("backName").Trim();
            }
            if(existing==null && !string.IsNullOrEmpty(key) && project.Images.TryGetValue(key,out var source)) {
                d.size=CardDesign.OriginalSize;d.nativeWidth=(int)Math.Round(source.Width);d.nativeHeight=(int)Math.Round(source.Height);
            }
            d=BatchDesignDialog.Normalize(d);
            if(template!=null)WithTemplate(d,template,a);
            if(a.ContainsKey("theme"))Theme(d,a.Int("theme"));
            if(a.On("resetPalette")){d.color=CardDesign.Colors[d.style];d.accent=CardDesign.Accent(d.style);d.brightness=CardDesign.Light[d.style];}
            if(a.On("regenerate")){d.seed=Guid.NewGuid().GetHashCode()&int.MaxValue;d.expandedPatterns=true;d.plain=false;if(d.frame==8)d.frame=0;}
            if(a.On("clearImage")){d.image="";d.plain=false;if(d.size==CardDesign.OriginalSize)d.size=0;}
            if(imported!=null) {
                d.image="";d.plain=true;d.size=CardDesign.OriginalSize;
                d.nativeWidth=imported.PixelWidth;d.nativeHeight=imported.PixelHeight;
            }
            if(a.ContainsKey("titlePreset"))d.titleFinish=TextFinish.Preset(a.Int("titlePreset"));
            if(a.ContainsKey("bodyPreset"))d.bodyFinish=TextFinish.Preset(a.Int("bodyPreset"));
            if(a.Get("copyFinish")=="titleToBody")d.bodyFinish=Json.Copy(d.titleFinish);
            if(a.Get("copyFinish")=="bodyToTitle")d.titleFinish=Json.Copy(d.bodyFinish);
            if(patch.ContainsKey("symmetry"))d.symmetryChosen=true;
            if(patch.ContainsKey("family") && !patch.ContainsKey("interior") && d.interior is 0 or 4)d.interior=2;
            if(d.frame==8 && patch.Keys.Any(k=>k is "accent" or "motif" or "placement" or "pattern" or "heading" or "symmetry" or "density" or "strength" or "complexity" or "surface" or "ramp"))d.frame=0;
            if(patch.ContainsKey("title") && !patch.ContainsKey("titleRuns"))d.titleRuns=LetterRun.Rebase(d.title,patch.Get("title"),d.titleRuns);
            if(patch.ContainsKey("body") && !patch.ContainsKey("bodyRuns"))d.bodyRuns=LetterRun.Rebase(d.body,patch.Get("body"),d.bodyRuns);
            int gradient=patch.Obj("ramp").Int("kind");
            if(gradient>=3 && gradient!=d.ramp.kind)d.ramp=ColorRamp.Preset(gradient);
            if(a.On("clearMotif"))d.stamp=new MotifLayer();
            d=Mcp.Patch(d,patch);
            EditLabels(d,labelEdits);
            EditText(d,textEdits);
            foreach(var label in d.labels)LetterRun.Resolve(LetterRun.Lines(label.text),label.runs);
            if(motifImage!=null) {
                d.stamp.Art=motifImage;d.stamp.asset="";
                if(!patch.Obj("stamp").ContainsKey("source"))d.stamp.source=1;
            }
            store.ResolveStamp(d);
            LetterRun.Resolve(LetterRun.Lines(d.title),d.titleRuns);
            LetterRun.Resolve(LetterRun.Lines(d.body),d.bodyRuns);
            if(d.titleSize is >0 and <9)throw new ArgumentException("titleSize は9～80です。");
            if(patch.ContainsKey("font")) {
                if(!patch.ContainsKey("titleFont"))d.titleFont=CardDesign.Fonts[d.font];
                if(!patch.ContainsKey("bodyFont"))d.bodyFont=CardDesign.Fonts[d.font];
            }
            var image=imported??BaseBitmap(store,d);
            if(op=="suggest") {
                var options=new List<object>();
                var visual=new DrawingVisual();
                using(var dc=visual.RenderOpen()) {
                    for(int i=0;i<6;i++) {
                        var option=Option(d,i,out string label);
                        options.Add(new{choice=i+1,label,recipe=option});
                        var sample=option.Copy();
                        if(proposal!="compare" && !objectMode && sample.labels.Length==0 && string.IsNullOrWhiteSpace(sample.title) && string.IsNullOrWhiteSpace(sample.body))sample.title="月影の鍵";
                        if(proposal=="compare" && a.Int("section")==6 && string.IsNullOrWhiteSpace(sample.title))sample.title="カード名の見本";
                        if(proposal=="compare" && a.Int("section")==7 && string.IsNullOrWhiteSpace(sample.body))sample.body="本文の見本です。";
                        var thumb=CardArt.Thumbnail(sample,proposal=="compare"?image:null);
                        double z=Math.Min(380d/thumb.PixelWidth,280d/ thumb.PixelHeight);
                        double w=thumb.PixelWidth*z,h=thumb.PixelHeight*z;
                        dc.DrawImage(thumb,new Rect(i%3*390+(390-w)/2,i/3*290+(290-h)/2,w,h));
                    }
                }
                var sheet=new RenderTargetBitmap(1170,580,96,96,PixelFormats.Pbgra32);
                sheet.Render(visual);replyImage=sheet;
                return new{proposal,offset,section=a.Int("section"),analysis=guide?.Summary,options};
            }
            if(a.ContainsKey("choice") || a.ContainsKey("proposal")) {
                d=Option(d,a.Int("choice",1)-1,out _);
                if(proposal!="compare")image=null;
            }
            if(d.plain && image==null)throw new ArgumentException("plain には持ち込み画像が必要です。");
            string CaptionPreview()=>objectMode?null:card==null?(autoCaption?d.Caption():""):
                autoCaption?store.NextCaption(card,isFront,d,a.On("forceCaption"),FromCaption(card,d,isFront)):
                card.args[isFront?"frontCaption":"backCaption"];
            if(op=="read")return new{editable=true,design=d,image=key,caption=CaptionPreview()};
            if(op=="text_preview")return TextPreview(d,a);
            if(op=="save_template") {
                string path=store.Template(a.Need("name"));
                if(File.Exists(path) && !a.On("overwrite"))throw new IOException("同名の書式があります。");
                CardArt.Render(d,image);
                store.SaveTemplate(path,a.Need("name"),d,image);return new{path,design=d};
            }
            if(op=="preview") {
                replyImage=multiPreview || a.On("thumbnail")?CardArt.Thumbnail(d,image):CardArt.Render(d,image);
                if(d.motion.effect!=0) {
                    var light=new CardLight(replyImage,d);
                    var current=new WriteableBitmap(light.Base());
                    var before=Int32Rect.Empty;
                    light.Preview(current,ref before,a.Num("phase",d.motion.route is 2 or 3?.095:d.motion.route>=4?.38:.19));
                    replyImage=current;
                }
                if(multiPreview) {
                    previews.Add((card.key,isFront,replyImage,CaptionPreview()));
                    continue;
                }
                return new{design=d,analysis=guide?.Summary,caption=CaptionPreview()};
            }
            if(op=="export") {
                string path=OutputPath(a,".png",".webp");
                var pic=CardArt.Render(d,image);
                var file=AnimatedCard.Encode(pic,d,path.EndsWith(".webp",StringComparison.OrdinalIgnoreCase));
                File.WriteAllBytes(path,file.bytes);
                return new{path,PixelWidth=file.width,PixelHeight=file.height,file.frames,file.fps,bytes=file.bytes.Length};
            }
            if(objectMode) {
                if(a.ContainsKey("name"))piece.objectName=a.Need("name").Trim();
                piece.image=store.Publish(d,image);
                if(piece.kind=="token" && piece.args["usedImage"]==key)piece.args["usedImage"]=piece.image;
                Commit(b,piece.id);
                return new{piece,dirty=Dirty};
            }
            if(create && string.IsNullOrWhiteSpace(card.name) || apply && isFront && a.On("syncName"))
                card.name=d.title.Replace("\r","").Replace("\n","").Trim();
            if(apply && !isFront && a.On("syncName"))card.backName=d.title.Replace("\r","").Replace("\n","").Trim();
            if(string.IsNullOrWhiteSpace(card.name))throw new ArgumentException("カードの name または patch.title を指定してください。");
            faces.Add(new DraftFace{card=card,front=isFront,recipe=d,bitmap=image});
            if(pair!="none")faces.Add(new DraftFace{card=card,front=false,recipe=pair=="cover"?CardReference.Cover(d,card.backName):d.Reverse()});
        }
        if(multiPreview) {
            if(previews.Count==0)return new{columns=0,faces=Array.Empty<object>(),skipped};
            int columns=Math.Min(4,previews.Count);
            var visual=new DrawingVisual();
            using(var dc=visual.RenderOpen())for(int i=0;i<previews.Count;i++){
                var pic=previews[i].picture;
                double z=Math.Min(310d/pic.PixelWidth,230d/pic.PixelHeight);
                double w=pic.PixelWidth*z,h=pic.PixelHeight*z;
                dc.DrawImage(pic,new Rect(i%columns*320+(320-w)/2,i/columns*240+(240-h)/2,w,h));
            }
            var sheet=new RenderTargetBitmap(columns*320,240*((previews.Count+columns-1)/columns),96,96,PixelFormats.Pbgra32);
            sheet.Render(visual);replyImage=sheet;
            return new{columns,faces=previews.Select(v=>new{v.key,side=v.front?"front":"back",v.caption}),skipped};
        }
        // Verify all faces before publishing. Revisions use new keys, so undo
        // and older board sets retain their original PNGs.
        if(faces.Count>1)foreach(var f in faces)CardArt.Render(f.recipe,f.bitmap);
        foreach(var f in faces) {
            if(f.recipe.stamp.Art!=null && f.recipe.stamp.asset=="" && f.recipe.stamp.Art==faces[0].recipe.stamp.Art)
                f.recipe.stamp.asset=faces[0].recipe.stamp.asset;
            f.key=store.Publish(f.recipe,f.bitmap);
            bool explicitSide=side=="both" || (side=="front")==f.front;
            store.ApplyFace(f.card,f.front,f.key,f.recipe,explicitSide && a.On("forceCaption"),
                apply && FromCaption(f.card,f.recipe,f.front),autoCaption);
        }
        if(templateTarget!=null) {
            if(faces.Count>0)project.UpdateTemplate(originalTemplate,cardsToEdit.Single());
            if(tab==LibraryTab.Templates)Tab(tab);
            return new{template=project.ReadTemplates().Single(c=>c.name==templateTarget),faces=faces.Count,skipped};
        }
        if(apply && side=="front" && pair=="none" && a.On("syncName")) {
            foreach(var card in cardsToEdit.Where(c=>string.IsNullOrEmpty(c.backName)))
                store.RenameFace(card,false,CardFor(board,card.key).name,card.name,autoCaption);
        }
        Commit(b,selection.Select(p=>p.id).ToArray());
        return new{cards=cardsToEdit.Select(c=>new{c.key,c.name,c.backName,front=c.args["frontImage"],c.back,
            frontCaption=c.args["frontCaption"],backCaption=c.args["backCaption"]}),faces=faces.Count,skipped,dirty=Dirty};
    }
}
#endif
