using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;

namespace EmoticonPaste
{
    // All the little toolbar and folder images share a 24-unit drawing grid.
    static class Art
    {
        static Dictionary<string,ImageSource> cache = new Dictionary<string,ImageSource>();
        static Color ColorOf(string s) { return (Color)ColorConverter.ConvertFromString("#"+s); }
        static Brush Fill(string s)
        {
            if (s == null) return null;
            string[] parts = s.Split('/');
            if (parts.Length == 1) return new SolidColorBrush(ColorOf(s));
            return new LinearGradientBrush(ColorOf(parts[0]),ColorOf(parts[1]),72);
        }
        static Pen Line(string s, double width)
        {
            if (s == null) return null;
            return new Pen(Fill(s),width) { StartLineCap=PenLineCap.Round, EndLineCap=PenLineCap.Round,
                LineJoin=PenLineJoin.Round };
        }

        public static ImageSource Icon(string name)
        {
            if (cache.ContainsKey(name)) return cache[name];
            var drawing = new DrawingGroup();
            using (var d = drawing.Open())
            {
                d.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,24,24));
                Action<string,string,string,double> path = (data,fill,line,width) =>
                    d.DrawGeometry(Fill(fill),Line(line,width),Geometry.Parse(data));
                Action<double,double,double,string,string> circle = (x,y,r,fill,line) =>
                    d.DrawEllipse(Fill(fill),Line(line,1),new Point(x,y),r,r);
                Action<string> glint = data => path(data,null,"D0FFFFFF",1.4);
                const string ink = "512E13";
                switch (name)
                {
                    case "All Emoticons": case "folder":
                        path("M2,20 L1,5 Q1,3 3,3 H9 L11,5 H21 V19 Z","FFE885/EB9609","AC6905",1);
                        path("M4,8 L18,4 L20,16 L5,19 Z","FFFFFF/BCD8FF","7994BE",1);
                        path("M2,21 L5,9 Q5,8 7,8 H23 L20,21 Z","FFF7BC/FFBA20","C18216",1);
                        glint("M3.5,19 L6,9 H22");
                        break;
                    case "Favorites":
                        path("M12,1 L15,8 L23,9 L17,14 L19,22 L12,18 L5,22 L7,14 L1,9 L9,8 Z","FFFF93/FF9900","BC7400",1.1);
                        glint("M4,10 L10,9 L12,4 L14,9");
                        path("M12,12 L19,22 L12,18 L5,22 Z","44F89800",null,0);
                        break;
                    case "Recent":
                        circle(12,12,10.6,"D2F2FF/3376C7","325597");
                        circle(12,12,8.5,"FFFFFF/E0F2FF","4779A9");
                        path("M12,6 L12,12 L17,14",null,"133674",2);
                        path("M12,12 L8,15",null,"DD3923",1.2);
                        break;
                    case "search":
                        path("M10,14 L3,21",null,"613D22",5);
                        path("M10,14 L3,21",null,"B06A2C",3);
                        glint("M9,14 L2,21");
                        circle(15,9,7.8,"F4FBFF/599DD8","426190");
                        circle(15,9,6,"FEFFFF/9DDAFF","759FCB");
                        glint("M11,9 Q11,5 16,5");
                        break;
                    case "back": case "forward": case "go":
                        if (name != "back") d.PushTransform(new ScaleTransform(-1,1,12,12));
                        circle(12,12,10.8,"B2F777/1A900D","278120");
                        glint("M4,9 Q7,-1 17,5");
                        path("M5,12 L12,5 V10 H19 V14 H12 V19 Z","FFFFFF",null,0);
                        if (name != "back") d.Pop();
                        break;
                    case "Love":
                        path("M12,22 C9,19 1,14 1,8 C1,1 9,1 12,6 C15,1 23,1 23,8 C23,14 15,20 12,22 Z","FF858F/D90A1A","AB1919",1);
                        glint("M3,8 Q4,3 8,5");
                        break;
                    case "copy":
                        path("M2,1 H12 L16,5 V17 H2 Z","FFFFFF/A7CCFC","406A9D",1);
                        path("M8,6 H17 L22,11 V23 H8 Z","FFFFFF/C4DCF9","325594",1);
                        path("M17,6 V11 H22 M11,14 H19 M11,17 H19 M11,20 H17",null,"5385C6",1);
                        break;
                    case "keys":
                        path("M1,5 H22 L23,19 H1 Z","FFFFFF/B4B8BA","555F70",1);
                        for(int i=0;i<5;i++)
                            for(int j=0;j<2;j++)
                                d.DrawRectangle(Fill("52617B"),null,new Rect(3+i*3.8,8+j*3.3,2.5,2));
                        path("M7,16 H17",null,"52617B",2);
                        break;
                    case "Party": case "random":
                        path("M3,20 L14,9",null,"2A3264",4);
                        path("M3,20 L14,9",null,"777BC4",2);
                        path("M16,1 L18,6 L23,7 L19,10 L20,15 L16,12 L11,15 L12,10 L8,7 L14,6 Z","FFFFA8/FFA811","BB7210",1);
                        path("M4,2 V8 M1,5 H7 M18,16 V22 M15,19 H21",null,"3C89D4",1.7);
                        break;
                    case "Animals":
                        circle(5,6,4.2,"EDB573/AC592B","803F1C");
                        circle(19,6,4.2,"EDB573/AC592B","803F1C");
                        circle(12,13,9.5,"FFE7A6/C57834","7B421E");
                        circle(8.5,11,1.5,ink,null); circle(15.5,11,1.5,ink,null);
                        circle(12,16,4.8,"FFF5DA",null);
                        path("M10,14 H14 L12,16 Z",ink,ink,1);
                        break;
                    case "Gestures":
                        path("M2,10 H7 Q11,7 11,2 Q15,0 15,5 L14,9 H21 Q24,9 20,19 Q19,21 16,21 H2 Z","FFF4C6/F9AB51","B57522",1.2);
                        path("M1,10 H7 V22 H1 Z","90C9FF/1359CA","1E5599",1);
                        glint("M9,11 Q13,7 13,3");
                        break;
                    case "Classics":
                        path("M1,2 H23 V18 H14 L8,23 V18 H1 Z","FFFFFF/89C8FF","2464A6",1.2);
                        path("M7,7 V8 M7,12 V13 M12,5 Q19,10 12,15",null,"1E4380",2);
                        break;
                    case "help":
                        circle(12,12,10.5,"8BD0FF/1152CC","10418B");
                        path("M8,9 C8,3 18,4 16,9 Q15,11 12,12 V14 M12,17 V18",null,"FFFFFF",2.5);
                        break;
                    default:
                        string tint = name=="Angry"?"FFAD5D/F14F20":name=="Sad"?"D1F6FF/5B9EE6":"FFFF9A/FFB412";
                        circle(12,12,10.7,tint,name=="Sad"?"3D79B0":"BB7200");
                        glint("M4,9 Q6,3 12,3");
                        if (name=="Sleepy") path("M6,10 Q8,12 10,10 M14,10 Q16,12 18,10",null,ink,1.6);
                        else
                        {
                            d.DrawEllipse(Fill(ink),null,new Point(8.5,10),1.35,2.1);
                            if (name=="Playful") path("M14,10 L18,9",null,ink,1.8);
                            else d.DrawEllipse(Fill(ink),null,new Point(15.5,10),1.35,2.1);
                        }
                        if (name=="Angry") path("M5,6 L10,9 M14,9 L19,6",null,ink,1.8);
                        if (name=="Sad" || name=="Angry") path("M7,18 Q12,12 17,18",null,ink,1.8);
                        else if (name=="Surprised" || name=="Sleepy") circle(12,16,2.7,ink,null);
                        else if (name=="Confused") path("M7,17 L16,15 M13,6 L18,5",null,ink,1.8);
                        else path("M5.5,14 C8,21 16,21 18.5,14",null,ink,1.9);
                        if (name=="Playful") path("M11,19 Q15,24 16,17 Z","FE5564","942528",1);
                        break;
                }
            }
            var image = new DrawingImage(drawing);
            image.Freeze();
            return cache[name] = image;
        }

        public static void Bitmap(Visual view, int width, int height, Stream file)
        {
            var target = new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
            target.Render(view);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(target));
            encoder.Save(file);
        }
    }
}
