# Reversi4colorWPF
リバーシアルゴリズムをC#で実装

## Description
リバーシのアルゴリズムをC#で実装したプロジェクトです。

## Usage
### Download
[最新リリース](https://github.com/yuta-yoshinaga/reversi4colorwpf/releases/latest) から `Reversi4ColorWpf-Setup-x.y.z.exe` をダウンロードして実行してください。管理者権限は不要です。.NET Framework 4.6.1 以降が必要です。署名がないため「Windows によって PC が保護されました」と表示された場合は、「詳細情報」から「実行」を選んでください。アンインストールは Windows の設定の「アプリ」から行えます。設定は `%ProgramData%\Y.Y Magic\Reversi4colorWpf` に残ります。
インストールせずに使う場合は、`Reversi4ColorWpf-x.y.z.zip` を展開して `Reversi4ColorWpf.exe` を実行してください。

### Install
```sh
git clone https://github.com/yuta-yoshinaga/reversi4colorwpf.git
cd reversi4colorwpf
```

### Test

Linux では Docker または .NET SDK 10 が必要です。

```sh
bash scripts/lint.sh
bash scripts/test.sh
```

### Deploy
[API Document](https://yuta-yoshinaga.github.io/reversi4colorwpf/)

## Future Releases
TensorFlowを使って、AIの更新がしたい。

## Contribution
1. Fork it  
2. Create your feature branch  
3. Commit your changes  
4. Push to the branch  
5. Create new Pull Request

## License
[MIT](LICENSE)