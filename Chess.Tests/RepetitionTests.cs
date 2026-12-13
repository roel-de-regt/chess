using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Chess.Core;
using Chess.Core.Notation;
using Chess.Engine;
using Chess.Games;
using Chess.Games.Notation;
using ChessUCI;
using Xunit;

namespace Chess.Tests;

public sealed class RepetitionTests
{
    private const string Knights = "4k1n1/8/8/8/8/8/8/4K1N1 w - - 0 1";
    private const string KnightCycle = "g1f3 g8f6 f3g1 f6g8";
    private const int WhiteAdvantage = 100;

    private static CancellationToken TestToken => TestContext.Current.CancellationToken;

    [Fact]
    public void ActualHistoryRequiresThreeOccurrencesAndKeepsALegalRootMove()
    {
        var line = PlayLine(Knights, $"{KnightCycle} {KnightCycle}");
        var engine = new ChessEngine<WhiteWins, int>();
        var first = engine.FindBestMove(line[0], Hashes(line[..1]), 1, TestToken);
        var second = engine.FindBestMove(line[4], Hashes(line[..5]), 1, TestToken);
        var third = engine.FindBestMove(line[8], Hashes(line), 2, TestToken);
        var timed = engine.FindBestMove(line[8], Hashes(line), TimeSpan.Zero, TimeSpan.Zero, TestToken);
        var incomplete = engine.FindBestMove(Fen.Parse(Fen.Format(line[8])), 1, TestToken);

        Assert.Equal(WhiteAdvantage, first.Score);
        Assert.Equal(WhiteAdvantage, second.Score);
        Assert.Equal(WhiteAdvantage, incomplete.Score);
        Assert.Equal(0, third.Score);
        Assert.Equal(0, timed.Score);
        Assert.Equal(0, third.Statistics.Nodes);
        Assert.Contains(third.BestMove, MoveGenerator.GetLegalMoves(line[8]));
        Assert.Contains(timed.BestMove, MoveGenerator.GetLegalMoves(line[8]));
    }

    [Fact]
    public void HypotheticalAndMixedPathsCountOnlyCurrentAncestors()
    {
        var line = PlayLine(Knights, $"{KnightCycle} {KnightCycle}");
        var engine = new ChessEngine<WhiteWins, int>();

        foreach (var rootIndex in new[] { 0, 4 })
        {
            var root = line[rootIndex];
            Initialize(engine, root, Hashes(line[..(rootIndex + 1)]));
            for (var index = rootIndex + 1; index < 8; index++)
                Assert.False(Record(engine, line[index], index - rootIndex));
            Assert.True(Record(engine, line[8], 8 - rootIndex));

            // Replace the previous occurrence on a sibling branch. Its old descendants
            // still occupy the buffer until visited again.
            if (rootIndex == 0)
            {
                var otherLine = PlayLine(Knights, "g1h3 g8f6 h3f4 f6g8 f4h3 g8f6 h3g1 f6g8");
                Assert.Equal(line[8].Hash, otherLine[8].Hash);
                for (var index = 1; index <= 8; index++)
                    Assert.False(Record(engine, otherLine[index], index));
            }
        }
    }

    [Fact]
    public void SearchPathCanGrowBeyondTheInitialReservation()
    {
        var line = PlayLine(Knights, string.Join(' ', Enumerable.Repeat(KnightCycle, 20)));
        var engine = new ChessEngine<WhiteWins, int>();
        Initialize(engine, line[0], []);
        for (var ply = 1; ply < line.Length; ply++)
            Assert.Equal(ply >= 8, Record(engine, line[ply], ply));
    }

    [Fact]
    public void LosingSideTakesTheDrawAndWinningSideAvoidsIt()
    {
        var line = PlayLine(Knights, $"{KnightCycle} g1f3 g8f6 f3g1");
        var root = line[^1];
        var repeat = FindMove(root, "f6g8");
        var losing = new ChessEngine<WhiteWins, int>();
        var winning = new ChessEngine<BlackWins, int>();

        var second = losing.FindBestMove(root, Hashes(line[4..]), 1, repeat, TestToken);
        Assert.Equal(-WhiteAdvantage, second.Score);
        Assert.Equal(repeat, second.BestMove);

        var draw = losing.FindBestMove(root, Hashes(line), 1, repeat, TestToken);
        Assert.Equal(0, draw.Score);
        Assert.Equal(repeat, draw.BestMove);

        var better = winning.FindBestMove(root, Hashes(line), 1, repeat, TestToken);
        Assert.Equal(WhiteAdvantage, better.Score);
        Assert.NotEqual(repeat, better.BestMove);
    }

