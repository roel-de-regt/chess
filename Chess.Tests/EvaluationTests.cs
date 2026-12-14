using System;
using System.Linq;
using Chess.Core;
using Chess.Core.Notation;
using Chess.Engine;
using Chess.Engine.Evaluators;
using Xunit;

namespace Chess.Tests;

public sealed class EvaluationTests
{
    [Theory]
    [InlineData("4k3/8/8/8/8/8/P7/4K3 w - - 0 1", "a2a3", 0)]
    [InlineData("4k3/8/8/8/8/8/P7/4K3 w - - 0 1", "a2a4", 0)]
    [InlineData("4k3/8/8/8/3n4/2P5/8/4K3 w - - 0 1", "c3d4", -1)]
    [InlineData("4k3/8/8/8/3P4/2p5/8/4K3 b - - 0 1", "c3c2", 0)]
    [InlineData("4k3/8/8/3pP3/8/8/8/4K3 w - d6 0 1", "e5d6", 0)]
    [InlineData("4k3/8/8/8/3Pp3/8/8/4K3 b - d3 0 1", "e4d3", 0)]
    [InlineData("r3k2r/8/8/8/8/8/8/R3K2R w KQkq - 0 1", "e1g1", 0)]
    [InlineData("r3k2r/8/8/8/8/8/8/R3K2R w KQkq - 0 1", "e1c1", 0)]
    [InlineData("r3k2r/8/8/8/8/8/8/R3K2R b KQkq - 0 1", "e8g8", 0)]
    [InlineData("r3k2r/8/8/8/8/8/8/R3K2R b KQkq - 0 1", "e8c8", 0)]
    [InlineData("7k/P7/8/8/8/8/8/4K3 w - - 0 1", "a7a8n", 1)]
    [InlineData("7k/P7/8/8/8/8/8/4K3 w - - 0 1", "a7a8b", 1)]
    [InlineData("7k/P7/8/8/8/8/8/4K3 w - - 0 1", "a7a8r", 2)]
    [InlineData("7k/P7/8/8/8/8/8/4K3 w - - 0 1", "a7a8q", 4)]
    [InlineData("1r5k/P7/8/8/8/8/8/4K3 w - - 0 1", "a7b8q", 2)]
    [InlineData("4k3/8/8/8/8/8/p7/1R5K b - - 0 1", "a2b1n", -1)]
    public void SpecialMovesAndPhaseDeltasMatchReinitialization(string fen, string moveText, int phaseDelta)
    {
        var position = Fen.Parse(fen);
        var move = Assert.Single(MoveGenerator.GetLegalMoves(position), move => move.ToString() == moveText);
        var next = position.MakeMove(move);
        var positional = CheckUpdate<PositionEvaluator>(position, PositionEvaluator.Initialize(position), move, next);
        var advanced = CheckUpdate<AdvancedEvaluator>(position, AdvancedEvaluator.Initialize(position), move, next);
        Assert.Equal(phaseDelta, positional.Phase - PositionEvaluator.Initialize(position).Phase);
        Assert.Equal(positional, advanced);
        CheckAdvancedScore(next, advanced);
    }

    [Fact]
    public void IncrementalStateDoesNotDriftAcrossSeededGames()
    {
        var random = new Random(0xE7A1);
        for (var game = 0; game < 4; game++)
        {
            var position = Position.Initial;
            var positional = PositionEvaluator.Initialize(position);
            var advanced = AdvancedEvaluator.Initialize(position);
            for (var ply = 0; ply < 64; ply++)
            {
                var moves = MoveGenerator.GetLegalMoves(position).OrderBy(move => move.Compact).ToArray();
                if (moves.Length == 0)
                    break;
                var move = moves[random.Next(moves.Length)];
                var next = position.MakeMove(move);
                positional = CheckUpdate<PositionEvaluator>(position, positional, move, next);
                advanced = CheckUpdate<AdvancedEvaluator>(position, advanced, move, next);
                CheckAdvancedScore(next, advanced);
                position = next;
            }
        }
    }

    [Theory]
    [InlineData(0, -60)]
    [InlineData(6, -20)]
    [InlineData(12, 20)]
    [InlineData(18, 60)]
    [InlineData(24, 100)]
    [InlineData(28, 100)]
    public void PhaseInterpolationUsesBothEndpointsAndCapsAtMiddlegame(int phase, int expected)
        => Assert.Equal(expected, new EvaluationState(100, -60, phase).Score);

    [Fact]
    public void EvaluationUsesTheCorrectKingTablesAndSideOrientation()
    {
        var endgame = Fen.Parse("4k3/8/8/8/3K4/8/8/8 w - - 0 1");
        var state = PositionEvaluator.Initialize(endgame);
        Assert.Equal(new EvaluationState(-40, 70, 0), state);
        Assert.Equal(70, PositionEvaluator.Evaluate(endgame, state));
        var blackToMove = Fen.Parse("4k3/8/8/8/3K4/8/8/8 b - - 0 1");
        Assert.Equal(state, PositionEvaluator.Initialize(blackToMove));
        Assert.Equal(-70, PositionEvaluator.Evaluate(blackToMove, state));
        Assert.Equal(24, PositionEvaluator.Initialize(Position.Initial).Phase);
        Assert.Equal(0, AdvancedEvaluator.Evaluate(Position.Initial, AdvancedEvaluator.Initialize(Position.Initial)));
    }

    [Theory]
    [InlineData("4k3/8/8/8/3K4/8/8/1N6 w - - 0 1", 1, 345)]
    [InlineData("1n6/8/8/3k4/8/8/8/4K3 b - - 0 1", -1, 345)]
    [InlineData("1n6/8/8/3k4/8/8/8/4K3 w - - 0 1", -1, -345)]
    public void MixedPhaseUsesReflectedPieceSquareWeightsAndSideOrientation(string fen, int sign, int expected)
    {
        var position = Fen.Parse(fen);
        var state = PositionEvaluator.Initialize(position);
        Assert.Equal(new EvaluationState(240 * sign, 350 * sign, 1), state);
        Assert.Equal(expected, PositionEvaluator.Evaluate(position, state));
        CheckAdvancedScore(position, state);
    }

    private static EvaluationState CheckUpdate<TEvaluator>(
        Position position, EvaluationState previous, Move move, Position next)
        where TEvaluator : struct, IPositionEvaluator<EvaluationState>
    {
        var actual = TEvaluator.Update(position, previous, move);
        var expected = TEvaluator.Initialize(next);
        Assert.True(actual == expected,
            $"{typeof(TEvaluator).Name}, {Fen.Format(position)}, {move}: expected {expected}, got {actual}.");
        return actual;
    }

    private static void CheckAdvancedScore(Position position, EvaluationState state)
    {
        var standard = PositionEvaluator.Evaluate(position, state) + MobilityTests.ReferenceScore(position);
        var pawnStructure = PawnStructureEvaluatorTests.ReferenceScore(position)
            + PawnConnectivityTests.ReferenceScore(position);
        Assert.Equal(standard, StandardEvaluator.Evaluate(position, state));
        Assert.Equal(standard + pawnStructure, AdvancedEvaluator.Evaluate(position, state));
    }
}
