using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Windows;
using Microsoft.Win32;

namespace Reversi4colorWpf
{
    /// <summary>更新処理をWPFアプリへ接続します。</summary>
    public sealed class UpdateHost : IReversiUpdateHost
    {
        private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\{F6CB04A9-C8FC-4D18-A350-EAE64E2397D7}_is1";
        private readonly MainWindow window;

        /// <summary>更新処理を表示するメイン画面を設定します。</summary>
        public UpdateHost(MainWindow window) { this.window = window; }

        /// <summary>実行中アセンブリの版です。</summary>
        public string version
        {
            get
            {
                Version value = typeof(UpdateHost).Assembly.GetName().Version;
                return value.Major + "." + value.Minor + "." + value.Build;
            }
        }

        /// <summary>インストール先と実行ファイルの場所が一致するか確認します。</summary>
        public bool installed => IsInstalled(Environment.ProcessPath);
        /// <summary>同じ実行ファイルの別プロセスが動いているか確認します。</summary>
        public bool otherCopyOpen
        {
            get
            {
                string exePath = Environment.ProcessPath;
                if (string.IsNullOrWhiteSpace(exePath)) return false;
                Process[] processes;
                try { processes = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exePath)); }
                catch { return false; }
                foreach (Process process in processes)
                {
                    using (process)
                    {
                        try
                        {
                            if (process.Id != Environment.ProcessId && string.Equals(process.MainModule?.FileName, exePath, StringComparison.OrdinalIgnoreCase)) return true;
                        }
                        catch { }
                    }
                }
                return false;
            }
        }
        /// <summary>現在のUTC時刻です。</summary>
        public DateTimeOffset now => DateTimeOffset.UtcNow;

        /// <summary>zip版が別のインストール済みアプリを更新しないよう、実行場所を照合します。</summary>
        public static bool IsInstalled(string exePath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(exePath)) return false;
                using RegistryKey key = Registry.CurrentUser.OpenSubKey(UninstallKey);
                string location = key?.GetValue("InstallLocation") as string;
                if (string.IsNullOrWhiteSpace(location)) return false;
                string installedPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(location));
                string executableFolder = Path.TrimEndingDirectorySeparator(Path.GetDirectoryName(Path.GetFullPath(exePath)));
                return string.Equals(installedPath, executableFolder, StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        /// <summary>更新の確認を表示し、はいの場合だけ続行します。</summary>
        public bool ask(string message)
        {
            // Enterは石を置く操作にも使うため、既定の回答は「いいえ」です。
            Window owner = GetOwner();
            return owner == null
                ? MessageBox.Show(message, "Reversi", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes
                : MessageBox.Show(owner, message, "Reversi", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;
        }

        /// <summary>更新結果を表示します。</summary>
        public void tell(string message)
        {
            Window owner = GetOwner();
            if (owner == null) MessageBox.Show(message, "Reversi", MessageBoxButton.OK, MessageBoxImage.Information);
            else MessageBox.Show(owner, message, "Reversi", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        /// <summary>ダウンロード状況をタイトルとタスクバーに表示します。</summary>
        public void progress(double value) { window.ShowUpdateProgress(value); }
        /// <summary>ブラウザーでリリースページを開きます。</summary>
        public void openPage(string url) { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }

        /// <summary>検証済みインストーラーを起動します。</summary>
        public void startInstaller(string path, IReadOnlyList<string> arguments)
        {
            ProcessStartInfo info = new ProcessStartInfo(path) { UseShellExecute = false };
            foreach (string argument in arguments) info.ArgumentList.Add(argument);
            using Process process = Process.Start(info);
        }

        /// <summary>アプリを終了します。</summary>
        public void quit() { Application.Current.Shutdown(); }

        /// <summary>アプリ設定の場所と一時作業場所を使って更新処理を作成します。</summary>
        public static ReversiUpdater Create(MainWindow window)
        {
            return new ReversiUpdater(new UpdateHost(window), new HttpClientHandler(), window.GetDataPath("Update.json"), Path.Combine(Path.GetTempPath(), "Reversi4ColorWpf-update"));
        }

        private static Window GetOwner()
        {
            foreach (Window candidate in Application.Current.Windows)
                if (candidate.IsActive && candidate.IsLoaded && candidate.IsVisible) return candidate;
            Window main = Application.Current.MainWindow;
            return main != null && main.IsLoaded && main.IsVisible ? main : null;
        }
    }
}