    [Fact]
    public void RegularRepetitionPrecedesCachedNonDrawAndIsNeverStoredDirectly()
    {
        var line = PlayLine(Knights, $"{KnightCycle} {KnightCycle}");
        var engine = new ChessEngine<WhiteWins, int>();
        var target = line[^1];
        Initialize(engine, line[^2], Hashes(line[..^1]));
        var table = GetTable(engine);

        Assert.Equal(0, Invoke<int>(engine, "Search",
            target, WhiteAdvantage, 1, 1, -1000, 1000, new EngineStatistics(), TestToken));
        Assert.False(table.TryGet(target.Hash, out _));

        table.Store(new TranspositionEntry { Hash = target.Hash, Bound = BoundType.Exact, Score = 77, Depth = 1 });
        Assert.Equal(0, Invoke<int>(engine, "Search",
            target, WhiteAdvantage, 1, 1, -1000, 1000, new EngineStatistics(), TestToken));
        Assert.True(table.TryGet(target.Hash, out var entry));
        Assert.Equal(77, entry.Score);

        Initialize(engine, line[^2], Hashes(line[^2..^1]));
        Assert.Equal(77, Invoke<int>(engine, "Search",
            target, WhiteAdvantage, 1, 1, -1000, 1000, new EngineStatistics(), TestToken));
    }

