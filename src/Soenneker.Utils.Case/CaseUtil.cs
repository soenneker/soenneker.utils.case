using Soenneker.Extensions.Char;
using System;
using System.Buffers;
using System.Globalization;
using System.Runtime.CompilerServices;
using Soenneker.Utils.Case.Dtos;
using Soenneker.Utils.Case.Enums;

namespace Soenneker.Utils.Case;

/// <summary>
/// High performance case transformation utility methods
/// </summary>
public static partial class CaseUtil
{
    // A separator can be inserted at most once between two adjacent input characters.
    private const int _singleWordThreshold = 64;
    private const int _singlePassLimit = 256;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsTokenChar(char c)
    {
        return c.IsLetterFast() || c.IsDigitFast();
    }

    private static bool TryReadToken(ReadOnlySpan<char> input, ref int index, out Token token)
    {
        int len = input.Length;

        while (index < len)
        {
            char c = input[index];

            if (IsTokenChar(c))
                break;

            index++;
        }

        if (index >= len)
        {
            token = default;
            return false;
        }

        int start = index;
        char first = input[index];

        // Keep common version markers together: v2, v10, V3.
        // Other letter/digit boundaries still split (e.g., X + 509).
        if ((first is 'v' or 'V') && start + 1 < len && input[start + 1].IsDigitFast())
        {
            index += 2;
            while (index < len && input[index].IsDigitFast())
            {
                index++;
            }

            token = new Token(start, index - start, TokenKind.Word);
            return true;
        }

        if (first.IsDigitFast())
        {
            index++;
            while (index < len && input[index].IsDigitFast())
            {
                index++;
            }

            token = new Token(start, index - start, TokenKind.Number);
            return true;
        }

        if (first.IsUpperFast())
        {
            index++;

            while (index < len && input[index].IsUpperFast())
            {
                index++;
            }

            int upperRunLength = index - start;

            if (upperRunLength > 1 && index < len && input[index].IsLowerFast())
            {
                index--;
                token = new Token(start, index - start, TokenKind.Acronym);
                return true;
            }

            if (upperRunLength > 1)
            {
                token = new Token(start, upperRunLength, TokenKind.Acronym);
                return true;
            }

            while (index < len && input[index].IsLowerFast())
            {
                index++;
            }

            token = new Token(start, index - start, TokenKind.Word);
            return true;
        }

        index++;
        while (index < len && input[index].IsLowerFast())
        {
            index++;
        }

        token = new Token(start, index - start, TokenKind.Word);
        return true;
    }

    private static void ComputeTokenStats(ReadOnlySpan<char> input, out int tokenCount, out int charCount)
    {
        tokenCount = 0;
        charCount = 0;

        var idx = 0;
        while (TryReadToken(input, ref idx, out Token token))
        {
            tokenCount++;
            charCount += token.Length;
        }
    }

    private static string? TryConvertSingleWord(ReadOnlySpan<char> input, bool capitalize, string? original = null)
    {
        if (!input.ContainsAnyExceptInRange('a', 'z'))
        {
            if (!capitalize)
                return input.ToString();

            return string.Create(input.Length, input, static (dest, source) =>
            {
                dest[0] = source[0].ToAsciiUpper();
                source[1..].CopyTo(dest[1..]);
            });
        }

        if (input.ContainsAnyExceptInRange('A', 'Z'))
            return null;

        return capitalize ? original ?? input.ToString() : string.Create(input.Length, input, static (dest, source) =>
            System.Text.Ascii.ToLower(source, dest, out _));
    }

