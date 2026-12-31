using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using Reversi4colorWpf;

/// <summary>
/// Lets the real installed app update itself, as a person would: with its own windows and its own requests.
/// Only the answers of GitHub are not real (FakeGitHub), so the app needs no switch for tests.
/// </summary>
internal static class UpdateTest
{
    private const string Yes = "6", No = "7"; // The ids that Windows gives to the buttons of a message box.

    private static string FileVersion(string exe) => FileVersionInfo.GetVersionInfo(exe).FileVersion?.Trim();

    // Windows and files come and go while the app works, so a failed look is only "not yet".
    private static T WaitFor<T>(Func<T> look, string what, int seconds = 60)
    {
        var until = DateTime.UtcNow.AddSeconds(seconds);
        while (true)
        {
            try
            {
                var found = look();
                if (!EqualityComparer<T>.Default.Equals(found, default)) { Console.WriteLine("window-test: ok: " + what); return found; }
            }
            catch (Exception ex) when (ex is ElementNotAvailableException or ElementNotEnabledException or COMException or IOException or UnauthorizedAccessException or InvalidOperationException) { }
            if (DateTime.UtcNow > until) throw new TimeoutException("window-test: waited too long for: " + what);
            Program.Pump();
            Thread.Sleep(100);
        }
    }

    private static IEnumerable<AutomationElement> Elements(int pid, AutomationProperty property, object value) =>
        AutomationElement.RootElement.FindAll(TreeScope.Children, new PropertyCondition(AutomationElement.ProcessIdProperty, pid)).Cast<AutomationElement>()
            .SelectMany(window => window.FindAll(TreeScope.Subtree, new PropertyCondition(property, value)).Cast<AutomationElement>());
    private static AutomationElement ById(int pid, string id) => Elements(pid, AutomationElement.AutomationIdProperty, id).FirstOrDefault();

