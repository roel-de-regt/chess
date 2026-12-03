namespace Chess.Games.Notation;

public enum PgnTokenType
{
    EndOfInput,
    OpenBracket,
    CloseBracket,
    OpenVariation,
    CloseVariation,
    Symbol,
    String,
    Integer,
    Period,
    Comment,
    Annotation,
    Result,
    OpenAngleBracket,
    CloseAngleBracket
}

internal readonly struct PgnToken
{
    public readonly PgnTokenType Type;
    public readonly string? Value;
    public readonly int Line;
    public readonly int Column;

    public PgnToken(PgnTokenType type, string? value, int line, int column)
    {
        Type = type;
        Value = value;
        Line = line;
        Column = column;
    }
}
