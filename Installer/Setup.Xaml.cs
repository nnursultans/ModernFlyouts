// SwiftFlyouts Setup - Windows 11 Fluent Design wizard XAML (parsed at runtime, no XAML build step required).
namespace SwiftFlyoutsSetup
{
    internal static class WindowXaml
    {
        public const string Text = @"
<Window xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
        xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
        Title='SwiftFlyouts Setup' Width='810' Height='556' ResizeMode='CanMinimize'
        WindowStartupLocation='CenterScreen' Background='#15171E' Foreground='#F6F8FC'
        FontFamily='Segoe UI Variable Text, Segoe UI' UseLayoutRounding='True' SnapsToDevicePixels='True'>
  <Window.Resources>
    <SolidColorBrush x:Key='Card' Color='#1F222C'/>
    <SolidColorBrush x:Key='CardHover' Color='#252936'/>
    <SolidColorBrush x:Key='Stroke' Color='#24FFFFFF'/>
    <SolidColorBrush x:Key='Divider' Color='#16FFFFFF'/>
    <SolidColorBrush x:Key='Fg' Color='#F6F8FC'/>
    <SolidColorBrush x:Key='Fg2' Color='#A3ADC2'/>
    <SolidColorBrush x:Key='FgMuted' Color='#6E778C'/>
    <SolidColorBrush x:Key='Accent' Color='#4F8CFF'/>
    <SolidColorBrush x:Key='AccentLight' Color='#60CDFF'/>

    <LinearGradientBrush x:Key='PrimaryGrad' StartPoint='0,0' EndPoint='1,1'>
      <GradientStop Color='#3B82F6' Offset='0'/>
      <GradientStop Color='#4F8CFF' Offset='0.5'/>
      <GradientStop Color='#38BDF8' Offset='1'/>
    </LinearGradientBrush>

    <LinearGradientBrush x:Key='PrimaryGradHover' StartPoint='0,0' EndPoint='1,1'>
      <GradientStop Color='#5294FF' Offset='0'/>
      <GradientStop Color='#65A0FF' Offset='0.5'/>
      <GradientStop Color='#56CBF9' Offset='1'/>
    </LinearGradientBrush>

