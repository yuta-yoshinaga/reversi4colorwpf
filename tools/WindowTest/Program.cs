using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Drawing;
using System.Reflection;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Reversi4colorWpf;

/// <summary>Plays in the real windows and takes pictures of them. It deletes the files that the app keeps.</summary>
internal static class Program
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    [STAThread]
    private static int Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        if (args.Length == 4 && args[0] == "update")
        {
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CI"))) { Console.Error.WriteLine("window-test: update test trusts a machine-wide certificate and runs only in CI"); return 2; }
            try { UpdateTest.Run(args[1], args[2], args[3]); Console.WriteLine("window-test: update ok"); return 0; }
            catch (Exception ex) { Console.Error.WriteLine("window-test: " + ex); return 1; }
        }
        if (args.Length is < 1 or > 2 || (args.Length == 2 && args[1] != "--force"))
        {
            Console.Error.WriteLine("usage: WindowTest <out-dir> [--force]");
            return 1;
        }
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CI")) && args.Length != 2)
        {
            Console.Error.WriteLine("window-test: this deletes your settings; add --force to run it");
            return 2;
        }
        try
        {
            Run(args[0]);
            Console.WriteLine("window-test: ok");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.Message.StartsWith("window-test:", StringComparison.Ordinal) ? ex.Message : "window-test: " + ex);
            return 1;
        }
    }

    internal static object Field(object target, string name) => target.GetType().GetField(name, Members)!.GetValue(target);
    internal static T Get<T>(object target, string name) => (T)Field(target, name)!;
    internal static void Call(object target, string name, params object[] arguments) => target.GetType().GetMethod(name, Members)!.Invoke(target, arguments);
    internal static void Assert(bool condition, string what)
    {
        if (!condition) throw new InvalidOperationException("window-test: failed: " + what);
        Console.WriteLine("window-test: ok: " + what);
    }
    internal static void Pump() => Dispatcher.CurrentDispatcher.Invoke(new Action(() => { }), DispatcherPriority.Background);
    internal static void WaitUntil(Func<bool> condition, string what)
    {
        var deadline = DateTime.Now.AddSeconds(30);
        while (!condition())
        {
            if (DateTime.Now > deadline) throw new TimeoutException("window-test: waited too long for " + what);
            Pump();
            Thread.Sleep(20);
        }
    }
    internal static string Moves(MainWindow window) => Get<System.Windows.Controls.TextBox>(window, "textBox_moves").Text;
    internal static bool Idle(MainWindow window)
    {
        var play = Get<ReversiPlay>(window, "m_ReversiPlay");
        return play.mPlayLock == 0 && play.mResetPending == 0;
    }
    internal static MainWindow OpenGame(string moves)
    {
        var window = new MainWindow();
        window.Show();
        WaitUntil(() => Get<string[,]>(window, "drawText")[2, 4] != null && Moves(window) == moves && Idle(window), $"a window with the moves '{moves}'");
        return window;
    }
    internal static void SendKey(MainWindow window, Key key, int times = 1, ModifierKeys modifiers = ModifierKeys.None)
    {
        for (var i = 0; i < times; i++) Call(window, "HandleKey", key, modifiers);
    }
    private static void SavePicture(Window window, string outDir, string name)
    {
        // Give the board redraw queued after a resize time to finish.
        var until = DateTime.Now.AddMilliseconds(500);
        while (DateTime.Now < until) { Pump(); Thread.Sleep(20); }
        var content = (FrameworkElement)window.Content;
        var bitmap = new RenderTargetBitmap((int)content.ActualWidth, (int)content.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            var rect = new Rect(0, 0, content.ActualWidth, content.ActualHeight);
            context.DrawRectangle(window.Background, null, rect);
            context.DrawRectangle(new VisualBrush(content), null, rect);
        }
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(Path.Combine(outDir, name + ".png"));
        encoder.Save(stream);
    }
    private static void Run(string output)
    {
        new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Y.Y Magic", "Reversi4colorWpf");
        if (Directory.Exists(data)) { foreach (var file in Directory.GetFiles(data, "*.xml")) File.Delete(file); var update = Path.Combine(data, "Update.json"); if (File.Exists(update)) File.Delete(update); }
        Directory.CreateDirectory(output);
        output = Path.GetFullPath(output);

        var window = OpenGame("");
        Assert(!Get<ButtonBase>(window, "btn_undo").IsEnabled, "UNDO is disabled without a move");
        SavePicture(window, output, "start");
        // Raise the same routed key event as the real keyboard so the cursor path is exercised.
        var source = PresentationSource.FromVisual(window)!;
        var keyEvent = new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, Key.Up) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
        window.RaiseEvent(keyEvent);
        Assert(keyEvent.Handled && Get<ReversiCursor>(window, "keyboardCursor").visible, "an arrow key shows the cursor");
        SendKey(window, Key.Up, 4); SendKey(window, Key.Left, 2); SavePicture(window, output, "cursor"); SendKey(window, Key.Enter);
        WaitUntil(() => Moves(window).StartsWith("1e3 2", StringComparison.Ordinal) && Idle(window), "the answers of the CPUs");
        var moves = Moves(window);
        Assert(moves.Split(' ').Length >= 4, "every CPU played: " + moves);
        Assert(Get<ButtonBase>(window, "btn_undo").IsEnabled, "UNDO is enabled after a move");
        SendKey(window, Key.Escape);
        Assert(!Get<ReversiCursor>(window, "keyboardCursor").visible, "Escape hides the cursor");
        SavePicture(window, output, "played");
        Assert(Get<System.Windows.Controls.Canvas>(window, "canvas_x04_y02").Children.Count == 1, "a square keeps only its last picture");
        window.Width = 500; window.Height = 520; SavePicture(window, output, "small");
        Assert(Get<ButtonBase>(window, "btn_undo").ActualHeight >= 20, "the buttons stay visible in a small window");

        // Another color must not cost the game.
        var setting = window.m_AppSettings.Clone(); setting.mPlayerColor2 = System.Drawing.Color.Yellow; Call(window, "ApplySettings", setting);
        WaitUntil(() => Idle(window), "the new color");
        Assert(Moves(window) == moves, "the game goes on after a change of a color"); SavePicture(window, output, "yellow"); window.Close();

        window = OpenGame(moves); Assert(true, "the game goes on after a restart");
        Assert(window.m_AppSettings.mPlayerColor2.R == 255, "the color was saved");
        SendKey(window, Key.Z, 1, ModifierKeys.Control); WaitUntil(() => Moves(window) == "" && Idle(window), "the undo");
        Assert(!Get<ButtonBase>(window, "btn_undo").IsEnabled, "UNDO is disabled again");
        Assert(!File.Exists(Path.Combine(data, "Save.xml")), "there is no save without a move");

        // A win against the normal CPU counts, and a game with an undo (player 0) does not.
        Call(window, "GameResultMsg", 1, 1, 1); Call(window, "GameResultMsg", 2, 0, 1);
        Assert(window.Title == "Reversi - 普通 1勝 0分 0敗", "the title shows the record: " + window.Title);
        setting = window.m_AppSettings.Clone(); setting.mMasuCntMenu = 1; setting.mMasuCnt = 8; setting.mMode = 1; Call(window, "ApplySettings", setting);
        WaitUntil(() => Idle(window) && Moves(window) == "", "a game of four people on a small board");
        Assert(window.Title == "Reversi", "there is no record without a CPU"); SavePicture(window, output, "eight");

        // The strong CPU, player 4 and the dark theme.
        setting = window.m_AppSettings.Clone(); setting.mMode = 0; setting.mType = 2; setting.mPlayer = 4; setting.mTheme = 1; setting.mMasuCntMenu = 3; setting.mMasuCnt = 12; Call(window, "ApplySettings", setting);
        WaitUntil(() => Moves(window).Split(' ').Length == 3 && Idle(window), "the opening of three CPUs");
        var point = window.m_ReversiPlay.mReversi.getPoint(4, 0); var watch = Stopwatch.StartNew(); Call(window, "PlaySquare", point.y, point.x);
        WaitUntil(() => Moves(window).Split(' ').Length >= 7 && Idle(window), "the answers of the strong CPUs");
        Console.WriteLine($"window-test: three strong CPUs answered in {watch.ElapsedMilliseconds} ms"); SavePicture(window, output, "dark");
        var settingsWindow = new SettingWindow(setting.Clone(), UpdateHost.Create(window)); settingsWindow.Show();
        Assert(Get<System.Windows.Controls.GroupBox>(settingsWindow, "groupBoxUpdate").IsEnabled, "the update settings are enabled");
        Assert(Get<System.Windows.Controls.CheckBox>(settingsWindow, "checkBoxUpdateAuto").IsChecked == true, "automatic update is checked by default");
        SavePicture(settingsWindow, output, "setting");
        var strong = Get<System.Windows.Controls.Primitives.ToggleButton>(settingsWindow, "radioButtonType3");
        Assert(strong.IsEnabled && strong.IsChecked == true, "the strong CPU can be chosen");
        Get<System.Windows.Controls.Primitives.ToggleButton>(settingsWindow, "radioButtonType4").IsChecked = true;
        Get<System.Windows.Controls.ComboBox>(settingsWindow, "comboBoxTheme").SelectedIndex = 2; Call(settingsWindow, "loadSettingForm");
        Assert(settingsWindow.mSetting.mType == 3 && settingsWindow.mSetting.mTheme == 2, "the fairly strong CPU and the theme are read from the window"); settingsWindow.Close();
        var old = Moves(window); SendKey(window, Key.F2);
        WaitUntil(() => Moves(window) != old && Moves(window).Split(' ').Length == 3 && Idle(window), "a new game with F2"); window.Close();
        foreach (var file in Directory.GetFiles(data, "*.xml")) File.Delete(file);

        // A broken save must not stop the app.
        File.WriteAllText(Path.Combine(data, "Save.xml"), "broken"); window = OpenGame(""); Assert(true, "a broken save starts a new game"); window.Close();
        foreach (var file in Directory.GetFiles(data, "*.xml")) File.Delete(file);
    }
}
