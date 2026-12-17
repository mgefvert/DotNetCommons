namespace DotNetCommons.Text;

using System.Globalization;

/// <summary>
/// Provides a comparer for sorting strings using natural sorting logic,
/// which considers numerical values within strings in addition to their lexicographical order.
/// </summary>
public class NaturalSortComparer : IComparer<string>
{
    private readonly bool _caseSensitive;

    public NaturalSortComparer(bool caseSensitive)
    {
        _caseSensitive = caseSensitive;
    }

    /// <summary>
    /// Compares two strings using natural sorting logic with optional case sensitivity.
    /// </summary>
    public int Compare(string? a, string? b)
    {
        if (ReferenceEquals(a, b)) return 0;
        if (a == null) return -1;
        if (b == null) return 1;

        int ia = 0,
            ib = 0,
            na = a.Length,
            nb = b.Length;

        while (ia < na && ib < nb)
        {
            var aIsDigit = DigitAt(a, ia) >= 0;
            var bIsDigit = DigitAt(b, ib) >= 0;
            if (aIsDigit && bIsDigit)
            {
                var result = CompareNumbers(a, ref ia, b, ref ib);
                if (result != 0)
                    return result;
            }
            else
            {
                // Use one position in the text ordering for digits from all scripts.
                var ca = aIsDigit ? '0' : _caseSensitive ? a[ia] : char.ToUpper(a[ia]);
                var cb = bIsDigit ? '0' : _caseSensitive ? b[ib] : char.ToUpper(b[ib]);

                if (ca < cb) return -1;
                if (ca > cb) return 1;
                ia++;
                ib++;
            }
        }

        return ia == na && ib == nb ? na.CompareTo(nb) : (na - ia).CompareTo(nb - ib);
    }

    private static int CompareNumbers(string a, ref int ia, string b, ref int ib)
    {
        var (startA, digitsA) = ReadNumber(a, ref ia);
        var (startB, digitsB) = ReadNumber(b, ref ib);
        if (digitsA != digitsB)
            return digitsA.CompareTo(digitsB);

        while (startA < ia)
        {
            var digitA = DigitAt(a, startA);
            var digitB = DigitAt(b, startB);
            if (digitA != digitB)
                return digitA.CompareTo(digitB);

            startA += char.IsHighSurrogate(a[startA]) ? 2 : 1;
            startB += char.IsHighSurrogate(b[startB]) ? 2 : 1;
        }

        return 0;
    }

    private static (int Start, int Digits) ReadNumber(string text, ref int index)
    {
        var start = index;
        var digits = 0;
        while (index < text.Length)
        {
            var digit = DigitAt(text, index);
            if (digit < 0)
                break;

            index += char.IsHighSurrogate(text[index]) ? 2 : 1;
            if (digit == 0 && digits == 0)
                start = index;
            else
                digits++;
        }

        return (start, digits);
    }

    private static int DigitAt(string text, int index)
    {
        var c = text[index];
        return c <= '\x7f'
            ? (char.IsAsciiDigit(c) ? c - '0' : -1)
            : CharUnicodeInfo.GetDecimalDigitValue(text, index);
    }
}
