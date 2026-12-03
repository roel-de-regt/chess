using Chess.Core;

namespace Chess.Extensions;

public static class SideExtensions
{
    extension(Side side)
    {
        public Side Opponent => side == Side.White ? Side.Black : Side.White;

        public bool IsWhite => side == Side.White;
        public bool IsBlack => side == Side.Black;
    }
}