    <Style x:Key='Primary' TargetType='Button'>
      <Setter Property='Foreground' Value='#FFFFFF'/>
      <Setter Property='FontSize' Value='13'/>
      <Setter Property='FontWeight' Value='SemiBold'/>
      <Setter Property='Cursor' Value='Hand'/>
      <Setter Property='MinWidth' Value='132'/>
      <Setter Property='Height' Value='36'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='Button'>
            <Border x:Name='Bd' CornerRadius='8' Background='{StaticResource PrimaryGrad}' Padding='20,0'>
              <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property='IsMouseOver' Value='True'>
                <Setter TargetName='Bd' Property='Background' Value='{StaticResource PrimaryGradHover}'/>
              </Trigger>
              <Trigger Property='IsPressed' Value='True'>
                <Setter TargetName='Bd' Property='Opacity' Value='0.86'/>
              </Trigger>
              <Trigger Property='IsEnabled' Value='False'>
                <Setter TargetName='Bd' Property='Opacity' Value='0.38'/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <Style x:Key='Secondary' TargetType='Button'>
      <Setter Property='Foreground' Value='{StaticResource Fg}'/>
      <Setter Property='FontSize' Value='13'/>
      <Setter Property='Cursor' Value='Hand'/>
      <Setter Property='MinWidth' Value='98'/>
      <Setter Property='Height' Value='36'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='Button'>
            <Border x:Name='Bd' CornerRadius='8' Background='{StaticResource Card}' BorderBrush='{StaticResource Stroke}' BorderThickness='1' Padding='16,0'>
              <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property='IsMouseOver' Value='True'>
                <Setter TargetName='Bd' Property='Background' Value='#2A2F3D'/>
                <Setter TargetName='Bd' Property='BorderBrush' Value='#38FFFFFF'/>
              </Trigger>
              <Trigger Property='IsPressed' Value='True'>
                <Setter TargetName='Bd' Property='Opacity' Value='0.85'/>
              </Trigger>
              <Trigger Property='IsEnabled' Value='False'>
                <Setter TargetName='Bd' Property='Opacity' Value='0.38'/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <Style x:Key='GhostLink' TargetType='Button'>
      <Setter Property='Foreground' Value='{StaticResource AccentLight}'/>
      <Setter Property='FontSize' Value='12'/>
      <Setter Property='Cursor' Value='Hand'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='Button'>
            <Border x:Name='Bd' Background='Transparent' CornerRadius='5' Padding='6,2'>
              <ContentPresenter VerticalAlignment='Center'/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property='IsMouseOver' Value='True'>
                <Setter TargetName='Bd' Property='Background' Value='#1A60CDFF'/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <Style x:Key='CaptionBtn' TargetType='Button'>
      <Setter Property='Foreground' Value='#9BA5BA'/>
      <Setter Property='Width' Value='42'/>
      <Setter Property='Height' Value='34'/>
      <Setter Property='Cursor' Value='Hand'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='Button'>
            <Border x:Name='Bd' Background='Transparent' CornerRadius='6'>
              <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property='IsMouseOver' Value='True'>
                <Setter TargetName='Bd' Property='Background' Value='#1FFFFFFF'/>
                <Setter Property='Foreground' Value='White'/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <Style x:Key='CaptionCloseBtn' TargetType='Button'>
      <Setter Property='Foreground' Value='#9BA5BA'/>
      <Setter Property='Width' Value='42'/>
      <Setter Property='Height' Value='34'/>
      <Setter Property='Cursor' Value='Hand'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='Button'>
            <Border x:Name='Bd' Background='Transparent' CornerRadius='6'>
              <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property='IsMouseOver' Value='True'>
                <Setter TargetName='Bd' Property='Background' Value='#E81123'/>
                <Setter Property='Foreground' Value='White'/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <Style x:Key='LangPill' TargetType='RadioButton'>
      <Setter Property='Foreground' Value='#9BA5BA'/>
      <Setter Property='FontSize' Value='11.5'/>
      <Setter Property='Cursor' Value='Hand'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='RadioButton'>
            <Border x:Name='Bd' Background='Transparent' BorderBrush='Transparent' BorderThickness='1' CornerRadius='12' Padding='10,4'>
              <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property='IsMouseOver' Value='True'>
                <Setter TargetName='Bd' Property='Background' Value='#19FFFFFF'/>
                <Setter Property='Foreground' Value='#F6F8FC'/>
              </Trigger>
              <Trigger Property='IsChecked' Value='True'>
                <Setter TargetName='Bd' Property='Background' Value='#284F8CFF'/>
                <Setter TargetName='Bd' Property='BorderBrush' Value='#664F8CFF'/>
                <Setter Property='Foreground' Value='#8CC2FF'/>
                <Setter Property='FontWeight' Value='SemiBold'/>
              </Trigger>
              <Trigger Property='IsEnabled' Value='False'>
                <Setter Property='Opacity' Value='0.45'/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <Style x:Key='RowSwitch' TargetType='CheckBox'>
      <Setter Property='Foreground' Value='{StaticResource Fg}'/>
      <Setter Property='Cursor' Value='Hand'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='CheckBox'>
            <Border x:Name='RowBd' Background='Transparent' CornerRadius='8' Padding='10,9'>
              <Grid>
                <Grid.ColumnDefinitions>
                  <ColumnDefinition Width='36'/>
                  <ColumnDefinition Width='*'/>
                  <ColumnDefinition Width='Auto'/>
                </Grid.ColumnDefinitions>
                <Border Width='28' Height='28' CornerRadius='7' Background='#1F4F8CFF' HorizontalAlignment='Left' VerticalAlignment='Center'>
                  <TextBlock Text='{TemplateBinding Uid}' FontFamily='Segoe Fluent Icons, Segoe MDL2 Assets' FontSize='14' Foreground='#7DB4FF' HorizontalAlignment='Center' VerticalAlignment='Center'/>
                </Border>
                <StackPanel Grid.Column='1' VerticalAlignment='Center' Margin='2,0,12,0'>
                  <ContentPresenter RecognizesAccessKey='False' TextElement.FontSize='13' TextElement.FontWeight='SemiBold' TextElement.Foreground='{StaticResource Fg}'/>
                  <TextBlock Text='{Binding Tag, RelativeSource={RelativeSource TemplatedParent}}' FontSize='11.5' Foreground='{StaticResource Fg2}' TextWrapping='Wrap' Margin='0,1,0,0'/>
                </StackPanel>
                <Border x:Name='Track' Grid.Column='2' Width='42' Height='22' CornerRadius='11' Background='#343946' BorderBrush='#30FFFFFF' BorderThickness='1' VerticalAlignment='Center'>
                  <Ellipse x:Name='Thumb' Width='14' Height='14' Fill='#D0D7E6' HorizontalAlignment='Left' Margin='3,0,0,0'/>
                </Border>
              </Grid>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property='IsMouseOver' Value='True'>
                <Setter TargetName='RowBd' Property='Background' Value='#12FFFFFF'/>
              </Trigger>
              <Trigger Property='IsChecked' Value='True'>
                <Setter TargetName='Track' Property='Background' Value='{StaticResource Accent}'/>
                <Setter TargetName='Track' Property='BorderBrush' Value='{StaticResource Accent}'/>
                <Setter TargetName='Thumb' Property='Fill' Value='White'/>
                <Setter TargetName='Thumb' Property='HorizontalAlignment' Value='Right'/>
                <Setter TargetName='Thumb' Property='Margin' Value='0,0,3,0'/>
              </Trigger>
              <Trigger Property='IsEnabled' Value='False'>
                <Setter Property='Opacity' Value='0.5'/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <Style x:Key='Input' TargetType='TextBox'>
      <Setter Property='Foreground' Value='{StaticResource Fg}'/>
      <Setter Property='Background' Value='#14171F'/>
      <Setter Property='CaretBrush' Value='White'/>
      <Setter Property='SelectionBrush' Value='#4F8CFF'/>
      <Setter Property='FontSize' Value='12.5'/>
      <Setter Property='Padding' Value='11,8'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='TextBox'>
            <Border x:Name='Bd' Background='{TemplateBinding Background}' BorderBrush='{StaticResource Stroke}' BorderThickness='1' CornerRadius='8'>
              <ScrollViewer x:Name='PART_ContentHost' Margin='{TemplateBinding Padding}'
                            VerticalScrollBarVisibility='{TemplateBinding VerticalScrollBarVisibility}'
                            HorizontalScrollBarVisibility='{TemplateBinding HorizontalScrollBarVisibility}'/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property='IsMouseOver' Value='True'>
                <Setter TargetName='Bd' Property='BorderBrush' Value='#40FFFFFF'/>
              </Trigger>
              <Trigger Property='IsKeyboardFocused' Value='True'>
                <Setter TargetName='Bd' Property='BorderBrush' Value='{StaticResource Accent}'/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <Style x:Key='Progress' TargetType='ProgressBar'>
      <Setter Property='Height' Value='8'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='ProgressBar'>
            <Grid>
              <Border x:Name='PART_Track' Height='8' CornerRadius='4' Background='#13151C'/>
              <Border x:Name='PART_Indicator' Height='8' CornerRadius='4' HorizontalAlignment='Left' Background='{StaticResource PrimaryGrad}'/>
            </Grid>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
  </Window.Resources>