    [Fact]
    public void QuiescenceFindsRepetitionThroughAQuietCheckEvasion()
    {
        const string cycle = "e8f8 f1e1 f8e8 e1f1";
        var line = PlayLine("k3r3/8/8/8/8/8/8/5K2 b - - 0 1", $"{cycle} e8f8 f1e1 f8e8");
        var root = line[^1];
        var engine = new ChessEngine<AlwaysPositive, int>();
        Assert.Equal(PositionState.InCheck, root.State);
        Assert.False(FindMove(root, "e1f1").IsCapture);
        Initialize(engine, root, Hashes(line));

        var statistics = new EngineStatistics();
        Assert.Equal(0, Invoke<int>(engine, "Quiescence",
            root, WhiteAdvantage, 0, -1000, 0, statistics, TestToken));
        Assert.True(statistics.QuiescenceNodes > 1);
        Assert.False(GetTable(engine).TryGet(line[0].Hash, out _));

        var withoutHistory = new ChessEngine<AlwaysPositive, int>();
        Initialize(withoutHistory, root, []);
        Assert.Equal(-WhiteAdvantage, Invoke<int>(withoutHistory, "Quiescence",
            root, WhiteAdvantage, 0, -1000, 0, new EngineStatistics(), TestToken));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CachedAncestorScoreMustRespectTheCurrentHistory(bool repeatFirst)
    {
        const string fen = "k3r3/5p2/8/8/8/8/8/5K2 b - - 0 1";
        var line = PlayLine(fen, "e8f8 f1e1 f8e8 e1f1 e8f8 f1e1");
        var root = line[^1];
        var preferred = FindMove(root, "f8e8");
        var fullHistory = Hashes(line);
        var shortHistory = Hashes(line[^1..]);
        var warm = new ChessEngine<AlwaysPositive, int>();
        var firstHistory = repeatFirst ? fullHistory : shortHistory;
        var secondHistory = repeatFirst ? shortHistory : fullHistory;
        var expectedFirst = repeatFirst ? 0 : WhiteAdvantage;
        var expectedSecond = repeatFirst ? WhiteAdvantage : 0;

        Assert.Equal(expectedFirst, new ReferenceSearch<AlwaysPositive, int>(root, firstHistory)
            .RootScores(root, 1).Values.Max());
        Assert.Equal(expectedSecond, new ReferenceSearch<AlwaysPositive, int>(root, secondHistory)
            .RootScores(root, 1).Values.Max());
        Assert.Equal(expectedFirst, warm.FindBestMove(root, firstHistory, 1, preferred, TestToken).Score);
        Assert.Equal(expectedSecond, new ChessEngine<AlwaysPositive, int>()
            .FindBestMove(root, secondHistory, 1, preferred, TestToken).Score);
        Assert.Equal(expectedSecond, warm.FindBestMove(root, secondHistory, 1, preferred, TestToken).Score);
    }

    [Theory]
    [InlineData("4k1n1/8/8/8/8/8/8/4K1N1 b - - 8 5", "4k1n1/8/8/8/8/8/8/4K1N1 w - - 8 5", false)]
    [InlineData("4k3/8/8/8/8/8/8/4K2R w K - 8 5", "4k3/8/8/8/8/8/8/4K2R w - - 8 5", false)]
    [InlineData("4k3/8/8/3pP3/8/8/8/4K3 w - d6 8 5", "4k3/8/8/3pP3/8/8/8/4K3 w - - 8 5", false)]
    [InlineData("4k3/8/8/3p4/8/8/8/4K3 w - d6 8 5", "4k3/8/8/3p4/8/8/8/4K3 w - - 8 5", true)]
    public void RepetitionUsesNormalizedPositionIdentity(string earlierFen, string currentFen, bool repeated)
    {
        var earlier = Fen.Parse(earlierFen);
        var current = Fen.Parse(currentFen);
        var engine = new ChessEngine<WhiteWins, int>();
        // Isolate hash identity from move legality when varying one position field.
        var history = new ulong[9];
        history[0] = history[4] = earlier.Hash;
        history[8] = current.Hash;
        Initialize(engine, current, history);

        Assert.Equal(repeated, Record(engine, current, 0));

        history[0] = history[4] = 0;
        history[1] = history[5] = current.Hash;
        Initialize(engine, current, history);
        Assert.False(Record(engine, current, 0));
    }

    [Theory]
    [InlineData("4k3/8/8/8/8/8/3P4/4K3 w - - 15 9", "d2d3")]
    [InlineData("4k3/8/8/8/8/8/3p4/3RK3 w - - 15 9", "d1d2")]
    public void IrreversibleMovesResetTheScanBound(string fen, string move)
    {
        var line = PlayLine(fen, move);
        var current = line[^1];
        Assert.Equal(0, current.HalfMoveCount);
        var history = new ulong[9];
        history[0] = history[4] = history[8] = current.Hash;

        var engine = new ChessEngine<WhiteWins, int>();
        Initialize(engine, current, history);
        Assert.False(Record(engine, current, 0));
    }

    [Fact]
    public void CancellationAndSubsequentSearchesDiscardPreviousHistory()
    {
        var line = PlayLine(Knights, $"{KnightCycle} {KnightCycle}");
        var engine = new ChessEngine<WhiteWins, int>();
        var root = line[^2];
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(TestToken);
        Assert.Throws<OperationCanceledException>(() => engine.FindBestMove(root, Hashes(line[..^1]), 3,
            cancel.Token, (_, _) => cancel.Cancel()));

        var repeat = FindMove(root, "f6g8");
        Assert.Equal(-WhiteAdvantage, engine.FindBestMove(root, 1, repeat, TestToken).Score);
        Assert.Equal(0, engine.FindBestMove(root, Hashes(line[..^1]), 1, repeat, TestToken).Score);
        Assert.Equal(-WhiteAdvantage, engine.FindBestMove(root, 1, repeat, TestToken).Score);
        Assert.Throws<ArgumentException>(() => engine.FindBestMove(root, Hashes(line), 1, TestToken));
    }

    [Theory]
    [InlineData("7k/6Q1/6K1/8/8/8/8/8 b - - 8 5", -100_000)]
    [InlineData("7k/5Q2/6K1/8/8/8/8/8 b - - 8 5", 0)]
    public void CheckmateAndStalemateKeepTheirScores(string fen, int rootScore)
    {
        var position = Fen.Parse(fen);
        var engine = new ChessEngine<WhiteWins, int>();
        var history = new ulong[9];
        history[0] = history[4] = history[8] = position.Hash;
        var result = engine.FindBestMove(position, history, 2, TestToken);
        Assert.True(result.BestMove.IsNone);
        Assert.Equal(rootScore, result.Score);

        foreach (var depth in new[] { 0, 1 })
            Assert.Equal(rootScore == 0 ? 0 : rootScore + 1, Invoke<int>(engine, "Search",
                position, WhiteAdvantage, depth, 1, -1000, 1000, new EngineStatistics(), TestToken));
        Assert.Equal(rootScore, Invoke<int>(engine, "Quiescence",
            position, WhiteAdvantage, 0, -1000, 1000, new EngineStatistics(), TestToken));
    }

    [Fact]
    public void UciReconstructsStartingPositionAndEveryPlyForBothPositionForms()
    {
        var moves = $"{KnightCycle} {KnightCycle}";
        var fromStart = UciSession<WhiteWins, int>.ParsePosition($"position startpos moves {moves}".Split(' '));
        var fromFen = UciSession<WhiteWins, int>.ParsePosition($"position fen {Knights} moves {moves}".Split(' '));
        var fenOnly = UciSession<WhiteWins, int>.ParsePosition($"position fen {Knights}".Split(' '));

        Assert.Equal(Hashes(PlayLine(Fen.Format(Position.Initial), moves)), fromStart.History.ToArray());
        Assert.Equal(Hashes(PlayLine(Knights, moves)), fromFen.History.ToArray());
        Assert.Equal(new[] { fenOnly.Position.Hash }, fenOnly.History.ToArray());
        Assert.Equal(fromFen.Position.Hash, fromFen.History.Span[^1]);

        var engine = new ChessEngine<WhiteWins, int>();
        Assert.Equal(0, engine.FindBestMove(fromFen.Position, fromFen.History.Span, 1, TestToken).Score);
        Assert.Throws<FormatException>(() =>
            UciSession<WhiteWins, int>.ParsePosition("position startpos moves g1f3 g8g5".Split(' ')));
    }

    [Fact]
    public void GameHistoryFollowsTheSelectedPgnVariationAndAncestors()
    {
        var game = Pgn.Parse("1. Nf3 (1. Nh3 Nf6 2. Ng1) Nf6 2. Ng1 *");
        var initial = game.InitialPosition;
        var alternative = Assert.Single(initial.Alternatives).To;
        var selected = alternative.Continuation!.To.Continuation!.To;
        Assert.Equal(Hashes(PlayLine(Fen.Format(Position.Initial), "g1h3 g8f6 h3g1")), selected.GetPositionHistory());
        Assert.Equal(Hashes(PlayLine(Fen.Format(Position.Initial), "g1h3")), alternative.GetPositionHistory());
        Assert.Equal(Hashes(PlayLine(Fen.Format(Position.Initial), "g1f3")), initial.Continuation!.To.GetPositionHistory());

        var newGame = new Game(selected.Position);
        Assert.Equal(new[] { selected.Position.Hash }, newGame.InitialPosition.GetPositionHistory());
    }

    [Fact]
    public async Task GameControllerHistoryTracksUndoAndRedo()
    {
        using var controller = new GameController();
        var game = Pgn.Parse("1. Nf3 Nf6 2. Ng1 Ng8 *");
        var expected = Hashes(PlayLine(Fen.Format(Position.Initial), KnightCycle));

        await controller.LoadGameAsync(game);
        Assert.Equal(expected, controller.CurrentPosition.GetPositionHistory());

        controller.UndoMove();
        Assert.Equal(expected[..^1], controller.CurrentPosition.GetPositionHistory());

        controller.RedoMove();
        Assert.Equal(expected, controller.CurrentPosition.GetPositionHistory());
    }

    private static Position[] PlayLine(string fen, string moves)
    {
        var tokens = moves.Split(' ');
        var positions = new Position[tokens.Length + 1];
        positions[0] = Fen.Parse(fen);
        for (var i = 0; i < tokens.Length; i++)
            positions[i + 1] = positions[i].MakeMove(FindMove(positions[i], tokens[i]));
        return positions;
    }

    private static Move FindMove(Position position, string notation)
        => Assert.Single(MoveGenerator.GetLegalMoves(position), move => move.ToString() == notation);

    private static ulong[] Hashes(Position[] positions) => positions.Select(position => position.Hash).ToArray();

    // Span parameters cannot be invoked by reflection. A depth-zero iterative request
    // initializes the real engine buffer without visiting any search nodes.
    private static void Initialize<T>(ChessEngine<T, int> engine, Position root, ulong[] history)
        where T : struct, IPositionEvaluator<int>
        => engine.FindBestMove(root, history, 0, TestToken);

    private static bool Record(object engine, Position position, int ply)
        => Invoke<bool>(engine, "RecordAndCheckRepetition", position, ply);

    private static TResult Invoke<TResult>(object engine, string name, params object[] arguments)
        => (TResult)engine.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(engine, arguments)!;

    private static TranspositionTable GetTable(object engine)
        => (TranspositionTable)engine.GetType().GetField("_table", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(engine)!;

    private readonly struct WhiteWins : IPositionEvaluator<int>
    {
        public static int Initialize(Position position) => WhiteAdvantage;
        public static int Update(Position position, int state, Move move) => state;
        public static int Evaluate(Position position, int state) => position.SideToMove == Side.White ? state : -state;
    }

    private readonly struct BlackWins : IPositionEvaluator<int>
    {
        public static int Initialize(Position position) => WhiteAdvantage;
        public static int Update(Position position, int state, Move move) => state;
        public static int Evaluate(Position position, int state) => position.SideToMove == Side.Black ? state : -state;
    }

    private readonly struct AlwaysPositive : IPositionEvaluator<int>
    {
        public static int Initialize(Position position) => WhiteAdvantage;
        public static int Update(Position position, int state, Move move) => state;
        public static int Evaluate(Position position, int state) => state;
    }
}
