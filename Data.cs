#if MURDER_BOARD
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Encodings.Web;
using System.Windows.Media.Imaging;
using Args = System.Collections.Generic.Dictionary<string, string>;

namespace MurderBoard;

static class FileNames {
    public static bool Portable(string name)=>!string.IsNullOrEmpty(name)
        && Regex.IsMatch(name,@"\A[A-Za-z0-9_-]+\z") && Regex.IsMatch(name,"[A-Za-z0-9]")
        && !Regex.IsMatch(name,@"\A(CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])\z",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);

    // Only suggest names for new files. Never rewrite user-specified paths or MZ set identifiers.
    public static string Suggest(string label,string fallback) {
        string name=Regex.Replace((label??"").Normalize(NormalizationForm.FormKC).Trim(),@"\s+","_");
        return name.Length<=80 && Portable(name)?name:fallback;
    }
}

static class Json {
    // MZ event parameters and MCP requests contain heterogeneous arrays and
    // dictionaries. Keep their CLR types for the existing import and validation code.
    sealed class DynamicValues : JsonConverter<object> {
        public override object Read(ref Utf8JsonReader reader,Type type,JsonSerializerOptions options) =>
            reader.TokenType switch {
                JsonTokenType.StartObject => JsonSerializer.Deserialize<Dictionary<string,object>>(ref reader,options),
                JsonTokenType.StartArray => JsonSerializer.Deserialize<object[]>(ref reader,options),
                JsonTokenType.String => reader.GetString(),
                JsonTokenType.True or JsonTokenType.False => reader.GetBoolean(),
                JsonTokenType.Number when reader.TryGetInt32(out int i) => i,
                JsonTokenType.Number when reader.TryGetInt64(out long n) => n,
                JsonTokenType.Number => reader.GetDouble(),
                _ => throw new JsonException()
            };
        public override void Write(Utf8JsonWriter writer,object value,JsonSerializerOptions options) {
            if(value.GetType()!=typeof(object))JsonSerializer.Serialize(writer,value,value.GetType(),options);
            else {writer.WriteStartObject();writer.WriteEndObject();}
        }
    }
    static readonly JsonSerializerOptions Codec = new() {
        IncludeFields=true, NumberHandling=JsonNumberHandling.AllowReadingFromString,
        Encoder=JavaScriptEncoder.UnsafeRelaxedJsonEscaping, Converters={new DynamicValues()}
    };
    public static string Write(object value) => JsonSerializer.Serialize(value,Codec);
    public static T Parse<T>(string text) => JsonSerializer.Deserialize<T>(text,Codec);
    public static T Read<T>(string path) => Parse<T>(File.ReadAllText(path));
    public static T Copy<T>(T value) => Parse<T>(Write(value));
}

sealed class Card {
    public string backName="";
    public string FaceName(bool front)=>front || string.IsNullOrEmpty(back) || string.IsNullOrWhiteSpace(backName)?name:backName;
    public string key = Guid.NewGuid().ToString("N"), name = "", back = "";
    public double scale = 25;
    public static string DefaultSE => "{\"name\":\"\",\"volume\":\"90\",\"pitch\":\"100\",\"pan\":\"0\"}";
    public Args args = Defaults();
    public Card Independent(string title) {
        var copy=Json.Copy(this);
        copy.key=Guid.NewGuid().ToString("N");
        copy.name=title;
        return copy;
    }
    public static Args Defaults() => new() {
        ["frontImage"]="", ["initialVisibility"]="visible", ["positionFixed"]="false",
        ["transparentPixelsNoHit"]="false", ["rotationLocked"]="true", ["flipLocked"]="true",
        ["operableCharacterId"]="0", ["prohibitPublicView"]="false", ["fontSize"]="26",
        ["removePermission"]="none", ["frontCaption"]="", ["backCaption"]="",
        ["seToFront"]=DefaultSE, ["seToBack"]=DefaultSE, ["maxLineChars"]="20",
        ["privateViewSwitch"]="0", ["publicViewSwitch"]="0", ["frontViewSwitch"]="0",
        ["specialActionText"]="", ["specialActionSwitch"]="0", ["specialActionVariable"]="0"
    };
    public void Merge(Args values) {
        args = Defaults();
        foreach (var pair in values)
            if (pair.Key != "pictureId") args[pair.Key] = pair.Value ?? "";
    }
}