  <Border BorderBrush='#28FFFFFF' BorderThickness='1'>
    <Grid>
      <Grid.ColumnDefinitions>
        <ColumnDefinition Width='248'/>
        <ColumnDefinition Width='*'/>
      </Grid.ColumnDefinitions>

      <!-- Left Fluent Sidebar -->
      <Border x:Name='SidebarDrag' Grid.Column='0' BorderBrush='#1CFFFFFF' BorderThickness='0,0,1,0'>
        <Border.Background>
          <LinearGradientBrush StartPoint='0,0' EndPoint='0.2,1'>
            <GradientStop Color='#1B254B' Offset='0'/>
            <GradientStop Color='#141827' Offset='0.55'/>
            <GradientStop Color='#101219' Offset='1'/>
          </LinearGradientBrush>
        </Border.Background>

        <Grid Margin='24,26,22,20'>
          <Grid.RowDefinitions>
            <RowDefinition Height='Auto'/>
            <RowDefinition Height='*'/>
            <RowDefinition Height='Auto'/>
          </Grid.RowDefinitions>

          <!-- Brand Header -->
          <StackPanel Grid.Row='0'>
            <StackPanel Orientation='Horizontal'>
              <Border Width='50' Height='50' CornerRadius='14' BorderBrush='#38FFFFFF' BorderThickness='1'>
                <Border.Background>
                  <LinearGradientBrush StartPoint='0,0' EndPoint='1,1'>
                    <GradientStop Color='#3B82F6' Offset='0'/>
                    <GradientStop Color='#7C3AED' Offset='1'/>
                  </LinearGradientBrush>
                </Border.Background>
                <Grid>
                  <Image x:Name='BrandIcon' Width='36' Height='36' Stretch='Uniform' Visibility='Collapsed' RenderOptions.BitmapScalingMode='HighQuality'/>
                  <TextBlock x:Name='BrandGlyph' Text='&#xE767;' FontFamily='Segoe Fluent Icons, Segoe MDL2 Assets' FontSize='24' Foreground='White' HorizontalAlignment='Center' VerticalAlignment='Center'/>
                </Grid>
              </Border>
              <StackPanel VerticalAlignment='Center' Margin='13,0,0,0'>
                <TextBlock Text='SwiftFlyouts' FontSize='19.5' FontWeight='Bold' Foreground='White'/>
                <Border x:Name='SideVerPill' Background='#244F8CFF' BorderBrush='#484F8CFF' BorderThickness='1' CornerRadius='9' Padding='8,2' HorizontalAlignment='Left' Margin='0,4,0,0'>
                  <TextBlock x:Name='SideVerText' FontSize='11' FontWeight='SemiBold' Foreground='#9CC5FF'/>
                </Border>
              </StackPanel>
            </StackPanel>
            <TextBlock x:Name='SideTag' FontSize='12' Foreground='{StaticResource Fg2}' TextWrapping='Wrap' Margin='0,12,0,0'/>
          </StackPanel>

