// 📁 DIPLOM/Converters/NullToVisibilityConverter.cs
using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace DIPLOM.Converters;

/// <summary>
/// Конвертер для преобразования null/пустых значений в Visibility
/// Parameter: "Inverted" — инвертирует логику (null = Visible, не null = Collapsed)
/// </summary>
public class NullToVisibilityConverter : IValueConverter
{
    // 🔹 Singleton instance для использования через {x:Static}
    public static NullToVisibilityConverter Instance { get; } = new NullToVisibilityConverter();

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        // 🔹 Определяем, нужно ли инвертировать результат
        bool invert = parameter is string str &&
                     (str.Equals("Inverted", StringComparison.OrdinalIgnoreCase) ||
                      str.Equals("True", StringComparison.OrdinalIgnoreCase));

        // 🔹 Проверяем, является ли значение "пустым"
        bool isEmpty = IsValueEmpty(value);

        // 🔹 Основная логика: пустое = Collapsed, не пустое = Visible
        bool isVisible = invert ? isEmpty : !isEmpty;

        return isVisible ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>
    /// Проверяет, является ли значение пустым (null, пустая строка, пустая коллекция)
    /// 🔹 БЕЗ явных проверок на nullable-типы (чтобы избежать ошибок XAML)
    /// </summary>
    private static bool IsValueEmpty(object value)
    {
        // 🔹 null всегда считается пустым
        if (value == null) return true;

        // 🔹 Пустые или пробельные строки
        if (value is string str) return string.IsNullOrWhiteSpace(str);

        // 🔹 Пустые коллекции (но не строки)
        if (value is System.Collections.IEnumerable enumerable && value is not string)
        {
            var enumerator = enumerable.GetEnumerator();
            bool hasItems = enumerator.MoveNext();
            if (enumerator is IDisposable disposable) disposable.Dispose();
            return !hasItems;
        }

        // 🔹 🔹 🔹 ИСПРАВЛЕНО: Проверка на "пустые" числовые значения через ToString()
        // Это работает для decimal?, int?, double? без явных проверок типов
        string valueStr = value.ToString();
        if (string.IsNullOrWhiteSpace(valueStr) || valueStr == "0" || valueStr == "0.0" || valueStr == "0.00")
        {
            // 🔹 Но не считаем "0" пустым, если это явно число (чтобы 0 ₽ отображался)
            // Проверяем, является ли исходное значение числовым типом
            if (value is IConvertible && value is not bool)
            {
                // 🔹 Для числовых типов: только null считаем пустым, 0 — не пустой
                return false;
            }
        }

        // 🔹 Для всех остальных типов: не пусто
        return false;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}