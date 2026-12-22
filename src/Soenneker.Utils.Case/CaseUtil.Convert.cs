using Soenneker.Extensions.Char;
using Soenneker.Extensions.String;
using System;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace Soenneker.Utils.Case;

/// <summary>
/// Represents the case util.
/// </summary>
public static partial class CaseUtil
{
    /// <summary>
    /// Converts any supported input casing to kebab-case.
    /// </summary>
    /// <returns>Converts any supported input casing to kebab-case.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static string ToKebab(ReadOnlySpan<char> input)
    {
        return WriteKebabLower(input);
    }

    /// <summary>
    /// Converts any supported input casing to snake_case.
    /// </summary>
    /// <returns>Converts any supported input casing to snake_case.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static string ToSnake(ReadOnlySpan<char> input)
    {
        return WriteSnakeLower(input);
    }

    /// <summary>
    /// Converts any supported input casing to UPPER_SNAKE_CASE.
    /// </summary>
    /// <returns>Converts any supported input casing to UPPER_SNAKE_CASE.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static string ToUpperSnake(ReadOnlySpan<char> input)
    {
        return WriteUpperSnake(input);
    }

    /// <summary>
    /// Converts any supported input casing to dot.case.
    /// </summary>
    /// <returns>Converts any supported input casing to dot.case.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static string ToDot(ReadOnlySpan<char> input)
    {
        return WriteDotLower(input);
    }

    /// <summary>
    /// Converts any supported input casing to flatcase.
    /// </summary>
    /// <returns>Converts any supported input casing to flatcase.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static string ToFlat(ReadOnlySpan<char> input)
    {
        return WriteFlatLower(input);
    }

    /// <summary>
    /// Converts any supported input casing to path/case.
    /// </summary>
    /// <returns>Converts any supported input casing to path/case.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static string ToPath(ReadOnlySpan<char> input)
    {
        return WritePathLower(input);
    }

    /// <summary>
    /// Converts any supported input casing to space case.
    /// </summary>
    /// <returns>Converts any supported input casing to space case.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static string ToSpace(ReadOnlySpan<char> input)
    {
        return WriteSpaceLower(input);
    }

    /// <summary>
    /// Converts any supported input casing to Train-Case.
    /// </summary>
    /// <returns>Converts any supported input casing to Train-Case.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static string ToTrain(ReadOnlySpan<char> input)
    {
        return WriteTrain(input);
    }

    /// <summary>
    /// Converts any supported input casing to PascalCase.
    /// </summary>
    /// <returns>Converts any supported input casing to PascalCase.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static string ToPascal(ReadOnlySpan<char> input)
    {
        return WritePascal(input);
    }

    /// <summary>
    /// Converts any supported input casing to camelCase.
    /// </summary>
    /// <returns>Converts any supported input casing to camelCase.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static string ToCamel(ReadOnlySpan<char> input)
    {
        return WriteCamel(input);
    }

    /// <summary>
    /// Converts any supported input casing to a title-cased phrase.
    /// </summary>
    /// <returns>Converts any supported input casing to a title-cased phrase.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static string ToTitle(ReadOnlySpan<char> input, CultureInfo? culture = null)
    {
        return WriteTitle(input, culture ?? CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Converts any supported input casing to a title-cased phrase.
    /// </summary>
    /// <returns>Converts any supported input casing to a title-cased phrase.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static string ToTitle(string? value, CultureInfo? culture = null)
    {
        if (value.IsNullOrWhiteSpace())
            return string.Empty;

        return WriteTitle(value.AsSpan(), culture ?? CultureInfo.InvariantCulture, value);
    }

    /// <summary>
    /// Normalizes kebab-case by collapsing dash runs and trimming leading/trailing dashes.
    /// Keeps non-dash chars unchanged.
    /// </summary>
    /// <returns>Normalizes kebab-case by collapsing dash runs and trimming leading/trailing dashes. Keeps non-dash chars unchanged.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static string NormalizeKebab(ReadOnlySpan<char> input)
    {
        input = input.Trim('-');
        if (input.Length == 0)
            return string.Empty;

        int first = input.IndexOf("--");
        if (first < 0)
            return input.ToString();

        if (input.Length <= _singlePassLimit)
        {
            Span<char> buffer = stackalloc char[input.Length];
            input[..first].CopyTo(buffer);
            int written = first + CollapseDashes(input[first..], buffer[first..]);
            return new string(buffer[..written]);
        }

        // One repeated run only needs two copies, even on very long paths.
        ReadOnlySpan<char> suffix = input[(first + 2)..];
        suffix = suffix[suffix.IndexOfAnyExcept('-')..];
        if (suffix.IndexOf("--") < 0)
            return string.Concat(input[..(first + 1)], suffix);

        int length = first;
        bool dash = false;
        foreach (char c in input[first..])
        {
            if (!dash || c != '-')
                length++;

            dash = c == '-';
        }

        return string.Create(length, input, static (dest, src) => CollapseDashes(src, dest));
    }

    private static int CollapseDashes(ReadOnlySpan<char> input, Span<char> destination)
    {
        int written = 0;
        bool dash = false;
        foreach (char c in input)
        {
            // The trimmed input ends in a non-dash, so a skipped dash always has room.
            destination[written] = c;
            if (!dash || c != '-')
                written++;

            dash = c == '-';
        }

        return written;
    }
}
