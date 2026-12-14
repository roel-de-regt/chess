using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Chess.Books;
using Chess.Core;
using Chess.Core.Notation;
using Chess.Games;
using Xunit;

namespace Chess.Tests;

public sealed class OpeningBookTests : IDisposable
{
    private const ulong Start = 0x463B96181691FC9C;
    private const ushort E4 = 12 * 64 + 28, D4 = 11 * 64 + 27;
    private readonly string _path = Path.GetTempFileName();

    public void Dispose() => File.Delete(_path);

    private void Write(params (ulong Key, ushort Move, ushort Weight)[] entries)
    {
        using var stream = File.Create(_path);
        foreach (var (key, move, weight) in entries.OrderBy(e => e.Key))
            stream.Write(Convert.FromHexString($"{key:X16}{move:X4}{weight:X4}89ABCDEF"));
    }

    [Theory]
    [InlineData("rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1", Start)]
    [InlineData("rnbqkbnr/pppppppp/8/8/4P3/8/PPPP1PPP/RNBQKBNR b KQkq e3 0 1", 0x823C9B50FD114196UL)]
    [InlineData("rnbqkbnr/ppp1pppp/8/3p4/4P3/8/PPPP1PPP/RNBQKBNR w KQkq d6 0 2", 0x0756B94461C50FB0UL)]
    [InlineData("rnbqkbnr/ppp1p1pp/8/3pPp2/8/8/PPPP1PPP/RNBQKBNR w KQkq f6 0 3", 0x22A48B5A8E47FF78UL)]
    [InlineData("rnbqkbnr/ppp1p1pp/8/3pPp2/8/8/PPPPKPPP/RNBQ1BNR b kq - 1 3", 0x652A607CA3F242C1UL)]
    [InlineData("rnbq1bnr/ppp1pkpp/8/3pPp2/8/8/PPPPKPPP/RNBQ1BNR w - - 2 4", 0x00FDD303C946BDD9UL)]
    [InlineData("k3r3/8/8/3pP3/8/8/8/4K3 w - d6 0 2", 0xFC93A44181D50F4EUL)]
    public void ReferenceHash(string fen, ulong expected)
        => Assert.Equal(expected, PolyglotHash.Compute(Fen.Parse(fen)));

    [Fact]
    public void FindsUnsignedKeysAndReadsBigEndianFields()
    {
        Write((0, 1, 2), (Start, 0x1234, 0xFEDC), (Start, 3, 4), (ulong.MaxValue, 5, 6));
        using var book = new PolyglotBook(_path);
        Assert.Equal(1, Assert.Single(book.Find(0)).Move);
        Assert.Equal(5, Assert.Single(book.Find(ulong.MaxValue)).Move);
        Assert.Empty(book.Find(Start - 1));
        Assert.Equal(new[]
        {
            new PolyglotBook.Entry(Start, 0x1234, 0xFEDC, 0x89ABCDEF),
            new PolyglotBook.Entry(Start, 3, 4, 0x89ABCDEF)
        }, book.Find(Start));
    }

    [Theory]
    [InlineData("r3k2r/8/8/8/8/8/8/R3K2R w KQkq - 0 1", 4, 7, 0, "e1g1", MoveType.KingSideCastling)]
    [InlineData("r3k2r/8/8/8/8/8/8/R3K2R b KQkq - 0 1", 60, 56, 0, "e8c8", MoveType.QueenSideCastling)]
    [InlineData("4k3/8/8/3pP3/8/8/8/4K3 w - d6 0 2", 36, 43, 0, "e5d6", MoveType.EnPassant)]
    [InlineData("4k3/P7/8/8/8/8/8/4K3 w - - 0 1", 48, 56, 1, "a7a8n", MoveType.PromoteKnight)]
    [InlineData("4k3/P7/8/8/8/8/8/4K3 w - - 0 1", 48, 56, 2, "a7a8b", MoveType.PromoteBishop)]
    [InlineData("4k3/P7/8/8/8/8/8/4K3 w - - 0 1", 48, 56, 3, "a7a8r", MoveType.PromoteRook)]
    [InlineData("1r2k3/P7/8/8/8/8/8/4K3 w - - 0 1", 48, 57, 4, "a7b8q", MoveType.CapturePromoteQueen)]
    public void UsesGeneratedMove(string fen, int from, int to, int promotion, string uci, MoveType type)
    {
        var position = Fen.Parse(fen);
        Write((PolyglotHash.Compute(position), (ushort)(promotion << 12 | from << 6 | to), 1));
        using var book = new OpeningBook(_path);
        var move = Assert.Single(book.GetCandidates(new Game(position).InitialPosition)).Move;
        Assert.Equal(uci, move.ToString());
        Assert.Equal(type, move.Type);
        Assert.Equal(move.IsCastling ? PieceType.King : PieceType.Pawn, move.PieceMoving);
    }

    private sealed class Ticket(long ticket) : Random
    {
        public override long NextInt64(long maxValue)
        {
            Assert.Equal(3_000_000_001L, maxValue);
            return ticket;
        }
    }

