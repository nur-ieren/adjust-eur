# adjust'eur

[English](README.md)

UnityのScene View全体に色相・彩度・明度を分解した表示を重ねるためのEditorツールです。
HSVまたは知覚的なOKLCH表示の確認を切り替えながら、シーンの色バランスや明度の配置を調べられます。
髪キメラや耳との色合わせに便利です。

## 概要

- **Unityバージョン：** 6000.0.67f1
- **メニュー：** `nur_ieren > adjust'eur`
- **Scene View：** Overlayパネルとメニュー項目から操作

## 機能

- Scene Viewの描画に全画面フィルターを適用します。
- **HSV** と **OKLCH** の色空間を切り替えられます。
- 表示モードは次の4種類です。
  - **Combined** — 色相・彩度・明度を組み合わせて表示
  - **HueOnly** — 色相だけを表示
  - **SaturationOnly** — 彩度だけをグレースケールで表示
  - **ValueOnly** — 明度だけをグレースケールで表示
- 彩度カーブ、低彩度ノイズ除去、色ぼかし、明度フラット、基準明度を調整できます。
- 設定はUnityのEditorPrefsに保存され、Unityの再起動後も有効です。

## 導入

1. このリポジトリのファイルをUnityプロジェクト内の `Assets/nur_ieren/adjust'eur` に配置してください。
2. Unityがコンパイルを完了するまで待ちます。
3. URPプロジェクトの場合のみ、URP Rendererアセットの Renderer Features に `AdjusteurRendererFeature` を追加します。
4. Scene Viewを開きます。

## 使い方

### メニューから有効・無効を切り替える

1. Unityのメニューバーから `nur_ieren > adjust'eur` を選びます。
2. メニュー項目にチェックが付くとScene Viewへのフィルターが有効になります。
3. もう一度選ぶと無効になります。

### Overlayパネルから調整する

1. Scene ViewのOverlayメニューから `adjust'eur` を表示します。
2. 上部のボタンでフィルターのON / OFFを切り替えます。
3. **色空間**でHSVまたはOKLCHを選択します。
4. **表示**で確認したいモードを選択します。
5. 表示モードに応じて、彩度カーブや明度などのスライダーを調整します。

## 調整項目

- **彩度カーブ** — 彩度の強弱を調整します。値を大きくすると低彩度側を強めに伸ばします。
- **ノイズ除去** — 低彩度部分をグレーに近づけます。
- **色ぼかし** — 色ベクトルだけをぼかし、明度の輪郭を維持しながら色の変化を確認します。
- **明度フラット** — Combinedモードで明度を基準値へ寄せます。
- **基準明度** — CombinedモードとHue Onlyモードで使う基準明度です。

## 注意事項

- 対応はBuilt-in Render PipelineとURPのみです。HDRPでは動作せず、警告を出して自動で無効化されます。
- Built-in Render PipelineではScene Viewカメラに `CameraEvent.AfterImageEffects` でCommandBufferを差し込みます。URPでは `AdjusteurRendererFeature` 経由で描画し、Scene Viewカメラにだけ適用されます。
- `Adjusteur.shader` と `AdjusteurURP.shader` のファイル名は変更しないでください（シェーダー名で検索します）。
- シーンの見た目を変更するEditor表示ツールであり、シーン上のオブジェクト、マテリアル、アニメーション、レンダー設定は変更しません。
- Scene View以外のカメラにはフィルターを適用しません。

## 作者

- nur_ieren
- vor_ges

## ライセンス

このプロジェクトは [PolyForm Noncommercial License 1.0.0](https://polyformproject.org/licenses/noncommercial/1.0.0)（SPDX: `PolyForm-Noncommercial-1.0.0`）で提供します。

- 個人利用、趣味、研究、教育機関・非営利団体・公的機関などでの**非営利目的**の利用・改変・再配布が可能です
- 営利目的での利用（会社の業務での利用など）は許可されません
- 再配布する場合は、ライセンスの条件（または上記 URL）と、下記の `Required Notice` の行を付けてください
- OSI の定義する「オープンソース」ではなく、ソース公開型のライセンスです

`Required Notice: Copyright (C) 2026 vor_ges and nur_ieren`
