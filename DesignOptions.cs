#if MURDER_BOARD
using System;
namespace MurderBoard;

static class DesignOptions {
    public static readonly string[] Parts={"デザイン全体","中央の模様だけ","散らし模様だけ","枠だけ","飾りの種類だけ","地模様だけ","カード名の装飾だけ","本文の装飾だけ","枠（旧指定）","飾りの種類（旧指定）","地模様（旧指定）","背景の質感","グラデーション","配色だけ"};
    public static readonly int[] Sections={0,3,4,5,11,12,13,1,2,6,7};
    static readonly int[] Frames={1,9,2,10,3,11,4,12,5,13,7,14};
    static readonly int[] Motifs={1,8,2,9,3,10,4,11,5,12,6,13};
    static readonly int[] Patterns={2,8,3,9,4,10,5,11,6,12,7,13};
    public static CardDesign Suggest(CardDesign d,CardReference guide,int i,int offset,bool palette,bool border,bool font,bool layout,bool size) {
        var v=guide?.Match(d,i,offset)??CardReference.Fantasy(d,i,unchecked(d.seed+offset+i*5923)&0x7fffffff);
        if(offset!=0) {
            var r=new Random(v.seed);
            v.motif=r.Next(8,14);v.pattern=r.Next(8,14);v.density=r.Next(22,98);
            v.rimScale=r.Next(70,121);v.complexity=r.Next(20,95);v.placement=r.Next(1,6);
        }
        if(palette) {
            v.color=d.color;v.accent=d.accent;v.brightness=d.brightness;v.ramp=d.ramp;v.surface=d.surface;v.shade=d.shade;
        }
        if(border) {
            v.frame=d.frame;v.style=d.style;v.motif=d.motif;v.placement=d.placement;v.density=d.density;
            v.rimScale=d.rimScale;v.complexity=d.complexity;v.symmetry=d.symmetry;v.seed=d.seed;v.expandedPatterns=d.expandedPatterns;
        }
        if(font) {
            v.titleFinish=d.titleFinish;v.bodyFinish=d.bodyFinish;v.titleFont=d.titleFont;v.bodyFont=d.bodyFont;
        }
        if(layout) {
            v.manualText=d.manualText;v.titleX=d.titleX;v.titleY=d.titleY;v.bodyX=d.bodyX;
            v.top=d.top;v.bottom=d.bottom;v.margin=d.margin;v.lineSpacing=d.lineSpacing;
            v.heading=d.heading;v.titleSize=d.titleSize;v.letter=d.letter;v.centered=d.centered;
        }
        if(size){v.size=d.size;v.nativeWidth=d.nativeWidth;v.nativeHeight=d.nativeHeight;}
        return v;
    }
    public static int Pages(int section)=>section==3?6:section==4?9:section==5?10:section is 1 or 2?8:1;
    public static CardDesign Compare(CardDesign d,int section,int i,int start,out string label) {
        var option=d.Copy();
        int slot=(start%Pages(section))*6+i;
        // A partial comparison keeps the seed, so the other layers stay put.
        if(section==0) {
            option.expandedPatterns=true;
            int j=start+i;
            option.seed=(((start*4+j%4)*6+j%6)*10+j%10)*35+j%5*7+j%7;
            label="模様番号 "+option.seed;
        } else if(section<=2) {
            option.interior=section;
            option.family=slot+1;
            label=CardDesign.Families[option.family];
        } else if(section is 3 or 8) {
            option.frame=section==8?9+i:slot>=12?slot+3:Frames[slot];
            label=CardDesign.Frames[option.frame];
        } else if(section is 4 or 9) {
            option.motif=section==9?8+i:slot>=12?slot+2:Motifs[slot];
            label=CardDesign.Motifs[option.motif];
        } else if(section is 5 or 10) {
            option.pattern=section==10?8+i:slot>=12?slot+2:Patterns[slot];
            label=CardDesign.Patterns[option.pattern];
        } else if(section==11) {
            option.surface=i+1;
            label=CardDesign.Surfaces[option.surface];
        } else if(section==12) {
            option.ramp=ColorRamp.Preset(3+i);
            label=ColorRamp.Background[option.ramp.kind];
        } else if(section==13) {
            CardReference.Palette(option,i);
            label=CardReference.Names[i];
        } else {
            if(section==6)option.titleFinish=TextFinish.Preset(i+1);
            else option.bodyFinish=TextFinish.Preset(i+1);
            label=TextFinish.Names[i+1];
        }
        if(option.frame==8 && section is 0 or 3 or 4 or 5 or >=8)option.frame=0;
        if(section is not (6 or 7))option.plain=false;
        return option;
    }
}
#endif