sealed class Sequence {
    public int defaultWait=1,loopCount,maxFrames;
    public string customWaits="",endDisplay="last";
    public static readonly string[] EndModes={"last","first","erase"};
    public int[] Waits() {
        var text=(customWaits??"").Trim();
        if(text.StartsWith("[") && text.EndsWith("]"))text=text.Substring(1,text.Length-2).Trim();
        if(text.Length==0)return Array.Empty<int>();
        return text.Split(',').Select(s=>int.TryParse(s.Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out int n)
            ?n:throw new ArgumentException("個別ウェイトは 3,2,2,4 のように整数をカンマで区切ってください。")).ToArray();
    }
    public void Check(int available) {
        if(available==0)throw new ArgumentException("末尾が数字の先頭画像を選んでください。例　Button/StarRotation0001");
        if(defaultWait<1 || loopCount<0 || !EndModes.Contains(endDisplay))
            throw new ArgumentException("基本ウェイト、ループ回数、終了後の表示を確認してください。");
        if(maxFrames<1 || maxFrames>available)
            throw new ArgumentException($"先頭から連続する画像は {available} 枚です。再生枚数を 1 ～ {available} にしてください。");
        Waits();
    }
}

sealed class Piece {
    public string objectName="";
    public int id, origin = 1, opacity = 255, blendMode = 0;
    public double x, y, scaleX = 100, scaleY = 100;
    public string kind = "picture", image, card;
    public bool locked;
    public Args args;
    public Sequence sequence;
    public string Kind() => kind switch {
        "background"=>"背景", "card"=>"カード", "floating"=>"フローティング", "token"=>"トークン", _=>sequence==null?"画像":"連番"
    };
    public void SetKind(string value) {
        if(value=="token" && sequence!=null)throw new ArgumentException("トークンにする前に連番を解除してください。");
        var defaults=value switch {
            "token"=>new Args{{"usedImage",image},{"ownerPcId","0"},{"movable","true"},{"rightClickEnabled","true"},{"unusedCaption",""},{"usedCaption",""}},
            "floating"=>new Args{{"fontSize","26"},{"maxLineChars","20"},{"caption",""},{"transparentPixelsNoHit","false"}},
            _=>null
        };
        if(value==kind && defaults!=null && args!=null)foreach(var pair in args)defaults[pair.Key]=pair.Value;
        kind=value;args=defaults;
    }
}

