////////////////////////////////////////////////////////////////////////////////
///	@file			MainWindow.xaml.cs
///	@brief			MainWindow.xamlクラス
///	@author			Yuta Yoshinaga
///	@date			2017.10.20
///	$Version:		$
///	$Revision:		$
///
/// Copyright (c) 2017 Yuta Yoshinaga. All Rights reserved.
///
/// - 本ソフトウェアの一部又は全てを無断で複写複製（コピー）することは、
///   著作権侵害にあたりますので、これを禁止します。
/// - 本製品の使用に起因する侵害または特許権その他権利の侵害に関しては
///   当社は一切その責任を負いません。
///
////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Timers;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using System.Xml.Serialization;

namespace Reversi4colorWpf
{
	////////////////////////////////////////////////////////////////////////////////
	///	@class		MainWindow
	///	@brief		MainWindow.xaml の相互作用ロジッククラス
	///
	////////////////////////////////////////////////////////////////////////////////
	public partial class MainWindow : Window
	{
		delegate void ViewMsgDlgDelegate(string title , string msg);
		delegate void DrawSingleDelegate(int y, int x, int sts, int bk, string text);
		delegate void CurColMsgDelegate(string text);
		delegate void CurStsMsgDelegate(string text);
		delegate void MovesMsgDelegate(string text, bool canUndo);
		delegate void LastMoveMsgDelegate(int y, int x);
		delegate void Reversi_ResizeEndDelegate(object sender, EventArgs e);

		public ReversiUpdater mUpdater;
		public ReversiSetting m_AppSettings;								//!< アプリ設定
		public ReversiPlay m_ReversiPlay;									//!< リバーシ本体
		private ReversiRecord m_Record = new ReversiRecord();				//!< 戦績
		private static System.Timers.Timer aTimer;							//!< タイマー
		private System.Windows.Size oldSize;								//!< リサイズ前のサイズ
		private int[,] drawSts = new int[ReversiConst.DEF_MASU_CNT_MAX_VAL, ReversiConst.DEF_MASU_CNT_MAX_VAL];	//!< 描いたステータス
		private int[,] drawBk = new int[ReversiConst.DEF_MASU_CNT_MAX_VAL, ReversiConst.DEF_MASU_CNT_MAX_VAL];	//!< 描いた背景
		private string[,] drawText = new string[ReversiConst.DEF_MASU_CNT_MAX_VAL, ReversiConst.DEF_MASU_CNT_MAX_VAL];	//!< 描いたテキスト
		private int lastMoveY = -1;	//!< 最後に置いたコマのY座標
		private int lastMoveX = -1;	//!< 最後に置いたコマのX座標
		private ReversiCursor keyboardCursor = new ReversiCursor();	//!< キーボードカーソル

		[System.Runtime.InteropServices.DllImport("gdi32.dll")]
		public static extern bool DeleteObject(IntPtr hObject);				//!< gdi32.dllのDeleteObjectメソッドの使用を宣言する。

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			コンストラクタ
		///	@fn				MainWindow()
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public MainWindow()
		{
			InitializeComponent();
			oldSize.Width = 0;
			oldSize.Height = 0;

			System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(this.GetDataPath("AppSetting.xml")));
			string setPath = this.GetDataPath("AppSetting.xml");
			try
			{
				this.m_AppSettings = this.LoadXmlFile<ReversiSetting>(setPath);
				if(this.m_AppSettings == null)
				{
					this.m_AppSettings = new ReversiSetting();
					this.SaveXmlFile(setPath, this.m_AppSettings);
				}
				this.m_Record = this.LoadXmlFile<ReversiRecord>(this.GetDataPath("Record.xml")) ?? new ReversiRecord();
				ReversiSave save = this.LoadXmlFile<ReversiSave>(this.GetDataPath("Save.xml"));
				this.m_ReversiPlay = new ReversiPlay();
				this.m_ReversiPlay.mSetting = this.m_AppSettings;
				this.m_ReversiPlay.viewMsgDlg = this.ViewMsgDlg;
				this.m_ReversiPlay.drawSingle = this.DrawSingle;
				this.m_ReversiPlay.curColMsg = this.CurColMsg;
				this.m_ReversiPlay.curStsMsg = this.CurStsMsg;
				this.m_ReversiPlay.moves = this.MovesMsg;
				this.m_ReversiPlay.lastMove = this.LastMoveMsg;
				this.m_ReversiPlay.gameResult = this.GameResultMsg;
				this.applyTheme();
				this.UpdateWindowTitle();
				this.appInit();
				Task newTask = new Task(() => { if (!this.m_ReversiPlay.restore(save)) this.m_ReversiPlay.reset(); });
				newTask.Start();
			}
			catch (Exception ex)
			{
				System.Console.WriteLine("MainWindow(1) : " + ex.Message);
				System.Console.WriteLine("MainWindow(1) : " + ex.StackTrace);
			}
		}