          <!-- Connected Vertical Stepper -->
          <StackPanel Grid.Row='1' VerticalAlignment='Center' Margin='0,10,0,10'>
            <StackPanel Orientation='Horizontal'>
              <Border x:Name='Halo1' Width='32' Height='32' CornerRadius='16' Background='Transparent'>
                <Border x:Name='Dot1' Width='24' Height='24' CornerRadius='12' Background='#262A36' HorizontalAlignment='Center' VerticalAlignment='Center'>
                  <TextBlock x:Name='Num1' FontSize='11.5' FontWeight='SemiBold' Foreground='White' HorizontalAlignment='Center' VerticalAlignment='Center'/>
                </Border>
              </Border>
              <TextBlock x:Name='Step1' FontSize='13.5' VerticalAlignment='Center' Margin='11,0,0,0'/>
            </StackPanel>
            <Border x:Name='Line1' Width='2' Height='18' Background='#262A36' HorizontalAlignment='Left' Margin='15,2,0,2' CornerRadius='1'/>

            <StackPanel Orientation='Horizontal'>
              <Border x:Name='Halo2' Width='32' Height='32' CornerRadius='16' Background='Transparent'>
                <Border x:Name='Dot2' Width='24' Height='24' CornerRadius='12' Background='#262A36' HorizontalAlignment='Center' VerticalAlignment='Center'>
                  <TextBlock x:Name='Num2' FontSize='11.5' FontWeight='SemiBold' Foreground='White' HorizontalAlignment='Center' VerticalAlignment='Center'/>
                </Border>
              </Border>
              <TextBlock x:Name='Step2' FontSize='13.5' VerticalAlignment='Center' Margin='11,0,0,0'/>
            </StackPanel>
            <Border x:Name='Line2' Width='2' Height='18' Background='#262A36' HorizontalAlignment='Left' Margin='15,2,0,2' CornerRadius='1'/>

            <StackPanel Orientation='Horizontal'>
              <Border x:Name='Halo3' Width='32' Height='32' CornerRadius='16' Background='Transparent'>
                <Border x:Name='Dot3' Width='24' Height='24' CornerRadius='12' Background='#262A36' HorizontalAlignment='Center' VerticalAlignment='Center'>
                  <TextBlock x:Name='Num3' FontSize='11.5' FontWeight='SemiBold' Foreground='White' HorizontalAlignment='Center' VerticalAlignment='Center'/>
                </Border>
              </Border>
              <TextBlock x:Name='Step3' FontSize='13.5' VerticalAlignment='Center' Margin='11,0,0,0'/>
            </StackPanel>
            <Border x:Name='Line3' Width='2' Height='18' Background='#262A36' HorizontalAlignment='Left' Margin='15,2,0,2' CornerRadius='1'/>

            <StackPanel Orientation='Horizontal'>
              <Border x:Name='Halo4' Width='32' Height='32' CornerRadius='16' Background='Transparent'>
                <Border x:Name='Dot4' Width='24' Height='24' CornerRadius='12' Background='#262A36' HorizontalAlignment='Center' VerticalAlignment='Center'>
                  <TextBlock x:Name='Num4' FontSize='11.5' FontWeight='SemiBold' Foreground='White' HorizontalAlignment='Center' VerticalAlignment='Center'/>
                </Border>
              </Border>
              <TextBlock x:Name='Step4' FontSize='13.5' VerticalAlignment='Center' Margin='11,0,0,0'/>
            </StackPanel>
          </StackPanel>