    [Fact]
    public void FiltersIllegalAndZeroWeightsAndCombinesDuplicates()
    {
        Write((Start, D4, 0), (Start, 0, 2), (Start, E4 | 0x8000, 4), (Start, E4, 3), (Start, E4, 2));
        using var book = new OpeningBook(_path);
        var candidate = Assert.Single(book.GetCandidates(new Game().InitialPosition));
        Assert.Equal("e2e4", candidate.Move.ToString());
        Assert.Equal(5, candidate.Weight);
        Assert.True(candidate.Move.IsDoublePush);
    }

    [Fact]
    public void WeightedBoundaryUsesLong()
    {
        Write((Start, E4, 1), (Start, D4, 1));
        using var book = new OpeningBook(_path);
        var choices = book.GetCandidates(new Game().InitialPosition).ToArray();
        choices[0] = choices[0] with { Weight = 3_000_000_000 };
        Assert.Equal(choices[0].Move, OpeningBook.Select(choices, new Ticket(2_999_999_999)));
        Assert.Equal(choices[1].Move, OpeningBook.Select(choices, new Ticket(3_000_000_000)));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(17)]
    public void UnavailableFilesAreOptional(int length)
    {
        if (length < 0) File.Delete(_path);
        else File.WriteAllBytes(_path, new byte[length]);
        using var book = new OpeningBook(_path);
        Assert.Null(book.ChooseMove(new Game().InitialPosition));
        Assert.False(book.IsOpen);
    }

    [Fact]
    public void ConfigurationAndLifetime()
    {
        var root = new Game().InitialPosition;
        using var book = new OpeningBook(_path);
        Assert.False(book.IsOpen);
        Assert.Equal(16, book.MaxPly);
        Write((Start, E4, 1));
        Assert.NotNull(book.ChooseMove(root));
        Assert.True(book.IsOpen);
        using var other = new OpeningBookTests();
        other.Write((Start, D4, 1));
        book.Configure(other._path);
        Assert.False(book.IsOpen);
        Assert.Equal("d2d4", book.ChooseMove(root).ToString());
        book.Configure(null);
        Assert.Null(book.ChooseMove(root));
        book.Configure(_path);
        root.Game.Tags["Variant"] = "Chess960";
        Assert.Null(book.ChooseMove(root));
        root.Game.Tags.Clear();
        Assert.NotNull(book.ChooseMove(root));
        book.Dispose();
        Assert.False(book.IsOpen);
        Assert.Throws<ObjectDisposedException>(() => book.ChooseMove(root));
    }

    [Fact]
    public async Task ReplayingABookMoveAsHumanUpdatesItsOrigin()
    {
        Write((Start, E4, 1));
        using var controller = new GameController();
        controller.OpeningBook.Configure(_path);
        var game = new Game();
        await controller.LoadGameAsync(game, Side.Black);
        var first = game.InitialPosition.Continuation!;
        Assert.Equal(MoveOrigin.OpeningBook, first.Origin);
        using var humans = new GameController();
        await humans.LoadGameAsync(game);
        humans.UndoMove();
        await humans.PlayHumanMoveAsync(first.Move);
        Assert.Same(first, humans.CurrentPosition.IncomingMove);
        Assert.Equal(MoveOrigin.Human, first.Origin);
    }

    [Fact]
    public async Task HumanMovesAndAlternativeRepliesRespectDepthAndNavigation()
    {
        using var controller = new GameController(action => action(), () => throw new InvalidOperationException());
        var root = new Game().InitialPosition;
        Move Find(string uci) => MoveGenerator.GetLegalMoves(root.Position).Single(m => m.ToString() == uci);
        var e4 = Find("e2e4");
        var d4 = Find("d2d4");
        Write((Start, E4, 1), (PolyglotHash.Compute(root.Position.MakeMove(e4)), 52 * 64 + 36, 1),
            (PolyglotHash.Compute(root.Position.MakeMove(d4)), 51 * 64 + 35, 1));
        var book = controller.OpeningBook;
        book.Configure(_path, 2);
        await controller.LoadGameAsync(root.Game, Side.White);
        Assert.NotEmpty(book.GetCandidates(root));
        await controller.PlayHumanMoveAsync(e4);
        var reply = controller.CurrentPosition;
        Assert.Equal(MoveOrigin.Human, root.Continuation!.Origin);
        Assert.Equal(MoveOrigin.OpeningBook, reply.IncomingMove!.Origin);
        Assert.False(book.IsOpen);
        controller.UndoMove();
        Assert.NotEmpty(book.GetCandidates(root));
        controller.RedoMove();
        Assert.Same(reply, controller.CurrentPosition);
        controller.UndoMove();
        await controller.PlayHumanMoveAsync(d4);
        Assert.Single(root.Alternatives);
        Assert.Equal("d7d5", controller.CurrentPosition.IncomingMove!.Move.ToString());
        book.Configure(_path, 1);
        Assert.Null(book.ChooseMove(root.Continuation!.To));
        Assert.NotNull(book.ChooseMove(root));
        await controller.LoadGameAsync(new Game(), Side.Black);
        Assert.Equal(MoveOrigin.OpeningBook, controller.CurrentPosition.IncomingMove!.Origin);
        controller.Dispose();
        Assert.False(book.IsOpen);
    }
}
