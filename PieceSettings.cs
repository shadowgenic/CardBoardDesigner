#if MURDER_BOARD
using System;
using System.Windows;
using System.Windows.Controls;
using static MurderBoard.UI;

namespace MurderBoard;

sealed class PieceSettings : Window {
    public readonly Piece Result;
    public PieceSettings(Window owner,Project project,Piece item) {
        Result=Json.Copy(item);
        Result.SetKind(item.kind);
        var args=Result.args;
        bool token=item.kind=="token";
        Setup(this,item.Kind()+"の設定　｜　#"+item.id,590,token?620:430,owner);
        var fields=Col();
        TextBox Caption(string k,string label) {
            var b=Box(args[k]);b.Height=72;b.AcceptsReturn=true;b.TextWrapping=TextWrapping.Wrap;
            b.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;b.VerticalContentAlignment=VerticalAlignment.Top;
            fields.Children.Add(Field(label,b));
            return b;
        }
        Button Picture(bool used) {
            string label=used?"使用後":"使用前";
            string Key()=>used?args["usedImage"]:Result.image;
            var b=new Button();
            void Update() {
                var name=Text(Key(),12,Dim);name.Width=190;name.ToolTip=Key();
                b.Content=Col(Text(label+"の画像を選択",14,Ink,true),Preview(project,Key(),190,110),name);
            }
            b.Click+=(_,__)=>Guard(()=>{
                string key=Dialogs.Pick(this,project,label+"の画像",Key());
                if(key==null)return;
                if(used)args["usedImage"]=key;else Result.image=key;
                Update();
            });
            Update();
            return b;
        }
        Action save;
        if(token) {
            var pc=Box(args["ownerPcId"]);
            var movable=Check("ドラッグで移動可能",args["movable"]=="true");
            var menu=Check("右クリックで使用可能",args["rightClickEnabled"]=="true");
            Fill(fields,Cells(2,Picture(false),Picture(true)),Field("所有PC番号（0で全員）",pc),Cells(2,movable,menu));
            var before=Caption("unusedCaption","使用前のキャプション");
            var after=Caption("usedCaption","使用後のキャプション");
            save=()=>{
                if(!project.Images.ContainsKey(Result.image) || !project.Images.ContainsKey(args["usedImage"]))
                    throw new ArgumentException("使用前と使用後の画像を指定してください。");
                args["ownerPcId"]=Number(pc,0,int.MaxValue).ToString();
                args["rightClickEnabled"]=menu.IsChecked==true?"true":"false";
                args["movable"]=movable.IsChecked==true?"true":"false";
                args["unusedCaption"]=LetterRun.Lines(before.Text);args["usedCaption"]=LetterRun.Lines(after.Text);
            };
        } else {
            fields.Children.Add(Note("ゲーム中にドラッグできる画像です。"));
            var text=Caption("caption","キャプション");
            var size=Box(args["fontSize"]);var chars=Box(args["maxLineChars"]);
            var alpha=Check("透明部分を当たり判定から除外",args["transparentPixelsNoHit"]=="true");
            Fill(fields,Cells(2,Field("文字サイズ",size),Field("1行の文字数",chars)),alpha);
            save=()=>{
                args["caption"]=LetterRun.Lines(text.Text);
                args["fontSize"]=Number(size,1,99999).ToString();
                args["maxLineChars"]=Number(chars,1,99999).ToString();
                args["transparentPixelsNoHit"]=alpha.IsChecked==true?"true":"false";
            };
        }
        var cancel=Btn("キャンセル",Close);cancel.IsCancel=true;
        var actions=Row(cancel,Btn("反映",()=>{save();DialogResult=true;},true));
        actions.HorizontalAlignment=HorizontalAlignment.Right;
        Content=Frame(Docked(Scroll(fields),bottom:actions),Paper,14);
    }
}
#endif
