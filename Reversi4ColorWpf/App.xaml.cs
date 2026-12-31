using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace Reversi4colorWpf
{
    /// <summary>
    /// App.xaml の相互作用ロジック
    /// </summary>
    public partial class App : Application
    {
        /// <summary>メイン画面を作成し、描画後に更新確認を始めます。</summary>
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            MainWindow window = new MainWindow();
            window.mUpdater = UpdateHost.Create(window);
            // MainWindow内で始めると、ツールやWindowTestでもGitHubへ接続してしまいます。
            EventHandler rendered = null;
            rendered = (sender, args) =>
            {
                window.ContentRendered -= rendered;
                _ = window.mUpdater.startAsync();
            };
            window.ContentRendered += rendered;
            MainWindow = window;
            window.Show();
        }
    }
}
