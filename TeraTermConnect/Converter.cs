using System.Globalization;
using System.Windows.Data;

namespace TeraTermConnect;

internal class ParseIntConverter : IValueConverter
{
  public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is int intValue ? intValue.ToString() : "";
  public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => value is string stringValue ? int.Parse(stringValue) : 0;
}
