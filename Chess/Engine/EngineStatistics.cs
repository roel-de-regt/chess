namespace Chess.Engine;

public class EngineStatistics
{
    public long Nodes { get; set; }
    public long QuiescenceNodes { get; set; }
    public int MaxPly { get; set; }
}