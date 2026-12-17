using System;
using System.IO;
using System.Windows;
using System.Windows.Media;

namespace EmoticonPaste
{
    static class MakeIcon
    {
        // Pack PNG frames at each Windows icon size, all drawn from the same vector.
        [STAThread] static void Main(string[] args)
        {
            using (var stream = File.Create(args[0]))
            using (var ico = new BinaryWriter(stream))
            {
                int[] sizes = {16,24,32,48,64,128};
                ico.Write((short)0); ico.Write((short)1); ico.Write((short)sizes.Length);
                int offset = 6 + sizes.Length*16;
                foreach (int size in sizes)
                {
                    var visual = new DrawingVisual();
                    using (var ctx = visual.RenderOpen()) ctx.DrawImage(Art.Icon("Happy"),new Rect(0,0,size,size));
                    using (var png = new MemoryStream())
                    {
                        Art.Bitmap(visual, size, size, png);
                        ico.Write((byte)size);
                        ico.Write((byte)size);
                        ico.Write((short)0);
                        ico.Write((short)1);
                        ico.Write((short)32);
                        ico.Write((int)png.Length);
                        ico.Write(offset);
                        long pos = stream.Position;
                        stream.Position = offset;
                        png.WriteTo(stream);
                        offset += (int)png.Length;
                        stream.Position = pos;
                    }
                }
            }
        }
    }
}
