#if MURDER_BOARD
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MurderBoard;

// VP8L literal encoder. One left-prediction tile mode and four independent
// canonical prefix tables keep the editor standalone (no native codec DLL).
// https://developers.google.com/speed/webp/docs/webp_lossless_bitstream_specification
sealed class Webp {
    readonly MemoryStream data=new();
    uint buffer;
    int bits;
    void Put(int value,int n) {
        buffer|=(uint)value<<bits;bits+=n;
        while(bits>=8){data.WriteByte((byte)buffer);buffer>>=8;bits-=8;}
    }
    static int Reverse(int value,int width) {
        int code=0;
        for(int i=0;i<width;i++){code=code*2+(value&1);value>>=1;}
        return code;
    }
    void Single(int symbol) {
        Put(1,1);Put(0,1);Put(1,1);Put(symbol,8);
    }
    sealed class Node {
        public int count,index;
        public Node a,b;
        public void Depth(int[] lengths,int n) {
            if(a==null)lengths[index]=n;
            else {a.Depth(lengths,n+1);b.Depth(lengths,n+1);}
        }
    }
    int[] Table(int[] freq,bool green) {
        int[] table=new int[256],length=new int[256];
        var used=Enumerable.Range(0,256).Where(i=>freq[i]>0).ToList();
        if(used.Count==1){Single(used[0]);return table;}
        int floor=1;
        do {
            var nodes=used.Select(i=>new Node{count=Math.Max(floor,freq[i]),index=i}).ToList();
            while(nodes.Count>1) {
                nodes.Sort((a,b)=>a.count.CompareTo(b.count));
                var item=new Node{count=nodes[0].count+nodes[1].count,a=nodes[0],b=nodes[1]};
                nodes.RemoveRange(0,2);nodes.Add(item);
            }
            nodes[0].Depth(length,0);
            floor*=2;
        } while(length.Max()>15);
        Put(0,1);Put(15,4);
        // Four-bit code lengths for symbols 0..15. Omit repeat symbols.
        for(int i=0;i<19;i++)Put(i is 0 or 1 or 8?0:4,3);
        Put(0,1);
        foreach(int len in length)Put(Reverse(len,4),4);
        if(green)for(int i=0;i<24;i++)Put(0,4);
        int previous=0,code=0;
        foreach(int i in used.OrderBy(i=>length[i])) {
            int len=length[i];
            code<<=len-previous;previous=len;
            table[i]=(Reverse(code++,len)<<4)|len;
        }
        return table;
    }
    public static byte[] Encode(BitmapSource source)=>new Webp().Write(source);
    byte[] Write(BitmapSource source) {
        int w=source.PixelWidth,h=source.PixelHeight;
        if(w>16384 || h>16384)throw new ArgumentException("WebP は各辺16384pxまでです。");
        var bmp=new FormatConvertedBitmap(source,PixelFormats.Bgra32,null,0);
        byte[] pixel=new byte[checked(w*h*4)];bmp.CopyPixels(pixel,w*4,0);
        var freq=Enumerable.Range(0,4).Select(_=>new int[256]).ToArray();
        // Traverse backwards to retain source neighbors until consumed.
        bool alpha=false;
        for(int i=pixel.Length-4;i>=0;i-=4) {
            alpha|=pixel[i+3]!=255;
            int prior=i-(i%(4*w)==0?w*4:4);
            for(int j=0;j<4;j++) {
                int predictor=prior<0?(j==3?255:0):pixel[prior+j];
                byte delta=unchecked((byte)(pixel[i+j]-predictor));
                pixel[i+j]=delta;freq[j][delta]++;
            }
        }
        Put(0x2f,8);Put(w-1,14);Put(h-1,14);Put(alpha?1:0,1);Put(0,3);
        Put(1,1);Put(0,2);Put(5,3); // Predictor, 128-pixel tiles.
        Put(0,1);Single(1);Single(0);Single(0);Single(255);Single(0);
        Put(0,1);Put(0,1);Put(0,1); // End transforms, no cache or meta image.
        var order=new[]{1,2,0,3};
        var tables=new int[4][];
        foreach(int channel in order)tables[channel]=Table(freq[channel],channel==1);
        Single(0);
        for(int i=0;i<pixel.Length;i+=4)foreach(int channel in order) {
            int item=tables[channel][pixel[i+channel]];
            Put(item>>4,item&15);
        }
        if(bits!=0)Put(0,8-bits);
        using var output=new MemoryStream();
        using var writer=new BinaryWriter(output);
        int size=(int)data.Length;
        writer.Write(Encoding.ASCII.GetBytes("RIFF"));writer.Write(12+size+(size&1));
        writer.Write(Encoding.ASCII.GetBytes("WEBPVP8L"));writer.Write(size);
        data.WriteTo(output);
        if((size&1)!=0)writer.Write((byte)0);
        return output.ToArray();
    }
}
#endif
