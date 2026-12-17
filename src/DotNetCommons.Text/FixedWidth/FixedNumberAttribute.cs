using System.Globalization;

namespace DotNetCommons.Text.FixedWidth;

public class FixedNumberAttribute : FixedWidthAttribute
{
    public int Decimals { get; set; }
    public int Scale { get; set; }

    public FixedNumberAttribute(int start, int length) : base(start, length)
    {
        Pad = '0';
    }

    public override string FormatValue(object? value, CultureInfo culture)
    {
        value ??= DefaultValue;
        if (value == null)
            return PadValue("", Alignment.Right);

        var format = "F" + Decimals;
        var result = value is decimal or sbyte or byte or short or ushort or int or uint or long or ulong
            ? ScaleDecimal(Convert.ToDecimal(value, culture), Scale).ToString(format, culture)
            : (Convert.ToDouble(value, culture) * Math.Pow(10, Scale)).ToString(format, culture);
        return PadValue(result, Alignment.Right);
    }

    public override object? Parse(string data, CultureInfo culture) =>
        ParseNumber(data, culture, exact: false, zeroIsValue: false);

    internal object? ParseNumber(string data, CultureInfo culture, Type valueType) =>
        ParseNumber(data, culture, exact: Type.GetTypeCode(valueType) is
            TypeCode.Decimal or TypeCode.SByte or TypeCode.Byte or TypeCode.Int16 or TypeCode.UInt16 or
            TypeCode.Int32 or TypeCode.UInt32 or TypeCode.Int64 or TypeCode.UInt64, zeroIsValue: true);

    private object? ParseNumber(string data, CultureInfo culture, bool exact, bool zeroIsValue)
    {
        var trimmed = TrimValue(data, Alignment.Right);
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            if (!zeroIsValue || Pad != '0' || data.AsSpan().Trim().IsEmpty)
                return null;
            trimmed = "0";
        }

        if (exact)
            return ScaleDecimal(decimal.Parse(trimmed, NumberStyles.Any, culture), -(long)Scale);

        return double.Parse(trimmed, NumberStyles.Any, culture) / Math.Pow(10, Scale);
    }

    private static decimal ScaleDecimal(decimal number, long scale)
    {
        while (scale > 0 && number != 0)
        {
            number *= 10;
            scale--;
        }

        // Divide once at ordinary scales so intermediate rounded values do not affect the result.
        while (scale < -28 && number != 0)
        {
            number /= 1e28m;
            scale += 28;
        }

        if (number == 0 || scale == 0)
            return number;

        var divisor = 1m;
        for (var i = 0; i > scale; i--)
            divisor *= 10;
        return number / divisor;
    }
}
