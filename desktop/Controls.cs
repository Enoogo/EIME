using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;
namespace Eime {
sealed partial class Studio {
    static ControlTemplate ReadTemplate(string body){
        return (ControlTemplate)XamlReader.Parse("<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' "+body+"</ControlTemplate>");
    }
    // One set of templates for all six palettes. Brushes are resolved in the
    // receiving window, including popups and dialogs.
    static readonly ControlTemplate textTemplate=ReadTemplate(@"TargetType='TextBox'>
        <Border x:Name='outline' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='6' Padding='1'>
            <ScrollViewer x:Name='PART_ContentHost'/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='outline' Property='BorderBrush' Value='{DynamicResource Ink}'/></Trigger>
          <Trigger Property='IsKeyboardFocused' Value='True'>
            <Setter TargetName='outline' Property='BorderBrush' Value='{DynamicResource Primary}'/>
            <Setter TargetName='outline' Property='BorderThickness' Value='2'/><Setter TargetName='outline' Property='Padding' Value='0'/>
          </Trigger>
        </ControlTemplate.Triggers>");
    static readonly ControlTemplate choiceTemplate=ReadTemplate(@"TargetType='ComboBox'>
      <Grid>
        <ToggleButton Focusable='False' ClickMode='Press' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'
          Foreground='{TemplateBinding Foreground}' IsChecked='{Binding IsDropDownOpen, RelativeSource={RelativeSource TemplatedParent},Mode=TwoWay}'>
          <ToggleButton.Template>
            <ControlTemplate TargetType='ToggleButton'>
              <Border x:Name='frame' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='6' Padding='12,8'>
                <Path Data='M0 0L5 5L10 0Z' Fill='{TemplateBinding Foreground}' HorizontalAlignment='Right' VerticalAlignment='Center'/>
              </Border>
              <ControlTemplate.Triggers>
                <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='frame' Property='BorderBrush' Value='{DynamicResource Ink}'/></Trigger>
                <Trigger Property='IsChecked' Value='True'><Setter TargetName='frame' Property='BorderBrush' Value='{DynamicResource Primary}'/><Setter TargetName='frame' Property='BorderThickness' Value='2'/></Trigger>
              </ControlTemplate.Triggers>
            </ControlTemplate>
          </ToggleButton.Template>
        </ToggleButton>
        <TextBlock Text='{TemplateBinding SelectionBoxItem}' Margin='13,8,28,8' IsHitTestVisible='False' VerticalAlignment='Center' TextTrimming='CharacterEllipsis'/>
        <Popup x:Name='PART_Popup' Placement='Bottom' AllowsTransparency='True' IsOpen='{TemplateBinding IsDropDownOpen}' PopupAnimation='Fade'>
          <Border Background='{DynamicResource Raised}' CornerRadius='12' BorderBrush='{DynamicResource Divider}' BorderThickness='1'
           Padding='4,8' MaxHeight='340' MinWidth='{Binding ActualWidth,RelativeSource={RelativeSource TemplatedParent}}'>
           <ScrollViewer VerticalScrollBarVisibility='Auto' CanContentScroll='True'><ItemsPresenter/></ScrollViewer>
          </Border>
        </Popup>
      </Grid>");
    static readonly ControlTemplate menuItemTemplate=ReadTemplate(@"TargetType='ComboBoxItem'>
        <Border x:Name='row' CornerRadius='8' Padding='12,10' Background='Transparent'>
          <ContentPresenter/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsSelected' Value='True'><Setter TargetName='row' Property='Background' Value='{DynamicResource Tonal}'/><Setter Property='Foreground' Value='{DynamicResource OnTonal}'/></Trigger>
          <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='row' Property='Background' Value='{DynamicResource Hover}'/></Trigger>
        </ControlTemplate.Triggers>");
    static readonly ControlTemplate switchTemplate=ReadTemplate(@"TargetType='CheckBox'>
      <StackPanel Orientation='Horizontal' Background='Transparent' MinHeight='40'>
        <Grid Width='52' Height='32'>
          <Border x:Name='track' BorderThickness='2' BorderBrush='{TemplateBinding BorderBrush}' Background='{DynamicResource Inactive}' CornerRadius='16'/>
          <Ellipse x:Name='thumb' Width='16' Height='16' HorizontalAlignment='Left' Margin='8,0,0,0' Fill='{TemplateBinding BorderBrush}'>
            <Ellipse.RenderTransform><TranslateTransform X='0'/></Ellipse.RenderTransform>
          </Ellipse>
          <Ellipse Name='highlight' Width='32' Height='32' HorizontalAlignment='Left' Opacity='0' Fill='{TemplateBinding Foreground}'/>
        </Grid>
        <ContentPresenter VerticalAlignment='Center' Margin='8,0,0,0'/>
      </StackPanel>
      <ControlTemplate.Triggers>
        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='highlight' Property='Opacity' Value='.08'/></Trigger>
        <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='highlight' Property='Opacity' Value='.12'/></Trigger>
        <Trigger Property='IsChecked' Value='True'>
          <Setter TargetName='track' Property='Background' Value='{Binding Background,RelativeSource={RelativeSource TemplatedParent}}'/>
          <Setter TargetName='track' Property='BorderBrush' Value='{Binding Background,RelativeSource={RelativeSource TemplatedParent}}'/>
          <Setter TargetName='thumb' Property='Fill' Value='{DynamicResource OnPrimary}'/>
          <Setter TargetName='thumb' Property='Width' Value='24'/><Setter TargetName='thumb' Property='Height' Value='24'/>
          <Setter TargetName='thumb' Property='Margin' Value='24,0,0,0'/><Setter TargetName='highlight' Property='HorizontalAlignment' Value='Right'/>
          <Trigger.EnterActions><BeginStoryboard><Storyboard>
            <DoubleAnimation Storyboard.TargetName='thumb' Storyboard.TargetProperty='(UIElement.RenderTransform).(TranslateTransform.X)' From='-18' To='0' Duration='0:0:0.15' DecelerationRatio='0.8'/>
          </Storyboard></BeginStoryboard></Trigger.EnterActions>
          <Trigger.ExitActions><BeginStoryboard><Storyboard>
            <DoubleAnimation Storyboard.TargetName='thumb' Storyboard.TargetProperty='(UIElement.RenderTransform).(TranslateTransform.X)' From='18' To='0' Duration='0:0:0.15' DecelerationRatio='0.8'/>
          </Storyboard></BeginStoryboard></Trigger.ExitActions>
        </Trigger>
      </ControlTemplate.Triggers>");
    static readonly ControlTemplate foldTemplate=ReadTemplate(@"TargetType='Expander'>
      <StackPanel>
        <ToggleButton Focusable='True' Cursor='Hand' Content='{TemplateBinding Header}' IsChecked='{Binding IsExpanded,Mode=TwoWay,RelativeSource={RelativeSource TemplatedParent}}'>
          <ToggleButton.Template><ControlTemplate TargetType='ToggleButton'>
            <Border x:Name='state' Background='Transparent' Padding='5,7' CornerRadius='10'>
              <DockPanel><Path x:Name='arrow' DockPanel.Dock='Right' Data='M2 5L8 11L14 5' StrokeLineJoin='Round' StrokeStartLineCap='Round' StrokeEndLineCap='Round'
                 Stroke='{DynamicResource Secondary}' StrokeThickness='1.8' VerticalAlignment='Center' Margin='12,0' RenderTransformOrigin='.5,.5'/>
                <ContentPresenter VerticalAlignment='Center'/></DockPanel>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='state' Property='Background' Value='{DynamicResource Hover}'/></Trigger>
              <Trigger Property='IsChecked' Value='True'><Setter TargetName='arrow' Property='RenderTransform'><Setter.Value><RotateTransform Angle='180'/></Setter.Value></Setter></Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate></ToggleButton.Template>
        </ToggleButton>
        <ContentPresenter x:Name='items' Visibility='Collapsed' Margin='6,8'/>
      </StackPanel>
      <ControlTemplate.Triggers><Trigger Property='IsExpanded' Value='True'><Setter TargetName='items' Property='Visibility' Value='Visible'/></Trigger></ControlTemplate.Triggers>");
    static readonly ControlTemplate scrollTemplate=ReadTemplate(@"TargetType='ScrollBar'>
      <Grid Background='Transparent' MinHeight='8' MinWidth='8'>
        <Border x:Name='rail' Background='{DynamicResource Inactive}' Height='4' CornerRadius='2' VerticalAlignment='Center' Visibility='Collapsed'/>
        <Track x:Name='PART_Track' IsDirectionReversed='True' Orientation='{TemplateBinding Orientation}' Focusable='False'>
          <Track.DecreaseRepeatButton><RepeatButton x:Name='back' Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='False'/></Track.DecreaseRepeatButton>
          <Track.Thumb><Thumb Cursor='Hand' x:Name='thumb' MinHeight='8' MinWidth='8'>
            <Thumb.Template><ControlTemplate TargetType='Thumb'>
              <Border x:Name='bar' Width='6' HorizontalAlignment='Center' CornerRadius='3' Background='{DynamicResource Outline}' Opacity='.70'/>
              <ControlTemplate.Triggers>
                <DataTrigger Binding='{Binding Orientation,RelativeSource={RelativeSource AncestorType=Track}}' Value='Horizontal'>
                  <Setter TargetName='bar' Property='Width' Value='Auto'/>
                  <Setter TargetName='bar' Property='Height' Value='8'/>
                  <Setter TargetName='bar' Property='CornerRadius' Value='4'/>
                  <Setter TargetName='bar' Property='VerticalAlignment' Value='Center'/>
                  <Setter TargetName='bar' Property='HorizontalAlignment' Value='Stretch'/>
                  <Setter TargetName='bar' Property='Background' Value='{DynamicResource Primary}'/>
                  <Setter TargetName='bar' Property='Opacity' Value='.86'/>
                </DataTrigger>
                <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='bar' Property='Background' Value='{DynamicResource Primary}'/><Setter TargetName='bar' Property='Opacity' Value='1'/></Trigger>
              </ControlTemplate.Triggers>
            </ControlTemplate></Thumb.Template>
          </Thumb></Track.Thumb>
          <Track.IncreaseRepeatButton><RepeatButton x:Name='forward' Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='False'/></Track.IncreaseRepeatButton>
        </Track>
      </Grid>
      <ControlTemplate.Triggers>
        <Trigger Property='Orientation' Value='Horizontal'>
          <Setter TargetName='rail' Property='Visibility' Value='Visible'/>
          <Setter TargetName='PART_Track' Property='IsDirectionReversed' Value='False'/>
          <Setter TargetName='back' Property='Command' Value='ScrollBar.PageLeftCommand'/><Setter TargetName='forward' Property='Command' Value='ScrollBar.PageRightCommand'/>
        </Trigger>
        <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.25'/></Trigger>
      </ControlTemplate.Triggers>");
    static readonly ControlTemplate headerTemplate=ReadTemplate(@"TargetType='GridViewColumnHeader'>
      <Border Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='0,0,0,1' Padding='10,0'>
        <ContentPresenter VerticalAlignment='Center'/>
      </Border>");
    static readonly ControlTemplate rowTemplate=ReadTemplate(@"TargetType='ListViewItem'>
      <Border x:Name='state' Background='Transparent' CornerRadius='0' BorderBrush='{DynamicResource Divider}' BorderThickness='0,0,0,1'>
        <GridViewRowPresenter VerticalAlignment='Center' Margin='4,0' Content='{TemplateBinding Content}' Columns='{Binding View.Columns,RelativeSource={RelativeSource AncestorType=ListView}}'/>
      </Border>
      <ControlTemplate.Triggers>
        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='state' Property='Background' Value='{DynamicResource Hover}'/></Trigger>
        <Trigger Property='IsSelected' Value='True'><Setter TargetName='state' Property='Background' Value='{DynamicResource Tonal}'/><Setter Property='Foreground' Value='{DynamicResource OnTonal}'/></Trigger>
      </ControlTemplate.Triggers>");
    static readonly ControlTemplate pillTemplate=ReadTemplate(@"TargetType='Button'>
        <ContentPresenter Margin='{TemplateBinding Padding}' VerticalAlignment='Center' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}'/>
        <ControlTemplate.Triggers>
          <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.42'/></Trigger>
        </ControlTemplate.Triggers>");
    static Style Templated(Type type,ControlTemplate template){
        var style=new Style(type);
        style.Setters.Add(new Setter(Control.TemplateProperty,template));
        return style;
    }
    void SetupControls(){
        var scroll=Templated(typeof(ScrollBar),scrollTemplate);
        scroll.Setters.Add(new EventSetter(FrameworkElement.LoadedEvent,new RoutedEventHandler(SizeTrack)));
        var h=new Trigger{Property=ScrollBar.OrientationProperty,Value=Orientation.Horizontal};
        h.Setters.Add(new Setter(HeightProperty,12.0));h.Setters.Add(new Setter(WidthProperty,double.NaN));scroll.Triggers.Add(h);
        var v=new Trigger{Property=ScrollBar.OrientationProperty,Value=Orientation.Vertical};
        v.Setters.Add(new Setter(HeightProperty,double.NaN));v.Setters.Add(new Setter(WidthProperty,12.0));scroll.Triggers.Add(v);
        Application.Current.Resources[typeof(ScrollBar)]=scroll;
        var menu=Templated(typeof(ComboBoxItem),menuItemTemplate);
        menu.Setters.Add(new Setter(Control.ForegroundProperty,ink));
        Application.Current.Resources[typeof(ComboBoxItem)]=menu;
    }
}
}