		/// @brief アプリデータファイルのパスを取得します。
		/// @fn string GetDataPath(string name)
		internal string GetDataPath(string name)
		{
			return System.IO.Path.Combine(System.Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Y.Y Magic\\Reversi4colorWpf", name);
		}

		/// @brief XMLファイルを読み込みます。
		/// @fn T LoadXmlFile<T>(string path)
		private T LoadXmlFile<T>(string path) where T : class
		{
			if (!File.Exists(path)) return null;
			try
			{
				using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
				{
					return (T)new XmlSerializer(typeof(T)).Deserialize(stream);
				}
			}
			catch (Exception ex)
			{
				System.Console.WriteLine("LoadXmlFile() : " + ex.Message);
				return null;
			}
		}

		/// @brief XMLファイルを一時ファイル経由で保存します。
		/// @fn void SaveXmlFile<T>(string path, T value)
		private void SaveXmlFile<T>(string path, T value)
		{
			string temp = path + ".tmp";
			try
			{
				using (FileStream stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
				{
					new XmlSerializer(typeof(T)).Serialize(stream, value);
				}
				if (File.Exists(path)) File.Replace(temp, path, null);
				else File.Move(temp, path);
			}
			catch (Exception ex)
			{
				System.Console.WriteLine("SaveXmlFile() : " + ex.Message);
			}
		}

		/// @brief 対局の続きを保存し、続きが無ければ保存ファイルを削除します。
		/// @fn void SaveGame()
		private void SaveGame()
		{
			ReversiSave save = this.m_ReversiPlay.getSave();
			if (save != null)
			{
				this.SaveXmlFile(this.GetDataPath("Save.xml"), save);
				return;
			}
			try { File.Delete(this.GetDataPath("Save.xml")); }
			catch (Exception ex) { System.Console.WriteLine("SaveGame() : " + ex.Message); }
		}

		/// @brief 対局結果を戦績に加えてタイトルを更新します。
		/// @fn void GameResultMsg(int winner, int player, int level)
		private void GameResultMsg(int winner, int player, int level)
		{
			this.SaveGame();
			if (player == 0) return;
			this.m_Record.add(winner, player, level);
			this.SaveXmlFile(this.GetDataPath("Record.xml"), this.m_Record);
			Dispatcher.Invoke(new Action(this.UpdateWindowTitle));
		}

		/// @brief 更新の進み具合をタスクバーとタイトルに表示します。
		/// @fn void ShowUpdateProgress(double value)
		internal void ShowUpdateProgress(double value)
		{
			if (value < 0)
			{
				if (this.TaskbarItemInfo != null) this.TaskbarItemInfo.ProgressState = System.Windows.Shell.TaskbarItemProgressState.None;
				this.UpdateWindowTitle();
				return;
			}
			if (this.TaskbarItemInfo == null) this.TaskbarItemInfo = new System.Windows.Shell.TaskbarItemInfo();
			this.TaskbarItemInfo.ProgressState = System.Windows.Shell.TaskbarItemProgressState.Normal;
			this.TaskbarItemInfo.ProgressValue = value;
			this.Title = "Reversi - 更新をダウンロード中 " + (int)(value * 100) + "%";
		}

		/// @brief 現在の戦績をウィンドウタイトルに表示します。
		/// @fn void UpdateWindowTitle()
		private void UpdateWindowTitle()
		{
			string[] names = { "弱い", "普通", "強い", "やや強い" };
			int type = this.m_AppSettings.mType;
			this.Title = this.m_AppSettings.mMode == ReversiConst.DEF_MODE_ONE && type >= 0 && type < names.Length
				? "Reversi - " + names[type] + " " + this.m_Record.getWin(type) + "勝 " + this.m_Record.getDraw(type) + "分 " + this.m_Record.getLose(type) + "敗"
				: "Reversi";
		}

		/// @brief 選択したテーマをウィンドウ部品に反映します。
		/// @fn void applyTheme()
		private void applyTheme()
		{
			if (this.m_AppSettings.mTheme == 0)
			{
				this.ClearValue(Window.BackgroundProperty);
				this.label_sts1.ClearValue(Control.ForegroundProperty);
				this.label_sts2.ClearValue(Control.ForegroundProperty);
				this.textBox_moves.ClearValue(Control.BackgroundProperty);
				this.textBox_moves.ClearValue(Control.ForegroundProperty);
				Button[] defaults = { this.btn_reset, this.btn_undo, this.btn_setting };
				foreach (Button button in defaults) { button.ClearValue(Control.BackgroundProperty); button.ClearValue(Control.ForegroundProperty); }
				return;
			}
			ReversiTheme theme = ReversiTheme.get(this.m_AppSettings.mTheme);
			SolidColorBrush background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(theme.window.A, theme.window.R, theme.window.G, theme.window.B));
			SolidColorBrush text = new SolidColorBrush(System.Windows.Media.Color.FromArgb(theme.text.A, theme.text.R, theme.text.G, theme.text.B));
			SolidColorBrush buttonBackground = new SolidColorBrush(System.Windows.Media.Color.FromArgb(theme.button.A, theme.button.R, theme.button.G, theme.button.B));
			this.Background = background;
			this.label_sts1.Foreground = text;
			this.label_sts2.Foreground = text;
			this.textBox_moves.Background = buttonBackground;
			this.textBox_moves.Foreground = text;
			Button[] buttons = { this.btn_reset, this.btn_undo, this.btn_setting };
			foreach (Button button in buttons) { button.Background = buttonBackground; button.Foreground = text; }
		}

		/// @brief キー入力を処理します。
		/// @fn bool HandleKey(Key key, ModifierKeys modifiers)
		private bool HandleKey(Key key, ModifierKeys modifiers)
		{
			if (key == Key.Tab) { this.HideKeyboardCursor(); return false; }
			if (key == Key.Escape) { this.HideKeyboardCursor(); return true; }
			if (key == Key.Z && (modifiers & ModifierKeys.Control) == ModifierKeys.Control && this.btn_undo.IsEnabled) { this.btn_undo_Click(this.btn_undo, new RoutedEventArgs()); return true; }
			if (key == Key.F2) { this.btn_reset_Click(this.btn_reset, new RoutedEventArgs()); return true; }
			if (this.textBox_moves.IsKeyboardFocused) return false;
			if (modifiers == ModifierKeys.None && (key == Key.Up || key == Key.Down || key == Key.Left || key == Key.Right))
			{
				this.MoveKeyboardCursor(key == Key.Up ? -1 : key == Key.Down ? 1 : 0, key == Key.Left ? -1 : key == Key.Right ? 1 : 0);
				return true;
			}
			if (this.keyboardCursor.visible && (key == Key.Enter || key == Key.Space)) { this.PlaySquare(this.keyboardCursor.y, this.keyboardCursor.x); return true; }
			return false;
		}

		/// @brief キーボードカーソルを移動して再描画します。
		/// @fn void MoveKeyboardCursor(int dy, int dx)
		private void MoveKeyboardCursor(int dy, int dx)
		{
			int oldY = this.keyboardCursor.y; int oldX = this.keyboardCursor.x; bool wasVisible = this.keyboardCursor.visible;
			this.keyboardCursor.move(dy, dx, this.m_AppSettings.mMasuCnt);
			if (wasVisible) this.DrawSingleRaw(oldY, oldX, this.drawSts[oldY, oldX], this.drawBk[oldY, oldX], this.drawText[oldY, oldX]);
			this.DrawSingleRaw(this.keyboardCursor.y, this.keyboardCursor.x, this.drawSts[this.keyboardCursor.y, this.keyboardCursor.x], this.drawBk[this.keyboardCursor.y, this.keyboardCursor.x], this.drawText[this.keyboardCursor.y, this.keyboardCursor.x]);
		}

		/// @brief キーボードカーソルを隠して再描画します。
		/// @fn void HideKeyboardCursor()
		private void HideKeyboardCursor()
		{
			if (!this.keyboardCursor.visible) return;
			int y = this.keyboardCursor.y; int x = this.keyboardCursor.x; this.keyboardCursor.hide();
			this.DrawSingleRaw(y, x, this.drawSts[y, x], this.drawBk[y, x], this.drawText[y, x]);
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			BITMAPかImageSourceに変換
		///	@fn				ImageSource ToImageSource(Bitmap bmp)
		///	@param[in]		Bitmap bmp
		///	@return			ImageSource
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public ImageSource ToImageSource(Bitmap bmp)
		{
			var handle = bmp.GetHbitmap();
			try
			{
				return Imaging.CreateBitmapSourceFromHBitmap(handle, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
			}
			finally { DeleteObject(handle); }
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			アプリ初期化
		///	@fn				void appInit()
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public void appInit()
		{
			// *** tableLayoutPanelの最適化 *** //
			System.Windows.Size formSize = new System.Windows.Size();
			formSize.Width = this.ActualWidth;
			formSize.Height = this.ActualHeight;
			System.Windows.Size tblSize = new System.Windows.Size();
			tblSize.Width = this.grid_reversi_fields.ActualWidth;
			tblSize.Height = this.grid_reversi_fields.ActualHeight;

			System.Windows.Size curSize = tblSize;
			float cellSizeAll = (float)curSize.Height;
			if (curSize.Width < cellSizeAll) cellSizeAll = (float)curSize.Width;
			float cellSize = cellSizeAll / (float)this.m_AppSettings.mMasuCnt;
			float per = cellSize / cellSizeAll * 100F;
			this.grid_reversi_fields.Visibility = Visibility.Collapsed;
			for (int i = 0; i < ReversiConst.DEF_MASU_CNT_MAX_VAL;i++)
			{
				for (int j = 0; j < ReversiConst.DEF_MASU_CNT_MAX_VAL;j++)
				{
					UIElement c = (UIElement)this.grid_reversi_fields.Children.Cast<UIElement>().First(e => Grid.GetRow(e) == i && Grid.GetColumn(e) == j);
					if (c != null)
					{
						if( i < this.m_AppSettings.mMasuCnt && j < this.m_AppSettings.mMasuCnt)
						{
							c.Visibility = Visibility.Visible;
						}
						else
						{
							c.Visibility = Visibility.Collapsed;
						}
					}
					// *** テーブルの列サイズを調整 *** //
					if(j < this.m_AppSettings.mMasuCnt)
					{
						this.grid_reversi_fields.ColumnDefinitions[j].Width = new GridLength(2.0, GridUnitType.Star);
					}
					else
					{
						this.grid_reversi_fields.ColumnDefinitions[j].Width = new GridLength(0.0, GridUnitType.Star);
					}
				}
				// *** テーブルの行サイズを調整 *** //
				if(i < this.m_AppSettings.mMasuCnt)
				{
					this.grid_reversi_fields.RowDefinitions[i].Height = new GridLength(2.0, GridUnitType.Star);
				}
				else
				{
					this.grid_reversi_fields.RowDefinitions[i].Height = new GridLength(0.0, GridUnitType.Star);
				}
			}
			this.grid_reversi_fields.Visibility = Visibility.Visible;
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			メッセージダイアログ
		///	@fn				void ViewMsgDlg(string title , string msg)
		///	@param[in]		string title	タイトル
		///	@param[in]		string msg		メッセージ
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public void ViewMsgDlg(string title , string msg)
		{
            Dispatcher.Invoke(new ViewMsgDlgDelegate(ViewMsgDlgLocal), title, msg);
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			メッセージダイアログ
		///	@fn				void ViewMsgDlgLocal(string title , string msg)
		///	@param[in]		string title	タイトル
		///	@param[in]		string msg		メッセージ
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public void ViewMsgDlgLocal(string title , string msg)
		{
			MessageBox.Show(msg, title, MessageBoxButton.OK, MessageBoxImage.Information);
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			1マス描画
		///	@fn				void DrawSingle(int y, int x, int sts, int bk, string text)
		///	@param[in]		int y		Y座標
		///	@param[in]		int x		X座標
		///	@param[in]		int sts		ステータス
		///	@param[in]		int bk		背景
		///	@param[in]		string text	テキスト
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public void DrawSingle(int y, int x, int sts, int bk, string text)
		{
            Dispatcher.Invoke(new DrawSingleDelegate(DrawSingleLocal), y, x, sts, bk, text);
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			1マス描画
		///	@fn				void DrawSingleLocal(int y, int x, int sts, int bk, string text)
		///	@param[in]		int y		Y座標
		///	@param[in]		int x		X座標
		///	@param[in]		int sts		ステータス
		///	@param[in]		int bk		背景
		///	@param[in]		string text	テキスト
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public void DrawSingleLocal(int y, int x, int sts, int bk, string text)
		{
			if (y < 0 || x < 0 || y >= ReversiConst.DEF_MASU_CNT_MAX_VAL || x >= ReversiConst.DEF_MASU_CNT_MAX_VAL) return;
			this.drawSts[y, x] = sts;
			this.drawBk[y, x] = bk;
			this.drawText[y, x] = text;
			this.DrawSingleRaw(y, x, sts, bk, text);
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief				コマ描画本体
		///	@fn					void DrawSingleRaw(int y, int x, int sts, int bk, string text)
		///	@param[in]		int y, int x, int sts, int bk, string text
		///	@return			ありません
		///
		////////////////////////////////////////////////////////////////////////////////
		private void DrawSingleRaw(int y, int x, int sts, int bk, string text)
		{
			Canvas curPict = (Canvas) this.grid_reversi_fields.Children.Cast<UIElement>().First(e => Grid.GetRow(e) == y && Grid.GetColumn(e) == x);
			if(
				curPict != null
				&& !Double.IsNaN(curPict.ActualWidth)
				&& !Double.IsNaN(curPict.ActualHeight)
				&& ((int)curPict.ActualWidth != 0)
				&& ((int)curPict.ActualHeight != 0)
			)
			{
				curPict.Children.Clear();
				// 描画先とするImageオブジェクトを作成する
				Bitmap canvas = new Bitmap((int)curPict.ActualWidth, (int)curPict.ActualHeight);
				// ImageオブジェクトのGraphicsオブジェクトを作成する
				Graphics g = Graphics.FromImage(canvas);
				g.SmoothingMode = SmoothingMode.HighQuality;
                System.Drawing.Pen curPen1 = new System.Drawing.Pen(m_AppSettings.mBorderColor,2);
				// Brushオブジェクトの作成
				SolidBrush curBru1 = null;
				SolidBrush curBru2 = null;
				SolidBrush curBru3 = null;
                System.Drawing.Color curBkColor = m_AppSettings.mBackGroundColor;
				byte tmpA = curBkColor.A;
				byte tmpR = curBkColor.R;
				byte tmpG = curBkColor.G;
				byte tmpB = curBkColor.B;
                System.Drawing.Color curBkColorRev;

				if (bk == 1) {
					// *** cell_back_blue *** //
					tmpG -= 127;
					if (tmpG < 0) tmpG += 255;
					tmpB += 255;
					if (255 < tmpB) tmpB -= 255;
					curBkColor = System.Drawing.Color.FromArgb(tmpA, tmpR, tmpG, tmpB);
				}
				else if (bk == 2) {
					// *** cell_back_red *** //
					tmpR += 255;
					if(255 < tmpR) tmpR -= 255;
					tmpG -= 127;
					if(tmpG < 0) tmpG += 255;
					tmpB -= 127;
					if(tmpB < 0) tmpB += 255;
					curBkColor = System.Drawing.Color.FromArgb(tmpA, tmpR, tmpG, tmpB);
			    } else if (bk == 3) {
					// *** cell_back_magenta *** //
					tmpR += 255;
					if(255 < tmpR) tmpR -= 255;
					tmpB += 255;
					if(255 < tmpB) tmpB -= 255;
					curBkColor = System.Drawing.Color.FromArgb(tmpA, tmpR, tmpG, tmpB);
			    } else {
					// *** cell_back_green *** //
					curBkColor = System.Drawing.Color.FromArgb(tmpA, tmpR, tmpG, tmpB);
			    }
				curBru1 = new SolidBrush(curBkColor);
				HslColor workCol = HslColor.FromRgb(curBkColor);
				float h = workCol.H + 180F;
				if (359F < h) h -= 360F;
				curBkColorRev = HslColor.ToRgb(new HslColor(h, workCol.S, workCol.L));
				curBru3 = new SolidBrush(curBkColorRev);

				if (sts == ReversiConst.REVERSI_STS_NONE)
				{
				}
				else if (sts == ReversiConst.REVERSI_STS_BLACK)
				{
					curBru2 = new SolidBrush(m_AppSettings.mPlayerColor1);
				}
				else if (sts == ReversiConst.REVERSI_STS_WHITE)
				{
					curBru2 = new SolidBrush(m_AppSettings.mPlayerColor2);
				}
				else if (sts == ReversiConst.REVERSI_STS_BLUE)
				{
					curBru2 = new SolidBrush(m_AppSettings.mPlayerColor3);
				}
				else if (sts == ReversiConst.REVERSI_STS_RED)
				{
					curBru2 = new SolidBrush(m_AppSettings.mPlayerColor4);
				}

				// 位置(x, y)にActualWidth x ActualHeightの四角を描く
				g.FillRectangle(curBru1, 0, 0, (float)curPict.ActualWidth, (float)curPict.ActualHeight);
				// 位置(x, y)にActualWidth x ActualHeightの四角を描く
				g.DrawRectangle(curPen1, 0, 0, (float)curPict.ActualWidth, (float)curPict.ActualHeight);
				// 先に描いた四角に内接する楕円を黒で描く
				if(curBru2 != null) g.FillEllipse(curBru2, 2, 2, (float)curPict.ActualWidth - 4, (float)curPict.ActualHeight - 4);
				if (this.keyboardCursor.visible && y == this.keyboardCursor.y && x == this.keyboardCursor.x)
				{
					using (System.Drawing.Pen cursorPen = new System.Drawing.Pen(System.Drawing.Color.DarkOrange, Math.Max(2F, (float)Math.Min(curPict.ActualWidth, curPict.ActualHeight) / 12F))) g.DrawRectangle(cursorPen, 3, 3, (int)curPict.ActualWidth - 6, (int)curPict.ActualHeight - 6);
				}
				if (y == this.lastMoveY && x == this.lastMoveX && sts != ReversiConst.REVERSI_STS_NONE)
				{
					int markSize = Math.Max(2, Math.Min((int)curPict.ActualWidth, (int)curPict.ActualHeight) / 4);
					int markX = ((int)curPict.ActualWidth - markSize) / 2;
					int markY = ((int)curPict.ActualHeight - markSize) / 2;
					using (System.Drawing.SolidBrush markBrush = new System.Drawing.SolidBrush(System.Drawing.Color.DarkOrange)) g.FillEllipse(markBrush, markX, markY, markSize, markSize);
					using (System.Drawing.Pen markPen = new System.Drawing.Pen(System.Drawing.Color.White, 1F)) g.DrawEllipse(markPen, markX, markY, markSize, markSize);
				}

				if (text != null && text.Length != 0 && text != "0")
				{
					// フォントオブジェクトの作成
					int fntSize = (int)curPict.ActualWidth;
					if(curPict.ActualHeight < fntSize) fntSize = (int)curPict.ActualHeight;
					fntSize = (int)((double)fntSize * 0.75);
					fntSize /= text.Length;
					if (fntSize < 8) fntSize = 8;
					Font fnt = new Font("MS UI Gothic", fntSize);
                    System.Drawing.Rectangle rect1 = new System.Drawing.Rectangle(0, 0, (int)curPict.ActualWidth, (int)curPict.ActualHeight);
					StringFormat stringFormat = new StringFormat();
					stringFormat.Alignment = StringAlignment.Center;
					stringFormat.LineAlignment = StringAlignment.Center;
					g.DrawString(text, fnt, curBru3, rect1, stringFormat);
					//リソースを解放する
					fnt.Dispose();
				}
				// リソースを解放する
				g.Dispose();
				// curPictに表示する
				System.Windows.Controls.Image img = new System.Windows.Controls.Image();
				img.Source = this.ToImageSource(canvas);
				img.Width = canvas.Width;
				img.Height = canvas.Height;
				Canvas.SetLeft(img, 0);
				Canvas.SetTop(img, 0);
				curPict.Children.Add(img);
				canvas.Dispose();
				curPen1.Dispose();
				curBru1.Dispose();
				if (curBru2 != null) curBru2.Dispose();
				curBru3.Dispose();
			}
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			現在の色メッセージ
		///	@fn				void CurColMsg(string text)
		///	@param[in]		string text	テキスト
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public void CurColMsg(string text)
		{
            Dispatcher.Invoke(new CurColMsgDelegate(CurColMsgLocal), text);
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			現在の色メッセージ
		///	@fn				void CurColMsgLocal(string text)
		///	@param[in]		string text	テキスト
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public void CurColMsgLocal(string text)
		{
			this.label_sts1.Content = text;
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			現在のステータスメッセージ
		///	@fn				void CurStsMsg(string text)
		///	@param[in]		string text	テキスト
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public void CurStsMsg(string text)
		{
			Dispatcher.Invoke(new CurStsMsgDelegate(CurStsMsgLocal), text);
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			現在のステータスメッセージ
		///	@fn				void CurStsMsgLocal(string text)
		///	@param[in]		string text	テキスト
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public void CurStsMsgLocal(string text)
		{
			this.label_sts2.Content = text;
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief				棋譜と待った可否を表示
		///	@fn					void MovesMsg(string text, bool canUndo)
		///	@param[in]		string text, bool canUndo	棋譜と待った可否
		///	@return			ありません
		///
		////////////////////////////////////////////////////////////////////////////////
		private void MovesMsg(string text, bool canUndo)
		{
			this.SaveGame();
			Dispatcher.Invoke(new MovesMsgDelegate(this.MovesMsgLocal), text, canUndo);
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief				棋譜と待った可否を画面へ反映
		///	@fn					void MovesMsgLocal(string text, bool canUndo)
		///	@param[in]		string text, bool canUndo	棋譜と待った可否
		///	@return			ありません
		///
		////////////////////////////////////////////////////////////////////////////////
		private void MovesMsgLocal(string text, bool canUndo)
		{
			this.textBox_moves.Text = text;
			this.textBox_moves.CaretIndex = this.textBox_moves.Text.Length;
			this.textBox_moves.ScrollToHorizontalOffset(Double.MaxValue);
			this.btn_undo.IsEnabled = canUndo;
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief				最後に置いたコマの印を更新
		///	@fn					void LastMoveMsg(int y, int x)
		///	@param[in]		int y, int x	座標。-1 は印なし
		///	@return			ありません
		///
		////////////////////////////////////////////////////////////////////////////////
		private void LastMoveMsg(int y, int x)
		{
			Dispatcher.Invoke(new LastMoveMsgDelegate(this.LastMoveMsgLocal), y, x);
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief				最後に置いたコマの印を画面へ反映
		///	@fn					void LastMoveMsgLocal(int y, int x)
		///	@param[in]		int y, int x	座標。-1 は印なし
		///	@return			ありません
		///
		////////////////////////////////////////////////////////////////////////////////
		private void LastMoveMsgLocal(int y, int x)
		{
			int oldY = this.lastMoveY;
			int oldX = this.lastMoveX;
			this.lastMoveY = y;
			this.lastMoveX = x;
			if (oldY >= 0 && oldX >= 0) this.DrawSingleRaw(oldY, oldX, this.drawSts[oldY, oldX], this.drawBk[oldY, oldX], this.drawText[oldY, oldX]);
			if (y >= 0 && x >= 0) this.DrawSingleRaw(y, x, this.drawSts[y, x], this.drawBk[y, x], this.drawText[y, x]);
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief				待ったクリック
		///	@fn					void btn_undo_Click(object sender, RoutedEventArgs e)
		///	@param[in]		object sender, RoutedEventArgs e	イベント引数
		///	@return			ありません
		///
		////////////////////////////////////////////////////////////////////////////////
		private void btn_undo_Click(object sender, RoutedEventArgs e)
		{
			Task newTask = new Task(() => { this.m_ReversiPlay.undo(); });
			newTask.Start();
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			マスクリック
		///	@fn				void pictureBox_Click(object sender, MouseButtonEventArgs e)
		///	@param[in]		object sender
		///	@param[in]		MouseButtonEventArgs e
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		private void pictureBox_Click(object sender, MouseButtonEventArgs e)
		{
			this.HideKeyboardCursor();
			int Column = Grid.GetColumn((UIElement)sender);
			int Row = Grid.GetRow((UIElement)sender);
			this.PlaySquare(Row, Column);
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief				指定マスをプレイする
		///	@fn					void PlaySquare(int y, int x)
		///	@param[in]		int y, int x	座標
		///	@return			ありません
		///
		////////////////////////////////////////////////////////////////////////////////
		private void PlaySquare(int y, int x)
		{
			Task newTask = new Task(() => { this.m_ReversiPlay.reversiPlay(y, x); });
			newTask.Start();
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			リセットクリック
		///	@fn				void btn_reset_Click(object sender, RoutedEventArgs e)
		///	@param[in]		object sender
		///	@param[in]		RoutedEventArgs e
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		private void btn_reset_Click(object sender, RoutedEventArgs e)
		{
			this.appInit();
			Task newTask = new Task( () => { this.m_ReversiPlay.reset(); } );
			newTask.Start();
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			セッティングクリック
		///	@fn				void button2_Click(object sender, RoutedEventArgs e)
		///	@param[in]		object sender
		///	@param[in]		RoutedEventArgs e
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		private void btn_setting_Click(object sender, RoutedEventArgs e)
		{
			this.HideKeyboardCursor();
			SettingWindow form = new SettingWindow(this.m_AppSettings.Clone(), this.mUpdater);
			form.Owner = this;
			if (form.ShowDialog() == true) this.ApplySettings(form.mSetting);
		}

		/// @brief 設定を保存して、必要に応じて新しい対局を開始します。
		/// @fn void ApplySettings(ReversiSetting setting)
		private void ApplySettings(ReversiSetting setting)
		{
			bool boardSizeChanged = this.m_AppSettings.mMasuCnt != setting.mMasuCnt;
			if (boardSizeChanged) this.HideKeyboardCursor();
			this.m_AppSettings = setting;
			System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(this.GetDataPath("AppSetting.xml")));
			this.SaveXmlFile(this.GetDataPath("AppSetting.xml"), this.m_AppSettings);
			bool canContinue = this.m_ReversiPlay.canContinue(this.m_AppSettings);
			if (!canContinue) this.m_ReversiPlay.mSetting = this.m_AppSettings;
			this.UpdateWindowTitle();
			this.applyTheme();
			this.appInit();
			this.UpdateLayout();
			Task newTask = new Task(() => { if (canContinue) this.m_ReversiPlay.changeSetting(this.m_AppSettings); else this.m_ReversiPlay.reset(); });
			newTask.Start();
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			リサイズ終了イベント
		///	@fn				void Reversi_Resize(object sender, EventArgs e)
		///	@param[in]		object sender
		///	@param[in]		EventArgs e
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		private void Reversi_ResizeEnd(object sender, EventArgs e)
		{
			// *** リサイズ終了後、再描画とレイアウトロジックを実行する *** //
			System.Console.WriteLine("Reversi_ResizeEnd() : ");

			System.Windows.Size curSize = new System.Windows.Size();
			curSize.Width = this.ActualWidth;
			curSize.Height = this.ActualHeight;
			if(oldSize.Width != curSize.Width || oldSize.Height != curSize.Height)
			{
				// *** ちらつき防止のためウィンドウサイズ変更されたときのみ再描画 *** //
				oldSize.Width = curSize.Width;
				oldSize.Height = curSize.Height;
				this.appInit();
				this.UpdateLayout();
				for (int y = 0; y < this.m_AppSettings.mMasuCnt; y++)
				{
					for (int x = 0; x < this.m_AppSettings.mMasuCnt; x++)
					{
						if (this.drawText[y, x] != null) this.DrawSingleRaw(y, x, this.drawSts[y, x], this.drawBk[y, x], this.drawText[y, x]);
					}
				}
			}
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			ウィンドウサイズ変更
		///	@fn				void Window_SizeChanged(object sender, SizeChangedEventArgs e)
		///	@param[in]		object sender
		///	@param[in]		SizeChangedEventArgs e
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		/// @brief ウィンドウのキー入力を処理します。
		/// @fn void Window_PreviewKeyDown(object sender, KeyEventArgs e)
		private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
		{
			e.Handled = this.HandleKey(e.Key, Keyboard.Modifiers);
		}

		private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
		{
			System.Console.WriteLine("Window_SizeChanged() : ");

			// Create a timer with a 0.1 second interval.
			double interval = 100.0;
			if(aTimer != null)
			{
				// *** タイマーキャンセル *** //
				aTimer.Enabled = false;
			}
			aTimer = new System.Timers.Timer(interval);
			// Hook up the event handler for the Elapsed event.
			aTimer.Elapsed += new ElapsedEventHandler(OnTimedEvent);
			// Only raise the event the first time Interval elapses.
			aTimer.AutoReset = false;
			aTimer.Enabled = true;
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			タイマーイベント
		///	@fn				void OnTimedEvent(object source, ElapsedEventArgs e)
		///	@param[in]		object source
		///	@param[in]		ElapsedEventArgs e
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		private void OnTimedEvent(object source, ElapsedEventArgs e)
		{
			Dispatcher.Invoke(new Reversi_ResizeEndDelegate(this.Reversi_ResizeEnd), source, e);
		}
	}
}
