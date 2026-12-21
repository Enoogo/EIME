using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace Eime {
sealed partial class Studio {
    // WPF clamps over-large horizontal and vertical radii independently.
    // Choose the same radius on both axes before drawing any state layer.
    static double RoundEnd(double width,double height){
        return Math.Min(width,height)*.5;
    }
    sealed class ShapeButton : Button {
        public double ShapeRadius {
            get {
                var r=RoundEnd(RenderSize.Width,RenderSize.Height);
                return Equals(Tag,"card")?Math.Min(16,r):r;
            }
        }
        protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e){
            base.OnPropertyChanged(e);
            var dp=e.Property;
            if(dp==IsMouseOverProperty||dp==IsPressedProperty||dp==IsKeyboardFocusedProperty||
               dp==BackgroundProperty||dp==ForegroundProperty||dp==TagProperty)InvalidateVisual();
        }
        protected override void OnRender(DrawingContext dc){
            var bounds=new Rect(RenderSize);
            double r=ShapeRadius;
            if(r<=0)return;
            dc.DrawRoundedRectangle(Background,null,bounds,r,r);
            if(IsPressed||IsMouseOver){
                dc.PushOpacity(IsPressed?.12:.08);
                dc.DrawRoundedRectangle(Foreground,null,bounds,r,r);
                dc.Pop();
            }
            if(IsKeyboardFocused){
                bounds.Inflate(2,2);
                dc.DrawRoundedRectangle(null,new Pen((Brush)FindResource("Primary"),2),bounds,r+2,r+2);
            }
        }
    }

    // Reserve usable drag length in the Track, not just in the Thumb visual.
    // Keeping the data range unchanged lets both endpoints remain reachable.
    sealed class ThumbViewport : IMultiValueConverter {
        public static readonly ThumbViewport Instance=new ThumbViewport();
        public object Convert(object[] v,Type type,object parameter,CultureInfo culture){
            if(!(v[0] is double)||!(v[1] is double)||!(v[2] is double)||!(v[3] is double))return 0d;
            double length=(double)v[0],viewport=(double)v[1],range=(double)v[2]-(double)v[3];
            if(length<=0||range<=0||double.IsNaN(viewport))return viewport;
            double minimum=Math.Min((double)parameter,length*.5);
            // length * viewport / (range + viewport) >= minimum
            return Math.Max(viewport,range*minimum/(length-minimum));
        }
        public object[] ConvertBack(object value,Type[] types,object parameter,CultureInfo culture){
            throw new NotSupportedException();
        }
    }
    static void SizeTrack(object sender,RoutedEventArgs args){
        var bar=(ScrollBar)sender;
        var track=bar.Template.FindName("PART_Track",bar) as Track;
        if(track==null)return;
        bool horizontal=bar.Orientation==Orientation.Horizontal;
        var bind=new MultiBinding{Mode=BindingMode.OneWay,Converter=ThumbViewport.Instance,ConverterParameter=horizontal?40d:28d};
        foreach(var name in new[]{horizontal?"ActualWidth":"ActualHeight","ViewportSize","Maximum","Minimum"})
            bind.Bindings.Add(new Binding(name){Source=bar});
        BindingOperations.SetBinding(track,Track.ViewportSizeProperty,bind);
    }
}
}
