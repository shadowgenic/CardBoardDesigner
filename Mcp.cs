#if MURDER_BOARD
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using D=System.Collections.Generic.Dictionary<string,object>;

namespace MurderBoard;

// One local STA editor session per stdio connection. Only the JSON-RPC writer
// owns stdout. The GUI is optional and shares this session's undo history.
static class Mcp {
    static Editor editor;
    static readonly UTF8Encoding Utf8=new(false);
    [STAThread]
    public static void Main() {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        using var theme=Assembly.GetExecutingAssembly().GetManifestResourceStream("Theme.xml");
        app.Resources=(ResourceDictionary)XamlReader.Load(theme);
        Task.Run(()=>{
            try{Listen(app.Dispatcher);}
            catch(Exception e){Console.Error.WriteLine(e.Message);}
            finally{app.Dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
        });
        app.Run();
    }
    static void Listen(Dispatcher ui) {
        using var input=new StreamReader(Console.OpenStandardInput(),Utf8);
        using var output=new StreamWriter(Console.OpenStandardOutput(),Utf8){AutoFlush=true,NewLine="\n"};
        string line;
        while((line=input.ReadLine())!=null) {
            if(string.IsNullOrWhiteSpace(line))continue;
            object id=null;
            void Fail(int code,string message)=>output.WriteLine(Json.Write(new{jsonrpc="2.0",id,error=new{code,message}}));
            D request;
            try{request=Json.Parse<D>(line);}
            catch{Fail(-32700,"Invalid JSON");continue;}
            if(request==null || request.Get("jsonrpc")!="2.0" || !request.ContainsKey("method")){Fail(-32600,"Invalid request");continue;}
            if(!request.TryGetValue("id",out id))continue;
            try {
                var args=request.Obj("params");
                object result;
                switch(request.Get("method")) {
                    case "initialize":
                        string version=args.Get("protocolVersion");
                        result=new {protocolVersion=version is "2024-11-05" or "2025-03-26" or "2025-06-18" or "2025-11-25"?version:"2025-11-25",
                            capabilities=new {tools=new {listChanged=false}},serverInfo=new{name="cardboard-designer",version="1.0.0"},
                            instructions="workspace open でフォルダまたは作品を開く。catalog は全設定と選択値。編集後に workspace save を呼ぶ。MCP専用セッションの画面は view show。"};
                        break;
                    case "ping":result=new {};break;
                    case "tools/list":result=new {tools=McpSchema.Tools.Select(p=>new{name=p.Key,description=p.Value.description,inputSchema=p.Value.schema})};break;
                    case "tools/call":
                        var name=args.Get("name");
                        if(!McpSchema.Tools.TryGetValue(name,out var tool)){Fail(-32602,"Unknown tool");continue;}
                        try {
                            var a=args.Obj("arguments");
                            McpSchema.Check(a,tool.schema,name);
                            result=ui.Invoke(()=>{
                                if(editor==null) {
                                    editor=new Editor();
                                    editor.Closed+=(_,__)=>editor=null;
                                }
                                return editor.Call(name,a);
                            });
                        } catch(Exception e){result=new {isError=true,content=new[]{new{type="text",text=e.GetBaseException().Message}}};}
                        break;
                    default:Fail(-32601,"Method not found");continue;
                }
                output.WriteLine(Json.Write(new{jsonrpc="2.0",id,result}));
            } catch(Exception e){Fail(-32602,e.GetBaseException().Message);}
        }
    }
    public static string Get(this D a,string k,string fallback="")=>a.TryGetValue(k,out var v)?Convert.ToString(v,CultureInfo.InvariantCulture):fallback;
    public static int Int(this D a,string k,int fallback=0)=>a.TryGetValue(k,out var v)?Convert.ToInt32(v):fallback;
    public static double Num(this D a,string k,double fallback=0)=>a.TryGetValue(k,out var v)?Convert.ToDouble(v):fallback;
    public static bool On(this D a,string k,bool fallback=false)=>a.TryGetValue(k,out var v)?(bool)v:fallback;
    public static D Obj(this D a,string k)=>a.TryGetValue(k,out var v)?v as D??throw new ArgumentException(k+" はオブジェクトです。"):new D();
    public static T[] List<T>(this D a,string k)=>a.TryGetValue(k,out var v)?Json.Parse<T[]>(Json.Write(v)):Array.Empty<T>();
    public static string Need(this D a,string k)=>!string.IsNullOrWhiteSpace(a.Get(k))?a.Get(k):throw new ArgumentException(k+" を指定してください。");
    public static T Patch<T>(T value,D fields) {
        void Apply(D target,D changes) {
            foreach(var pair in changes) {
                if(pair.Value is D inner && target.TryGetValue(pair.Key,out var current) && current is D child)Apply(child,inner);
                else target[pair.Key]=pair.Value;
            }
        }
        var json=Json.Parse<D>(Json.Write(value));Apply(json,fields);
        return Json.Parse<T>(Json.Write(json));
    }
}

sealed partial class Editor {
    BitmapSource replyImage;
    public object Call(string tool,D a) {
        if(!IsEnabled || moving!=null || OwnedWindows.OfType<Window>().Any(w=>w.IsVisible))
            throw new InvalidOperationException("手動操作中です。開いているダイアログまたはドラッグを完了してください。");
        if(project==null && tool is not ("workspace" or "catalog" or "view" or "state" or "fonts"))
            throw new InvalidOperationException("最初に workspace の open で制作フォルダかMZMurderのプロジェクトを開いてください。");
        replyImage=null;
        object answer=tool switch {
            "workspace"=>Workspace(a),"state"=>State(a),"catalog"=>McpSchema.Catalog(a),
            "assets"=>Assets(a),"events"=>Events(a),"view"=>ViewTool(a),"fonts"=>FontTool(a),
            "card"=>CardTool(a),"design"=>DesignTool(a),"templates"=>TemplatesTool(a),
            "piece"=>PieceTool(a),"arrange"=>Arrange(a),"coordinates"=>Coordinates(a),
            "export"=>ExportTool(a),_=>throw new ArgumentException(tool)
        };
        // Materialize deferred queries while the editor still owns this turn.
        string json=Json.Write(answer);
        var parts=new List<object>{new{type="text",text=json}};
        if(replyImage!=null) {
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(replyImage));
            using var bytes=new MemoryStream();encoder.Save(bytes);
            parts.Add(new {type="image",mimeType="image/png",data=Convert.ToBase64String(bytes.ToArray())});
            replyImage=null;
        }
        return new{content=parts,structuredContent=Json.Parse<D>(json),isError=false};
    }
    static string LocalFile(string path) {
        if(!Path.IsPathRooted(path) || path.StartsWith(@"\\") || path.StartsWith("//") || path.Length<3 ||
            path[1]!=':' || !(path[2]=='\\' || path[2]=='/') || path.IndexOf(':',2)>=0)
            throw new ArgumentException("ローカルドライブの絶対パスを指定してください。");
        return Path.GetFullPath(path);
    }
    static string OutputPath(D a,params string[] extensions) {
        string path=LocalFile(a.Need("path"));
        if(!extensions.Contains(Path.GetExtension(path),StringComparer.OrdinalIgnoreCase))
            throw new ArgumentException("拡張子は "+string.Join(" / ",extensions));
        if(File.Exists(path) && !a.On("overwrite"))throw new IOException("同名ファイルがあります。上書きする場合は overwrite=true。");
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        return path;
    }
    static BitmapSource SourceFile(string fileName) {
        string path=LocalFile(fileName);
        if(!new[]{".jpg",".jpeg",".png",".tif",".tiff",".bmp"}.Contains(Path.GetExtension(path),StringComparer.OrdinalIgnoreCase))
            throw new ArgumentException("PNG・JPEG・TIFF・BMPの画像ファイルを指定してください。");
        return DesignStore.LoadImage(path);
    }
    object Summary()=>new {
        opened=project!=null,path=project?.Root,standalone=project?.Standalone,set=SetName,dirty=Dirty,visible=IsVisible,
        width=board?.width,height=board?.height,maximum=project?.Max,unit=project?.Unit,
        start=board?.pictureIdStart,end=board?.pictureIdEnd,cards=board?.cards.Count,items=board?.items.Count,
        selected=selection.Select(p=>p.id).ToArray(),undo=undo.Count,redo=redo.Count,front=front.IsChecked,grid=lines.IsChecked,
        tab=tab.ToString().ToLowerInvariant(),search=search.Text,folder=folders.Selection,
        showMurderSettings=project?.MurderSettings,pictureRangeExpanded=pictureRange.IsExpanded,
        cardSettingsExpanded=project?.CardSettingsExpanded,captionExpanded=project?.CaptionExpanded,
        snap=grid.IsChecked,step=Step,zoom,imageKind=ImageKinds[imageKind.SelectedIndex],cardPicture=project?.Installed,sequenceController=project?.SequenceInstalled
    };
    object State(D a) {
        if(board==null || a.Get("detail","summary")=="summary")return Summary();
        return a.Get("detail") switch {
            "cards"=>new{cards=board.cards.Select(c=>new{c.key,c.name,c.backName,c.back,front=c.args["frontImage"],placements=board.items.Where(p=>p.card==c.key).Select(p=>p.id)})},
            "pieces"=>new{items=board.Layers()},"board"=>new{board},_=>Summary()
        };
    }
    void CheckSwitch(D a) {
        if(Dirty && !a.On("discard"))throw new InvalidOperationException("未保存の変更があります。先に save するか、破棄する場合は discard=true。");
    }
    object Workspace(D a) {
        string action=a.Need("action");
        if(action=="open") {
            CheckSwitch(a);
            string path=LocalFile(a.Need("path"));
            bool folder=Directory.Exists(path);
            string ext=folder?"":Path.GetExtension(path).ToLowerInvariant();
            bool work=ext==Project.Extension,json=ext==".json";
            if(!folder && (!File.Exists(path) || !work && !json && ext!=".rmmzproject"))throw new ArgumentException("フォルダ、.cardwork、.rmmzproject、盤面JSONを指定してください。");
            string root=folder?path:Path.GetDirectoryName(path);
            var gameRoot=work || json?Project.GameRootForFile(path):null;
            if(json && gameRoot==null)throw new ArgumentException("data/CardPictures または旧 data/MurderBoards 内の盤面JSONを指定してください。");
            if(gameRoot!=null)root=gameRoot;
            bool standalone=work && gameRoot==null || folder && (a.Get("mode")=="folder" || a.Get("mode")!="mz" && !File.Exists(Path.Combine(root,"data","System.json")));
            var nextProject=new Project(root,standalone);
            string name=json || work?Path.GetFileNameWithoutExtension(path):a.Get("name",standalone?"cards01":"board01");
            nextProject.FileName(name);
            if(!json && !work && a.ContainsKey("name")) {
                path=nextProject.FileName(name);
                if(!File.Exists(path))throw new FileNotFoundException("指定セットがありません。新規作成は open 後に new。");
                work=true;
            } else if(folder && standalone) {
                var files=Directory.GetFiles(root,"*"+Project.Extension);
                if(files.Length==1){work=true;path=files[0];name=Path.GetFileNameWithoutExtension(path);}
                else if(files.Length>1)throw new ArgumentException("name でセットを指定してください。候補 "+string.Join(", ",files.Select(Path.GetFileNameWithoutExtension)));
            }
            string raw=work || json?File.ReadAllText(path):null;
            var nextBoard=work?nextProject.ReadWork(raw):json?Board.Decode(raw,nextProject):nextProject.Empty();
            if((nextBoard.width!=nextProject.Width || nextBoard.height!=nextProject.Height) && !a.On("allowResize"))
                throw new ArgumentException("画面サイズに差があります。座標を維持して開く場合は allowResize=true。");
            if(project?.Root!=root || project?.Standalone!=standalone){copiedPieces=null;copiedCards=null;}
            SetProject(nextProject);
            Title=UI.AppTitle+"　｜　MCP　｜　"+root;
            home.Visibility=Visibility.Collapsed;workspace.Visibility=tools.Visibility=Visibility.Visible;
            Reset(nextBoard,name,work?raw:null,json);folders.Populate(project);
            return Summary();
        }
        if(project==null)throw new InvalidOperationException("workspace open が必要です。");
        if(action=="set_name"){
            string name=a.Need("name").Trim();
            project.FileName(name);
            file.Text=name;
            return Summary();
        }
        if(action=="list")return new{sets=Directory.Exists(project.Folder)?Directory.GetFiles(project.Folder,"*.cardwork").Select(Path.GetFileNameWithoutExtension).ToArray():Array.Empty<string>()};
        if(action=="new") {
            CheckSwitch(a);project.FileName(a.Need("name"));Reset(project.Empty(),a.Need("name"));return Summary();
        }
        if(action=="save" || action=="validate") {
            if(action=="validate"){board.Check(project,true);return new{valid=true};}
            string name=a.Get("name",SetName),path=project.FileName(name);
            if(!a.On("overwrite") && File.Exists(path) && (savedName!=name || diskText!=File.ReadAllText(path)))
                throw new IOException("保存先が既に存在するか外部で変更されています。再読込か overwrite=true が必要です。");
            project.Save(name,board);diskText=File.ReadAllText(path);saved=Json.Write(board);file.Text=savedName=name;Status();
            return new{path,state=Summary()};
        }
        if(action=="undo" || action=="redo"){if(action=="undo")Travel(undo,redo);else Travel(redo,undo);return Summary();}
        var candidate=Json.Copy(board);
        candidate.pictureIdStart=a.Int("start",board.pictureIdStart);candidate.pictureIdEnd=a.Int("end",board.pictureIdEnd);
        if(a.On("renumber"))candidate.Renumber();
        Commit(candidate);return Summary();
    }
    void Commit(Board candidate,params int[] selected) {
        candidate.Check(project,false);
        var before=Json.Write(board);
        board=candidate;selection.Clear();
        foreach(int id in selected)selection.Add(board.items.First(p=>p.id==id));
        ShowRange();Record(before);
    }
}
#endif
