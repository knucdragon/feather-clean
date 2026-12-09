using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using Microsoft.Win32;
using FeatherClean.Core;

namespace FeatherClean.Ui
{
    /// <summary>
    /// 깃털클리너 모양 — 깃털 캘린더 '정돈' 스킨과 같은 색·모양.
    /// 글꼴: 제목 페이퍼로지, 본문 나눔고딕(작은 글씨가 또렷한 힌팅 글꼴, Ideal 방식) · 그림: 토스페이스(PNG)
    /// </summary>
    public static class Theme
    {
        public static bool Dark { get; private set; }

        public static Color Back, Paper, Ink, Sub, Faint, Line, LineStrong, Hover, Accent, AccentDeep, AccentSoft,
            Danger, DangerSoft, Warn, WarnSoft, Ok, OkSoft, Mint, MintSoft, Violet, VioletSoft, Track, Shadow;

        public static FontFamily Body = new FontFamily("Malgun Gothic");
        public static FontFamily Title = new FontFamily("Malgun Gothic");
        public static FontFamily Icons = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        public static string StyleError;

        private static readonly Dictionary<uint, SolidColorBrush> Cache = new Dictionary<uint, SolidColorBrush>();
        private static ResourceDictionary _styles;

        public static Color Hex(string hex)
        {
            try { return (Color)ColorConverter.ConvertFromString(hex.StartsWith("#") ? hex : "#" + hex); }
            catch { return Colors.Gray; }
        }

        public static SolidColorBrush B(Color c, double opacity = 1)
        {
            var col = opacity >= 1 ? c : Color.FromArgb((byte)Math.Round(c.A * Fmt.Clamp(opacity, 0, 1)), c.R, c.G, c.B);
            uint key = (uint)(col.A << 24 | col.R << 16 | col.G << 8 | col.B);
            lock (Cache)
            {
                SolidColorBrush hit;
                if (Cache.TryGetValue(key, out hit)) return hit;
                var b = new SolidColorBrush(col);
                b.Freeze();
                Cache[key] = b;
                return b;
            }
        }

        public static string ToHex(Color c) { return "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2"); }

