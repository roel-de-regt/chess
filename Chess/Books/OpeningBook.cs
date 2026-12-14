using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Chess.Core;
using Chess.Games;

namespace Chess.Books;

public sealed class OpeningBook : IDisposable
{
    public readonly record struct Candidate(Move Move, long Weight);

    private PolyglotBook? _book;
    private bool _disposed;
    public string? FilePath { get; private set; }
    public int MaxPly { get; private set; }
    internal bool IsOpen => _book != null;

    public OpeningBook(string? filePath = null, int maxPly = 16) => Configure(filePath, maxPly);

    public void Configure(string? filePath, int maxPly = 16)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        Release();
        FilePath = filePath;
        MaxPly = maxPly;
    }

    public IReadOnlyList<Candidate> GetCandidates(GamePosition node)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (string.IsNullOrWhiteSpace(FilePath) || node.Ply >= MaxPly ||
            node.Game.Tags.Any(tag => tag.Key.Equals("Variant", StringComparison.OrdinalIgnoreCase) &&
                !tag.Value.Equals("Standard", StringComparison.OrdinalIgnoreCase)))
        {
            Release();
            return [];
        }

        try
        {
            _book ??= new PolyglotBook(FilePath);
            var candidates = ReadCandidates(node.Position);
            if (candidates.Count != 0)
                return candidates;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException
            or ArgumentException or NotSupportedException)
        {
            // The configured book is optional, including when opening a saved game.
        }

        Release();
        return [];
    }

    private List<Candidate> ReadCandidates(Position position)
    {
        Dictionary<ushort, Move>? legal = null;
        var weights = new Dictionary<Move, long>();
        foreach (var entry in _book!.Find(PolyglotHash.Compute(position)))
        {
            if (entry.Weight == 0) continue;
            legal ??= MoveGenerator.GetLegalMoves(position).ToDictionary(Encode);
            if (legal.TryGetValue(entry.Move, out var move))
                weights[move] = checked(weights.GetValueOrDefault(move) + entry.Weight);
        }

        return weights.Select(pair => new Candidate(pair.Key, pair.Value)).ToList();
    }

    // Match in the book's encoding so the generator supplies all flags and piece metadata.
    private static ushort Encode(Move move)
    {
        var to = move.IsCastling
            ? new Square(move.IsKingSideCastling ? 7 : 0, move.From.Rank)
            : move.To;
        var promotion = move.IsPromotion ? (int)move.Promotion - 1 : 0;
        return (ushort)((promotion << 12) | (move.From.Index << 6) | to.Index);
    }

    public Move? ChooseMove(GamePosition node) => Select(GetCandidates(node), Random.Shared);

    internal static Move? Select(IReadOnlyList<Candidate> candidates, Random random)
    {
        var total = candidates.Sum(candidate => candidate.Weight);
        if (total == 0) return null;
        var ticket = random.NextInt64(total);
        foreach (var candidate in candidates)
        {
            if (ticket < candidate.Weight) return candidate.Move;
            ticket -= candidate.Weight;
        }
        throw new InvalidOperationException();
    }

    internal void Release()
    {
        _book?.Dispose();
        _book = null;
    }

    public void Dispose()
    {
        Release();
        _disposed = true;
    }
}