sealed class Board {
    public string format = "MZMurderBoard";
    public int version = 1, width, height;
    public int pictureIdStart=1, pictureIdEnd;
    public List<Card> cards = new();
    public List<Piece> items = new();
    public int Capacity() => pictureIdEnd-pictureIdStart+1;
    public bool InRange(int id) => id>=pictureIdStart && id<=pictureIdEnd;
    public int[] AvailableIds(int needed,int? exclude=null) {
        var used=new HashSet<int>(items.Select(i=>i.id));
        if(exclude.HasValue)used.Add(exclude.Value);
        var ids=Enumerable.Range(pictureIdStart,Capacity());
        // Keep #1 available for the background on legacy boards until all other slots fill.
        if(pictureIdStart==1 && !items.Any(i=>i.kind=="background"))
            ids=ids.Skip(1).Concat(new[]{1});
        var available=ids.Where(id=>!used.Contains(id)).Take(needed).ToArray();
        if(available.Length<needed && exclude.HasValue && InRange(exclude.Value) && !items.Any(p=>p.id==exclude.Value))
            throw new InvalidOperationException($"コピー元の #{exclude} 以外に空き番号がありません。ピクチャ番号の範囲を広げてください。");
        if(available.Length<needed)
            throw new InvalidOperationException($"ピクチャ番号 #{pictureIdStart} ～ #{pictureIdEnd} の空きは {available.Length} 件です。{needed} 件分の空きを確保してください。");
        return available;
    }
    public void AssignCopyIds(List<Piece> copies) {
        var sorted=copies.OrderBy(p=>p.id).ToArray();
        var ids=AvailableIds(sorted.Length,sorted.Length==1?sorted[0].id:null);
        Array.Sort(ids);
        // After deletion or a board change, even the original IDs may be available.
        for(int i=0;i<sorted.Length;i++) {
            if(ids[i]!=sorted[i].id)continue;
            int j=(i+1)%ids.Length;
            (ids[i],ids[j])=(ids[j],ids[i]);
        }
        for(int i=0;i<sorted.Length;i++)sorted[i].id=ids[i];
    }
    public void Renumber() {
        if(items.Count>Capacity())throw new InvalidOperationException($"全配置を振り直すには {items.Count} 件分の番号が必要です。");
        int id=pictureIdStart;
        foreach(var p in items.OrderBy(p=>p.kind=="background"?0:1).ThenBy(p=>p.id).ToArray())p.id=id++;
    }
    public Card DuplicateCard(Card source) {
        string title=source.name+"（複製）";
        for(int n=2;cards.Any(c=>c.name==title);n++)title=source.name+$"（複製 {n}）";
        var copy=source.Independent(title);
        cards.Add(copy);
        return copy;
    }
    public Card Definition(Piece p) => p.kind == "card" ? cards.First(c=>c.key==p.card) : null;
    public string Name(Piece p,bool front=true) => Definition(p)?.FaceName(front) ?? (string.IsNullOrWhiteSpace(p.objectName)?p.image:p.objectName);
    public string Image(Piece p,bool front) {
        var c = Definition(p);
        return c == null ? p.image : front || string.IsNullOrEmpty(c.back) ? c.args["frontImage"] : c.back;
    }
    public List<Piece> Layers() {
        var last = items.Where(i=>i.kind=="card").Select(i=>i.id).DefaultIfEmpty().Max();
        return items.OrderBy(i=>i.kind=="card" ? 1 : i.id>last ? 2 : 0).ThenBy(i=>i.id).ToList();
    }
    public IEnumerable<string> GeneratedImages() {
        return cards.SelectMany(c=>new[]{c.back,c.args["frontImage"]})
            .Concat(items.Where(p=>p.kind!="card").Select(p=>p.image))
            .Concat(items.Where(p=>p.kind=="token").Select(p=>p.args["usedImage"]))
            .Where(DesignStore.Generated).Distinct(StringComparer.Ordinal);
    }
    public static Board Decode(string json,Project project,bool working=false) {
        var value = Json.Parse<Dictionary<string,object>>(json);
        if (value==null || !new[]{"format","version","cards","items"}.All(value.ContainsKey))
            throw new InvalidDataException("盤面セットのJSONを指定してください。");
        var b = Json.Parse<Board>(json);
        if(!value.ContainsKey("pictureIdEnd"))b.pictureIdEnd=project.Max;
        foreach (var card in b.cards) card.Merge(card.args);
        b.Check(project,false);
        project.LoadWorkingImages(b.GeneratedImages(),working);
        return b;
    }
    public void Check(Project project, bool saving,bool placedOnly=false) {
        if (version!=1 || format!="MZMurderBoard") throw new InvalidDataException("未対応の盤面データです。");
        if(pictureIdStart<1 || pictureIdEnd>project.Max || pictureIdStart>pictureIdEnd)
            throw new InvalidDataException($"ピクチャ番号の範囲を 1 ～ {project.Max} の間で指定してください。");
        void CheckImage(string name) {
            if (string.IsNullOrWhiteSpace(name) || (saving && !project.Images.ContainsKey(name)))
                throw new InvalidDataException("画像が見つかりません　" + name);
        }
        var keys = new HashSet<string>();
        var placed=placedOnly?new HashSet<string>(items.Where(p=>p.kind=="card").Select(p=>p.card)):null;
        foreach (var c in cards) {
            if(placed!=null&&!placed.Contains(c.key))continue;
            if (string.IsNullOrEmpty(c.key) || !keys.Add(c.key) || string.IsNullOrWhiteSpace(c.name) || !(c.scale>0))
                throw new InvalidDataException("カードの名前・識別子・倍率を確認してください。");
            if(!project.Standalone || !string.IsNullOrEmpty(c.back))CheckImage(c.back);
            CheckImage(c.args["frontImage"]);
            foreach (string k in new[]{"seToFront","seToBack"}) {
                if (string.IsNullOrEmpty(c.args[k])) c.args[k]=Card.DefaultSE;
                if (Json.Parse<Args>(c.args[k])==null) throw new InvalidDataException("SEの設定を確認してください。");
            }
        }
        var ids = new HashSet<int>();
        foreach (var p in items) {
            if (p.id<1 || p.id>project.Max || !ids.Add(p.id))
                throw new InvalidDataException("番号が重複または範囲外です　#" + p.id);
            if (p.kind is not ("picture" or "card" or "background" or "floating" or "token") ||
                p.origin is <0 or >1 || p.opacity is <0 or >255 || p.blendMode is <0 or >3 ||
                !(p.scaleX>0 && p.scaleY>0) || (p.kind=="card" && !keys.Contains(p.card)))
                throw new InvalidDataException("配置を確認してください　#" + p.id);
            if (p.kind!="card") CheckImage(p.image);
            if(p.sequence!=null) {
                if(p.kind is "card" or "token")throw new InvalidDataException($"カード・トークンには連番を設定できません　#{p.id}");
                // A missing frame must not prevent opening the editor to repair the set.
                if(saving) {
                    try {p.sequence.Check(project.Frames(p.image).Count);}
                    catch(ArgumentException ex){throw new InvalidDataException($"#{p.id}　{p.image}\n"+ex.Message);}
                }
            }
            if (p.kind=="token") CheckImage(p.args["usedImage"]);
        }
    }
}

