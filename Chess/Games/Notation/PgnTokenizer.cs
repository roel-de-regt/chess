using System;
using System.IO;
using System.Text;

namespace Chess.Games.Notation;

internal class PgnTokenizer
{
    private readonly TextReader _reader;
    private PgnToken? _bufferedToken;
    private int _line = 1;
    private int _column = 1;
    private bool _afterCarriageReturn;

    internal PgnTokenizer(TextReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        _reader = reader;
        if (_reader.Peek() == '\uFEFF')
            _reader.Read();
    }

    public PgnToken Peek()
        => _bufferedToken ??= ReadToken();

    public PgnToken Read()
    {
        var token = Peek();
        _bufferedToken = null;
        return token;
    }

    private PgnToken ReadToken()
    {
        while (_reader.Peek() is >= 0 and var next)
        {
            if (char.IsWhiteSpace((char)next))
                ReadChar();
            else if (next == '%' && _column == 1)
                ReadRestOfLine();
            else
                break;
        }

        var line = _line;
        var column = _column;
        var first = ReadChar();

        return first switch
        {
            -1 => new(PgnTokenType.EndOfInput, null, line, column),
            '[' => new(PgnTokenType.OpenBracket, null, line, column),
            ']' => new(PgnTokenType.CloseBracket, null, line, column),
            '(' => new(PgnTokenType.OpenVariation, null, line, column),
            ')' => new(PgnTokenType.CloseVariation, null, line, column),
            '<' => new(PgnTokenType.OpenAngleBracket, null, line, column),
            '>' => new(PgnTokenType.CloseAngleBracket, null, line, column),
            '.' => new(PgnTokenType.Period, null, line, column),
            '*' => new(PgnTokenType.Result, "*", line, column),
            '"' => new(PgnTokenType.String, ReadString(line, column), line, column),
            '{' => new(PgnTokenType.Comment, ReadBraceComment(line, column), line, column),
            ';' => new(PgnTokenType.Comment, ReadRestOfLine(), line, column),
            '$' => new(PgnTokenType.Annotation, ReadNumericAnnotation(line, column), line, column),
            '!' or '?' => new(PgnTokenType.Annotation, ReadSuffixAnnotation(first), line, column),
            _ when IsLetterOrDigit(first) => ReadSymbol(first, line, column),
            _ => throw InvalidToken($"Unexpected character '{(char)first}'", line, column)
        };
    }

    private string ReadString(int line, int column)
    {
        var value = new StringBuilder();
        while (true)
        {
            var next = ReadChar();
            switch (next)
            {
                case '"':
                    return value.ToString();
                case -1 or '\r' or '\n':
                    throw InvalidToken("Unterminated string", line, column);
                case '\\':
                    next = ReadChar();
                    if (next is not ('"' or '\\'))
                        throw InvalidToken("Invalid string escape", line, column);
                    break;
            }

            value.Append((char)next);
        }
    }

    private string ReadBraceComment(int line, int column)
    {
        var value = new StringBuilder();
        while (ReadChar() is >= 0 and var next)
        {
            if (next == '}')
                return value.ToString();
            value.Append((char)next);
        }

        throw InvalidToken("Unterminated brace comment", line, column);
    }

    private string ReadRestOfLine()
    {
        var value = new StringBuilder();
        while (_reader.Peek() is >= 0 and not ('\r' or '\n'))
            value.Append((char)ReadChar());

        return value.ToString();
    }

    private string ReadNumericAnnotation(int line, int column)
    {
        if (!IsDigit(_reader.Peek()))
            throw InvalidToken("Expected digits after '$'", line, column);

        var value = new StringBuilder("$");
        while (IsDigit(_reader.Peek()))
            value.Append((char)ReadChar());

        return value.ToString();
    }

    private string ReadSuffixAnnotation(int first)
    {
        var value = ((char)first).ToString();
        if (_reader.Peek() is '!' or '?')
            value += (char)ReadChar();

        return value;
    }

    private PgnToken ReadSymbol(int first, int line, int column)
    {
        var value = new StringBuilder().Append((char)first);
        var allDigits = IsDigit(first);
        var hasSlash = false;
        while (_reader.Peek() is var next &&
               (IsLetterOrDigit(next) || next is '_' or '+' or '#' or '=' or ':' or '-' or '/'))
        {
            value.Append((char)ReadChar());
            allDigits &= IsDigit(next);
            hasSlash |= next == '/';
        }

        var symbol = value.ToString();
        if (symbol is "1-0" or "0-1" or "1/2-1/2")
            return new(PgnTokenType.Result, symbol, line, column);

        if (hasSlash)
            throw InvalidToken($"Invalid symbol '{symbol}'", line, column);

        return new(allDigits ? PgnTokenType.Integer : PgnTokenType.Symbol, symbol, line, column);
    }

    private int ReadChar()
    {
        var next = _reader.Read();
        if (next < 0)
            return next;

        if (next == '\r' || (next == '\n' && !_afterCarriageReturn))
        {
            _line++;
            _column = 1;
        }
        else if (next != '\n')
        {
            _column++;
        }

        _afterCarriageReturn = next == '\r';
        return next;
    }

    private static bool IsDigit(int c) => c is >= '0' and <= '9';

    private static bool IsLetterOrDigit(int c)
        => IsDigit(c) || c is >= 'A' and <= 'Z' or >= 'a' and <= 'z';

    private static FormatException InvalidToken(string message, int line, int column)
        => new($"{message} at line {line}, column {column}.");
}