          <!-- Sidebar Footer Metadata -->
          <Border Grid.Row='2' BorderBrush='#18FFFFFF' BorderThickness='0,1,0,0' Padding='0,12,0,0'>
            <StackPanel>
              <TextBlock Text='Windows 10 / 11 (64-bit)' FontSize='11.5' Foreground='#8691A8'/>
              <TextBlock x:Name='SideNoAdmin' FontSize='11' Foreground='#646E84' Margin='0,2,0,0'/>
            </StackPanel>
          </Border>
        </Grid>
      </Border>

      <!-- Right Content Area -->
      <Grid Grid.Column='1'>
        <Grid.RowDefinitions>
          <RowDefinition Height='46'/>
          <RowDefinition Height='*'/>
          <RowDefinition Height='Auto'/>
        </Grid.RowDefinitions>

        <!-- Custom Top Bar with Language Selector & Caption Buttons -->
        <Grid x:Name='TopDragBar' Grid.Row='0' Background='Transparent' Margin='28,6,6,0'>
          <Grid.ColumnDefinitions>
            <ColumnDefinition Width='*'/>
            <ColumnDefinition Width='Auto'/>
            <ColumnDefinition Width='Auto'/>
          </Grid.ColumnDefinitions>

          <TextBlock x:Name='StepCrumb' Grid.Column='0' FontSize='11.5' FontWeight='SemiBold' Foreground='#778199' VerticalAlignment='Center'/>

          <Border x:Name='LangBar' Grid.Column='1' Background='#1A1D26' BorderBrush='#1FFFFFFF' BorderThickness='1' CornerRadius='14' Padding='3,2' VerticalAlignment='Center' Margin='0,0,10,0'>
            <StackPanel Orientation='Horizontal'>
              <RadioButton x:Name='LangEn' Content='English' GroupName='lang' Style='{StaticResource LangPill}'/>
              <RadioButton x:Name='LangRu' Content='Русский' GroupName='lang' Style='{StaticResource LangPill}'/>
              <RadioButton x:Name='LangZh' Content='中文' GroupName='lang' Style='{StaticResource LangPill}'/>
              <RadioButton x:Name='LangFr' Content='Français' GroupName='lang' Style='{StaticResource LangPill}'/>
            </StackPanel>
          </Border>

          <StackPanel Grid.Column='2' Orientation='Horizontal' VerticalAlignment='Center'>
            <Button x:Name='MinBtn' Style='{StaticResource CaptionBtn}'>
              <TextBlock Text='&#xE921;' FontFamily='Segoe Fluent Icons, Segoe MDL2 Assets' FontSize='10'/>
            </Button>
            <Button x:Name='CloseBtn' Style='{StaticResource CaptionCloseBtn}'>
              <TextBlock Text='&#xE8BB;' FontFamily='Segoe Fluent Icons, Segoe MDL2 Assets' FontSize='10'/>
            </Button>
          </StackPanel>
        </Grid>

        <!-- Wizard Pages Host -->
        <Grid Grid.Row='1' Margin='32,12,32,10'>

          <!-- Page 1: Welcome -->
          <Grid x:Name='Page1'>
            <StackPanel>
              <TextBlock x:Name='P1Title' FontSize='24' FontWeight='Bold' TextWrapping='Wrap'/>
              <TextBlock x:Name='P1Sub' FontSize='13' Foreground='{StaticResource Fg2}' TextWrapping='Wrap' Margin='0,6,0,14'/>

              <!-- Update Detected Banner -->
              <Border x:Name='UpdBanner' Visibility='Collapsed' Background='#1C2F9E6B' BorderBrush='#4D2F9E6B' BorderThickness='1' CornerRadius='10' Padding='13,9' Margin='0,0,0,12'>
                <Grid>
                  <Grid.ColumnDefinitions>
                    <ColumnDefinition Width='28'/>
                    <ColumnDefinition Width='*'/>
                  </Grid.ColumnDefinitions>
                  <TextBlock Text='&#xE895;' FontFamily='Segoe Fluent Icons, Segoe MDL2 Assets' FontSize='15' Foreground='#4ADE80' VerticalAlignment='Center'/>
                  <TextBlock x:Name='UpdBannerText' Grid.Column='1' FontSize='12' Foreground='#C7F9DB' TextWrapping='Wrap' VerticalAlignment='Center'/>
                </Grid>
              </Border>