    private static string WriteSeparatedLower(ReadOnlySpan<char> input, char separator)
    {
        if (input.Length >= 16 && !input.ContainsAnyExceptInRange('a', 'z'))
            return input.ToString();

        if (input.Length >= _singleWordThreshold && !input.ContainsAnyExceptInRange('A', 'Z'))
            return string.Create(input.Length, input, static (dest, source) => System.Text.Ascii.ToLower(source, dest, out _));

        if (input.Length <= _singlePassLimit)
        {
            Span<char> buffer = stackalloc char[input.Length * 2];
            int written = FillSeparatedLower(buffer, input, separator);
            return new string(buffer[..written]);
        }

        ComputeTokenStats(input, out int tokenCount, out int charCount);
        if (tokenCount == 0)
            return string.Empty;

        int outputLength = charCount + tokenCount - 1;
        var state = new SeparatedState(input, separator);

        return string.Create(outputLength, state, static (dest, st) =>
            FillSeparatedLower(dest, st.Source, st.Separator));
    }

    private static int FillSeparatedLower(Span<char> dest, ReadOnlySpan<char> src, char separator)
    {
        var di = 0;
        var idx = 0;
        var wroteToken = false;

        while (TryReadToken(src, ref idx, out Token token))
        {
            if (wroteToken)
                dest[di++] = separator;

            int end = token.Start + token.Length;
            for (int i = token.Start; i < end; i++)
            {
                dest[di++] = src[i].ToAsciiLower();
            }

            wroteToken = true;
        }

        return di;
    }

    private static string WriteSeparatedUpper(ReadOnlySpan<char> input, char separator)
    {
        if (input.Length >= _singleWordThreshold)
        {
            if (!input.ContainsAnyExceptInRange('A', 'Z'))
                return input.ToString();

            if (!input.ContainsAnyExceptInRange('a', 'z'))
                return string.Create(input.Length, input, static (dest, source) => System.Text.Ascii.ToUpper(source, dest, out _));
        }

        if (input.Length <= _singlePassLimit)
        {
            Span<char> buffer = stackalloc char[input.Length * 2];
            int written = FillSeparatedUpper(buffer, input, separator);
            return new string(buffer[..written]);
        }

        ComputeTokenStats(input, out int tokenCount, out int charCount);
        if (tokenCount == 0)
            return string.Empty;

        int outputLength = charCount + tokenCount - 1;
        var state = new SeparatedState(input, separator);

        return string.Create(outputLength, state, static (dest, st) =>
            FillSeparatedUpper(dest, st.Source, st.Separator));
    }

    private static int FillSeparatedUpper(Span<char> dest, ReadOnlySpan<char> src, char separator)
    {
        var di = 0;
        var idx = 0;
        var wroteToken = false;

        while (TryReadToken(src, ref idx, out Token token))
        {
            if (wroteToken)
                dest[di++] = separator;

            int end = token.Start + token.Length;
            for (int i = token.Start; i < end; i++)
            {
                dest[di++] = src[i].ToAsciiUpper();
            }

            wroteToken = true;
        }

        return di;
    }

    private static int CountLettersAndDigits(ReadOnlySpan<char> input)
    {
        int count = 0;
        foreach (char c in input)
        {
            if (char.IsLetterOrDigit(c))
                count++;
        }

        return count;
    }

    private static readonly SearchValues<char> _asciiLettersAndDigits =
        SearchValues.Create("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789");

    private static string? TryFlattenAscii(ReadOnlySpan<char> input)
    {
        if (!input.ContainsAnyExceptInRange('a', 'z'))
            return input.ToString();

        if (input.ContainsAnyExcept(_asciiLettersAndDigits))
            return null;

        return string.Create(input.Length, input, static (dest, source) => System.Text.Ascii.ToLower(source, dest, out _));
    }

    private static string WriteFlatLower(ReadOnlySpan<char> input)
    {
        if (input.Length >= _singleWordThreshold && TryFlattenAscii(input) is { } word)
            return word;

        if (input.Length <= _singlePassLimit)
        {
            Span<char> buffer = stackalloc char[input.Length];
            int written = FillFlatLower(buffer, input);
            return new string(buffer[..written]);
        }

        int charCount = CountLettersAndDigits(input);
        if (charCount == 0)
            return string.Empty;

        return string.Create(charCount, input, static (dest, source) =>
            FillFlatLower(dest, source));
    }

