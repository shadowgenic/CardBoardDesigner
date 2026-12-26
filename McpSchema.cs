#if MURDER_BOARD
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using D=System.Collections.Generic.Dictionary<string,object>;

namespace MurderBoard;

static class McpSchema {
    static D T(string type,string description="") {
        var d=new D{{"type",type}};
        if(description!="")d["description"]=description;
        return d;
    }
    static D S(string description="")=>T("string",description);
    static D B(string description="")=>T("boolean",description);
    static D E(params string[] options)=>new(){{"type","string"},{"enum",options}};
    static D I(double min=0,double max=int.MaxValue,string type="integer",string label="") {
        var d=T(type,label);d["minimum"]=min;d["maximum"]=max;return d;
    }
    static D N(double min=-99999,double max=99999)=>I(min,max,"number");
    static D A(D item)=>new(){{"type","array"},{"items",item}};
    static D Obj(params (string name,D value)[] fields) {
        var props=new D();var req=new List<string>();
        foreach(var (name,value) in fields) {
            var key=name.TrimEnd('!');
            props.Add(key,value);
            if(key!=name)req.Add(key);
        }
        var d=new D{{"type","object"},{"properties",props},{"additionalProperties",false}};
        if(req.Count>0)d["required"]=req.ToArray();
        return d;
    }
    static readonly Dictionary<string,string[]> Choices=new() {
        ["source"]=MotifLayer.Sources,["layout"]=MotifLayer.Layouts,["orientation"]=MotifLayer.Directions,
        ["effect"]=CardMotion.Effects,["route"]=CardMotion.Routes,["tone"]=CardMotion.Tones,
        ["style"]=CardDesign.Styles,["symmetry"]=new[]{"上下左右","点","左右","上下","非対称"},
        ["size"]=CardDesign.Sizes.Select((s,i)=>i==CardDesign.OriginalSize?"nativeWidth × nativeHeight":s.w+" × "+s.h).ToArray(),
        ["font"]=CardDesign.Fonts,["frame"]=CardDesign.Frames,["motif"]=CardDesign.Motifs,
        ["placement"]=CardDesign.Placements,["pattern"]=CardDesign.Patterns,["heading"]=CardDesign.Headings,
        ["interior"]=CardDesign.Interiors,["family"]=CardDesign.Families,["surface"]=CardDesign.Surfaces,
        ["captionStyle"]=CardDesign.CaptionStyles,
        ["fill"]=new[]{"自動","単色","グラデーション","金属光沢"},["kind"]=ColorRamp.Basic,["backgroundGradient"]=ColorRamp.Background,
        ["weight"]=new[]{"標準","細字","レギュラー","太字","極太"},["preset"]=TextFinish.Names,
        ["compare"]=DesignOptions.Parts,["fantasy"]=CardReference.Names
    };
    static D Choice(string name)=>I(0,Choices[name].Length-1,"integer",string.Join(" / ",Choices[name].Select((s,i)=>i+"="+s)));
    static D Model(Type t,bool background=false) {
        var props=new List<(string,D)>();
        foreach(var f in t.GetFields(BindingFlags.Instance|BindingFlags.Public)) {
            var k=f.Name;
            D field;
            if(f.FieldType==typeof(MotifLayer))field=Model(typeof(MotifLayer));
            else if(t==typeof(MotifLayer))field=k switch {
                "asset"=>S("保存済みモチーフID。新規は motifPath または motifKey"),
                "source" or "layout" or "orientation"=>Choice(k),
                "scale"=>I(1,100),"cols" or "rows"=>I(1,32),"angle"=>I(-180,180),
                "inset"=>I(0,45),"variation"=>I(0,95),_=>I(0,100)
            };
            else if(f.FieldType==typeof(FreeLabel[])) {
                field=A(Model(typeof(FreeLabel)));
                field["description"]="自由配置のテキスト。x,yは文字ブロックの中心％。配列ごと置換、後ろほど前面。";
            } else if(t==typeof(FreeLabel) && k is "x" or "y")field=N(0,100);
            else if(t==typeof(FreeLabel) && k=="angle")field=I(-180,180);
            else if(k=="align")field=I(0,2,"integer","0 左、1 中央、2 右");
            else if(k=="pointSize")field=I(6,160);
            else if(f.FieldType==typeof(LetterRun[])) {
                field=A(Obj(("start!",I()),("length!",I(1)),("size",I(0,160)),("color",new D{{"type","string"},{"pattern","^(?:[A-Fa-f0-9]{6})?$"}}),
                    ("bold",B("太字")),("underline",B("下線")),("strikethrough",B("打ち消し線"))));
                field["description"]="文字単位の上書き。先頭0、改行は1文字、長さ1以上、重複不可。sizeは6～160、colorはRRGGBB。0・空欄は基本書式。[]で全解除。";
            } else if(f.FieldType==typeof(TextFinish) || f.FieldType==typeof(ColorRamp) || f.FieldType==typeof(CardMotion))field=Model(f.FieldType,t==typeof(CardDesign));
            else if(background && k=="kind")field=Choice("backgroundGradient");
            else if(f.FieldType==typeof(bool))field=B();
            else if(f.FieldType==typeof(string)) {
                field=S();
                if(k is "color" or "accent" or "end" or "outer" or "line" or "shadow" or "halo")
                    field["pattern"]=k=="accent"?"^(?:[A-Fa-f0-9]{6})?$":"^[A-Fa-f0-9]{6}$";
                if(k=="image")field["description"]="保存済みの持ち込み画像ID。新規ファイルは imagePath";
            } else if(Choices.ContainsKey(k))field=Choice(k);
            else field=k switch {
                "seconds"=>I(4,12),"intensity"=>I(1,100),"seed"=>I(),"nativeWidth" or "nativeHeight"=>I(0,4096),"titleSize"=>I(0,80,"integer","9～80、0は旧書式の自動値"),
                "letter"=>I(12,45),"top"=>I(0,95),"bottom" or "margin"=>I(0,35),"rimScale"=>I(45,145),
                "bodyX"=>I(0,85),"lineSpacing"=>I(95,210),"angle"=>I(0,360),"reach"=>I(5,180),
                "x" or "y" when t==typeof(TextFinish)=>I(-16,16),"radius"=>I(1,30),"blur"=>I(0,24),
                "width" or "outerWidth"=>N(0,6),_=>I(0,100)
            };
            props.Add((k,field));
        }
        return Obj(props.ToArray());
    }
    static D CardArgs() {
        var se=Obj(("name",S()),("volume",I(0,100)),("pitch",I(50,150)),("pan",I(-100,100)));
        return Obj(Card.Defaults().Keys.Select(k=>(k,k switch {
            "frontImage" or "frontCaption" or "backCaption" or "specialActionText"=>S(),
            "initialVisibility"=>E("visible","hidden"),"removePermission"=>E("none","front","back","both"),
            "seToFront" or "seToBack"=>se,"fontSize" or "maxLineChars"=>I(1,99999),
            "positionFixed" or "rotationLocked" or "flipLocked" or "prohibitPublicView" or "transparentPixelsNoHit"=>B(),
            _=>I(0,99999)
        })).ToArray());
    }
    // MZ serializes plugin arguments as strings, including booleans and SE
    // objects. Expose a typed copy for use in subsequent tool calls.
    public static D EditableArgs(Dictionary<string,string> args) {
        var props=CardArgs().Obj("properties");
        var result=new D();
        foreach(var pair in args) {
            if(!props.TryGetValue(pair.Key,out var spec))continue;
            switch(((D)spec).Get("type")) {
                case "boolean":result[pair.Key]=pair.Value=="true";break;
                case "integer":if(int.TryParse(pair.Value,out int value))result[pair.Key]=value;break;
                case "object":
                    var se=Json.Parse<D>(pair.Value);
                    result[pair.Key]=new{name=se.Get("name"),volume=se.Int("volume",90),pitch=se.Int("pitch",100),pan=se.Int("pan")};
                    break;
                default:result[pair.Key]=pair.Value;break;
            }
        }
        return result;
    }
    static D SequenceFields()=>Obj(("defaultWait",I(1)),("customWaits",S("例 3,2,2,4")),("loopCount",I()),("maxFrames",I(1)),("endDisplay",E(Sequence.EndModes)));
    static D PieceFields()=>Obj(("kind",E("picture","background","card","floating","token")),("card",S("カードkey")),
        ("image",S("素材キー")),("objectName",S("配置一覧の名前")),("origin",I(0,1,"integer","0 左上、1 中央")),("x",N()),("y",N()),
        ("scaleX",N(.0001,10000)),("scaleY",N(.0001,10000)),("opacity",I(0,255)),("blendMode",I(0,3,"integer","通常、加算、乗算、スクリーン")),
        ("locked",B()),("args",Obj(("usedImage",S()),("unusedCaption",S()),("usedCaption",S()),("rightClickEnabled",B()),
            ("ownerPcId",I()),("movable",B()),("transparentPixelsNoHit",B()),("caption",S()),("fontSize",I(1)),("maxLineChars",I(1)))),
        ("sequence",SequenceFields()));
    static D TextEdit()=>Obj(("target!",E("title","body","label")),("index",I()),("start",I()),("length",I()),
        ("text",S("指定すると範囲を置換。length=0で挿入。未指定は書式変更のみ。")),
        ("clear",B("指定範囲の部分書式を解除")),("color",new D{{"type","string"},{"pattern","^(?:[A-Fa-f0-9]{6})?$"}}),
        ("size",I(0,160)),("bold",B()),("underline",B()),("strikethrough",B()),("toggle",E("bold","underline","strikethrough")));
    static D LabelEdit()=>Obj(("action!",E("add","update","duplicate","delete","move")),("index",I()),
        ("fields",Model(typeof(FreeLabel))),("preset",Choice("preset")),("copyFinish",E("title","body")),
        ("dx",N(-100,100)),("dy",N(-100,100)));
    public static readonly Dictionary<string,(string description,D schema)> Tools=new() {
        ["workspace"]=("開く・保存・検証・履歴・番号範囲。open は既存フォルダかファイル絶対パス。folder は制作フォルダ。save は .cardwork のみ。ゲームには export の mzmurder を使用。name指定で既存セット、newで空セット。セット名は半角英数字・_・- を推奨。保存は明示的に行う。",
            Obj(("action!",E("open","list","new","set_name","save","validate","undo","redo","range")),("path",S()),("mode",E("auto","folder","mz")),
                ("name",S("拡張子なし")),("discard",B()),("overwrite",B()),("allowResize",B()),("start",I(1)),("end",I(1)),("renumber",B()))),
        ["state"]=("現在のセッション、全カードのキー、配置、または生の盤面データを読み取る。",Obj(("detail",E("summary","cards","pieces","board")))),
        ["catalog"]=("全パラメータのスキーマ、初期値、テーマ・模様・書体の番号と名称を確認。",Obj(("section",E("choices","defaults","design","piece","card","all")))),
        ["fonts"]=("書体を日本語名・英語名で検索、見本PNG、前回の書体・最近の5件を取得。selectは指定欄の新規作成用。persist=trueでGUIにも保存。",
            Obj(("action!",E("list","settings","preview","select")),("target",E("title","body","free")),("family",S()),
                ("query",S()),("skip",I()),("limit",I(1,1000)),("sample",S()),("size",I(6,160)),("persist",B()))),
        ["assets"]=("画像ツリー・効果音・連番・インストール済みフォントを検索。preview は画像キーをPNGで返す。sequence_preview は配置idまたは先頭画像key、任意の仮設定sequenceとtickでコマを確認。",
            Obj(("action!",E("images","folders","sounds","frames","fonts","preview","sequence_preview")),("id",I(1)),("sequence",SequenceFields()),("tick",I(0,int.MaxValue,"integer","連番の時刻。60で1秒")),("key",S()),("query",S()),("skip",I()),("limit",I(1,1000)))),
        ["events"]=("MZMurderのプロジェクトのマップ・イベントページ一覧と盤面取込。ページは1始まり。マップは変更しない。",
            Obj(("action!",E("maps","pages","import")),("map",I(1,9999)),("event",I(1)),("page",I(1)),("discard",B()))),
        ["view"]=("MCP専用の編集画面の表示・非表示。設定または盤面PNGの取得。front は表面確認、snap は吸着、grid はグリッド線。",
            Obj(("action!",E("show","hide","settings","preview","help")),("front",B()),("grid",B()),("snap",B()),("step",I(1,9999)),("zoom",N(.25,8)),
                ("showMurderSettings",B("制作フォルダでMZMurder用の設定を表示・有効化。MZでは常に有効。")),
                ("pictureRangeExpanded",B()),("cardSettingsExpanded",B()),("captionExpanded",B()),
                ("tab",E("cards","images","templates")),("imageKind",E("picture","floating","token")),("search",S()),("folder",S("画像ツリーのパス。空文字ですべて、. で直下")),("maxPixels",I(100,4096)))),
        ["card"]=("カード定義を操作。create は画像キーまたはテンプレートから登録。update は指定項目だけ変更。文字から生成する場合は design create。",
            Obj(("action!",E("get","create","update","duplicate","swap","delete")),("key",S()),("template",S("カードテンプレート名")),
                ("name",S("表面または共通のカード名")),("backName",S("裏面専用名。空文字で共通に戻す")),("back",S()),("scale",N(.0001,10000)),("args",CardArgs()))),
        ["templates"]=("カード定義テンプレートとデザイン書式を管理。card の save は key のカードを使用。デザイン保存は design save_template。",
            Obj(("action!",E("list","get","save","rename","delete")),("type",E("card","design")),("name",S()),("newName",S("カードテンプレートの新しい名前")),("key",S()),("overwrite",B()),
                ("args",CardArgs()),("back",S()),("backName",S()),("scale",N(.0001,10000)))),
        ["design"]=("カード表裏とオブジェクトの生成・編集・画像解析・書き出し。オブジェクト作成はtarget=object、編集はobjectId、自由配置文字はpatch.labels。カードはcreateにnameまたはtitle、apply・previewにkeyかkeys。previewは最大36面。suggestは6案。motifPathまたはmotifKeyで粒子画像を選び、patch.stampで複製と向きを設定。保存はworkspace save。",
            Obj(("action!",E("read","preview","text_preview","samples","suggest","create","apply","save_template","export")),("key",S()),("keys",A(S())),
                ("textTarget",E("title","body","label")),("index",I()),("dark",B("text_previewで入力欄の背景だけを暗くする")),
                ("target",E("card","object")),("objectId",I(1)),("side",E("front","back","both")),("name",S("カード名・オブジェクト名または保存書式名")),("template",S("読込書式名")),("includeText",B("書式の文章も読み込む")),
                ("cardTemplate",S("盤面の代わりに直接編集するカードテンプレート名。既存の変更はapplyとoverwrite=true。即時保存。")),
                ("sourceKey",S("保存書式の代わりに見本にするカードkey")),("sourceSide",E("front","back")),("syncName",B("各面の印刷タイトルをその面のカード名にも反映")),
                ("forceCaption",B("指定した面のキャプション全体をカード名と本文で置換。既定は末尾の自動作成分を更新、または追記。")),
                ("autoCaption",B("キャプションの自動更新。省略時はMZMurder用の設定に従う。")),
                ("labelEdits",A(LabelEdit())),("textEdits",A(TextEdit())),("resetPalette",B("テーマの標準色に戻す")),
                ("skipUneditable",B("一括操作で編集データがない面を除外")),
                ("templateGroups",A(E("decoration","palette","title","body","layout","image","size","motion","stamp"))),
                ("phase",I(0,1,"number","previewで光を確認する位置。1周期は0～1。")),
                ("patch",Model(typeof(CardDesign))),("theme",Choice("style")),("titlePreset",Choice("preset")),("bodyPreset",Choice("preset")),
                ("motifPath",S()),("motifKey",S()),("clearMotif",B()),
                ("copyFinish",E("titleToBody","bodyToTitle")),("regenerate",B()),("imagePath",S()),("imageKey",S()),("clearImage",B()),
                ("proposal",E("compare","fantasy","reference")),("section",Choice("compare")),("referencePath",S()),("referenceKey",S()),
                ("choice",I(1,6)),("offset",I(0,159999)),("keep",A(E("palette","border","font","layout","size"))),
                ("pair",E("none","blank","cover")),("backName",S("裏面専用名。coverのタイトルにも使用")),("convert",B("画像のみの既存面の作り直しを許可")),("path",S()),("overwrite",B()),("thumbnail",B()))),
        ["piece"]=("配置の追加・更新・削除・背景合わせ。id省略時は空き番号を採番。fields.sequenceで連番を設定。",
            Obj(("action!",E("add","update","delete","background")),("id",I(1)),("newId",I(1)),("fields",PieceFields()),("clearSequence",B()),("force",B()),("snap",B()))),
        ["arrange"]=("指定順に複数選択。先頭基準で整列。duplicateは定義を共有、copy→pasteは独立したカードを採番。resizeはハンドル方向と移動量で指定。",
            Obj(("action!",E("select","move","resize","align","match","rows","snap","duplicate","copy","paste","remove")),("ids",A(I(1))),
                ("columns",I(1)),("gap",I(0,99999)),("dx",N()),("dy",N()),("x",N()),("y",N()),("width",N(.0001,9999999)),("height",N(.0001,9999999)),
                ("edge",E("left","centerX","right","top","centerY","bottom")),("handleX",I(-1,1)),("handleY",I(-1,1)),("snap",B()),("force",B()))),
        ["coordinates"]=("配置を左上・中心と移植先サイズに換算。",Obj(("width",N(.001,1000000)),("height",N(.001,1000000)),("origin",E("leftTop","center")),("anchor",E("center","leftTop")))),
        ["export"]=("scope=board は盤面上の配置物と座標資料、cards は未配置含む全カードと見本一覧。folder は path にHTMLと両面画像を出力。imageFormat は png または webp。html は単体ファイルで flip=true なら両面。folder / html の既定は board。png / webp は画像のみ、既定は全カード。個別指定の keys・objectIds は scope と併用不可。演出はAPNG / アニメーションWebP（5MB以内）。mzmurder は path・scope を省き、data/CardPictures に出力。name は省略で現在のセット名。",
            Obj(("format!",E("png","webp","html","mzmurder","folder")),("scope",E("board","cards")),("imageFormat",E("png","webp")),("name",S()),("path",S()),("keys",A(S())),("objectIds",A(I(1))),("side",E("both","front","back")),("front",B()),("flip",B()),("overwrite",B())))
    };
    public static object Catalog(D args) {
        var d=new D();var section=args.Get("section","choices");
        void Add(string k,object value){if(section=="all" || section==k)d.Add(k,value);}
        Add("choices",Choices);if(section is "all" or "choices")d["letterColors"]=RichCardText.Palette;
        Add("defaults",new{design=BatchDesignDialog.Normalize(new CardDesign{frame=0,interior=0,seed=CardDesign.Samples[0],expandedPatterns=true,
                titleFont=CardFontBox.Initial(CardFontBox.FieldKind.Title),bodyFont=CardFontBox.Initial(CardFontBox.FieldKind.Body)}),
            card=EditableArgs(Card.Defaults()),piece=new Piece(),sequence=new Sequence(),
            groups=DesignCollection.Groups.Select(g=>new{g.name,g.ids}),
            themes=CardDesign.Styles.Select((name,i)=>new{i,name,seed=CardDesign.Samples[i],color=CardDesign.Colors[i],accent=CardDesign.Accent(i),brightness=CardDesign.Light[i],font=CardDesign.Fonts[CardDesign.Type[i]]})});
        Add("design",Model(typeof(CardDesign)));Add("piece",PieceFields());Add("card",CardArgs());
        return d;
    }
    public static void Check(object value,D schema,string path) {
        void Must(bool ok){if(!ok)throw new ArgumentException(path+" の値が不正です。"+Json.Write(schema));}
        switch(schema.Get("type")) {
            case "object":
                if(value is not D map)throw new ArgumentException(path+" はオブジェクトです。");
                var fields=schema.Obj("properties");
                foreach(var k in schema.List<string>("required"))if(!map.ContainsKey(k))throw new ArgumentException(path+"."+k+" が必要です。");
                foreach(var pair in map) {
                    if(!fields.TryGetValue(pair.Key,out var child))throw new ArgumentException("未定義の項目 "+path+"."+pair.Key);
                    Check(pair.Value,(D)child,path+"."+pair.Key);
                }
                break;
            case "array":
                if(value is not IList list)throw new ArgumentException(path+" は配列です。");
                foreach(var item in list)Check(item,schema.Obj("items"),path+"[]");
                break;
            case "boolean":Must(value is bool);break;
            case "string":
                Must(value is string);
                if(schema.ContainsKey("enum"))Must(((string[])schema["enum"]).Contains((string)value));
                if(schema.ContainsKey("pattern"))Must(System.Text.RegularExpressions.Regex.IsMatch((string)value,schema.Get("pattern")));
                break;
            default:
                Must(value is int or long or decimal or double);
                double n=Convert.ToDouble(value);
                Must(n>=schema.Num("minimum") && n<=schema.Num("maximum") && (schema.Get("type")!="integer" || Math.Floor(n)==n));break;
        }
    }
}
#endif