              <!-- Feature 1 -->
              <Border Background='{StaticResource Card}' BorderBrush='{StaticResource Stroke}' BorderThickness='1' CornerRadius='10' Padding='14,11' Margin='0,0,0,9'>
                <Grid>
                  <Grid.ColumnDefinitions>
                    <ColumnDefinition Width='48'/>
                    <ColumnDefinition Width='*'/>
                  </Grid.ColumnDefinitions>
                  <Border Width='36' Height='36' CornerRadius='10' Background='#243B82F6' HorizontalAlignment='Left' VerticalAlignment='Center'>
                    <TextBlock Text='&#xE790;' FontFamily='Segoe Fluent Icons, Segoe MDL2 Assets' FontSize='16' Foreground='#60A5FA' HorizontalAlignment='Center' VerticalAlignment='Center'/>
                  </Border>
                  <StackPanel Grid.Column='1' VerticalAlignment='Center'>
                    <TextBlock x:Name='F1T' FontSize='13.5' FontWeight='SemiBold'/>
                    <TextBlock x:Name='F1D' FontSize='12' Foreground='{StaticResource Fg2}' TextWrapping='Wrap' Margin='0,2,0,0'/>
                  </StackPanel>
                </Grid>
              </Border>

              <!-- Feature 2 -->
              <Border Background='{StaticResource Card}' BorderBrush='{StaticResource Stroke}' BorderThickness='1' CornerRadius='10' Padding='14,11' Margin='0,0,0,9'>
                <Grid>
                  <Grid.ColumnDefinitions>
                    <ColumnDefinition Width='48'/>
                    <ColumnDefinition Width='*'/>
                  </Grid.ColumnDefinitions>
                  <Border Width='36' Height='36' CornerRadius='10' Background='#24A855F7' HorizontalAlignment='Left' VerticalAlignment='Center'>
                    <TextBlock Text='&#xE767;' FontFamily='Segoe Fluent Icons, Segoe MDL2 Assets' FontSize='16' Foreground='#C084FC' HorizontalAlignment='Center' VerticalAlignment='Center'/>
                  </Border>
                  <StackPanel Grid.Column='1' VerticalAlignment='Center'>
                    <TextBlock x:Name='F2T' FontSize='13.5' FontWeight='SemiBold'/>
                    <TextBlock x:Name='F2D' FontSize='12' Foreground='{StaticResource Fg2}' TextWrapping='Wrap' Margin='0,2,0,0'/>
                  </StackPanel>
                </Grid>
              </Border>

              <!-- Feature 3 -->
              <Border Background='{StaticResource Card}' BorderBrush='{StaticResource Stroke}' BorderThickness='1' CornerRadius='10' Padding='14,11'>
                <Grid>
                  <Grid.ColumnDefinitions>
                    <ColumnDefinition Width='48'/>
                    <ColumnDefinition Width='*'/>
                  </Grid.ColumnDefinitions>
                  <Border Width='36' Height='36' CornerRadius='10' Background='#2410B981' HorizontalAlignment='Left' VerticalAlignment='Center'>
                    <TextBlock Text='&#xE774;' FontFamily='Segoe Fluent Icons, Segoe MDL2 Assets' FontSize='16' Foreground='#34D399' HorizontalAlignment='Center' VerticalAlignment='Center'/>
                  </Border>
                  <StackPanel Grid.Column='1' VerticalAlignment='Center'>
                    <TextBlock x:Name='F3T' FontSize='13.5' FontWeight='SemiBold'/>
                    <TextBlock x:Name='F3D' FontSize='12' Foreground='{StaticResource Fg2}' TextWrapping='Wrap' Margin='0,2,0,0'/>
                  </StackPanel>
                </Grid>
              </Border>
            </StackPanel>
          </Grid>

          <!-- Page 2: Options -->
          <Grid x:Name='Page2' Visibility='Collapsed'>
            <StackPanel>
              <TextBlock x:Name='P2Title' FontSize='23' FontWeight='Bold' Margin='0,0,0,14'/>