        /// <summary>윈도 설정이 어두운 모드인지</summary>
        public static bool SystemDark()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    var v = k == null ? null : k.GetValue("AppsUseLightTheme");
                    return v is int && (int)v == 0;
                }
            }
            catch { return false; }
        }

        public static void Init(string mode)
        {
            var uri = new Uri("pack://application:,,,/");
            Body = new FontFamily(uri, "./res/fonts/#NanumGothic, Segoe UI Symbol, Malgun Gothic");
            Title = new FontFamily(uri, "./res/fonts/#Paperlogy, ./res/fonts/#NanumGothic, Malgun Gothic");
            Apply(mode == "dark" || (mode != "light" && SystemDark()));
        }

        public static void Apply(bool dark)
        {
            Dark = dark;
            if (!dark)
            {
                Back = Hex("#F5F6F8"); Paper = Hex("#FFFFFF"); Ink = Hex("#191F28"); Sub = Hex("#6B7684"); Faint = Hex("#A3ACB7");
                Line = Hex("#EBEDF0"); LineStrong = Hex("#DDE1E6"); Hover = Hex("#F2F4F6");
                Accent = Hex("#4F6BED"); AccentDeep = Hex("#3D57D6"); AccentSoft = Hex("#EEF1FE");
                Danger = Hex("#F04452"); DangerSoft = Hex("#FDECEE"); Warn = Hex("#E8890C"); WarnSoft = Hex("#FFF4E2");
                Ok = Hex("#20A974"); OkSoft = Hex("#E3F6EE"); Mint = Hex("#24B88F"); MintSoft = Hex("#E2F7F0");
                Violet = Hex("#7B5CE0"); VioletSoft = Hex("#F1ECFE"); Track = Hex("#E5E8EB"); Shadow = Hex("#000000");
            }
            else
            {
                Back = Hex("#16181C"); Paper = Hex("#1F2228"); Ink = Hex("#ECEEF1"); Sub = Hex("#9AA1AB"); Faint = Hex("#68707B");
                Line = Hex("#2C3038"); LineStrong = Hex("#3A3F48"); Hover = Hex("#272A31");
                Accent = Hex("#8096FF"); AccentDeep = Hex("#9AABFF"); AccentSoft = Hex("#2A3256");
                Danger = Hex("#FF6B73"); DangerSoft = Hex("#3A2227"); Warn = Hex("#FFB547"); WarnSoft = Hex("#3A2F1E");
                Ok = Hex("#3BD39A"); OkSoft = Hex("#1C352C"); Mint = Hex("#45D6AE"); MintSoft = Hex("#1B3530");
                Violet = Hex("#A78BFA"); VioletSoft = Hex("#2E2648"); Track = Hex("#30343C"); Shadow = Hex("#000000");
            }
            var app = Application.Current;
            if (app == null) return;
            app.Resources["BodyFont"] = Body;
            app.Resources["TitleFont"] = Title;
            try
            {
                var xaml = StylesXaml
                    .Replace("{Ink}", ToHex(Ink)).Replace("{Sub}", ToHex(Sub)).Replace("{Faint}", ToHex(Faint))
                    .Replace("{Paper}", ToHex(Paper)).Replace("{Back}", ToHex(Back)).Replace("{Line}", ToHex(Line))
                    .Replace("{LineStrong}", ToHex(LineStrong)).Replace("{Hover}", ToHex(Hover)).Replace("{Accent}", ToHex(Accent))
                    .Replace("{AccentDeep}", ToHex(AccentDeep)).Replace("{AccentSoft}", ToHex(AccentSoft)).Replace("{Danger}", ToHex(Danger))
                    .Replace("{DangerSoft}", ToHex(DangerSoft)).Replace("{Track}", ToHex(Track)).Replace("{OnAccent}", dark ? "#10131A" : "#FFFFFF");
                var dict = (ResourceDictionary)XamlReader.Parse(xaml);
                if (_styles != null) app.Resources.MergedDictionaries.Remove(_styles);
                app.Resources.MergedDictionaries.Add(dict);
                _styles = dict;
                StyleError = null;
            }
            catch (Exception ex)
            {
                StyleError = ex.Message;
                Log.Write("모양 사전 오류: " + ex);
            }
        }

        /// <summary>단추·체크·스위치·입력칸·스크롤·풍선 도움말 기본 모양 (속성 값은 작은따옴표)</summary>
        private const string StylesXaml = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                    xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>

  <ControlTemplate x:Key='BtnT' TargetType='Button'>
    <Grid>
      <Border x:Name='b' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='12'/>
      <Border x:Name='h' Background='{TemplateBinding Foreground}' CornerRadius='12' Opacity='0'/>
      <ContentPresenter Margin='{TemplateBinding Padding}' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center' RecognizesAccessKey='False'/>
    </Grid>
    <ControlTemplate.Triggers>
      <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='h' Property='Opacity' Value='0.07'/></Trigger>
      <Trigger Property='IsPressed' Value='True'><Setter TargetName='h' Property='Opacity' Value='0.15'/></Trigger>
      <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.45'/></Trigger>
    </ControlTemplate.Triggers>
  </ControlTemplate>

  <ControlTemplate x:Key='PillT' TargetType='Button'>
    <Grid>
      <Border x:Name='b' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='18'/>
      <Border x:Name='h' Background='{TemplateBinding Foreground}' CornerRadius='18' Opacity='0'/>
      <ContentPresenter Margin='{TemplateBinding Padding}' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center' RecognizesAccessKey='False'/>
    </Grid>
    <ControlTemplate.Triggers>
      <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='h' Property='Opacity' Value='0.08'/></Trigger>
      <Trigger Property='IsPressed' Value='True'><Setter TargetName='h' Property='Opacity' Value='0.16'/></Trigger>
      <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.45'/></Trigger>
    </ControlTemplate.Triggers>
  </ControlTemplate>

  <Style TargetType='Button'>
    <Setter Property='Foreground' Value='{Ink}'/>
    <Setter Property='Background' Value='{Paper}'/>
    <Setter Property='BorderBrush' Value='{LineStrong}'/>
    <Setter Property='BorderThickness' Value='1'/>
    <Setter Property='Padding' Value='14,8'/>
    <Setter Property='FontSize' Value='13'/>
    <Setter Property='FontWeight' Value='SemiBold'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='HorizontalContentAlignment' Value='Center'/>
    <Setter Property='Template' Value='{StaticResource BtnT}'/>
  </Style>
  <Style x:Key='Primary' TargetType='Button' BasedOn='{StaticResource {x:Type Button}}'>
    <Setter Property='Background' Value='{Accent}'/>
    <Setter Property='BorderBrush' Value='{Accent}'/>
    <Setter Property='Foreground' Value='{OnAccent}'/>
    <Setter Property='Template' Value='{StaticResource PillT}'/>
    <Setter Property='Padding' Value='18,9'/>
  </Style>
  <Style x:Key='Danger' TargetType='Button' BasedOn='{StaticResource {x:Type Button}}'>
    <Setter Property='Background' Value='{Danger}'/>
    <Setter Property='BorderBrush' Value='{Danger}'/>
    <Setter Property='Foreground' Value='{OnAccent}'/>
    <Setter Property='Template' Value='{StaticResource PillT}'/>
    <Setter Property='Padding' Value='18,9'/>
  </Style>
  <Style x:Key='Soft' TargetType='Button' BasedOn='{StaticResource {x:Type Button}}'>
    <Setter Property='Background' Value='{AccentSoft}'/>
    <Setter Property='BorderBrush' Value='{AccentSoft}'/>
    <Setter Property='Foreground' Value='{AccentDeep}'/>
    <Setter Property='Template' Value='{StaticResource PillT}'/>
    <Setter Property='Padding' Value='14,7'/>
  </Style>
  <Style x:Key='Pill' TargetType='Button' BasedOn='{StaticResource {x:Type Button}}'>
    <Setter Property='Template' Value='{StaticResource PillT}'/>
    <Setter Property='Padding' Value='14,7'/>
  </Style>
  <Style x:Key='Ghost' TargetType='Button' BasedOn='{StaticResource {x:Type Button}}'>
    <Setter Property='Background' Value='Transparent'/>
    <Setter Property='BorderBrush' Value='Transparent'/>
    <Setter Property='Foreground' Value='{Sub}'/>
    <Setter Property='Template' Value='{StaticResource PillT}'/>
    <Setter Property='Padding' Value='10,6'/>
  </Style>

  <Style TargetType='TextBox'>
    <Setter Property='Padding' Value='10,7'/>
    <Setter Property='FontSize' Value='13.5'/>
    <Setter Property='Foreground' Value='{Ink}'/>
    <Setter Property='BorderBrush' Value='{LineStrong}'/>
    <Setter Property='Background' Value='{Paper}'/>
    <Setter Property='CaretBrush' Value='{Accent}'/>
    <Setter Property='SelectionBrush' Value='{Accent}'/>
    <Setter Property='VerticalContentAlignment' Value='Center'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='TextBox'>
          <Border x:Name='b' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='12'>
            <ScrollViewer x:Name='PART_ContentHost' VerticalAlignment='{TemplateBinding VerticalContentAlignment}' Focusable='False' HorizontalScrollBarVisibility='Hidden'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{Accent}'/></Trigger>
            <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.55'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType='CheckBox'>
    <Setter Property='FontSize' Value='13'/>
    <Setter Property='Foreground' Value='{Ink}'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='VerticalAlignment' Value='Center'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='CheckBox'>
          <Grid Background='Transparent'>
            <Grid.ColumnDefinitions><ColumnDefinition Width='Auto'/><ColumnDefinition Width='*'/></Grid.ColumnDefinitions>
            <Border x:Name='box' Width='20' Height='20' CornerRadius='6' BorderThickness='1.6' BorderBrush='{LineStrong}' Background='{Paper}' VerticalAlignment='Center'>
              <Path x:Name='mark' Data='M4,9 L7.6,12.4 L13.4,5.6' Stroke='{OnAccent}' StrokeThickness='2.3' StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round' Visibility='Collapsed'/>
            </Border>
            <ContentPresenter Grid.Column='1' Margin='8,0,0,0' VerticalAlignment='Center' RecognizesAccessKey='False'/>
          </Grid>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='box' Property='BorderBrush' Value='{Accent}'/></Trigger>
            <Trigger Property='IsChecked' Value='True'>
              <Setter TargetName='box' Property='Background' Value='{Accent}'/>
              <Setter TargetName='box' Property='BorderBrush' Value='{Accent}'/>
              <Setter TargetName='mark' Property='Visibility' Value='Visible'/>
            </Trigger>
            <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.45'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style x:Key='Switch' TargetType='CheckBox'>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Foreground' Value='{Ink}'/>
    <Setter Property='FontSize' Value='13.5'/>
    <Setter Property='VerticalAlignment' Value='Center'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='CheckBox'>
          <Grid Background='Transparent'>
            <Grid.ColumnDefinitions><ColumnDefinition Width='*'/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions>
            <ContentPresenter VerticalAlignment='Center' Margin='0,0,12,0' RecognizesAccessKey='False'/>
            <Border x:Name='track' Grid.Column='1' Width='42' Height='24' CornerRadius='12' Background='{Track}' VerticalAlignment='Center'>
              <Border x:Name='thumb' Width='20' Height='20' CornerRadius='10' Background='#FFFFFF' HorizontalAlignment='Left' Margin='2,0,0,0'/>
            </Border>
          </Grid>
          <ControlTemplate.Triggers>
            <Trigger Property='IsChecked' Value='True'>
              <Setter TargetName='track' Property='Background' Value='{Accent}'/>
              <Setter TargetName='thumb' Property='HorizontalAlignment' Value='Right'/>
              <Setter TargetName='thumb' Property='Margin' Value='0,0,2,0'/>
            </Trigger>
            <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.45'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style x:Key='ScrollThumb' TargetType='Thumb'>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Thumb'><Border CornerRadius='4' Background='{LineStrong}'/></ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <Style x:Key='ScrollPage' TargetType='RepeatButton'>
    <Setter Property='Focusable' Value='False'/>
    <Setter Property='IsTabStop' Value='False'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <Style TargetType='ScrollBar'>
    <Setter Property='Width' Value='10'/>
    <Setter Property='MinWidth' Value='10'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ScrollBar'>
          <Grid Background='Transparent'>
            <Track x:Name='PART_Track' IsDirectionReversed='True' Margin='2,3'>
              <Track.DecreaseRepeatButton><RepeatButton Style='{StaticResource ScrollPage}' Command='ScrollBar.PageUpCommand'/></Track.DecreaseRepeatButton>
              <Track.IncreaseRepeatButton><RepeatButton Style='{StaticResource ScrollPage}' Command='ScrollBar.PageDownCommand'/></Track.IncreaseRepeatButton>
              <Track.Thumb><Thumb Style='{StaticResource ScrollThumb}'/></Track.Thumb>
            </Track>
          </Grid>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
    <Style.Triggers>
      <Trigger Property='Orientation' Value='Horizontal'>
        <Setter Property='Width' Value='Auto'/>
        <Setter Property='MinWidth' Value='0'/>
        <Setter Property='Height' Value='10'/>
        <Setter Property='Template'>
          <Setter.Value>
            <ControlTemplate TargetType='ScrollBar'>
              <Grid Background='Transparent'>
                <Track x:Name='PART_Track' Margin='3,2'>
                  <Track.DecreaseRepeatButton><RepeatButton Style='{StaticResource ScrollPage}' Command='ScrollBar.PageLeftCommand'/></Track.DecreaseRepeatButton>
                  <Track.IncreaseRepeatButton><RepeatButton Style='{StaticResource ScrollPage}' Command='ScrollBar.PageRightCommand'/></Track.IncreaseRepeatButton>
                  <Track.Thumb><Thumb Style='{StaticResource ScrollThumb}'/></Track.Thumb>
                </Track>
              </Grid>
            </ControlTemplate>
          </Setter.Value>
        </Setter>
      </Trigger>
    </Style.Triggers>
  </Style>

  <Style TargetType='ToolTip'>
    <Setter Property='Foreground' Value='{Ink}'/>
    <Setter Property='Background' Value='{Paper}'/>
    <Setter Property='BorderBrush' Value='{LineStrong}'/>
    <Setter Property='FontSize' Value='12.5'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ToolTip'>
          <Border Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='10' Padding='10,7'>
            <ContentPresenter/>
          </Border>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
</ResourceDictionary>";
    }
}
