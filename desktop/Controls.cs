using System.Windows.Controls;
using System.Windows.Markup;

namespace Eime {
sealed partial class Studio {
    static ControlTemplate ReadTemplate(string body){
        return (ControlTemplate)XamlReader.Parse("<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' "+body+"</ControlTemplate>");
    }
    static readonly ControlTemplate textTemplate=ReadTemplate(@"TargetType='TextBox'>
        <Border x:Name='surface' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='9'>
            <ScrollViewer x:Name='PART_ContentHost' Margin='2'/>
        </Border>
        <ControlTemplate.Triggers><Trigger Property='IsKeyboardFocused' Value='True'>
            <Setter TargetName='surface' Property='BorderBrush' Value='{Binding Foreground,RelativeSource={RelativeSource TemplatedParent}}'/>
        </Trigger></ControlTemplate.Triggers>");
    static readonly ControlTemplate choiceTemplate=ReadTemplate(@"TargetType='ComboBox'>
      <Grid>
        <ToggleButton Focusable='False' ClickMode='Press' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'
          Foreground='{TemplateBinding Foreground}' IsChecked='{Binding IsDropDownOpen, RelativeSource={RelativeSource TemplatedParent},Mode=TwoWay}'>
          <ToggleButton.Template>
            <ControlTemplate TargetType='ToggleButton'>
              <Border Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='9' Padding='10,8'>
                <Path Data='M0 0L5 5L10 0' Stroke='{TemplateBinding Foreground}' StrokeThickness='1.5' HorizontalAlignment='Right' VerticalAlignment='Center'/>
              </Border>
            </ControlTemplate>
          </ToggleButton.Template>
        </ToggleButton>
        <TextBlock Text='{TemplateBinding SelectionBoxItem}' Margin='11,8,26,8' IsHitTestVisible='False' VerticalAlignment='Center' TextTrimming='CharacterEllipsis'/>
        <Popup x:Name='PART_Popup' Placement='Bottom' AllowsTransparency='True' IsOpen='{TemplateBinding IsDropDownOpen}' PopupAnimation='Fade'>
          <Border Background='{TemplateBinding Background}' CornerRadius='10' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1'
           Padding='5' MaxHeight='340' MinWidth='{Binding ActualWidth,RelativeSource={RelativeSource TemplatedParent}}'>
           <ScrollViewer VerticalScrollBarVisibility='Auto' CanContentScroll='True'><ItemsPresenter/></ScrollViewer>
          </Border>
        </Popup>
      </Grid>");
    static readonly ControlTemplate switchTemplate=ReadTemplate(@"TargetType='CheckBox'>
      <StackPanel Orientation='Horizontal' Background='Transparent'>
        <Grid Width='40' Height='24'>
           <Border x:Name='track' Background='{TemplateBinding BorderBrush}' CornerRadius='12'/>
           <Ellipse x:Name='thumb' Width='16' Height='16' HorizontalAlignment='Left' Margin='4,0,0,0' Fill='{TemplateBinding Foreground}'>
             <Ellipse.RenderTransform><TranslateTransform X='0'/></Ellipse.RenderTransform>
           </Ellipse>
        </Grid>
        <ContentPresenter VerticalAlignment='Center' Margin='6,0,0,0'/>
      </StackPanel>
      <ControlTemplate.Triggers>
        <Trigger Property='IsChecked' Value='True'>
          <Setter TargetName='track' Property='Background' Value='{Binding Background,RelativeSource={RelativeSource TemplatedParent}}'/>
          <Setter TargetName='thumb' Property='Fill' Value='White'/>
          <Setter TargetName='thumb' Property='Margin' Value='20,0,0,0'/>
          <Trigger.EnterActions><BeginStoryboard><Storyboard>
             <DoubleAnimation Storyboard.TargetName='thumb' Storyboard.TargetProperty='(UIElement.RenderTransform).(TranslateTransform.X)' From='-16' To='0' Duration='0:0:0.14'/>
          </Storyboard></BeginStoryboard></Trigger.EnterActions>
          <Trigger.ExitActions><BeginStoryboard><Storyboard>
             <DoubleAnimation Storyboard.TargetName='thumb' Storyboard.TargetProperty='(UIElement.RenderTransform).(TranslateTransform.X)' From='16' To='0' Duration='0:0:0.14'/>
          </Storyboard></BeginStoryboard></Trigger.ExitActions>
        </Trigger>
      </ControlTemplate.Triggers>");
}
}