              <!-- Destination Card -->
              <Border Background='{StaticResource Card}' BorderBrush='{StaticResource Stroke}' BorderThickness='1' CornerRadius='10' Padding='15,12'>
                <StackPanel>
                  <Grid Margin='0,0,0,7'>
                    <Grid.ColumnDefinitions>
                      <ColumnDefinition Width='*'/>
                      <ColumnDefinition Width='Auto'/>
                    </Grid.ColumnDefinitions>
                    <TextBlock x:Name='DirLabel' FontSize='12.5' FontWeight='SemiBold' Foreground='{StaticResource Fg}' VerticalAlignment='Center'/>
                    <Button x:Name='ResetDirBtn' Grid.Column='1' Style='{StaticResource GhostLink}' Visibility='Collapsed'/>
                  </Grid>
                  <Grid>
                    <Grid.ColumnDefinitions>
                      <ColumnDefinition Width='*'/>
                      <ColumnDefinition Width='Auto'/>
                    </Grid.ColumnDefinitions>
                    <TextBox x:Name='DirBox' Style='{StaticResource Input}' VerticalContentAlignment='Center'/>
                    <Button x:Name='BrowseBtn' Grid.Column='1' Style='{StaticResource Secondary}' Margin='8,0,0,0'/>
                  </Grid>
                  <TextBlock x:Name='SpaceText' FontSize='11.5' Foreground='{StaticResource Fg2}' Margin='2,7,0,0'/>
                  <TextBlock x:Name='P2Error' Visibility='Collapsed' Foreground='#FF6B74' FontSize='12' TextWrapping='Wrap' Margin='2,4,0,0'/>
                </StackPanel>
              </Border>

              <!-- Toggle Switches Card -->
              <Border Margin='0,12,0,0' Background='{StaticResource Card}' BorderBrush='{StaticResource Stroke}' BorderThickness='1' CornerRadius='10' Padding='8,6'>
                <StackPanel>
                  <CheckBox x:Name='DesktopSw' Uid='&#xE7F4;' Style='{StaticResource RowSwitch}'/>
                  <Border Height='1' Background='{StaticResource Divider}' Margin='10,2'/>
                  <CheckBox x:Name='MenuSw' Uid='&#xE8A9;' Style='{StaticResource RowSwitch}'/>
                  <Border Height='1' Background='{StaticResource Divider}' Margin='10,2'/>
                  <CheckBox x:Name='AutoSw' Uid='&#xE7E8;' Style='{StaticResource RowSwitch}'/>
                </StackPanel>
              </Border>
            </StackPanel>
          </Grid>

          <!-- Page 3: Installing -->
          <Grid x:Name='Page3' Visibility='Collapsed'>
            <StackPanel>
              <TextBlock x:Name='P3Title' FontSize='23' FontWeight='Bold'/>
              <TextBlock x:Name='P3Sub' FontSize='13' Foreground='{StaticResource Fg2}' TextWrapping='Wrap' Margin='0,5,0,18'/>

              <Border Background='{StaticResource Card}' BorderBrush='{StaticResource Stroke}' BorderThickness='1' CornerRadius='10' Padding='16,14'>
                <StackPanel>
                  <Grid>
                    <Grid.ColumnDefinitions>
                      <ColumnDefinition Width='*'/>
                      <ColumnDefinition Width='Auto'/>
                    </Grid.ColumnDefinitions>
                    <TextBlock x:Name='StepNow' FontSize='13.5' FontWeight='SemiBold'/>
                    <TextBlock x:Name='PctText' Grid.Column='1' FontSize='14' FontWeight='Bold' Foreground='{StaticResource AccentLight}'/>
                  </Grid>
                  <ProgressBar x:Name='ProgBar' Style='{StaticResource Progress}' Minimum='0' Maximum='100' Value='0' Margin='0,10,0,0'/>
                </StackPanel>
              </Border>

              <Border Margin='0,14,0,0' Background='#101218' BorderBrush='{StaticResource Stroke}' BorderThickness='1' CornerRadius='10' Padding='12,10'>
                <StackPanel>
                  <TextBlock x:Name='LogHeader' FontSize='10.5' FontWeight='SemiBold' Foreground='#6E778C' Margin='2,0,0,6'/>
                  <TextBox x:Name='LogBox' IsReadOnly='True' Height='178' BorderThickness='0'
                           Background='Transparent' Foreground='#9AA5B8' CaretBrush='White' FontFamily='Consolas' FontSize='11.5'
                           VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Hidden' TextWrapping='NoWrap'/>
                </StackPanel>
              </Border>
            </StackPanel>
          </Grid>

