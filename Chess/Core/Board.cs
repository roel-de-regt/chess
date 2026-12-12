using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Contracts;
using System.Numerics;
using System.Runtime.CompilerServices;
using Chess.Extensions;

namespace Chess.Core;

public struct Board : IEquatable<Board>
{
    private const int BitBoardStorageLength = 12;
    
    private ulong _white;
    private ulong _black;
    private BitBoardStorage _bitboards;

    public readonly bool Equals(Board other)
    {
        ReadOnlySpan<ulong> pieces = _bitboards;
        return pieces.SequenceEqual(other._bitboards);
    }

    public readonly override bool Equals(object? obj)
        => obj is Board other && Equals(other);

    public readonly override int GetHashCode()
    {
        var hash = new HashCode();
        for (var i = 0; i < BitBoardStorageLength; i++)
            hash.Add(_bitboards[i]);

        return hash.ToHashCode();
    }

    public static bool operator ==(Board left, Board right) => left.Equals(right);

    public static bool operator !=(Board left, Board right) => !left.Equals(right);

    [Pure]
    public Piece GetPiece(Square square)
    {
        var mask = (ulong)square;
        
        // most squares are empty so optimize

        if (((_white | _black) & mask) == 0) return Piece.Empty;

        var index = FindIndex(mask);
        Debug.Assert(index >= 0);

        return ToPiece(index);
    }

    public readonly void CountMaterial(Span<int> counts)
    {
        for (var i = 0; i < BitBoardStorageLength; i++)
            counts[i] = BitOperations.PopCount(_bitboards[i]);
    }
    
    // adds a piece, assuming the square is empty
    
    public void AddPiece(Square square, Piece piece)
    {
        Debug.Assert(piece != Piece.Empty);
        
        var mask = (ulong)square;
        var index = ToIndex(piece);
        
        Debug.Assert(((_white | _black) & mask) == 0);

        _bitboards[index] |= mask;
        GetOccupancyRef(ref this, index) |= mask;
    }
    
    // moves a piece, assuming the square being moved is not empty
    
    public void MovePiece(Square from, Square to)
        => MovePiece(from, to, FindIndex((ulong)from));

    internal void MovePiece(Square from, Square to, Piece piece)
        => MovePiece(from, to, ToIndex(piece));

    private void MovePiece(Square from, Square to, int index)
    {
        var fromMask = (ulong)from;
        var toMask = (ulong)to;

        Debug.Assert(fromMask != toMask);
        
        Debug.Assert(index >= 0);
        Debug.Assert((_bitboards[index] & fromMask) != 0);

        var capturedIndex = FindIndex(toMask);
        if (capturedIndex >= 0)
        {
            _bitboards[capturedIndex] &= ~toMask;
            GetOccupancyRef(ref this, capturedIndex) &= ~toMask;
        }
        
        _bitboards[index] = (_bitboards[index] & ~fromMask) | toMask;
        ref ulong occupancy = ref GetOccupancyRef(ref this, index);
        occupancy = (occupancy & ~fromMask) | toMask;
    }
    
    // removes a piece

    public void RemovePiece(Square square)
    {
        var index = FindIndex((ulong)square);
        if (index < 0) return;

        RemovePiece(square, index);
    }

    internal void RemovePiece(Square square, Piece piece)
        => RemovePiece(square, ToIndex(piece));

    private void RemovePiece(Square square, int index)
    {
        var mask = (ulong)square;
        _bitboards[index] &= ~mask;
        GetOccupancyRef(ref this, index) &= ~mask;
    }
    
    public Piece this[Square square]
    {
        get => GetPiece(square);
        set
        {
            RemovePiece(square);
            if (value != Piece.Empty)
                AddPiece(square, value);
        }
    }

    public readonly ulong WhiteMask => _white;

    public readonly ulong BlackMask => _black;

    [Pure]
    public readonly ulong GetPieceMask(Piece piece) => _bitboards[ToIndex(piece)];
    
    [Pure]
    public Square WhiteKingSquare => (Square)_bitboards[ToIndex(Piece.WhiteKing)];

    [Pure]
    public Square BlackKingSquare => (Square)_bitboards[ToIndex(Piece.BlackKing)];

    [Pure]
    public bool IsWhite(Square square)
        => (_white & (ulong)square) != 0;

    [Pure]
    public bool IsBlack(Square square)
        => (_black & (ulong)square) != 0;
    
    [Pure]
    public bool IsOccupied(Square square)
        => ((_black | _white) & (ulong)square) != 0;

    [Pure]
    public IEnumerable<(Square, Piece)> GetPieces()
    {
        for (var i = 0; i < BitBoardStorageLength; i++)
        {
            var bb = _bitboards[i];
            while (bb != 0ul)
            {
                yield return (GetSquare(bb), ToPiece(i));
                bb &= bb - 1;
            }
        } 
    }
    
    [Pure]
    private int FindIndex(ulong mask)
    {
        if ((_black & mask) != 0)
        {
            for (var i = 0; i < 6; i++)
                if ((_bitboards[i] & mask) != 0)
                    return i;
        }
        else if ((_white & mask) != 0)
        {
            for (var i = 6; i < 12; i++)
                if ((_bitboards[i] & mask) != 0)
                    return i;
        }

        return -1;
    }

    private static ref ulong GetOccupancyRef(ref Board board, int index)
        => ref (index > 5 ? ref board._white : ref board._black);    
      
    [Pure]
    public static Piece ToPiece(int index)
        => (Piece)(index - (index > 5 ? 5 : 6));
    
    [Pure]
    public static int ToIndex(Piece piece)
        => (int)piece + (piece.IsWhite ? 5 : 6);
    
    private static Square GetSquare(ulong bb)
    {
        Debug.Assert(bb != 0ul);
        var index = BitOperations.TrailingZeroCount(bb);
        return new Square(index & 7, index >> 3);
    }
    
    [InlineArray(BitBoardStorageLength)]
    private struct BitBoardStorage
    {
        private ulong _first;
    }
}
