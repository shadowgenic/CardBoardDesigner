#if MURDER_BOARD
using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MurderBoard;

// Container formats: https://www.w3.org/TR/png-3/ (APNG)
// https://developers.google.com/speed/webp/docs/riff_container (animated VP8L)
static class AnimatedCard {
    const int Limit=5_000_000;
    public sealed class Output {
        public byte[] bytes;
        public int width,height,frames,fps;
        public string Description=>$"{width} × {height} px　{frames} コマ　{bytes.Length/1000000d:0.000} MB";
    }
    public static Output Encode(BitmapSource original,CardDesign design,bool webp) {
        if(design?.motion==null || design.motion.effect==0)
            return new Output{bytes=webp?Webp.Encode(original):BoardExport.Png(original),width=original.PixelWidth,height=original.PixelHeight,frames=1};
        design.motion.Check();
        // Always measure the finished file. Preserve resolution first; if the
        // base alone uses the budget, resample the original, never a prior try.
        double scale=1;
        while(true) {
            BitmapSource image=scale==1?original:new TransformedBitmap(original,new ScaleTransform(scale,scale));
            var light=new CardLight(image,design);
            byte[] first=webp?Webp.Encode(light.Base()):BoardExport.Png(light.Base());
            if(first.Length<Limit) {
                foreach(int fps in new[]{24,16,10}) {
                    var result=TryEncode(light,design.motion,webp,first,fps);
                    if(result!=null)return result;
                }
            }
            scale*=Math.Min(.8,Math.Sqrt(3500000d/first.Length));
            if(original.PixelWidth*scale<1 || original.PixelHeight*scale<1)
                throw new InvalidOperationException("5 MB以内に収められません。小さい画像サイズでお試しください。");
        }
    }
    static Output TryEncode(CardLight light,CardMotion settings,bool webp,byte[] first,int fps) {
        using var bytes=new MemoryStream();
        using var output=new BinaryWriter(bytes);
        int w=light.W,h=light.H,count=0,sequence=0;
        if(webp) {
            Tag(output,"RIFF");output.Write(0);Tag(output,"WEBP");
            Tag(output,"VP8X");output.Write(10);output.Write(0x12);
            U24(output,w-1);U24(output,h-1);
            Tag(output,"ANIM");output.Write(6);output.Write(0);output.Write((ushort)0);
        } else {
            output.Write(first,0,33); // signature and RGBA IHDR
            Chunk(output,"acTL",new byte[8]);
        }
        void Add(byte[] image,Int32Rect rect,int duration) {
            if(webp)WebFrame(output,image,rect,duration);
            else PngFrame(output,image,rect,duration,ref sequence);
            count++;
        }
        int frames=settings.seconds*fps;
        int start=0;
        byte[] pending=first;
        var bounds=new Int32Rect(0,0,w,h);
        var prior=Int32Rect.Empty;
        for(int i=1;i<frames;i++) {
            var patch=light.At((double)i/frames);
            if(patch==null && prior.IsEmpty)continue;
            int time=(int)Math.Round(i*1000d/fps);
            Add(pending,bounds,time-start);
            if(bytes.Length>Limit)return null;
            start=time;
            var update=light.Delta(prior,patch);
            var image=update.Image();
            bounds=update.area;
            pending=webp?Webp.Encode(image):BoardExport.Png(image);
            prior=patch?.area??Int32Rect.Empty;
        }
        Add(pending,bounds,settings.seconds*1000-start);
        if(webp) {
            bytes.Position=4;output.Write((int)bytes.Length-8);
        } else {
            Chunk(output,"IEND",Array.Empty<byte>());
            bytes.Position=33;
            var header=new byte[8];BE(header,0,count);Chunk(output,"acTL",header);
        }
        if(bytes.Length>Limit)return null;
        return new Output{bytes=bytes.ToArray(),width=w,height=h,frames=count,fps=fps};
    }
    static void Tag(BinaryWriter w,string s)=>w.Write(Encoding.ASCII.GetBytes(s));
    static void U24(BinaryWriter w,int n){w.Write((ushort)n);w.Write((byte)(n>>16));}
    static void WebFrame(BinaryWriter w,byte[] image,Int32Rect b,int duration) {
        // The tile starts on even coordinates. Replacing pixels preserves alpha.
        Tag(w,"ANMF");w.Write(16+image.Length-12);
        U24(w,b.X/2);U24(w,b.Y/2);U24(w,b.Width-1);U24(w,b.Height-1);
        U24(w,duration);w.Write((byte)2);
        w.Write(image,12,image.Length-12);
    }
    static void BE(byte[] a,int offset,int n) {
        for(int i=3;i>=0;i--){a[offset+i]=(byte)n;n>>=8;}
    }
    static readonly uint[] CrcTable=CreateTable();
    static uint[] CreateTable() {
        var table=new uint[256];
        for(uint i=0;i<table.Length;i++) {
            uint c=i;
            for(int k=0;k<8;k++)c=(c>>1)^((c&1)==1?0xedb88320U:0);
            table[i]=c;
        }
        return table;
    }
    static void Chunk(BinaryWriter w,string tag,byte[] payload) {
        byte[] name=Encoding.ASCII.GetBytes(tag),number=new byte[4];
        BE(number,0,payload.Length);w.Write(number);w.Write(name);w.Write(payload);
        uint crc=uint.MaxValue;
        foreach(byte b in name)crc=CrcTable[(crc^b)&255]^(crc>>8);
        foreach(byte b in payload)crc=CrcTable[(crc^b)&255]^(crc>>8);
        BE(number,0,unchecked((int)~crc));w.Write(number);
    }
    static void PngFrame(BinaryWriter output,byte[] image,Int32Rect b,int duration,ref int sequence) {
        if(image[24]!=8 || image[25]!=6)throw new InvalidDataException("APNGの画像形式は8ビットRGBAが必要です。");
        bool first=sequence==0;
        var control=new byte[26];
        BE(control,0,sequence++);BE(control,4,b.Width);BE(control,8,b.Height);
        BE(control,12,b.X);BE(control,16,b.Y);
        BE(control,20,(duration<<16)|1000);
        Chunk(output,"fcTL",control);
        // WIC may split the zlib stream into several IDAT chunks.
        for(int i=33;i+12<=image.Length;) {
            int n=image[i]<<24|image[i+1]<<16|image[i+2]<<8|image[i+3];
            if(Encoding.ASCII.GetString(image,i+4,4)=="IDAT") {
                if(first)output.Write(image,i,n+12);
                else {
                    var frame=new byte[n+4];BE(frame,0,sequence++);
                    Buffer.BlockCopy(image,i+8,frame,4,n);Chunk(output,"fdAT",frame);
                }
            }
            i+=n+12;
        }
    }
}
#endif