sealed class Asset {
    readonly string file;
    public string FilePath=>file;
    readonly double density;
    BitmapSource thumb, full;
    public double Width {get;}
    public double Height {get;}
    public Asset(string path, double density) {
        file=path;
        this.density=density;
        using var stream = File.OpenRead(file);
        var header = new byte[24];
        if (stream.Read(header,0,24)!=24 || header[0]!=137 || header[1]!=80) {
            if(Path.GetExtension(file).Equals(".png",StringComparison.OrdinalIgnoreCase))return;
            stream.Position=0;
            var image=BitmapFrame.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
            Width=image.PixelWidth/density;Height=image.PixelHeight/density;
            return;
        }
        int Size(int i) => (header[i]<<24) + (header[i+1]<<16) + (header[i+2]<<8) + header[i+3];
        Width=Size(16)/density; Height=Size(20)/density;
    }
    public BitmapSource Bitmap(bool small=false) {
        if (small && thumb!=null) return thumb;
        if (!small && full!=null) return full;
        using var stream = File.OpenRead(file);
        var b = new BitmapImage();
        b.BeginInit();
        b.CacheOption=BitmapCacheOption.OnLoad;
        b.StreamSource=stream;
        int max=small?210:2048;
        if (Width*density>max) b.DecodePixelWidth=max;
        b.EndInit();
        b.Freeze();
        if (small) thumb=b; else full=b;
        return b;
    }
    public void Release() => full=null;
    public BitmapSource Original()=>DesignStore.LoadImage(file);
}

#pragma warning disable CS0649
sealed class SystemInfo {
    public sealed class Settings { public int screenWidth, screenHeight, uiAreaHeight, picturesUpperLimit=100; }
    public Settings advanced;
    public int mzePictureMode,mzeBaseW=816,mzeBaseH=624;
}
sealed class Plugin { public string name; public bool status; public Args parameters; }
sealed class MapInfo {
    public int id; public string name;
    public override string ToString() => $"Map{id:000}　{name}";
}
sealed class EventPage { public Command[] list; }
sealed class MapEvent { public int id; public string name; public EventPage[] pages; }
sealed class MapFile { public MapEvent[] events; }
sealed class Command {
    public int code;
    public object[] parameters;
    public bool PlaysSequence()=>code==357 && parameters.Length>=4 &&
        parameters[0] as string=="SequenceController" && parameters[1] as string=="play";
}
#pragma warning restore CS0649

sealed class CardWork {
    public string format;
    public int version;
    public Board board;
    public Dictionary<string,CardDesign> designs=new();
}