          <!-- Page 4: Finish -->
          <Grid x:Name='Page4' Visibility='Collapsed'>
            <StackPanel>
              <!-- Status Hero Row -->
              <StackPanel Orientation='Horizontal' Margin='0,4,0,16'>
                <Border x:Name='FinHalo' Width='58' Height='58' CornerRadius='29' Background='#2210B981'>
                  <Border x:Name='FinCircle' Width='44' Height='44' CornerRadius='22' Background='#10B981' HorizontalAlignment='Center' VerticalAlignment='Center'>
                    <TextBlock x:Name='FinGlyph' FontFamily='Segoe Fluent Icons, Segoe MDL2 Assets' FontSize='22' Foreground='White' HorizontalAlignment='Center' VerticalAlignment='Center'/>
                  </Border>
                </Border>
                <StackPanel VerticalAlignment='Center' Margin='16,0,0,0' MaxWidth='410'>
                  <TextBlock x:Name='FinTitle' FontSize='23' FontWeight='Bold' TextWrapping='Wrap'/>
                  <TextBlock x:Name='FinSub' FontSize='13' Foreground='{StaticResource Fg2}' TextWrapping='Wrap' Margin='0,3,0,0'/>
                </StackPanel>
              </StackPanel>

              <!-- Installed Location Card -->
              <Border x:Name='FinPathCard' Background='{StaticResource Card}' BorderBrush='{StaticResource Stroke}' BorderThickness='1' CornerRadius='10' Padding='15,12'>
                <Grid>
                  <Grid.ColumnDefinitions>
                    <ColumnDefinition Width='*'/>
                    <ColumnDefinition Width='Auto'/>
                  </Grid.ColumnDefinitions>
                  <StackPanel VerticalAlignment='Center' Margin='0,0,12,0'>
                    <TextBlock x:Name='FinLocLabel' FontSize='11' FontWeight='SemiBold' Foreground='#7A849B'/>
                    <TextBlock x:Name='FinPath' FontFamily='Consolas' FontSize='12' Foreground='{StaticResource Fg}' TextWrapping='Wrap' Margin='0,3,0,0'/>
                  </StackPanel>
                  <Button x:Name='FinOpenBtn' Grid.Column='1' Style='{StaticResource Secondary}' VerticalAlignment='Center'/>
                </Grid>
              </Border>

              <!-- Error Card (shown only on failure) -->
              <Border x:Name='FinErrorCard' Visibility='Collapsed' Background='#1A2E161B' BorderBrush='#4DE44C55' BorderThickness='1' CornerRadius='10' Padding='14,12'>
                <StackPanel>
                  <TextBox x:Name='FinError' IsReadOnly='True' BorderThickness='0' Background='Transparent' Foreground='#FCA5A5'
                           FontFamily='Consolas' FontSize='12' Height='86' TextWrapping='Wrap' VerticalScrollBarVisibility='Auto'/>
                  <Button x:Name='FinLogBtn' Style='{StaticResource Secondary}' HorizontalAlignment='Left' Margin='0,10,0,0'/>
                </StackPanel>
              </Border>

              <!-- Launch Now Switch Card -->
              <Border x:Name='FinLaunchCard' Margin='0,12,0,0' Background='{StaticResource Card}' BorderBrush='{StaticResource Stroke}' BorderThickness='1' CornerRadius='10' Padding='8,6'>
                <CheckBox x:Name='FinLaunchSw' Uid='&#xE768;' Style='{StaticResource RowSwitch}'/>
              </Border>

              <TextBlock x:Name='FinHint' FontSize='11.5' Foreground='#778199' TextWrapping='Wrap' Margin='4,14,0,0'/>
            </StackPanel>
          </Grid>
        </Grid>

        <!-- Footer Action Bar -->
        <Border Grid.Row='2' Background='#12141B' BorderBrush='#1AFFFFFF' BorderThickness='0,1,0,0' Padding='32,13,32,15'>
          <Grid>
            <Button x:Name='CancelBtn' Style='{StaticResource Secondary}' HorizontalAlignment='Left' IsCancel='True'/>
            <StackPanel Orientation='Horizontal' HorizontalAlignment='Right'>
              <Button x:Name='BackBtn' Style='{StaticResource Secondary}' Margin='0,0,10,0'/>
              <Button x:Name='NextBtn' Style='{StaticResource Primary}' IsDefault='True'/>
            </StackPanel>
          </Grid>
        </Border>
      </Grid>
    </Grid>
  </Border>
</Window>";
    }
}
