using System.Globalization;
using System.Windows.Data;
using TF2Studio.Core.Enums;

namespace TF2Studio.App.Converters;

public sealed class ProjectTypeToDisplayConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value switch
        {
            ProjectType.Hud => "HUD",
            ProjectType.Model => "Modelo",
            _ => "Proyecto"
        };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

