using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace KR2Launcher.Views
{
    /// true → green "ok" brush, false → red.
    public sealed class OkBrushConverter : IValueConverter
    {
        static readonly Brush Ok = Freeze(Color.FromRgb(0x6F, 0xD4, 0x9A));
        static readonly Brush Bad = Freeze(Color.FromRgb(0xE0, 0x26, 0x2B));
        static Brush Freeze(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
        public object Convert(object value, Type t, object p, CultureInfo c) { return value is bool b && b ? Ok : Bad; }
        public object ConvertBack(object value, Type t, object p, CultureInfo c) { throw new NotSupportedException(); }
    }

    public sealed class BoolToVisibility : IValueConverter
    {
        public bool Invert { get; set; }
        public object Convert(object value, Type t, object p, CultureInfo c)
        {
            bool v = value is bool b && b;
            return v ^ Invert ? Visibility.Visible : Visibility.Collapsed;
        }
        public object ConvertBack(object value, Type t, object p, CultureInfo c) { throw new NotSupportedException(); }
    }

    /// Two values equal → the string "True" (for Tag triggers), else "False".
    public sealed class EqualsConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type t, object p, CultureInfo c)
        {
            return values.Length == 2 && ReferenceEquals(values[0], values[1]) ? "True" : "False";
        }
        public object[] ConvertBack(object value, Type[] t, object p, CultureInfo c) { throw new NotSupportedException(); }
    }

    /// Empty/null string → Collapsed.
    public sealed class TextToVisibility : IValueConverter
    {
        public object Convert(object value, Type t, object p, CultureInfo c)
        {
            return string.IsNullOrEmpty(value as string) ? Visibility.Collapsed : Visibility.Visible;
        }
        public object ConvertBack(object value, Type t, object p, CultureInfo c) { throw new NotSupportedException(); }
    }
}
