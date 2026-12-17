using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace EmoticonPaste
{
    class Picker
    {
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd, int id);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern uint RegisterWindowMessage(string name);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
        const int HotkeyMessage = 0x312;
        static readonly uint OpenMessage = RegisterWindowMessage("EmoticonPaste.Show.782DEB3D");
        static readonly string Settings = Path.Combine(Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData), "EmoticonPaste", "settings.txt");

        [STAThread] static void Main(string[] args)
        {
            bool minimized = args.Contains("--minimized", StringComparer.OrdinalIgnoreCase);
            bool first;
            using (var mutex = new Mutex(true, @"Local\EmoticonPaste.782DEB3D",out first))
            {
                if (!first)
                {
                    // A second sign-in launch must not bring the existing picker to the front.
                    if (!minimized && OpenMessage != 0)
                        PostMessage(new IntPtr(0xffff), OpenMessage, IntPtr.Zero, IntPtr.Zero);
                    return;
                }
                var app = CreateApp();
                var picker = new Picker(new Library(), Settings, text => Clipboard.SetText(text,TextDataFormat.UnicodeText));
                picker.Start(minimized);
                // Start the message loop without showing a window at sign-in.
                if (!minimized) picker.Window.Show();
                app.Run();
            }
        }

        internal static Application CreateApp()
        {
            var app = new Application();
            var luna = new Uri("pack://application:,,,/PresentationFramework.Luna;v4.0.0.0;31bf3856ad364e35;component/themes/luna.normalcolor.xaml");
            app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = luna });
            return app;
        }

        readonly Library library;
        readonly string settings;
        readonly Action<string> setClipboard;
        internal readonly Window Window;
        readonly TextBox search;
        readonly ListBox tiles;
        readonly CheckBox autoHide;
        readonly TextBlock status;
        readonly Stack<string> back = new Stack<string>(), forward = new Stack<string>();
        readonly Dictionary<string,Button> nav = new Dictionary<string,Button>();
        readonly Random random = new Random();
        readonly DispatcherTimer delay = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(105) };
        readonly DispatcherTimer reset = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        string folder = Library.All;
        bool navigating, exiting, maximized, saveFailed;
        Rect normal;
        Forms.NotifyIcon tray;
        IntPtr handle, previous;
        int hotkey;
        Window dialog;
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();

        internal T Find<T>(string name) where T:class { return (T)Window.FindName(name); }
        void Menu(string name, Action handler) { Find<MenuItem>(name).Click += (s,e) => handler(); }
        void Button(string name, Action handler) { Find<Button>(name).Click += (s,e) => handler(); }
        static StackPanel Label(string icon, string text, int size)
        {
            var label = new StackPanel {Orientation=Orientation.Horizontal};
            label.Children.Add(new Image {Source=Art.Icon(icon),Width=size,Height=size});
            if (text.Length > 0) label.Children.Add(new TextBlock { Text=text,
                VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(size>20?5:7,0,0,0) });
            return label;
        }
        void Tool(string name,string icon,string label,Action handler,int size=24)
        {
            Find<Button>(name).Content=Label(icon,label,size);
            Button(name,handler);
        }
        string Shortcut { get { return "Ctrl+Alt+" + library.Shortcut; } }

        internal Picker(Library model, string file, Action<string> copy)
        {
            library=model;
            settings=file;
            setClipboard=copy;
            try { library.Load(settings); }
            catch (IOException) { saveFailed=true; }
            catch (UnauthorizedAccessException) { saveFailed=true; }

            using (var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Window.xaml"))
                Window=(Window)XamlReader.Load(stream);
            search=Find<TextBox>("Search");
            tiles=Find<ListBox>("Tiles");
            tiles.ItemsPanel=new ItemsPanelTemplate(new FrameworkElementFactory(typeof(TilePanel)));
            autoHide=Find<CheckBox>("AutoHide");
            status=Find<TextBlock>("Status");
            Find<Image>("AppIcon").Source=Art.Icon("Happy");
            Find<Image>("Lens").Source=Art.Icon("search");
            Find<Image>("CopyIcon").Source=Art.Icon("copy");
            Find<Image>("StatusIcon").Source=Art.Icon("help");
            autoHide.IsChecked=library.AutoHide;
            autoHide.Click+=(s,e)=> { library.AutoHide=autoHide.IsChecked==true; Save(); };
            Button("Close",Hide);
            Button("Minimize",()=>Window.WindowState=WindowState.Minimized);
            Button("Maximize",Maximize);
            Find<Border>("TitleBar").MouseLeftButtonDown+=(s,e)=>{
                if (e.ClickCount==2) Maximize();
                else if (!maximized && e.LeftButton==MouseButtonState.Pressed) Window.DragMove();
            };
            Tool("Back","back","Back",()=>Travel(back,forward));
            Tool("Forward","forward","",()=>Travel(forward,back));
            Tool("Favorites",Library.Stars,Library.Stars,()=>Navigate(Library.Stars));
            Tool("Recent",Library.History,Library.History,()=>Navigate(Library.History));
            Tool("Random","random","Random",RandomPick);
            Tool("Keys","keys",Shortcut,ChangeKey,20);
            Tool("Go","go","Go",()=>Select(0),19);
            Button("Clear",()=> {search.Clear(); FocusSearch();});
            Menu("HideItem",Hide);
            Menu("ExitItem",Exit);
            Menu("FindItem",FocusSearch);
            Menu("FavoriteItem",()=>Toggle(tiles.SelectedItem as Face));
            Menu("ClearItem",()=> { library.Recent.Clear(); Save(); if(folder==Library.History) Refresh(); });
            Menu("AllItem",()=>Navigate(Library.All));
            Menu("StarsItem",()=>Navigate(Library.Stars));
            Menu("HistoryItem",()=>Navigate(Library.History));
            Menu("SidebarItem",()=>Find<ScrollViewer>("Sidebar").Visibility=
                Find<MenuItem>("SidebarItem").IsChecked?Visibility.Visible:Visibility.Collapsed);
            Menu("KeysItem",ChangeKey);
            Menu("RandomItem",RandomPick);
            Menu("HelpItem",Help);
            foreach(var group in new []{Library.All,Library.Stars,Library.History}.Concat(library.Categories))
            {
                var btn=new Button { Content=Label(group,group,18),Style=(Style)Window.Resources["Nav"] };
                btn.Click+=(s,e)=>Navigate(group);
                nav[group]=btn;
                Find<StackPanel>(library.Categories.Contains(group)?"Categories":"Collection").Children.Add(btn);
            }

            search.TextChanged+=(s,e)=>{
                bool blank=search.Text.Length==0;
                Find<TextBlock>("Hint").Visibility=blank?Visibility.Visible:Visibility.Collapsed;
                Find<Button>("Clear").Visibility=blank?Visibility.Collapsed:Visibility.Visible;
                delay.Stop();
                if (!navigating) delay.Start();
            };
            delay.Tick+=(s,e)=>Refresh();
            reset.Tick+=(s,e)=>Ready();
            tiles.PreviewMouseRightButtonDown+=(s,e)=>{
                var item=ItemsControl.ContainerFromElement(tiles,e.OriginalSource as DependencyObject) as ListBoxItem;
                if(item!=null) { e.Handled=true; Toggle(item.Content as Face); }
            };
            tiles.PreviewMouseLeftButtonUp+=(s,e)=>{
                var item=ItemsControl.ContainerFromElement(tiles,e.OriginalSource as DependencyObject) as ListBoxItem;
                if(item!=null && item.IsSelected) Copy(item.Content as Face);
            };
            Window.PreviewKeyDown+=KeyDown;
            Window.Loaded+=(s,e)=>FocusSearch();
            Window.Closing+=(s,e)=> { if(!exiting && tray!=null) { e.Cancel=true; Hide(); } };
            Window.Closed+=(s,e)=>{
                if(hotkey!=0) UnregisterHotKey(handle,hotkey);
                if(tray!=null) { tray.Visible=false; tray.ContextMenuStrip.Dispose(); tray.Dispose(); }
            };
            FitToScreen();
            Refresh();
        }

        static T Child<T>(DependencyObject node) where T:DependencyObject
        {
            if(node is T) return (T)node;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
            {
                var match=Child<T>(VisualTreeHelper.GetChild(node,i));
                if(match!=null) return match;
            }
            return null;
        }

        void FitToScreen()
        {
            Window.MaxHeight=SystemParameters.WorkArea.Height;
            Window.MaxWidth=SystemParameters.WorkArea.Width;
        }

        void Maximize()
        {
            Rect target;
            if(!maximized)
            {
                normal=new Rect(Window.Left,Window.Top,Window.ActualWidth,Window.ActualHeight);
                var area=Forms.Screen.FromHandle(handle).WorkingArea;
                var convert=PresentationSource.FromVisual(Window).CompositionTarget.TransformFromDevice;
                target=Rect.Transform(new Rect(area.X,area.Y,area.Width,area.Height),convert);
                Window.MaxHeight=Window.MaxWidth=double.PositiveInfinity;
            }
            else { target=normal; FitToScreen(); }
            maximized=!maximized;
            Window.Left=target.X; Window.Top=target.Y; Window.Width=target.Width; Window.Height=target.Height;
            Find<System.Windows.Shapes.Path>("MaxGlyph").Data=Geometry.Parse(maximized?
                "M3,3 V0 H11 V8 H8 M0,3 H8 V11 H0 Z":"M0,0 H11 V10 H0 Z M0,2 H11");
        }

        void Travel(Stack<string> from,Stack<string> to)
        {
            if(from.Count==0) return;
            to.Push(folder);
            Navigate(from.Pop(),false);
        }
        internal void Navigate(string next,bool remember=true)
        {
            if(remember && next!=folder) {back.Push(folder); forward.Clear();}
            folder=next;
            navigating=true;
            search.Clear();
            navigating=false;
            Refresh();
            FocusSearch();
        }

        internal void Refresh()
        {
            delay.Stop();
            foreach(var pair in nav) pair.Value.Tag=pair.Key==folder?"active":"";
            Find<Button>("Back").IsEnabled=back.Count>0;
            Find<Button>("Forward").IsEnabled=forward.Count>0;
            Find<Image>("FolderIcon").Source=Art.Icon(folder);
            Find<TextBlock>("Heading").Text=folder;
            var results=library.Filter(folder,search.Text);
            tiles.ItemsSource=results;
            var scroll=Child<ScrollViewer>(tiles);
            if(scroll!=null) scroll.ScrollToTop();
            if(!string.IsNullOrWhiteSpace(search.Text) && results.Count>0) tiles.SelectedIndex=0;
            Find<TextBlock>("Count").Text=results.Count+(results.Count==1?" emoticon":" emoticons");
            Find<Button>("Random").IsEnabled=Find<MenuItem>("RandomItem").IsEnabled=results.Count>0;
            Find<TextBlock>("Empty").Text=results.Count>0 ? "" :
                search.Text.Trim().Length>0 ? "No matches in "+folder+".\nTry another search or choose All Emoticons." :
                folder==Library.Stars ? "Right-click an emoticon to add it to Favorites." :
                "Your most recently copied emoticons will appear here.";
            Ready();
        }

        void FocusSearch() { search.Focus(); search.SelectAll(); }
        void Select(int index)
        {
            if(delay.IsEnabled) Refresh();
            if(tiles.Items.Count==0) return;
            tiles.SelectedIndex=Math.Max(0,Math.Min(index,tiles.Items.Count-1));
            tiles.ScrollIntoView(tiles.SelectedItem);
            tiles.UpdateLayout();
            var item=tiles.ItemContainerGenerator.ContainerFromIndex(tiles.SelectedIndex) as ListBoxItem;
            if(item!=null) item.Focus();
        }
        void RandomPick()
        {
            if(delay.IsEnabled) Refresh();
            if(tiles.Items.Count>0) Select(random.Next(tiles.Items.Count));
        }

        void KeyDown(object sender,KeyEventArgs e)
        {
            var key=e.Key==Key.System?e.SystemKey:e.Key;
            var mods=Keyboard.Modifiers;
            if(Find<Menu>("MenuBar").IsKeyboardFocusWithin) return;
            if(key==Key.Escape)
            {
                if(search.Text.Length>0) {search.Clear(); FocusSearch();}
                else Hide();
            }
            else if(key==Key.F1) Help();
            else if(mods==ModifierKeys.Control && key==Key.F) FocusSearch();
            else if(mods==ModifierKeys.Control && key==Key.D) Toggle(tiles.SelectedItem as Face);
            else if(mods==ModifierKeys.Alt && key==Key.Left) Travel(back,forward);
            else if(mods==ModifierKeys.Alt && key==Key.Right) Travel(forward,back);
            else if(search.IsKeyboardFocusWithin && key==Key.Down) Select(0);
            else if(tiles.IsKeyboardFocusWithin && key>=Key.Left && key<=Key.Down)
            {
                int columns=Child<TilePanel>(tiles).Columns;
                Select(tiles.SelectedIndex+(key==Key.Left?-1:key==Key.Right?1:key==Key.Up?-columns:columns));
            }
            else if(key==Key.Enter && (search.IsKeyboardFocusWithin || tiles.IsKeyboardFocusWithin))
            {
                if(delay.IsEnabled) Refresh();
                if(tiles.Items.Count>0) Copy((tiles.SelectedItem??tiles.Items[0]) as Face);
            }
            else return;
            e.Handled=true;
        }

        void Ready()
        {
            reset.Stop();
            status.Text=saveFailed?"Could not access your local settings.":
                folder==Library.Stars?"Right-click to remove from Favorites.":
                "Right-click an emoticon to add it to Favorites.";
        }
        void Say(string message)
        {
            status.Text=message;
            reset.Stop();
            reset.Start();
        }
        void Save()
        {
            try { library.Save(settings); saveFailed=false; }
            catch(IOException) { saveFailed=true; }
            catch(UnauthorizedAccessException) { saveFailed=true; }
        }
        internal void Toggle(Face face)
        {
            if(face==null) {Say("Select an emoticon first."); return;}
            face.Saved=!face.Saved;
            Save();
            if(folder==Library.Stars) Refresh();
            else tiles.Items.Refresh();
            Say(face.Name+(face.Saved?" added to":" removed from")+" Favorites.");
        }
        // Update history and focus only after Windows accepts the clipboard text.
        internal void Copy(Face face)
        {
            if(face==null) return;
            try { setClipboard(face.Text); }
            catch(ExternalException) {Say("Clipboard busy. Please try again."); return;}
            library.Record(face);
            Save();
            if(folder==Library.History) Refresh();
            if(library.AutoHide) Hide();
            else Say("Copied "+face.Name+" to the clipboard. Paste with Ctrl+V.");
        }

        internal void Start(bool minimized = false)
        {
            handle=new WindowInteropHelper(Window).EnsureHandle();
            HwndSource.FromHwnd(handle).AddHook(Hook);
            tray=new Forms.NotifyIcon {Icon=System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location),
                ContextMenuStrip=new Forms.ContextMenuStrip()};
            tray.ContextMenuStrip.Items.Add("Open Emoticon Paste",null,(s,e)=>Show());
            tray.ContextMenuStrip.Items.Add("Change shortcut...",null,(s,e)=> {Show(); ChangeKey();});
            tray.ContextMenuStrip.Items.Add("Exit",null,(s,e)=>Exit());
            tray.MouseClick+=(s,e)=> { if(e.Button==Forms.MouseButtons.Left) Show(); };
            tray.Visible=true;
            var wanted=library.Shortcut;
            if(!Register(wanted))
            {
                foreach(Key key in new[]{Key.M,Key.J,Key.K,Key.U})
                    if(Register(key)) break;
                string message="Ctrl+Alt+"+wanted+" is unavailable. "+
                    (hotkey==0?"Open the picker from the tray and choose another shortcut.":"Using "+Shortcut+" instead.");
                if(minimized) tray.ShowBalloonTip(5000,"Emoticon Paste",message,Forms.ToolTipIcon.Info);
                else MessageBox.Show(message,"Emoticon Paste");
            }
        }

        bool Register(Key key)
        {
            if(hotkey!=0 && library.Shortcut==key) return true;
            int id=hotkey==1?2:1;
            // Reserve the new key before releasing the old one so a conflict is harmless.
            // MOD_NOREPEAT | MOD_CONTROL | MOD_ALT
            if(!RegisterHotKey(handle,id,0x4003,(uint)KeyInterop.VirtualKeyFromKey(key))) return false;
            if(hotkey!=0) UnregisterHotKey(handle,hotkey);
            hotkey=id;
            library.Shortcut=key;
            Find<Button>("Keys").Content=Label("keys",Shortcut,20);
            tray.Text="Emoticon Paste ("+Shortcut+")";
            return true;
        }

        IntPtr Hook(IntPtr hwnd,int msg,IntPtr w,IntPtr l,ref bool handled)
        {
            if(msg==HotkeyMessage && w.ToInt32()==hotkey)
            {
                handled=true;
                if(Window.IsActive && dialog==null) Hide(); else Show();
            }
            else if(OpenMessage!=0 && msg==OpenMessage) {handled=true; Show();}
            return IntPtr.Zero;
        }

        internal void Show()
        {
            if(dialog!=null) {dialog.Activate(); return;}
            IntPtr foreground=GetForegroundWindow();
            if(foreground!=handle) previous=foreground;
            if(!Window.IsVisible) Window.Show();
            Window.WindowState=WindowState.Normal;
            SetForegroundWindow(handle);
            Window.Activate();
            FocusSearch();
        }
        internal void Hide()
        {
            bool restore=Window.IsActive;
            Window.Hide();
            if(restore && previous!=IntPtr.Zero) SetForegroundWindow(previous);
            previous=IntPtr.Zero;
        }
        void Exit() { exiting=true; Window.Close(); }

        void ChangeKey()
        {
            if(dialog!=null) {dialog.Activate(); return;}
            dialog=new Window {Title="Change shortcut",Owner=Window,ShowInTaskbar=false,
                WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,
                FontFamily=Window.FontFamily,SizeToContent=SizeToContent.WidthAndHeight,
                Background=new SolidColorBrush(Color.FromRgb(236,233,216))};
            var body=new StackPanel {Margin=new Thickness(16)};
            body.Children.Add(new TextBlock {Text="Show or hide Emoticon Paste from any app."});
            var row=new StackPanel {Orientation=Orientation.Horizontal,Margin=new Thickness(0,14,0,14)};
            row.Children.Add(new TextBlock {Text="Ctrl + Alt +   ",VerticalAlignment=VerticalAlignment.Center});
            var letters=new ComboBox {Width=76,ItemsSource=Enumerable.Range(0,26).Select(i=>Key.A+i).ToArray(),
                SelectedItem=library.Shortcut};
            row.Children.Add(letters);
            body.Children.Add(row);
            var buttons=new StackPanel {Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
            var ok=new Button { Content="OK",IsDefault=true,Width=78,Height=24,Margin=new Thickness(0,0,6,0)};
            ok.Click+=(s,e)=>{
                if(!Register((Key)letters.SelectedItem))
                    MessageBox.Show(dialog,"Shortcut unavailable. Choose another letter.","Emoticon Paste");
                else {Save(); dialog.Close();}
            };
            buttons.Children.Add(ok);
            buttons.Children.Add(new Button { Content="Cancel",IsCancel=true,Width=78,Height=24});
            body.Children.Add(buttons);
            dialog.Content=body;
            dialog.ShowDialog();
            dialog=null;
            FocusSearch();
        }
        void Help()
        {
            MessageBox.Show(Window,
                Shortcut+" opens and hides the picker. Change it in Tools.\n\n"+
                "Search the current folder with Ctrl+F. Press Down to browse with the arrow keys. Click or press Enter to copy, then paste with Ctrl+V.\n\n"+
                "Right-click or press Ctrl+D to toggle a favorite. Random selects a face for you to preview.\n\n"+
                "Esc clears a search or hides the picker. The red X hides it in the notification area. File > Exit closes it completely.",
                "Using Emoticon Paste");
        }
    }
}