    private static int FillFlatLower(Span<char> dest, ReadOnlySpan<char> src)
    {
        int di = 0;
        foreach (char c in src)
        {
            if (char.IsLetterOrDigit(c))
                dest[di++] = c.ToAsciiLower();
        }

        return di;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string WriteKebabLower(ReadOnlySpan<char> input)
    {
        return WriteSeparatedLower(input, '-');
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string WriteSnakeLower(ReadOnlySpan<char> input)
    {
        return WriteSeparatedLower(input, '_');
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string WriteUpperSnake(ReadOnlySpan<char> input)
    {
        return WriteSeparatedUpper(input, '_');
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string WriteDotLower(ReadOnlySpan<char> input)
    {
        return WriteSeparatedLower(input, '.');
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string WritePathLower(ReadOnlySpan<char> input)
    {
        return WriteSeparatedLower(input, '/');
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string WriteSpaceLower(ReadOnlySpan<char> input)
    {
        return WriteSeparatedLower(input, ' ');
    }

    private static string WriteTitle(ReadOnlySpan<char> input, CultureInfo culture, string? original = null)
    {
        if (input.Length >= _singleWordThreshold && TryConvertSingleWord(input, capitalize: true, original) is { } word)
            return word;

        if (input.Length <= _singlePassLimit)
        {
            Span<char> buffer = stackalloc char[input.Length * 2];
            int written = FillTitle(buffer, input, culture);
            ReadOnlySpan<char> result = buffer[..written];
            return original is not null && result.SequenceEqual(input) ? original : new string(result);
        }

        // Avoid a second tokenization pass for medium titles. Bound the rental and
        // retain exact sizing for larger inputs.
        if (input.Length <= 16_384)
            return WritePooledTitle(input, culture, original);

        ComputeTokenStats(input, out int tokenCount, out int charCount);
        if (tokenCount == 0)
            return string.Empty;

        int outputLength = charCount + tokenCount - 1;

        var state = new TitleState(input, culture);

        return string.Create(outputLength, state, static (dest, st) =>
            FillTitle(dest, st.Source, st.Culture));
    }

    private static string WritePooledTitle(ReadOnlySpan<char> input, CultureInfo culture, string? original)
    {
        char[] buffer = ArrayPool<char>.Shared.Rent(input.Length * 2);
        try
        {
            int written = FillTitle(buffer, input, culture);
            ReadOnlySpan<char> result = buffer.AsSpan(0, written);
            return original is not null && result.SequenceEqual(input) ? original : new string(result);
        }
        finally
        {
            buffer.AsSpan(0, input.Length * 2).Clear();
            ArrayPool<char>.Shared.Return(buffer);
        }
    }

    private static int FillTitle(Span<char> dest, ReadOnlySpan<char> src, CultureInfo ci)
    {
        var di = 0;
        var idx = 0;
        var wroteToken = false;

        while (TryReadToken(src, ref idx, out Token token))
        {
            if (wroteToken)
                dest[di++] = ' ';

            int end = token.Start + token.Length;

            if (token.Kind == TokenKind.Acronym)
            {
                for (int i = token.Start; i < end; i++)
                {
                    char c = src[i];
                    dest[di++] = c <= 127 ? c.ToAsciiUpper() : char.ToUpper(c, ci);
                }
            }
            else if (token.Kind == TokenKind.Number)
            {
                for (int i = token.Start; i < end; i++)
                {
                    dest[di++] = src[i];
                }
            }
            else
            {
                char first = src[token.Start];
                dest[di++] = first <= 127 ? first.ToAsciiUpper() : char.ToUpper(first, ci);

                for (int i = token.Start + 1; i < end; i++)
                {
                    char c = src[i];
                    // The rest of a word contains lowercase letters or version digits.
                    dest[di++] = c <= 127 ? c : char.ToLower(c, ci);
                }
            }

            wroteToken = true;
        }

        return di;
    }

    private static string WritePascal(ReadOnlySpan<char> input)
    {
        if (input.Length >= _singleWordThreshold && TryConvertSingleWord(input, capitalize: true) is { } word)
            return word;

        if (input.Length <= _singlePassLimit)
        {
            Span<char> buffer = stackalloc char[input.Length];
            int written = FillPascal(buffer, input);
            return new string(buffer[..written]);
        }

        int charCount = CountLettersAndDigits(input);
        if (charCount == 0)
            return string.Empty;

        return string.Create(charCount, input, static (dest, source) =>
            FillPascal(dest, source));
    }

    private static int FillPascal(Span<char> dest, ReadOnlySpan<char> src)
    {
        int di = 0;
        bool capitalize = true;
        foreach (char c in src)
        {
            if (c.IsLetterFast())
            {
                // Uppercase boundaries are already capitalized, including acronyms.
                dest[di++] = capitalize ? c.ToAsciiUpper() : c;
                capitalize = false;
            }
            else
            {
                if (c.IsDigitFast())
                    dest[di++] = c;

                capitalize = true;
            }
        }

        return di;
    }

    private static string WriteCamel(ReadOnlySpan<char> input)
    {
        if (input.Length >= _singleWordThreshold && TryConvertSingleWord(input, capitalize: false) is { } word)
            return word;

        if (input.Length <= _singlePassLimit)
        {
            Span<char> buffer = stackalloc char[input.Length];
            int written = FillCamel(buffer, input);
            return new string(buffer[..written]);
        }

        int charCount = CountLettersAndDigits(input);
        if (charCount == 0)
            return string.Empty;

        return string.Create(charCount, input, static (dest, source) =>
            FillCamel(dest, source));
    }

    private static int FillCamel(Span<char> dest, ReadOnlySpan<char> src)
    {
        var di = 0;
        var idx = 0;
        var tokenIndex = 0;

        while (TryReadToken(src, ref idx, out Token token))
        {
            int end = token.Start + token.Length;

            if (tokenIndex == 0)
            {
                for (int i = token.Start; i < end; i++)
                {
                    dest[di++] = src[i].ToAsciiLower();
                }
            }
            else if (token.Kind == TokenKind.Number)
            {
                for (int i = token.Start; i < end; i++)
                {
                    dest[di++] = src[i];
                }
            }
            else
            {
                dest[di++] = src[token.Start].ToAsciiUpper();

                for (int i = token.Start + 1; i < end; i++)
                {
                    dest[di++] = src[i].ToAsciiLower();
                }
            }

            tokenIndex++;
        }

        return di;
    }

    private static string WriteTrain(ReadOnlySpan<char> input)
    {
        if (input.Length >= _singleWordThreshold && TryConvertSingleWord(input, capitalize: true) is { } word)
            return word;

        if (input.Length <= _singlePassLimit)
        {
            Span<char> buffer = stackalloc char[input.Length * 2];
            int written = FillTrain(buffer, input);
            return new string(buffer[..written]);
        }

        ComputeTokenStats(input, out int tokenCount, out int charCount);
        if (tokenCount == 0)
            return string.Empty;

        int outputLength = charCount + tokenCount - 1;

        return string.Create(outputLength, input, static (dest, source) =>
            FillTrain(dest, source));
    }

    private static int FillTrain(Span<char> dest, ReadOnlySpan<char> src)
    {
        var di = 0;
        var idx = 0;
        var wroteToken = false;

        while (TryReadToken(src, ref idx, out Token token))
        {
            if (wroteToken)
                dest[di++] = '-';

            int end = token.Start + token.Length;

            if (token.Kind == TokenKind.Acronym)
            {
                for (int i = token.Start; i < end; i++)
                {
                    dest[di++] = src[i].ToAsciiUpper();
                }
            }
            else if (token.Kind == TokenKind.Number)
            {
                for (int i = token.Start; i < end; i++)
                {
                    dest[di++] = src[i];
                }
            }
            else
            {
                dest[di++] = src[token.Start].ToAsciiUpper();

                for (int i = token.Start + 1; i < end; i++)
                {
                    dest[di++] = src[i].ToAsciiLower();
                }
            }

            wroteToken = true;
        }

        return di;
    }

}
