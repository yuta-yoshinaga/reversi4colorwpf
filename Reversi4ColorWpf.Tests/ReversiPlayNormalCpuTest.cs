using Reversi4colorWpf;
using Xunit;

namespace Reversi4ColorWpf.Tests
{
	/// <summary>The squares that the normal CPU prefers. Without a preference it would choose at random.</summary>
	public class ReversiPlayNormalCpuTest
	{
		// White (2) is the CPU. Every row with stones gives it one or two moves.
		private const string Corner = "01200000"; // (0,0)
		private const string TwoFromCorner = "00012000"; // (5,2)
		private const string Side = "01210000"; // (3,0) and, without a preference, (3,4)
		private const string Empty = "00000000";

		[Theory]
		[InlineData(Corner, Side, TwoFromCorner, 0, 0)]
		[InlineData(Empty, Side, TwoFromCorner, 5, 2)]
		[InlineData(Empty, Side, Empty, 3, 0)]
		public void ItPrefersTheCornerThenTwoFromItThenTheSide(string row0, string row3, string row5, int y, int x)
		{
			for (var i = 0; i < 20; i++)
			{
				var play = new ReversiPlay();
				play.mSetting.mMode = 0;
				play.mSetting.mPlayer = 1;
				play.mSetting.mType = 1;
				play.mSetting.mMasuCnt = 8;
				play.mSetting.mPlayCpuInterVal = 0;
				play.reset();
				var rows = new[] { row0, Empty, Empty, row3, Empty, row5, Empty, "00000134" };
				for (var r = 0; r < 8; r++) for (var c = 0; c < 8; c++) play.mReversi.setMasuStsForcibly(rows[r][c] - '0', r, c);
				play.mReversi.AnalysisReversi(0, 0, 0, 0);
				Assert.Equal(0, play.mReversi.getMasuSts(y, x));

				Assert.Equal(1, play.reversiPlayCpu(2, 1));

				Assert.Equal(2, play.mReversi.getMasuSts(y, x));
			}
		}
	}
}
