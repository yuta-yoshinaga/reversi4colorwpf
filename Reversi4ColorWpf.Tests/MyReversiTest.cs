using Reversi4colorWpf;
using Xunit;

namespace Reversi4ColorWpf.Tests
{
	/// <summary>
	/// Board rules of MyReversi. The expected values are worked out by hand from the
	/// four-color rules and are not taken from the constants of the application.
	/// </summary>
	public class MyReversiTest
	{
		private const int None = 0;
		private const int Black = 1;
		private const int White = 2;
		private const int Blue = 3;
		private const int Red = 4;

		private static MyReversi NewBoard()
		{
			return new MyReversi(8, 8);
		}

		private static void AssertBoard(MyReversi board, string[] rows)
		{
			for (var y = 0; y < rows.Length; y++)
			{
				var actual = "";
				for (var x = 0; x < rows[y].Length; x++)
				{
					actual += ".BWLR"[board.getMasuSts(y, x)];
				}
				Assert.Equal(rows[y], actual);
			}
		}

		private static readonly string[] InitialBoard =
		{
			"........",
			"........",
			"..BWRL..",
			"..WBLR..",
			"..BLWR..",
			"..LBRW..",
			"........",
			"........",
		};

		[Fact]
		public void ResetPlacesFourStonesOfEachColor()
		{
			var board = NewBoard();

			AssertBoard(board, InitialBoard);
			Assert.Equal(4, board.getBetCnt(Black));
			Assert.Equal(4, board.getBetCnt(White));
			Assert.Equal(4, board.getBetCnt(Blue));
			Assert.Equal(4, board.getBetCnt(Red));
			Assert.Equal(0, board.getHistoryCnt());
			Assert.Equal(0, board.getGameEndSts());
		}

		[Fact]
		public void SixBySixResetPlacesFourStonesOfEachColorAndBlackCanMove()
		{
			var board = new MyReversi(6, 6);

			Assert.Equal(4, board.getBetCnt(Black));
			Assert.Equal(4, board.getBetCnt(White));
			Assert.Equal(4, board.getBetCnt(Blue));
			Assert.Equal(4, board.getBetCnt(Red));
			Assert.True(board.getPointCnt(Black) > 0);
		}

		[Fact]
		public void MoveFlipsEveryOtherColorInAllClosedLines()
		{
			var board = NewBoard();

			// Left: blue, red, white, then black. Down left: red, white, then black.
			Assert.Equal(5, board.getMasuStsCnt(Black, 2, 6));
			Assert.Equal(0, board.setMasuSts(Black, 2, 6));

			AssertBoard(board, new[]
			{
				"........",
				"........",
				"..BBBBB.",
				"..WBLB..",
				"..BLBR..",
				"..LBRW..",
				"........",
				"........",
			});
			Assert.Equal(10, board.getBetCnt(Black));
			Assert.Equal(2, board.getBetCnt(White));
			Assert.Equal(3, board.getBetCnt(Blue));
			Assert.Equal(2, board.getBetCnt(Red));
		}

		[Fact]
		public void MoveIsRecordedInTheHistory()
		{
			var board = NewBoard();

			board.setMasuSts(Black, 2, 6);

			Assert.Equal(1, board.getHistoryCnt());
			var move = board.getHistory(0);
			Assert.Equal(Black, move.color);
			Assert.Equal(2, move.point.y);
			Assert.Equal(6, move.point.x);
		}

		[Theory]
		[InlineData(0, 0)] // touches no stone
		[InlineData(2, 2)] // already taken
		public void IllegalMoveIsRefusedAndChangesNothing(int y, int x)
		{
			var board = NewBoard();

			Assert.Equal(-1, board.setMasuSts(Black, y, x));

			AssertBoard(board, InitialBoard);
			Assert.Equal(0, board.getHistoryCnt());
		}

		[Theory]
		[InlineData(20, 0)]
		[InlineData(0, 20)]
		[InlineData(-1, 0)]
		[InlineData(0, -1)]
		public void SquaresOutsideTheLargestBoardAreRefused(int y, int x)
		{
			var board = new MyReversi(20, 20);

			Assert.Equal(-1, board.getMasuSts(y, x));
			Assert.Equal(-1, board.getMasuStsOld(y, x));
			foreach (var color in new[] { Black, White, Blue, Red })
			{
				Assert.Equal(0, board.getMasuStsEna(color, y, x));
				Assert.Equal(-1, board.getMasuStsCnt(color, y, x));
				Assert.Equal(0, board.getPassEna(color, y, x));
				Assert.Null(board.getPointAnz(color, y, x));
				Assert.Equal(-1, board.setMasuSts(color, y, x));
			}
		}

		[Fact]
		public void TheLastSquareIsOnTheBoard()
		{
			var board = new MyReversi(20, 20);
			board.setMasuStsForcibly(White, 19, 19);

			Assert.Equal(White, board.getMasuSts(19, 19));
			Assert.Equal(None, board.getMasuStsOld(19, 19));
			Assert.Equal(0, board.getMasuStsCnt(Black, 19, 19));
			Assert.NotNull(board.getPointAnz(Black, 19, 19));
		}

		[Fact]
		public void ListsEndAtTheNumberOfSquares()
		{
			var board = new MyReversi(20, 20);

			foreach (var color in new[] { Black, White, Blue, Red })
			{
				Assert.NotNull(board.getPoint(color, 399));
				Assert.Null(board.getPoint(color, 400));
			}
			Assert.NotNull(board.getHistory(399));
			Assert.Null(board.getHistory(400));
		}

		[Fact]
		public void MoveLeftFromALargerBoardIsRefused()
		{
			var board = new MyReversi(10, 20);
			board.setMasuStsForcibly(Black, 6, 5);
			board.setMasuStsForcibly(White, 7, 5);
			board.setMasuStsForcibly(None, 8, 5);
			board.AnalysisReversi(0, 0, 0, 0);
			Assert.NotEqual(0, board.getMasuStsEna(Black, 8, 5));

			board.setMasuCnt(8);

			Assert.Equal(0, board.getMasuStsEna(Black, 8, 5));
			Assert.Equal(-1, board.setMasuSts(Black, 8, 5));
			Assert.Equal(0, board.getHistoryCnt());
		}

		[Fact]
		public void TheLargestBoardSizeIsAllowed()
		{
			var board = new MyReversi(8, 20);

			Assert.Equal(0, board.setMasuCnt(20));
			Assert.Equal(20, board.mMasuCnt);
			Assert.Equal(-1, board.setMasuCnt(21));
			Assert.Equal(20, board.mMasuCnt);
		}

		[Fact]
		public void GameEndsWhenNoColorCanMove()
		{
			var board = NewBoard();
			for (var y = 0; y < 8; y++)
			{
				for (var x = 0; x < 8; x++)
				{
					board.setMasuStsForcibly(None, y, x);
				}
			}
			board.setMasuStsForcibly(Black, 0, 0);
			board.AnalysisReversi(0, 0, 0, 0);

			Assert.Equal(1, board.getGameEndSts());
			Assert.Equal(1, board.getBetCnt(Black));
		}
	}
}
