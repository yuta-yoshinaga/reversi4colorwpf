# Reversi4colorWPF
Windows で遊べる 4 色リバーシ

## Description
黒、白、青、赤の 4 色で対戦するリバーシです。C# と WPF で作っています。

## Rules
- プレイヤー 1（黒）、2（白）、3（青）、4（赤）の順に打ちます
- 相手のコマを自分のコマで挟むと、自分の色になります。挟むコマは何色が混ざっていてもかまいません
- 置ける場所がないプレイヤーの番は飛ばします
- 誰も置けなくなったら終わりで、コマが一番多いプレイヤーの勝ちです。一番多いプレイヤーが 2 人以上なら引き分けです

## Features
- CPU 3 人との対戦と、1 台での 4 人対戦
- CPU の強さは 4 段階です。「やや強い」と「強い」は、乱数で最後まで打つ試し打ちを繰り返して、勝率の高い手を選びます。CPU 対戦では、プレイヤー 1〜4 のどれになるかを選べます
- 8×8 から 20×20 までの盤
- 置ける場所を示すアシスト
- コマ、マス、枠線の色と画面のテーマ、ゲームの速さ、終了時のアニメーションの変更
- 待った（UNDO）、棋譜、最後に置いたコマの印
- CPU の強さごとの戦績。待ったを使った対局は数えません
- 途中で閉じても、次に起動したときに続きから再開
- 新しい版が出ると知らせ、選べばアプリが自分で入れ替わります

### キーボード操作
| キー | 動作 |
| --- | --- |
| 矢印キー | マスを選ぶ |
| Enter、Space | 選んだマスに置く |
| Esc | マスの選択をやめる |
| Ctrl+Z | 待った |
| F2 | 新しい対局 |

## Usage
### Download
[最新リリース](https://github.com/yuta-yoshinaga/reversi4colorwpf/releases/latest) から `Reversi4ColorWpf-Setup-x.y.z.exe` をダウンロードして実行してください。管理者権限は不要です。Windows 10 version 1607 以降の 64 bit 版が必要です。.NET のインストールは不要です。署名がないため「Windows によって PC が保護されました」と表示された場合は、「詳細情報」から「実行」を選んでください。アンインストールは Windows の設定の「アプリ」から行えます。設定と戦績、途中の対局は `%ProgramData%\Y.Y Magic\Reversi4colorWpf` に残ります。
インストールせずに使う場合は、`Reversi4ColorWpf-x.y.z.zip` を展開して `Reversi4ColorWpf.exe` を実行してください。

### Update
起動時に 1 日 1 回 GitHub で最新リリースを確認し、新しい版があればお知らせします。「はい」を選ぶとダウンロード、検証、入れ替えを行い、アプリを開き直します。対局は続きから遊べます。自動で更新することはありません。SETTING の「更新」から「今すぐ確認」を使え、起動時の確認もオフにできます。zip 版はダウンロードページを開くだけです。対局や設定は送信しません。2.0.0 以前にはこの機能がないため、新しい版を一度手動でインストールしてください。

### Install
```sh
git clone https://github.com/yuta-yoshinaga/reversi4colorwpf.git
cd reversi4colorwpf
```

### Test

ビルドには .NET 10 SDK が必要です。Linux では Docker または .NET 10 SDK を使います。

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
