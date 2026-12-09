using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FeatherClean.Core;

namespace FeatherClean.Ui
{
    /// <summary>
    /// 토스페이스 그림(res/emoji)·깃털이(res/mascot). WPF는 컬러 이모지 글꼴을 흑백으로 그려서 PNG로 미리 그려 넣음.
    /// 처음 쓸 때 한 번만 읽고 얼려서 다시 씀
    /// </summary>
    public static class Emo
    {
        private static readonly Dictionary<string, ImageSource> Cache = new Dictionary<string, ImageSource>();

        public static ImageSource Src(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            lock (Cache)
            {
                ImageSource hit;
                if (Cache.TryGetValue(name, out hit)) return hit;
                ImageSource src = null;
                try
                {
                    var folder = name.StartsWith("m-") ? "mascot" : "emoji";
                    var file = name.StartsWith("m-") ? name.Substring(2) : name;
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.UriSource = new Uri("pack://application:,,,/FeatherClean;component/res/" + folder + "/" + file + ".png", UriKind.Absolute);
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.EndInit();
                    bmp.Freeze();
                    src = bmp;
                }
                catch (Exception ex) { Log.Write("그림 " + name + ": " + ex.Message); }
                Cache[name] = src;
                return src;
            }
        }

        public static FrameworkElement Img(string name, double size, string tip = null)
        {
            var src = Src(name);
            if (src == null) return new Border { Width = size, Height = size, ToolTip = tip };
            var img = new Image { Source = src, Width = size, Height = size, Stretch = Stretch.Uniform, ToolTip = tip, VerticalAlignment = VerticalAlignment.Center, SnapsToDevicePixels = true };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            return img;
        }

        /// <summary>윈도 기본 단색 아이콘 글자 (Segoe Fluent/MDL2) — 작은 도구 단추용</summary>
        public static TextBlock Glyph(string ch, double size, Brush fg = null)
        {
            return new TextBlock { Text = ch, FontFamily = Theme.Icons, FontSize = size, Foreground = fg ?? Theme.B(Theme.Sub), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        }

        public const string GSearch = "", GRefresh = "", GFolder = "", GChevronDown = "", GChevronRight = "",
            GClose = "", GBack = "", GGlobe = "", GMore = "", GShield = "", GUp = "";
    }

    /// <summary>프로그램 아이콘 (실행 파일·DisplayIcon에서 뽑아 비동기로 채움)</summary>
    public static class AppIcons
    {
        private static readonly Dictionary<string, ImageSource> Cache = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, List<Grid>> Pending = new Dictionary<string, List<Grid>>(StringComparer.OrdinalIgnoreCase);

        public static FrameworkElement For(string iconSpec, double size, string fallbackEmoji)
        {
            var holder = new Grid { Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center };
            var fallback = Emo.Img(fallbackEmoji, size * 0.86);
            fallback.HorizontalAlignment = HorizontalAlignment.Center;
            holder.Children.Add(fallback);
            if (string.IsNullOrWhiteSpace(iconSpec) || !Env.IsWindows) return holder;
            ImageSource hit;
            lock (Cache)
            {
                if (Cache.TryGetValue(iconSpec, out hit))
                {
                    if (hit != null) { holder.Children.Clear(); holder.Children.Add(MakeImage(hit, size)); }
                    return holder; // 못 읽은 아이콘은 다시 읽지 않음
                }
                List<Grid> wait;
                if (Pending.TryGetValue(iconSpec, out wait)) { wait.Add(holder); return holder; } // 읽는 중 — 끝나면 함께 채움
                Pending[iconSpec] = new List<Grid> { holder };
            }
            var disp = holder.Dispatcher;
            Task.Run(() =>
            {
                var src = Load(iconSpec);
                List<Grid> holders;
                lock (Cache)
                {
                    Cache[iconSpec] = src;
                    if (!Pending.TryGetValue(iconSpec, out holders)) holders = new List<Grid>();
                    Pending.Remove(iconSpec);
                }
                if (src == null) return;
                disp.BeginInvoke(new Action(() =>
                {
                    foreach (var h in holders) { h.Children.Clear(); h.Children.Add(MakeImage(src, h.Width)); }
                }));
            });
            return holder;
        }

        private static Image MakeImage(ImageSource s, double size)
        {
            var img = new Image { Source = s, Width = size, Height = size, Stretch = Stretch.Uniform };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            return img;
        }

        private static ImageSource Load(string spec)
        {
            try
            {
                var s = AppPaths.Expand(spec);
                int index = 0;
                int comma = s.LastIndexOf(',');
                if (comma > 2 && !File.Exists(s))
                {
                    int.TryParse(s.Substring(comma + 1).Trim(), out index);
                    s = s.Substring(0, comma).Trim().Trim('"');
                }
                if (!File.Exists(s)) return null;
                var large = new IntPtr[1];
                var small = new IntPtr[1];
                if (Native.ExtractIconEx(s, index, large, small, 1) > 0 && large[0] != IntPtr.Zero)
                {
                    try { return Freeze(Imaging.CreateBitmapSourceFromHIcon(large[0], Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions())); }
                    finally { Native.DestroyIcon(large[0]); if (small[0] != IntPtr.Zero) Native.DestroyIcon(small[0]); }
                }
                var info = new Native.SHFILEINFO();
                Native.SHGetFileInfo(s, 0, ref info, (uint)System.Runtime.InteropServices.Marshal.SizeOf(info), Native.SHGFI_ICON | Native.SHGFI_LARGEICON);
                if (info.hIcon != IntPtr.Zero)
                {
                    try { return Freeze(Imaging.CreateBitmapSourceFromHIcon(info.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions())); }
                    finally { Native.DestroyIcon(info.hIcon); }
                }
            }
            catch { }
            return null;
        }

        private static ImageSource Freeze(BitmapSource b) { b.Freeze(); return b; }
    }
}