sealed class Project {
    public readonly string Root;
    public readonly bool Standalone;
    public bool ShowMurderSettings;
    public bool MurderSettings=>!Standalone || ShowMurderSettings;
    public bool CardSettingsExpanded=true,CaptionExpanded=true;
    public const string Extension=".cardwork";
    public string AuthorFolder=>Path.Combine(Root,"Designer");
    public string LegacyFolder=>Path.Combine(Root,Standalone?"CardAssets":"MurderBoardEditor");
    public string AuthorFile(string relative) {
        var path=Path.Combine(AuthorFolder,relative);
        if(File.Exists(path))return path;
        var old=Path.Combine(LegacyFolder,relative);
        return File.Exists(old)?old:path;
    }
    public string PictureFolder=>Standalone?Root:Path.Combine(Root,"img","pictures");
    public Dictionary<string,CardDesign> Designs=new();
    public string Data => Path.Combine(Root,"data");
    public string Folder=>Standalone?Root:AuthorFolder;
    public const string GameBoards="CardPictures";
    public static string GameRootForFile(string file) {
        var dir=Directory.GetParent(file);
        bool Is(string name)=>string.Equals(dir?.Name,name,StringComparison.OrdinalIgnoreCase);
        if(Path.GetExtension(file).Equals(Extension,StringComparison.OrdinalIgnoreCase))
            return Is("Designer") && dir.Parent!=null && File.Exists(Path.Combine(dir.Parent.FullName,"data","System.json"))?dir.Parent.FullName:null;
        return (Is(GameBoards) || Is("MurderBoards")) && string.Equals(dir?.Parent?.Name,"data",StringComparison.OrdinalIgnoreCase)
            ?dir.Parent.Parent?.FullName:null;
    }
    public readonly int Width,Height,Max;
    public readonly bool Installed, SequenceInstalled, Fix;
    public readonly double Unit;
    readonly SystemInfo system;
    public readonly SortedDictionary<string,Asset> Images = new(StringComparer.Ordinal);
    public readonly List<string> Sounds = new() {""};
    public Project(string path):this(path,false) {}
    public Project(string path,bool standalone) {
        Root=Path.GetFullPath(path);
        Standalone=standalone;
        if(Standalone) {
            Width=1600;Height=900;Max=9999;Unit=1;
            ScanCards(new DirectoryInfo(Root));return;
        }
        if (!File.Exists(Path.Combine(Data,"System.json"))) throw new InvalidDataException("MZMurderのプロジェクトを選択してください。");
        system=Json.Read<SystemInfo>(Path.Combine(Data,"System.json"));
        var a=system.advanced;
        Width=a.screenWidth; Height=a.screenHeight; Max=a.picturesUpperLimit;
        if (Width<=0 || Height<=0 || Max<=0) throw new InvalidDataException("画面サイズまたはピクチャ上限が不正です。");
        var source=File.ReadAllText(Path.Combine(Root,"js","plugins.js"));
        var start=source.IndexOf('[');
        var plugins=Json.Parse<Plugin[]>(source.Substring(start,source.LastIndexOf(']')+1-start));
        var plugin=plugins.FirstOrDefault(p=>p.status && p.name=="FixScreenSize");
        Fix=plugin!=null;
        Unit=Fix && a.uiAreaHeight>0 ? (double)Height/a.uiAreaHeight : 1;
        var cardFile=Path.Combine(Root,"js","plugins","CardPicture.js");
        string cardSource=plugins.Any(p=>p.name=="CardPicture" && p.status) && File.Exists(cardFile)?File.ReadAllText(cardFile):"";
        Installed=cardSource.Contains("@command loadBoard") && cardSource.Contains("data/CardPictures/");
        SequenceInstalled=Installed && cardSource.Contains("SequenceController:play") &&
            plugins.Any(p=>p.name=="SequenceController" && p.status) && File.Exists(Path.Combine(Root,"js","plugins","SequenceController.js"));
        void Scan(string folder,int density) {
            var dir=Path.Combine(Root,folder,"pictures");
            if (!Directory.Exists(dir)) return;
            foreach (var file in Directory.EnumerateFiles(dir,"*.png",SearchOption.AllDirectories)) {
                var name=Relative(dir,file);
                if (Images.ContainsKey(name)) continue;
                var image=new Asset(file,density);
                if (image.Width>0 && image.Height>0) Images.Add(name,image);
            }
        }
        Scan("img",1);
        if (Fix) {
            Scan("img2x",2);
            int density=2;
            if (plugin.parameters!=null && plugin.parameters.TryGetValue("HiDPIScale",out var s) && int.TryParse(s,out int n))
                density=Math.Max(1,Math.Min(16,n));
            Scan("imgHiDPI",density);
        }
        var se=Path.Combine(Root,"audio","se");
        if (Directory.Exists(se))
            Sounds.AddRange(Directory.EnumerateFiles(se,"*.ogg",SearchOption.AllDirectories).Select(x=>Relative(se,x)).OrderBy(x=>x));
    }
    void ScanCards(DirectoryInfo dir) {
        foreach(var file in dir.EnumerateFiles()) {
            string ext=file.Extension.ToLowerInvariant();
            if(ext is not (".png" or ".jpg" or ".jpeg" or ".bmp" or ".tif" or ".tiff"))continue;
            string key=Relative(Root,file.FullName);
            if(ext!=".png")key+=file.Extension;
            try {
                var image=new Asset(file.FullName,1);
                if(image.Width>0 && image.Height>0)Images[key]=image;
            } catch(Exception ex) when(ex is IOException or NotSupportedException or UnauthorizedAccessException or FileFormatException) {}
        }
        foreach(var child in dir.EnumerateDirectories()) {
            if((child.Attributes&(FileAttributes.ReparsePoint|FileAttributes.Hidden|FileAttributes.System))!=0 ||
                string.Equals(child.FullName,AuthorFolder,StringComparison.OrdinalIgnoreCase) ||
                string.Equals(child.FullName,LegacyFolder,StringComparison.OrdinalIgnoreCase))continue;
            try {ScanCards(child);}catch(UnauthorizedAccessException){}
        }
    }
    static string Relative(string folder,string file) => Path.ChangeExtension(file.Substring(folder.TrimEnd('\\','/').Length+1),null).Replace('\\','/');
    public List<string> Frames(string file) {
        var result=new List<string>();
        var match=Regex.Match(file??"",@"[0-9]+$");
        if(!match.Success || !long.TryParse(match.Value,out long index) || index>9007199254740991L)return result;
        string prefix=file.Substring(0,match.Index);
        while(index<=9007199254740991L) {
            string name=prefix+index.ToString(CultureInfo.InvariantCulture).PadLeft(match.Length,'0');
            if(!Images.ContainsKey(name))break;
            result.Add(name);index++;
        }
        return result;
    }
    public Board Empty() => new() {width=Width,height=Height,pictureIdEnd=Max};
    public string FileName(string name) {
        if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(Path.GetInvalidFileNameChars())>=0 || name.EndsWith("."))
            throw new InvalidDataException("有効な盤面セット名を入力してください。");
        return Path.Combine(Folder,name+Extension);
    }
    public string GameFile(string name) {
        if(Standalone)throw new InvalidOperationException("MZMurderのプロジェクトを開いてください。");
        FileName(name);
        return Path.Combine(Data,GameBoards,name+".json");
    }
    public Board ReadWork(string raw) {
        var work=Json.Parse<CardWork>(raw);
        if(work?.format!="CardWorkspace" || work.version!=1 || work.board==null)
            throw new InvalidDataException("カード制作の作業ファイルを選択してください。");
        var result=Board.Decode(Json.Write(work.board),this,true);
        Designs=work.designs??new();
        return result;
    }
    // A revision keeps its game key throughout editing. Only load the working
    // copies referenced by the opened document or its templates, not abandoned edits.
    public void LoadWorkingImages(IEnumerable<string> keys,bool preferWorking=false) {
        foreach(string key in keys) {
            if(!DesignStore.Generated(key) || !preferWorking && Images.ContainsKey(key))continue;
            string path=Path.Combine(AuthorFolder,key+".png");
            if(File.Exists(path))Images[key]=new Asset(path,1);
        }
    }
    public void Save(string name,Board board) {
        board.Check(this,false);
        var work=new CardWork{format="CardWorkspace",version=1,board=board};
        var store=new DesignStore(this);
        foreach(var key in board.GeneratedImages())
            if(store.Face(key) is CardDesign face)work.designs[key]=face;
        SaveJson(FileName(name),work);
    }
    public string ExportGame(string name,Board document,bool overwrite) {
        var target=GameFile(name);
        if(!overwrite && File.Exists(target))throw new IOException("同名の盤面があります。上書きする場合は overwrite=true を指定してください。");
        var board=Json.Copy(document);
        var placed=new HashSet<string>(board.items.Where(p=>p.kind=="card").Select(p=>p.card));
        board.cards.RemoveAll(c=>!placed.Contains(c.key));
        board.Check(this,true);
        var images=board.GeneratedImages().ToArray();
        var created=new List<string>();
        try {
            foreach(var key in images) {
                string source=Images[key].FilePath;
                if(source!=Path.Combine(AuthorFolder,key+".png"))continue;
                string path=Path.Combine(PictureFolder,key+".png");
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                if(File.Exists(path)) {
                    if(!File.ReadAllBytes(source).SequenceEqual(File.ReadAllBytes(path)))
                        throw new IOException("同じ名前の別の画像があるため保存できません。\n"+path);
                } else {
                    using var input=File.OpenRead(source);
                    using var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write);
                    created.Add(path);
                    input.CopyTo(output);
                }
            }
            SaveJson(target,board,overwrite);
        } catch {
            // This save owns only files opened with CreateNew above.
            foreach(var path in created)File.Delete(path);
            throw;
        }
        return target;
    }

    // Authoring data stays out of the board files loaded by CardPicture.
    string TemplateFile=>Path.Combine(AuthorFolder,"CardTemplates.json");
    public List<Card> ReadTemplates() {
        var file=AuthorFile("CardTemplates.json");
        if(!File.Exists(file))return new List<Card>();
        var list=Json.Read<List<Card>>(file);
        var keys=new HashSet<string>();
        if(list==null || list.Any(c=>c==null || string.IsNullOrWhiteSpace(c.name) ||
            string.IsNullOrEmpty(c.key) || !keys.Add(c.key) || c.args==null))
            throw new InvalidDataException("テンプレートを読み込めません。\n"+file);
        foreach(var c in list)c.Merge(c.args);
        LoadWorkingImages(list.SelectMany(c=>new[]{c.back,c.args["frontImage"]}));
        return list;
    }
    public void UpdateTemplate(Card original,Card result) {
        var list=ReadTemplates();
        int index=original==null?-1:list.FindIndex(c=>c.key==original.key);
        if(original!=null && (index<0 || Json.Write(list[index])!=Json.Write(original)))
            throw new IOException("テンプレートが外部で変更されました。「テンプレート」を開き直してください。");
        if(result==null)list.RemoveAt(index);
        else {
            if(list.Any(c=>c.key!=original?.key && string.Equals(c.name,result.name,StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("同名のテンプレートがあります。別の名前を入力してください。");
            if(index<0)list.Add(result.Independent(result.name));
            else list[index]=result;
        }
        SaveJson(TemplateFile,list);
    }
    internal static void SaveJson(string target,object value,bool overwrite=true) {
        string folder=Path.GetDirectoryName(target);
        Directory.CreateDirectory(folder);
        var temp=Path.Combine(folder,Guid.NewGuid().ToString("N")+".tmp");
        try {
            File.WriteAllText(temp,Json.Write(value),new UTF8Encoding(false));
            if (overwrite && File.Exists(target)) File.Replace(temp,target,null);
            else File.Move(temp,target);
        } finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    public Board Import(Command[] list) {
        var b=Empty();
        var byId=new Dictionary<int,Piece>();
        var cards=new Dictionary<int,Card>();
        foreach (var cmd in list) {
            var p=cmd.parameters;
            int N(int k) => Convert.ToInt32(p[k]);
            if (cmd.code is 231 or 232) {
                int id=N(0);
                if (N(3)!=0 || N(6)<=0 || N(7)<=0) {
                    if (cmd.code==231) byId.Remove(id);
                    continue;
                }
                if (cmd.code==231) byId[id]=new Piece{id=id,image=(string)p[1]};
                if (!byId.TryGetValue(id,out var piece)) continue;
                var mode=cmd.code==231 && p.Length>10 && N(10)!=0 ? N(10) : system.mzePictureMode;
                bool useBase=cmd.code==231 && Fix && mode==1;
                piece.x=useBase?Math.Floor((double)N(4)*Width/system.mzeBaseW+.5):N(4);
                piece.y=useBase?Math.Floor((double)N(5)*Height/system.mzeBaseH+.5):N(5);
                piece.origin=N(2);piece.scaleX=N(6);piece.scaleY=N(7);piece.opacity=N(8);piece.blendMode=N(9);
            }
            if (cmd.code!=357 || p.Length<4) continue;
            var plugin=(string)p[0]; var action=(string)p[1];
            if (plugin!="CardPicture" && plugin!="EnhancedPicture" && !cmd.PlaysSequence()) continue;
            var args=Json.Parse<Args>(Json.Write(p[3]));
            if(cmd.PlaysSequence()) {
                string Arg(string key,string fallback="")=>args.TryGetValue(key,out var v) && !string.IsNullOrEmpty(v)?v:fallback;
                int Int(string key,int fallback=0)=>int.Parse(Arg(key,fallback.ToString()),CultureInfo.InvariantCulture);
                double Num(string key,double fallback=0)=>double.Parse(Arg(key,fallback.ToString(CultureInfo.InvariantCulture)),CultureInfo.InvariantCulture);
                int id=Int("pictureId");
                string file=Arg("file");
                int available=Frames(file).Count,limit=Int("maxFrames");
                var seq=new Sequence{defaultWait=Int("defaultWait",1),customWaits=Arg("customWaits"),
                    loopCount=Int("loopCount"),endDisplay=Arg("endDisplay","last"),
                    maxFrames=limit>0 && available>0?Math.Min(limit,available):available};
                byId[id]=new Piece{id=id,image=file,origin=Int("origin"),x=Num("x"),y=Num("y"),
                    scaleX=Num("scaleX",100),scaleY=Num("scaleY",100),opacity=Int("opacity",255),
                    blendMode=Int("blendMode"),sequence=seq};
                continue;
            }
            if (plugin=="CardPicture" && action=="changeCardVisibility") {
                int.TryParse(args["pictureIdStart"],out var first);
                int.TryParse(args["pictureIdEnd"],out var last);
                if (first==0) first=last;
                if (last==0) last=first;
                if (args["visibility"] is "visible" or "hidden")
                    foreach (var kv in cards.Where(k=>k.Key>=Math.Min(first,last) && k.Key<=Math.Max(first,last)))
                        kv.Value.args["initialVisibility"]=args["visibility"];
            }
            if (!args.TryGetValue("pictureId",out string number) || !int.TryParse(number,out int pid) ||
                !byId.TryGetValue(pid,out Piece item)) continue;
            args.Remove("pictureId");
            if (plugin=="CardPicture" && action=="makeCard") {
                var card=new Card{back=item.image,scale=item.scaleX};
                card.Merge(args);
                card.name=string.IsNullOrWhiteSpace(card.args["backCaption"])?card.args["frontImage"]:card.args["backCaption"];
                cards[pid]=card;
                item.kind="card";item.card=card.key;
            }
            if (plugin=="EnhancedPicture" && action is "makeToken" or "makeFloating") {
                item.kind=action=="makeToken"?"token":"floating";
                item.args=args;
            }
        }
        foreach (var item in byId.Values.OrderBy(i=>i.id)) {
            if (item.kind=="card") { item.image=null; b.cards.Add(cards[item.id]); }
            if (item.kind=="picture" && item.id==1 && item.origin==0 && item.x==0 && item.y==0) {
                item.kind="background";item.locked=true;
            }
            b.items.Add(item);
        }
        if (b.items.Count==0) throw new InvalidDataException("固定座標のピクチャがありません。");
        b.Check(this,false);
        return b;
    }
}
#endif