    private static void Click(int pid, string id) => WaitFor(() =>
    {
        var button = ById(pid, id);
        if (button == null) return false;
        ((InvokePattern)button.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        return true;
    }, "a click on " + id);

    private static void WaitForGame(int pid, string moves, string what) =>
        WaitFor(() => ById(pid, "textBox_moves") is { } box && ((ValuePattern)box.GetCurrentPattern(ValuePattern.Pattern)).Current.Value == moves, what);

    private static TogglePattern AutoCheck(int pid) =>
        (TogglePattern)WaitFor(() => ById(pid, "checkBoxUpdateAuto"), "the choice to check at the start").GetCurrentPattern(TogglePattern.Pattern);

    /// <summary>Answers the message box with this text. The default button must be No, because Enter also places stones.</summary>
    private static void Answer(int pid, string text, string button)
    {
        var box = MessageBox(pid, text, $"a question with '{text}'");
        AutomationElement Button(string id) => box.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.AutomationIdProperty, id));
        WaitFor(() => Button(No).Current.HasKeyboardFocus, "No is the default answer");
        ((InvokePattern)Button(button).GetCurrentPattern(InvokePattern.Pattern)).Invoke();
    }

    private static AutomationElement MessageBox(int pid, string text, string what) => WaitFor(() =>
        Elements(pid, AutomationElement.ClassNameProperty, "#32770").FirstOrDefault(dialog =>
            dialog.FindAll(TreeScope.Descendants, System.Windows.Automation.Condition.TrueCondition).Cast<AutomationElement>().Any(part => part.Current.Name.Contains(text, StringComparison.Ordinal))), what);

    private static Process Running(string exe) => Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe))
        .FirstOrDefault(process => string.Equals(process.MainModule?.FileName, exe, StringComparison.OrdinalIgnoreCase));

    private static void SaveScreen()
    {
        try
        {
            Directory.CreateDirectory("artifacts/screen");
            var size = System.Windows.Forms.Screen.PrimaryScreen.Bounds.Size;
            using var bitmap = new System.Drawing.Bitmap(size.Width, size.Height);
            using var graphics = System.Drawing.Graphics.FromImage(bitmap);
            graphics.CopyFromScreen(0, 0, 0, 0, size);
            bitmap.Save("artifacts/screen/update-failure.png");
        }
        catch (Exception ex) { Console.Error.WriteLine("window-test: no picture of the screen: " + ex.Message); }
    }

    /// <summary>Plays one move in this process. The installed app must go on with that game.</summary>
    private static string PlayAMove()
    {
        var window = Program.OpenGame("");
        Program.SendKey(window, Key.Up, 5); Program.SendKey(window, Key.Left, 2); Program.SendKey(window, Key.Enter);
        Program.WaitUntil(() => Program.Moves(window).StartsWith("1e3 2", StringComparison.Ordinal) && Program.Idle(window), "the answers of the CPUs");
        var moves = Program.Moves(window);
        window.Close();
        return moves;
    }

    public static void Run(string exe, string nextInstaller, string nextVersion)
    {
        new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Y.Y Magic", "Reversi4colorWpf");
        var state = Path.Combine(data, "Update.json");
        if (Directory.Exists(data)) foreach (var file in Directory.GetFiles(data, "*.xml").Append(state)) File.Delete(file);
        var moves = PlayAMove();
        var oldVersion = FileVersion(exe);

        using var gitHub = new FakeGitHub(nextInstaller, nextVersion);
        using var store = new X509Store(StoreName.Root, StoreLocation.LocalMachine);
        store.Open(OpenFlags.ReadWrite);
        using var certificate = X509CertificateLoader.LoadCertificate(gitHub.Certificate.Export(X509ContentType.Cert));
        store.Add(certificate);
        try
        {
            var start = new ProcessStartInfo(exe) { UseShellExecute = false };
            start.Environment["HTTPS_PROXY"] = gitHub.ProxyUrl;
            using var old = Process.Start(start);
            var pid = old.Id;

            Answer(pid, nextVersion, No); // The check at the start.
            WaitForGame(pid, moves, "the installed app goes on with the saved game");
            Program.Assert(File.Exists(state), "the time of the check is kept");

            Click(pid, "btn_setting");
            var auto = AutoCheck(pid);
            Program.Assert(auto.Current.ToggleState == ToggleState.On, "the check at the start is on");
            auto.Toggle();
            Click(pid, "buttonSave");
            WaitFor(() => File.ReadAllText(state).Contains("\"auto\":false", StringComparison.Ordinal), "the check at the start is turned off");
            Click(pid, "btn_setting");
            Program.Assert(AutoCheck(pid).Current.ToggleState == ToggleState.Off, "the settings show that it is off");

            gitHub.Corrupt = true;
            Click(pid, "buttonUpdateCheck");
            Answer(pid, nextVersion, Yes);
            Answer(pid, "更新できませんでした", No);
            Program.Assert(!old.HasExited && FileVersion(exe) == oldVersion, "a changed installer is refused and the app goes on");

            gitHub.Corrupt = false;
            using var second = Process.Start(start);
            WaitForGame(second.Id, moves, "a second copy is open");
            Click(pid, "buttonUpdateCheck");
            Answer(pid, nextVersion, Yes);
            var blocked = MessageBox(pid, "ほかにも開いています", "the update is blocked while a second copy is open");
            ((WindowPattern)blocked.GetCurrentPattern(WindowPattern.Pattern)).Close();
            Program.Assert(!old.HasExited && FileVersion(exe) == oldVersion, "the app stays open while a second copy would block the installer");
            second.Refresh();
            second.CloseMainWindow();
            WaitFor(() => second.HasExited, "the second copy closes");

            Click(pid, "buttonUpdateCheck");
            Answer(pid, nextVersion, Yes);
            WaitFor(() => old.HasExited, "the old app ends");
            WaitFor(() => FileVersion(exe) == nextVersion + ".0", "the installed app is replaced", 180);
            using var updated = WaitFor(() => Running(exe), "the new app starts by itself");
            WaitForGame(updated.Id, moves, "the new app goes on with the saved game");
            updated.Refresh();
            Program.Assert(updated.CloseMainWindow(), "the new app is asked to close");
            WaitFor(() => updated.HasExited, "the new app closes");

            const string repository = "yuta-yoshinaga/reversi4colorwpf/releases/";
            var expected = new[] { "https://api.github.com/repos/" + repository + "latest", $"https://github.com/{repository}download/{nextVersion}/Reversi4ColorWpf-Setup-{nextVersion}.exe" };
            Program.Assert(gitHub.Urls.Distinct().Order(StringComparer.Ordinal).SequenceEqual(expected), "the app asked only for the release and its installer");
            Program.Assert(gitHub.Errors.Length == 0, "every request was answered");
        }
        catch
        {
            SaveScreen();
            Console.Error.WriteLine("window-test: requests: " + string.Join(" | ", gitHub.Urls.Concat(gitHub.Errors)));
            throw;
        }
        finally
        {
            store.Remove(certificate);
            try { Running(exe)?.Kill(true); } catch (Exception ex) { Console.Error.WriteLine("window-test: " + ex.Message); }
        }
    }
}
