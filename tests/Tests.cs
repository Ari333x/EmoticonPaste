using System;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Runtime.InteropServices;

namespace EmoticonPaste
{
    class Tests
    {
        static readonly string Output = AppDomain.CurrentDomain.BaseDirectory;

        static void Expect(bool condition, string message)
        {
            if(!condition) throw new Exception("Failed: " + message);
        }
        static void Capture(Picker picker,string name)
        {
            var frame=picker.Find<Border>("Frame");
            frame.Measure(new Size(886,648));
            frame.Arrange(new Rect(0,0,886,648));
            frame.UpdateLayout();
            using(var stream=File.Create(Path.Combine(Output,name+".png"))) Art.Bitmap(frame,886,648,stream);
        }
        [STAThread] static int Main(string[] args)
        {
            // Leave the user's settings alone.
            string path=Path.Combine(Output,"test-"+Guid.NewGuid()+".txt");
            try
            {
                var app=Picker.CreateApp();
                var model=new Library();
                Console.WriteLine(model.Faces.Count+" faces");
                Expect(model.Faces.Count>600 && model.Categories.Count==12,"catalog");
                Expect(model.Categories.All(c=>model.Filter(c,"").Count>=50),"folders");
                Expect(model.Filter(Library.All,"shrug").First().Text==@"¯\_(ツ)_/¯","name search");
                Expect(model.Filter(Library.All,"HAPPY CAT").First().Name=="Happy cat","multi word");
                Expect(model.Filter(Library.All,"applause").Single().Name=="Clapping","old name search");
                Expect(model.Filter(Library.All,"(╯°□°)╯︵ ┻━┻").First().Name=="Table flip","text search");
                string clipboard=null;
                bool busy=false;
                var start=Stopwatch.StartNew();
                var picker=new Picker(model,path,text=>{
                    if(busy) throw new COMException();
                    clipboard=text;
                });
                if(args.Contains("--interactive"))
                {
                    // Manual tests use the same fake clipboard.
                    picker.Window.Title="Emoticon Paste (test)";
                    picker.Start();
                    app.Run(picker.Window);
                    return 0;
                }
                Console.WriteLine("Loaded in "+start.ElapsedMilliseconds+"ms");
                Capture(picker,"preview");
                Console.WriteLine("First render in "+start.ElapsedMilliseconds+"ms");
                var tiles=picker.Find<ListBox>("Tiles");
                Expect(tiles.Items.Count==model.Faces.Count,"all items");
                int last=tiles.Items.Count-1;
                tiles.ScrollIntoView(tiles.Items[last]);
                tiles.UpdateLayout();
                Expect(tiles.ItemContainerGenerator.ContainerFromIndex(last)!=null,"last page");
                tiles.ScrollIntoView(tiles.Items[0]);
                tiles.UpdateLayout();
                Expect(tiles.ItemContainerGenerator.ContainerFromIndex(0)!=null,"return to top");
                var face=model.Faces.First(f=>f.Name=="Shrug");
                var edit=picker.Find<MenuItem>("EditMenu");
                var favorite=picker.Find<MenuItem>("FavoriteItem");
                tiles.SelectedItem=face;
                edit.RaiseEvent(new RoutedEventArgs(MenuItem.SubmenuOpenedEvent));
                Expect((string)favorite.Header=="_Add to Favorites","add favorite label");
                picker.Toggle(face);
                edit.RaiseEvent(new RoutedEventArgs(MenuItem.SubmenuOpenedEvent));
                Expect((string)favorite.Header=="_Remove from Favorites","remove favorite label");
                picker.Navigate(Library.Stars);
                Expect(tiles.Items.Count==1,"favorites");
                picker.Find<CheckBox>("AutoHide").IsChecked=model.AutoHide=false;
                busy=true;
                picker.Copy(face);
                Expect(model.Recent.Count==0 && clipboard==null,"failed copy");
                busy=false;
                picker.Copy(face);
                Expect(clipboard==face.Text,"unicode");
                picker.Navigate(Library.History);
                picker.Copy(face);
                Expect(model.Recent.Count==1 && tiles.Items.Count==1,"no repeated history");
                var restored=new Library();
                restored.Load(path);
                Expect(restored.Recent.Single().Saved && !restored.AutoHide,"persistence");
                foreach(var item in model.Faces.Take(45)) model.Record(item);
                Expect(model.Recent.Count==40 && model.Recent[0]==model.Faces[44],"recent cap and order");
                picker.Navigate(Library.All);
                picker.Find<TextBox>("Search").Text="cat";
                picker.Refresh();
                Capture(picker,"search");
                Expect(tiles.SelectedIndex==0 && tiles.Items.Count>5,"search results");
                picker.Find<TextBox>("Search").Text="nothingshouldmatchthis";
                picker.Refresh();
                Expect(tiles.Items.Count==0,"empty search");
                var fontNames="Segoe UI, Segoe UI Symbol, Yu Gothic UI, Malgun Gothic, Microsoft YaHei UI, Cambria Math, Arial, Nirmala UI, Gadugi, Leelawadee UI, Microsoft Himalaya, Segoe UI Historic";
                var fonts=fontNames.Split(',').Select(n=>{
                    GlyphTypeface type;
                    return new Typeface(n.Trim()).TryGetGlyphTypeface(out type)?type:null;
                }).Where(t=>t!=null).ToList();
                var missing=string.Concat(model.Faces.SelectMany(f=>f.Text).Distinct().Where(c=>!fonts.Any(t=>t.CharacterToGlyphMap.ContainsKey(c))));
                if(missing.Length>0) Console.WriteLine("Missing characters: "+missing);
                Console.WriteLine("Tests passed");
                app.Shutdown();
                return 0;
            }
            catch(Exception ex) { Console.Error.WriteLine(ex);return 1; }
            finally
            {
                File.Delete(path);
                File.Delete(path+".tmp");
            }
        }
    }
}
