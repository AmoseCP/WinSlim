using System.Globalization;
using System.Windows.Data;
using WinSlim.Core.Utils;

namespace WinSlim.App.Converters;

public sealed class BytesToStringConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is long bytes ? ByteFormatter.Format(bytes) : "";

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
