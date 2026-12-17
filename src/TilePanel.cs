using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace EmoticonPaste
{
    // A fixed-height, wrapping grid. Keep only the visible rows and one spare
    // row on each side so typing in the search field stays responsive.
    public class TilePanel : VirtualizingPanel, IScrollInfo
    {
        const double Row = 84;
        double offset;
        public int Columns { get; private set; }
        public ScrollViewer ScrollOwner { get; set; }
        public double ExtentHeight { get; private set; }
        public double ViewportHeight { get; private set; }
        public double ViewportWidth { get; private set; }
        public double VerticalOffset { get { return offset; } }
        public double HorizontalOffset { get { return 0; } }
        public double ExtentWidth { get { return ViewportWidth; } }
        public bool CanHorizontallyScroll { get; set; }
        public bool CanVerticallyScroll { get; set; }

        protected override Size MeasureOverride(Size space)
        {
            var children = InternalChildren;
            var generator = ItemContainerGenerator;
            int count = ItemsControl.GetItemsOwner(this).Items.Count;
            Columns = Math.Max(1,(int)(space.Width/154));
            ViewportHeight = space.Height;
            ViewportWidth = space.Width;
            ExtentHeight = ((count+Columns-1)/Columns)*Row;
            offset = Clamp(offset);
            if (ScrollOwner!=null) ScrollOwner.InvalidateScrollInfo();

            int first = Math.Max(0,(int)(offset/Row)-1)*Columns;
            int end = Math.Min(count,((int)Math.Ceiling((offset+space.Height)/Row)+1)*Columns);
            for(int i=children.Count-1;i>=0;i--)
            {
                var pos = new GeneratorPosition(i,0);
                int index = generator.IndexFromGeneratorPosition(pos);
                if(index<first || index>=end)
                {
                    generator.Remove(pos,1);
                    RemoveInternalChildRange(i,1);
                }
            }
            using(generator.StartAt(generator.GeneratorPositionFromIndex(first),GeneratorDirection.Forward,true))
            {
                for(int i=first;i<end;i++)
                {
                    bool created;
                    var item = (UIElement)generator.GenerateNext(out created);
                    if(created)
                    {
                        InsertInternalChild(i-first,item);
                        generator.PrepareItemContainer(item);
                    }
                    item.Measure(new Size(space.Width/Columns,Row));
                }
            }
            return space;
        }

        protected override Size ArrangeOverride(Size size)
        {
            double width=size.Width/Columns;
            for(int i=0;i<InternalChildren.Count;i++)
            {
                int index=ItemContainerGenerator.IndexFromGeneratorPosition(new GeneratorPosition(i,0));
                InternalChildren[i].Arrange(new Rect(index%Columns*width,index/Columns*Row-offset,width,Row));
            }
            return size;
        }

        protected override void OnItemsChanged(object sender,ItemsChangedEventArgs args)
        {
            // The owner replaces or refreshes the filtered list as a whole.
            if(args.Action==System.Collections.Specialized.NotifyCollectionChangedAction.Reset)
                RemoveInternalChildRange(0,InternalChildren.Count);
            base.OnItemsChanged(sender,args);
        }

        double Clamp(double y) { return Math.Max(0,Math.Min(ExtentHeight-ViewportHeight,y)); }
        public void SetVerticalOffset(double y)
        {
            y=Clamp(y);
            if(offset==y) return;
            offset=y;
            InvalidateMeasure();
            if(ScrollOwner!=null) ScrollOwner.InvalidateScrollInfo();
        }
        protected override void BringIndexIntoView(int index)
        {
            if(Columns==0) return;
            double y=index/Columns*Row;
            if(y<offset) SetVerticalOffset(y);
            else if(y+Row>offset+ViewportHeight) SetVerticalOffset(y+Row-ViewportHeight);
        }
        public Rect MakeVisible(Visual visual,Rect rectangle)
        {
            var owner=ItemsControl.GetItemsOwner(this);
            var item=ItemsControl.ContainerFromElement(owner,visual);
            if(item==null) return Rect.Empty;
            int index=owner.ItemContainerGenerator.IndexFromContainer(item);
            if(index<0) return Rect.Empty;
            BringIndexIntoView(index);
            return new Rect(index%Columns*ViewportWidth/Columns,index/Columns*Row-offset,ViewportWidth/Columns,Row);
        }
        public void LineUp() { SetVerticalOffset(offset-Row); }
        public void LineDown() { SetVerticalOffset(offset+Row); }
        public void PageUp() { SetVerticalOffset(offset-ViewportHeight); }
        public void PageDown() { SetVerticalOffset(offset+ViewportHeight); }
        public void MouseWheelUp() { SetVerticalOffset(offset-Row*2); }
        public void MouseWheelDown() { SetVerticalOffset(offset+Row*2); }
        // IScrollInfo requires these methods. The grid wraps to fit its viewport.
        public void SetHorizontalOffset(double x) {}
        public void LineLeft() {}
        public void LineRight() {}
        public void MouseWheelLeft() {}
        public void MouseWheelRight() {}
        public void PageLeft() {}
        public void PageRight() {}
    }
}
