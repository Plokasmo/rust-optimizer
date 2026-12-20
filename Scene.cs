using System;
using System.Windows;
using System.Windows.Media;
using System.Globalization;

namespace RustV3 {
internal static class Scene {
    static SolidColorBrush Ink(string hex) {return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+hex));}
    static LinearGradientBrush Fade(string a,string b,double angle) {
        return new LinearGradientBrush(Ink(a).Color,Ink(b).Color,angle);
    }
    static void Fill(DrawingContext dc,Brush b,string path) { dc.DrawGeometry(b,null,Geometry.Parse(path)); }
    static void Tower(DrawingContext dc,double x,double y,double size,Brush ink) {
        dc.PushTransform(new TranslateTransform(x,y));
        dc.PushTransform(new ScaleTransform(size,size));
        var pen=new Pen(ink,1.8);
        dc.DrawGeometry(null,pen,Geometry.Parse("M-17,120 L-4,38 -6,8 -3,1 0,9 3,1 6,8 4,38 17,120 M-6,9 H6 M-5,17 L-22,24 H22 L5,17 M-4,31 L-25,38 H25 L4,31 M-5,11 L5,23 -4,37 7,53 -10,73 13,94 -16,115 M5,11 L-5,23 4,37 -7,53 10,73 -13,94 16,115 M-7,53 H7 M-10,73 H10 M-13,94 H13 M-22,24 V29 M22,24 V29 M-25,38 V43 M25,38 V43"));
        dc.Pop(); dc.Pop();
    }
    public static ImageSource Draw() {
        var g=new DrawingGroup(); var r=new Random(1224);
        using(var dc=g.Open()) {
            dc.DrawRectangle(Fade("231A1E","A03A2B",90),null,new Rect(0,0,1040,120));
            double sun=740;
            dc.DrawEllipse(Fade("FC4B2D","FE9261",90),null,new Point(sun,71),51,51);
            for(int i=0;i<65;i++) {
                double x=r.Next(450,1040),y=r.Next(12,85);
                dc.DrawEllipse(Ink("162A171C"),null,new Point(x,y),r.Next(3,59),r.Next(1,3));
            }
            Fill(dc,Ink("933629"),"M350,95 L468,75 512,80 551,59 563,61 602,38 619,42 640,53 655,51 694,69 725,77 770,71 830,55 868,57 913,34 961,62 1020,58 1040,65 V120 H350Z");
            Fill(dc,Ink("652A27"),"M350,112 L410,77 493,81 567,65 590,69 608,61 638,67 682,87 731,92 797,78 821,66 847,62 863,53 882,56 902,48 951,58 1040,36 V120 H350Z");
            var dark=Ink("221C20");
            var wire=new Pen(dark,.95);
            dc.DrawGeometry(null,wire,Geometry.Parse("M423,4 Q524,74 628,55 Q728,83 807,36 Q913,83 1060,19 M424,17 Q523,85 627,64 Q726,100 805,49 Q914,99 1060,34 M657,55 Q746,72 849,36 Q930,73 1060,5 M658,64 Q757,87 851,49 Q930,88 1060,18"));
            Tower(dc,643,36,.65,dark);
            Tower(dc,828,9,.94,dark);
            for(int i=0;i<7;i++) {
                double x=655+r.Next(60), y=14+r.Next(30);
                dc.DrawGeometry(null,new Pen(dark,1.2),Geometry.Parse(String.Format(CultureInfo.InvariantCulture,"M{0},{1} q3,0 5,3 q1,-3 5,-4",x,y)));
            }
            for(int layer=0;layer<3;layer++) {
                Brush b=Ink(new[]{"4A2423","321F21","16171A"}[layer]);
                for(int x=380;x<=1050;x+=3) {
                    double y=78+layer*14+Math.Sin(x*.014+layer*1.6)*8+Math.Cos(x*.026)*6;
                    if(layer==2) y=109+9*Math.Sin(x*.023)-Math.Max(0,x-915)*.29;
                    dc.DrawRectangle(b,null,new Rect(x,y,4,Math.Max(1,136-y)));
                    if(r.Next(4)!=0 || Math.Abs(x-725)<73) continue;
                    double h=r.Next(5,24)*(1+layer*.35);
                    dc.PushTransform(new TranslateTransform(x,y+3));
                    dc.PushTransform(new ScaleTransform(h/45,h/45));
                    Fill(dc,b,"M0,-45 L-4,-28 -2,-29 -7,-18 -4,-19 -9,-8 -5,-9 -11,0 H11 L5,-9 9,-8 4,-19 7,-18 2,-29 4,-28Z");
                    dc.Pop();dc.Pop();
                }
            }
            Fill(dc,dark,"M680,114 V92 L695,86 701,87 V78 H705 V88 L719,92 V99 H727 V95 H753 V88 L757,88 V95 H766 V114Z");
            for(int i=0;i<4;i++) dc.DrawRectangle(Ink("DC613A"),null,new Rect(687+6*i,95,3,3));
            var shade=Fade("18191C","0018191C",0);
            shade.GradientStops.Add(new GradientStop(Ink("18191C").Color,.36));
            shade.GradientStops.Add(new GradientStop(Ink("0518191C").Color,.66));
            dc.DrawRectangle(shade,null,new Rect(0,0,1040,120));
            dc.DrawRectangle(Fade("0017181B","17181B",90),null,new Rect(0,104,1040,16));
        }
        g.ClipGeometry=new RectangleGeometry(new Rect(0,0,1040,120));
        var image=new DrawingImage(g); image.Freeze(); return image;
    }
}
}
