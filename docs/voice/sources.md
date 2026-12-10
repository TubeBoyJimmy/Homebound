# 來源（voice-plan.md 的出處）

> **查證日期：全部是 2026-12-10**（同一天查的，下面不再每條重寫）。
> 條文照原文抄（日文、英文不翻），後面用中文說明意思。原文用「」或 "" 包起來；「…」是我省略的部分。
> 標「讀不到」「查不到」的，是查證時工具讀不到或找不到，不代表不存在。
> 標「二手」的，是新聞或第三方網站的轉述，不是權利人自己的文字。
> 這份檔案裡的日文引文保留日文原本的字形（例如「声」「内」「学」），不轉成繁體中文，因為那是條文原文。

## 目錄

- J：日文的引擎、聲音庫、服務（J1–J28）
- M：開源模型和工具（M1–M21）
- C：雲端服務和相關政策（C1–C14）
- Y、U：Yarn Spinner、Unity、嘴型（Y1–Y6、U1–U2）
- G：業界的部分語音例子（G1–G3）
- P：專案內的檔案（不是網路來源）

---

## J：日文

### J1 VOICEVOX 軟體的利用規約
- 網址：https://voicevox.hiroshiba.jp/term/
- 重點：商用、非商用都可以；生成的聲音要照每個聲音庫（角色）的規約；要標示用了 VOICEVOX；禁止公序良俗違反；頁面沒有最後更新日期。
- 原文：
  - 「商用・非商用問わず利用することができます」
  - 「作成された音声を利用する際は、各音声ライブラリの規約に従ってください」
  - 「作成された音声の利用を他者に許諾する際は、当該他者に対し本許諾内容の 2 及び 3 の遵守を義務付けてください」
  - 禁止事項：「本ソフトウェアの全てまたは一部を無断で再配布すること」「逆コンパイル・リバースエンジニアリング及びこれらの方法を公開すること」「製作者または第三者に不利益をもたらす行為」「公序良俗に反する行為」
  - 「ご利用の際は VOICEVOX を利用したことがわかるクレジット表記が必要です。」
- 成人向：沒有專門的條文；只有「公序良俗に反する行為」。

### J2 VOICEVOX 首頁
- 網址：https://voicevox.hiroshiba.jp/
- 重點：查證時的版本 0.26.3（頁面沒寫日期）；44 個角色＋沒有角色的 VOICEVOX Nemo；頁面寫「商用・非商用問わず無料」，註解要求看每個角色的規約。

### J3 VOICEVOX 網站原始碼裡的角色資料（年齡、規約網址）
- 網址：https://github.com/VOICEVOX/voicevox_blog/tree/main/src/constants/characterInfos （每個角色一個 `.ts` 檔；例：`number_seven.ts`、`white_cul.ts`、`meimei_himari.ts`）
- 重點（照檔案裡的 `labelInfos` 和 `policyUrl`）：

| 角色 | 年齡（原文） | 聲音的描述（原文） | 風格 | 規約網址 |
|---|---|---|---|---|
| No.7 | 23 歳 | しっかりした凛々しい声 | ノーマル、アナウンス、読み聞かせ；CV：小岩井ことり | https://voiceseven.com/#j0200 |
| WhiteCUL | 20 歳 | 聞き心地のよい率直な声 | ノーマル、たのしい、かなしい、びえーん | https://www.whitecul.net/guideline |
| 冥鳴ひまり | 18 歳 | 柔らかく温かい声 | ノーマル | https://meimeihimari.wixsite.com/himari/terms-of-use（轉址到 https://www.meimeihimari.com/terms-of-use） |
| 後鬼 | 少なくとも1300歳以上 | 包容力のある奥ゆかしい声 | 人間ver.、ぬいぐるみver.、人間（怒り）ver.、鬼ver.；CV：七海映子 | https://ついなちゃん.com/voicevox_terms/ |
| 雨晴はう | （沒寫；描述是「現役看護師です！」） | 優しく可愛い声 | ノーマル；CV：結崎このみ | https://amehau.com/?page_id=225 |
| もち子さん | （沒寫） | 明瞭で穏やかな声 | ノーマル、セクシー／あん子、泣き、怒り、喜び、のんびり；CV：明日葉よもぎ | https://vtubermochio.wixsite.com/mochizora/利用規約 |
| 東北イタコ | 19歳 | 雅やかで余韻のある声 | ノーマル | https://zunko.jp/con_ongen_kiyaku.html |
| 東北ずん子 | 17歳 | しとやかで愛嬌のある声 | ノーマル | 同上 |
| 九州そら | 0 歳（外見年齢は17歳） | 気品のある大人な声 | ノーマル、あまあま、ツンツン、セクシー、ささやき | 同上 |
| 中部つるぎ | （沒寫） | 凛然とした存在感のある声 | ノーマル、怒り、ヒソヒソ、おどおど、絶望と敗北 | 同上 |
| 春歌ナナ | 10 歳 | はつらつとした力強い声 | ノーマル | https://nanahira.jp/haruka_nana/guideline.html |
| 櫻歌ミコ | 3.5 歳 | かわいらしい少女の声 | ノーマル、第二形態、ロリ | https://voicevox35miko.studio.site/rule |
| 夜語トバリ | 16歳 | 理知的で輪郭のある声 | ノーマル、明るい、哀しみ、呆れ | https://yogataritobari.studio.site/#rules（讀不到內容） |
| 暁記ミタマ | 不詳 | 儚げで浮遊感のある声 | ノーマル、怒り、哀しみ、ささやき | 同上 |
| 里石ユカ | 17歳 | （未定） | つぼみ | https://satoishiyuka.wixsite.com/satoishi/kiyaku |
| 琴詠ニア | （沒寫） | 滑らかで無機質な声 | ノーマル | https://commons.nicovideo.jp/works/nc315435 |
| 小夜/SAYO | （沒寫） | 和やかで温厚な声 | ノーマル | https://316soramegu.wixsite.com/sayo-official/guideline |
| ぞん子 | （沒寫） | 熱血的でありありとした声 | ノーマル、低血圧、覚醒、実況風 | https://zonko.zone-energy.jp/guideline |

- 其餘角色（四国めたん、ずんだもん、春日部つむぎ…）這一輪沒有逐一查年齡和規約。

### J4 No.7 的規約
- 網址：https://voiceseven.com/#j0200 （VOICEVOX 的條件在「音声合成ソフト」那一段）
- 重點：
  - 不標示出處的商用：「クレジット表記をしない商用利用については，利用料250,000円（＋消費税）で契約いたします．」
  - 「上記はVOICEVOXにのみ適用される条件となります．」
  - 遊戲：商用的「ゲームでの利用」要洽詢；非商用的「同人ゲームでの利用」列為可以。
  - 禁止：「キャラクターのイメージを著しく損なう利用」「他者の権利を侵害する，または侵害のおそれがある利用」；「本キャラクターを使った商標や意匠を登録するといった「独占利用」は許諾しておりません．」；反社會勢力。
  - 頁面說規約可以隨時、不經通知變更。
- 成人向：沒寫。只能靠「キャラクターのイメージを著しく損なう利用」判斷 → 灰色，要問。

### J5 WhiteCUL 的規約
- 網址：https://www.whitecul.net/guideline
- 原文：
  - 第5条「乙は音源を商用・非商用問わず使用することができるものとします。」
  - 第5条「乙が音源を利用する際には動画内、概要欄など任意の場所にクレジット表記を第三者が閲覧できるように表示してください。」（例：「VOICEVOX:WhiteCUL」）
  - 第6条（禁止）：「公序良俗に著しく反する内容の本音源の使用。」「音声提供者及び「キャラクター」の有する信用、品質、品位、イメージを著しく損なうような本音源を利用した音声の公開。」「本音源をおよび出力音声をベースとして、機械学習、転移学習やファインチューニング等で新たな音響モデルなどを生成すること。」「甲に許可を得ず、VOICEVOXで出力音声を合成したことを表記せず利用すること。」
  - 「上記以外にも甲又は音声提供者が不適当と判断した場合には、乙に対して出力音声の公開を中止するよう要請する場合があるため、こちらに従ってください。」
- 說明：沒有成人向的條文；但權利人覺得不適當可以要求停止公開。頁面只有「© 2022」，沒有更新日期。

### J6 冥鳴ひまり的規約
- 網址：https://www.meimeihimari.com/terms-of-use
- 原文：「１．VOICEVOX冥鳴ひまりは商用、非商用ともにご利用いただけます」「３．利用の際はクレジット表記をしてください」；禁止事項「１．公序良俗に反する行為」「２．第三者に不利益・損害を与える行為」「３．特定の思想・団体に当たる行為」「４．冥鳴ひまりが不適切と判断する行為」；Q&A「冥鳴ひまりとVOICEVOXの利用規約を確認の上、私に見つからないようこっそりやるのが紳士的です」
- 說明：Q&A 那一句是玩笑話，不是許可；「不適切と判断する行為」由權利人判斷 → 灰色。

### J7 雨晴はう的規約
- 網址：https://amehau.com/?page_id=225
- 原文：「個人様/企業様ともに商用・非商用問わず利用可能です。」「VOICEVOXのクレジット記載は必須となります。」**「ただし音声のR18指定利用はご遠慮ください。」**；「倫理的配慮が欠如している作品の公開はお控えください。」
- 說明：明文請求不要用在 R18 指定的用途 → 成人向作品不行。頁面「©2021-2026 Amehare Project」。

### J8 もち子さん的規約
- 網址：https://vtubermochio.wixsite.com/mochizora/利用規約 （VOICEVOX 那一段「2024/09/21 更新」）
- 原文：
  - 「以下の禁止事項は未成年向け、成年向けに関わらず適応されます。」
  - FAQ：「コッショリ(成人向け)なものの場合は適切な場所で公開してくださいね」
  - 禁止：「出力した合成音声を使用したゲーム作品の有償販売と、キャラクターもち子さん以外でのCV起用ゲーム作品の無償配布。」
  - 「ゲーム作品が無償かつ、キャラクターもち子のCVとしてVOICEVOXもち子さん(CV明日葉よもぎ)のご使用でしたら問題ありません」
  - 「商用利用・非商用利用にかかわらず、クレジット省略ライセンスを取得していない場合、使用される際はクレジット表記として『VOICEVOX もち子さん(cv明日葉よもぎ)』を使用した旨の記載をお願いいたします。」
- 說明：成人向本身可以（要放在適當的地方），但遊戲裡只能替「もち子」本人配音 → 不能當她的聲音。查證時頁面內容有截斷，可能還有其他條文。

### J9 東北ずん子・ずんだもんプロジェクト：音源の利用規約
- 網址：https://zunko.jp/con_ongen_kiyaku.html
- 適用：VOICEVOX 的ずんだもん、東北ずん子、東北きりたん、東北イタコ、四国めたん、九州そら、中国うさぎ、中部つるぎ、あんこもん（還有 MMVC、Voiceger 的版本）。
- 原文：「商用、非商用ともにご利用いただけます。」「利用の際にはクレジット表記が必要になります。」不標示出處的商用「利用料を１キャラクター毎に４０万円（＋消費税）で契約させていただきます。」「性風俗関連特殊営業に当てはまる業態での利用は禁止となります。」共通禁止「公序良俗に反する利用」
- 頁面只有「Copyright (C) SSS LLC. All Rights Reserved.」，沒有更新日期。

### J10 同一個專案的「キャラクター利用の手引き」
- 網址：https://zunko.jp/guideline.html
- 原文：FAQ「風俗や公序良俗に反するもの、虐待をする/される、凶悪な殺人鬼になるなどキャラクターイメージを著しく悪化させるものに関してはＮＧです。」；禁止「・公序良俗に反する利用」；FAQ（成人用途）「そういうのはこっそりやるものです」
- 說明：沒有寫 R-18；那句 FAQ 是玩笑話，不是許可；條文是否適用於聲音，頁面沒寫清楚（大部分例子是插畫、二次創作）。

### J11 後鬼的規約（鬼っ子ハンターついなちゃん プロジェクト）
- 網址：https://ついなちゃん.com/voicevox_terms/
- 原文：第2条「商用・非商用問わず利用することが可能です。」（企業要先用聯絡表單確認用途）；「利用に際しては、動画内、概要欄など任意の場所に利用した音源名「VOICEVOX:後鬼」「COEIROINK:八蜂鞠ククリ」等とクレジット表記をしてください。」；第5条禁止「誹謗中傷や第三者に不快感を与える内容、歴史修正主義、差別や犯罪の助長を目的とした作品やサイトなどへの出力音声の使用。」「公序良俗に著しく反する内容の本音源の使用。」；第6条可以「告知なしに」修改。

### J12 VOICEVOX Nemo
- 網址：規約 https://voicevox.hiroshiba.jp/nemo/term/ ；介紹 https://voicevox.hiroshiba.jp/nemo/
- 重點：沒有角色的朗讀聲音，女聲 1–6、男聲 1–3（各有 CV）。
- 原文：「VOICEVOX Nemo を用いて制作された音声は、クレジットを表記すれば商用・非商用問わずご利用いただけます。」禁止「クレジット表記無しでの利用」「公序良俗に著しく反する内容での利用」「VOICEVOX や音声提供者の有する信用、品質、品位、イメージを著しく損なうような利用」「VOICEVOX、音声提供者、及び第三者の権利を侵害する内容での利用」「機械学習での利用」「本規約に違反しての利用」

### J13 VOICEVOX ENGINE（HTTP 介面、辭典、每拍的時間）
- 網址：https://github.com/VOICEVOX/voicevox_engine ；資料結構 https://raw.githubusercontent.com/VOICEVOX/voicevox_engine/master/voicevox_engine/tts_pipeline/model.py
- 重點：`/audio_query` 取得查詢、再 POST 到 `/synthesis` 拿 WAV；`/user_dict_word` 可以新增、修改、刪除辭典的詞（`surface`、`pronunciation`（片假名）、`accent_type`）；`--use_gpu`；輸出取樣率 24000 Hz；授權 LGPL-3.0（雙授權）。
- 每一拍的資料（`Mora`）：`text`「文字」、`consonant`「子音の音素」、`consonant_length`「子音の長さ」、`vowel`「母音の音素」、`vowel_length`「母音の長さ」、`pitch`「音高」 → 可以照時間做嘴型。

### J14 VOICEVOX CORE 和聲音模型（VVM）
- 網址：https://github.com/VOICEVOX/voicevox_core ；https://github.com/VOICEVOX/voicevox_vvm
- 重點：CORE 的程式碼和建置產物是 MIT（「VOICEVOX CORE のソースコード及びビルド成果物のライセンスは MIT LICENSE です。」）；有 C API、Python，社群有 C# 等。
- VVM 規約原文：「商用・非商用問わず利用することができます」「アプリケーションに組み込んで再配布することができます」「作成された音声を利用する際は、各音声ライブラリの規約に従ってください」「ご利用の際は VOICEVOX を利用したことがわかるクレジット表記が必要です。」
- 模型檔的大小：沒查到。

### J15 VOICEVOX 使い方
- 網址：https://voicevox.hiroshiba.jp/how_to_use/
- 重點：第一次啟動時選 CPU 版或 GPU 版（「ここでは、CPU 版と GPU 版のどちらをダウンロードするか選択できます。」），之後可以切換；安裝大小、系統需求頁面沒寫。

### J16 AivisSpeech 官網
- 網址：https://aivis-project.com/
- 重點：查證時下載的版本 1.3.0；AivisSpeech 和 AivisSpeech Engine 是 LGPL-3.0；軟體本身不要求標示；模型的授權有 ACML、ACML-NC、CC0、自訂、未設定（只限私人上傳）；有 Aivis Cloud API（計次、月費，價格頁面沒寫數字）。

### J17 AivisSpeech Engine
- 網址：https://github.com/Aivis-Project/AivisSpeech-Engine
- 重點：「初回起動時はデフォルトモデル (約 250MB) と推論時に必要な BERT モデル (約 650MB) が自動的にダウンロードされる」；授權「LGPL-3.0 のみを単独で継承します。」；「概ね VOICEVOX ENGINE の HTTP API と互換性があります。」；`--use_gpu` 在 Windows 用 DirectML；**「`consonant_length` / `vowel_length` / `pitch` フィールドはサポートされていません。」、固定回傳 0.0** → 不能照時間做嘴型。

### J18 ACML 1.0（Aivis Common Model License）
- 網址：https://github.com/Aivis-Project/ACML/blob/master/ACML-1.0.md ；總覽 https://github.com/Aivis-Project/ACML
- 禁止事項原文（摘）：
  - 「音声合成モデルの元となった話者や無関係な他者の「本人」「原作者」「公式関係者」であるとの誤解を招く/騙すような利用」
  - 「話者のイメージ・尊厳・品位・社会的評価を「傷つける」「価値を下げる」「貶める」ような利用」；「第三者が『この声がこんな用途に使われるのは嫌だ』と感じるような使い方をしないでください。」；「話者がキャラクターのときは、そのキャラクターが登場する作品に対しても同様に適用されます。」
  - 其他：攻擊、虛假資訊、不實行銷、政治宗教、反社會。
- 可以做的事原文：「上記「できないこと（禁止事項）」に該当しない、すべての個人利用・法人利用・非営利利用・営利利用」「クレジット表記は任意です。」「この音声合成モデルを他の人に配布・共有する場合は、必ずこのライセンス文書も一緒に添付してください。」
- 嵌入 App 的特例原文：「「アプリ・Web サービスの開発元自身がこのライセンスを遵守し、現実的な範囲でなるべく禁止事項に該当する利用が起きないよう努めていれば」お使いいただけます。」
- 非強制的請求：「刺激の強い/万人向けでない表現を公開するときは、「見たくない人・見るべきでない人の目に入らない」よう十分配慮してほしい」（文件說不遵守這一條不算違反授權）。
- 說明：沒有「成人向」的字；「話者のイメージ・尊厳・品位」的判斷在權利人 → 灰色。ACML-NC 是非商業版。

### J19 Anneli 模型的原作者頁面
- 網址：https://huggingface.co/kaunista/style-bert-vits2-Anneli
- 原文：「このモデルの学習に際して、ゲームメーカー Navel や、声優 野々山紅 さん、あるいは同じような声を持っている声優・シンガーソングライターの山村響さん の許諾は一切取っておりません。」；「ライセンスがもともとのCreativeML Open RAIL-Mライセンスから、Aivis Speech独自のACMLライセンス に変更されて転載されています。」；AivisSpeech 方面「事前連絡・事後連絡は特にありませんでした」「金銭等の取引はありません」。
- 說明：原作者自己說學習資料是商業遊戲女主角的聲音、沒有取得許可。**現在的 AivisSpeech 預設模型是不是還是 Anneli，查不到**（見 open-questions）。

### J20 GIGAZINE 的 AivisSpeech 評測（二手）
- 網址：https://www.gigazine.net/news/20241203-aivis-project-aivisspeech/ （英文版 https://wbgsv0a.gigazine.net/gsc_news/en/20241203-aivis-project-aivisspeech）
- 重點（搜尋摘要，沒有開啟全文）："By default, 'Anneli' is installed as a speech synthesis model in AivisSpeech"（2024-12-03）。

### J21 AivisHub
- 網址：https://hub.aivis-project.com/
- 重點：首頁列出官方模型「まお」（「若い女性の声」、ノーマル／ふつー／あまあま／おちつき／からかい／せつなめ）等；列表上看不到每個模型的授權；模型頁面查證時讀不到（404）。

### J22 Style-Bert-VITS2
- 網址：https://github.com/litagin02/Style-Bert-VITS2 ；規約 https://github.com/litagin02/Style-Bert-VITS2/blob/master/docs/TERMS_OF_USE.md
- 重點：程式「This repository is licensed under the GNU Affero General Public License v3.0」（`text/user_dict/` 是 LGPL-3.0）；2.7.0（2025-08-24）；自訂聲音要訓練（「学習には2-14秒程度の音声ファイルが複数と、それらの書き起こしデータが必要です。」）；只合成時 CPU 也能跑。
- 預設模型：JVNV（jvnv-F1-jp 等）是 CC BY-SA 4.0（「これを継承します。」）；小春音アミ、あみたろ：「規約を守れば商用非商用問わず利用できます」，**禁止「年齢制限のある作品・用途への使用」**；要標示（例「Style-BertVITS2モデル: あみたろ、あみたろの声素材工房 (https://amitaro.net/)」）；模型合併要另一方許可，あみたろ的聲音佔 25% 以上就照あみたろ的規約。
- 「お願い」的部分原文：「ただしモデルの利用規約以前の箇所はあくまで「お願い」であり、何の強制力はなく、」

### J23 COEIROINK 的規約
- 網址：https://coeiroink.com/terms
- 原文：「商用・非商用を問わず利用できます。」「音声ライブラリの規約で商用利用が禁止されている場合、その音声は商用利用できません。」「生成された音声を使用する際は**クレジット表記が必須**です。」禁止「刺激の強い表現を[ゾーニング]なしで公開すること。」；ゾーニングの例「「音声作品内で年齢制限を伴う性的表現」がある場合、「※ 性的表現注意」のようにゾーニング用のタグを使用することで、苦手な人が閲覧を回避することができます。」；「生成された音声を不特定の他者に対して二次利用を許可する形で公開することは禁止です。」；遊戲：讓第三者發截圖、影片時，要求標明遊戲名稱，衍生作品就不用另標 COEIROINK。
- 更新紀錄最新一筆：「2026/10/21」。

### J24 SHAREVOX
- 網址：https://www.sharevox.app/ ；https://github.com/SHAREVOX/sharevox/releases
- 重點：最新版 0.2.1，31 August（照附檔的時間是 2023 年）；之後只有 0.3.0-preview.1。看起來沒在維護。官網沒讀到授權和角色。

### J25 VOICEPEAK
- 網址：產品 https://www.ah-soft.com/voice/ ；6 ナレーターセット https://www.ah-soft.com/voice/6nare/ ；商用授權 https://www.ah-soft.com/commercial/voicepeak/ ；AHS 角色指引 https://www.ah-soft.com/guideline/ ；EULA（音街ウナ版，賣家インターネット、企劃エム・ティー・ケー、開發 Dreamtonics、AHS） https://www.ssw.co.jp/products/talk/voicepeak_una/vpuna_license_agreement.pdf
- 6 ナレーターセット FAQ 原文：「「VOICEPEAK 商用可能 6ナレーターセット」は、商用・業務利用可能な製品となっておりますので基本的に当社にご連絡なくご利用頂けます。」；女聲 1–3（若守みづき、野宮佳乃、藍沢歩実），還有一個「女の子」（小學生左右）；價格：包裝 29,800 円、下載 23,800 円（含稅）。
- 商用授權頁原文：「営利目的で有償配布する場合、教育機関様、法人様など、ご利用になられる方や用途によって、別途ライセンスが必要になります。」
- EULA 原文（音街ウナ版；我用本機的 `pdftotext` 把下載的 PDF 轉成文字讀的）：
  - 「14. ユーザーは、本製品の利⽤にあたり、以下に該当する⾏為およびその恐れのある⾏為を⾏なってはなりません。」「（6） 公序良俗に反する⾏為またはわいせつな文書や図画、⾳声合成などを他⼈に公開する⾏為」「（8） ユーザーが本製品で作成した⾳声ファイルを素材として配布する⾏為」「（14） 本製品または本製品で出⼒した⾳声を使⽤して、他の⾳声合成技術開発の研究、またはそれを実⽤化する⾏為」
  - 「13. 本製品を別のソフトウェアなどに組み込んで商⽤利⽤する際には、当社らまでお問い合わせ下さい。」
- AHS 指引原文：「著しくイメージを損なうような使用、公序良俗に反するような使用、」（禁止公開、散布）。
- 說明：6 ナレーターセット自己的 EULA 全文這一輪沒讀到；上面的 EULA 是同一系列的版本。「わいせつな…音声合成…を他人に公開」明文禁止。

### J26 A.I.VOICE
- 網址：EULA（在 ssw.co.jp 的 A.I.VOICE2 音街ウナ頁面） https://www.ssw.co.jp/products/talk/aivoice2_una/AIVOICE2_EULA.pdf ；官網 https://aivoice.jp/ （查證時擋自動讀取，回 403）
- EULA 原文（用 `pdftotext` 讀）：「株式会社エーアイ（以下「当社」といいます）が提供する「A.I.VOICE」シリーズ製品」；第３条（禁止事項）「（１）本ソフトウェアで作成した音声ファイルをお客様の業務用途その他用途を問わず商用目的で利用し、又は 第三者に再販すること」「（６）本ソフトウェアで作成した公序良俗に反する音声を公開又は配布すること」「（７）本ソフトウェアで作成した音声ファイルを素材として配布すること」「（１１）その他、当社が不適切であると合理的に判断する行為」；修訂紀錄到「2023 年 12 月 22 日 改訂」。
- 說明：這份 EULA 的版本禁止商用；角色（琴葉姊妹等）的指引這一輪沒讀到。

### J27 CeVIO AI／VoiSona
- 網址：VoiSona 小春六花指引 https://voisona.com/static/pdf/ja/koharu-rikka_guidelines.pdf （PDF 建立日 2024-05-19；用 `pdftotext` 讀）；小樽潮風高校 Project（二手，ニコニコ大百科） https://dic.nicovideo.jp/a/%E5%B0%8F%E6%A8%BD%E6%BD%AE%E9%A2%A8%E9%AB%98%E6%A0%A1project ；CeVIO AI 的 EULA 例（沒讀完） https://ec.crypton.co.jp/download/pdf/eula_soyogi.pdf 、 https://www.ssw.co.jp/products/talk/cevio_rosa/rosa_license_agreement.pdf
- 小春六花指引原文：「VoiSona の「小春六花」ボイスライブラリを用いて出力した合成音声の非商用利用の際は、 無償かつ当社および株式会社 AHS および合同会社 TOKYO6 ENTERTAINMENT の許諾不要でご利 用頂けます。」；「以下の表現・内容を伴う利用はお控えください。 - 公序良俗に反するもの、反社会的なもの … - 当社、当社製品、当社キャラクターのイメージを著しく損なうもの … - その他当社または株式会社 AHS または合同会社 TOKYO6 ENTERTAINMENT が不適切と判断 するもの」
- 說明：小春六花、夏色花梨、花隈千冬屬於「小樽潮風高校 Project」（高中的設定）→ 照規則不考慮。CeVIO AI 每個聲音的發行公司不同，條款要逐一看，這一輪沒做。

### J28 にじボイス 停止服務
- 網址：https://pc.watch.impress.co.jp/docs/news/2065958.html （2025-11-25）
- 重點：DMM 集團的 Algomatic 營運；2025-11-21 公告、**2026-02-04 停止服務**。原文理由：「実演家の「声が似ている」という指摘に対し、企業として「それは主観である」と主張することが生身の人間にとってどう感じられるのかを考えた結果、サービスの提供を終了する判断にいたった」；公司說沒有發現法律上的權利侵害。已產生的聲音之後能不能用，文章沒寫。

---

## M：開源模型和工具

### M1 Qwen3-TTS（阿里巴巴 Qwen 團隊）
- 網址：程式 https://github.com/QwenLM/Qwen3-TTS ；VoiceDesign 模型 https://huggingface.co/Qwen/Qwen3-TTS-12Hz-1.7B-VoiceDesign ；Base 模型檔案 https://huggingface.co/Qwen/Qwen3-TTS-12Hz-1.7B-Base/tree/main ；論文 https://arxiv.org/abs/2601.15621 ；線上示範 https://huggingface.co/spaces/Qwen/Qwen3-TTS
- 重點：
  - 釋出：2026.1.22（README 的消息）。
  - 模型：Tokenizer-12Hz、1.7B-VoiceDesign、1.7B／0.6B-CustomVoice、1.7B／0.6B-Base（3 秒複製、可微調）。
  - 授權：HF 模型頁 "License: apache-2.0"；技術報告說 tokenizer 和模型都用 Apache 2.0（搜尋摘要）。模型頁沒有額外的使用限制。
  - 語言：Chinese, English, Japanese, Korean, German, French, Russian, Portuguese, Spanish, Italian；方言聲音有北京（Dylan）、四川（Eric）。台灣沒列。
  - 固定聲音的官方流程原文："use the **VoiceDesign** model to synthesize a short reference clip that matches your target persona."，再用 Base 的 `create_voice_clone_prompt`、`generate_voice_clone`。
  - CustomVoice 的 `instruct` 可以調語氣、語速、情緒（官方範例的參數值照原文是 `instruct="用特别愤怒的语气说"`，意思是「用特別生氣的語氣說」）。
  - 內建的日文女聲只有 Ono_Anna（"Playful Japanese female voice with a light, nimble timbre."）。
  - Base 1.7B 的資料夾 4.54 GB，其中 `model.safetensors` 3.86 GB；VRAM、取樣率官方沒寫；建議 FlashAttention 2（選配）、Python 3.12。

### M2 Kokoro-82M
- 網址：https://huggingface.co/hexgrad/Kokoro-82M ；聲音和評等 https://huggingface.co/hexgrad/Kokoro-82M/blob/main/VOICES.md ；檔案 https://huggingface.co/hexgrad/Kokoro-82M/tree/main ；樣本 https://huggingface.co/hexgrad/Kokoro-82M/blob/main/SAMPLES.md
- 重點：v1.0（2025-01-27）、8 種語言 54 個聲音；授權 Apache-2.0（"With Apache-licensed weights, Kokoro can be deployed anywhere from production environments to personal projects."）；24000 Hz；`kokoro-v1_0.pth` 327 MB。
- 訓練資料（模型頁的說法）：只用寬鬆授權或沒有著作權的音訊——公有領域、Apache／MIT 授權的音訊，以及**「閉源商業 TTS 供應商的合成音訊」**（不用開源 TTS 的輸出、不用自訂的複製聲音）。
- 評等：日文 jf_alpha C+、jf_gongitsune C、jf_nezumi C-、jf_tebukuro C、jm_kumo C-；中文 8 個（zf_xiaobei、zf_xiaoni、zf_xiaoxiao、zf_xiaoyi、zm_yunjian、zm_yunxi、zm_yunxia、zm_yunyang）全部 D；英文 af_heart A、af_bella A-。原文："Support for non-English languages may be absent or thin due to weak G2P and/or lack of training data."
- 我的觀察（不是官方說法）：中文聲音的名字和 Azure 的聲音同名。

### M3 Fun-CosyVoice 3
- 網址：https://github.com/FunAudioLLM/CosyVoice ；模型 https://huggingface.co/FunAudioLLM/Fun-CosyVoice3-0.5B-2512 ；示範 https://funaudiollm.github.io/cosyvoice3
- 重點：Fun-CosyVoice3-0.5B-2512 在 2025/12 釋出；HF "License: apache-2.0"；9 種語言（中英日韓德西法義俄）、18 種以上中文方言（粵、閩南、四川、東北、上海、山東…），**台灣華語沒列**；可跨語言的參考音複製；指示可以控制語言、方言、情緒、速度、音量；雙向串流、延遲最低 150ms。示範頁的聲明 "The content provided above is for academic purposes only"。

### M4 GPT-SoVITS
- 網址：https://github.com/RVC-Boss/GPT-SoVITS
- 重點：MIT；最新列出 V5（沒寫日期）；跨語言 "English, Japanese, Korean, Cantonese and Chinese"；零樣本要 5 秒參考音、少樣本 1 分鐘資料微調；RTF：4060Ti 0.028、4090 0.014；有 `api_v2.py`；README 沒有關於取得同意的聲明。

### M5 Fish Audio（Fish Speech／OpenAudio）
- 網址：https://github.com/fishaudio/fish-speech ；授權 https://github.com/fishaudio/fish-speech/blob/main/LICENSE ；S2-Pro 授權 https://huggingface.co/fishaudio/s2-pro/blob/main/LICENSE.md （搜尋時各鏡像一致，官方頁沒直接開）
- 重點：最新的是 Drama 3（35B 總參數、每個 token 3B）和上一代 S2-Pro（4B）；約 100 種語言；參考音 10–30 秒；標記 `[whisper]` `[angry]` `[laughing]` 等。
- Fish Audio Community License Agreement "Version 1.0 — Last Updated: October 13, 2026"（程式和 README 說的權重）原文：
  - 商用門檻："but only while Your Annual Revenue is less than USD 500,000 (the "Revenue Threshold")."；不授權架設 Hosted Service。
  - 輸出："You own any outputs generated from the Models or Derivative Works"
  - 禁止：生成 "sexual content involving a minor or a voice presented as a minor's"；"using the voice of any real person without that person's consent" 生成性內容；未經同意模仿可辨識的人的聲音。
  - 標示："These Fish Audio Materials are licensed under the Fish Audio Community License, Version 1.0."；散布產品要 "prominently display 'Built with Fish Audio.'"
- S2-Pro："The S2-Pro weights remain under the Fish Audio Research License."（2026-03-07）：研究和非商業（"personal use (i.e., hobbyist)"）免費，商用要另簽；禁止用輸出訓練其他基礎生成模型。
- 我的推算：Drama 3 的 35B 參數以 16 位元存要約 70 GB，16 GB 顯示卡放不下（沒有實測、沒查量化版）。

### M6 F5-TTS
- 網址：https://github.com/SWivid/F5-TTS
- 原文："Our code is released under MIT License." "The pre-trained models are licensed under the CC-BY-NC license due to the training data Emilia."；最新消息 2025/03/12（v1）。

### M7 XTTS-v2（Coqui）
- 網址：https://huggingface.co/coqui/XTTS-v2 ；公司關閉的討論（二手） https://github.com/coqui-ai/TTS/discussions/4145 、 https://analyticsindiamag.com/deep-tech/conversational-ai-startup-coqui-shuts-down/
- 重點：權重是 Coqui Public Model License（只允許非商業，二手來源的說法）；17 種語言含日中；公司在 2023 年底到 2024 年初關閉（各來源日期不一）；有人寫信要商用授權沒有回應。

### M8 IndexTTS（bilibili）
- 網址：https://github.com/index-tts/index-tts ；授權 https://github.com/index-tts/index-tts/blob/main/LICENSE ；IndexTTS2 示範 https://index-tts.github.io/index-tts2.github.io/
- 重點：IndexTTS-2.5「2026/08/10」，"Now supports Chinese, English, Japanese, Spanish and Arabic."；情緒：參考音（`emo_audio_prompt`、`emo_alpha`）、8 維向量（happy、angry、sad、afraid、disgusted、melancholic、surprised、calm）、文字描述；2.5 的語速 `duration_factor` 0.5–2.0；要參考音；Windows 可能要 CUDA Toolkit 12.8 以上；商用合作找官方信箱。
- bilibili Model Use License Agreement 原文（摘）：要另外取得授權的門檻 "had more than 100 million monthly active users in the immediately preceding calendar month"、"annual revenue in the immediately preceding calendar year exceeded RMB 1 billion"；"You may not Use the bilibili indextts2 or any Derivative Work to improve any AI model"；"You may not Use the Model or any Derivative Work for any purpose that violates the laws or regulatory requirements"；"You must retain all original copyright notices and a copy of this Agreement"；準據法中國法、上海仲裁；中文版優先；定義裡把 "model outputs" 算進 Derivative Work。
- 說明：沒有性內容的條文；「不得違法」看的是適用地的法律。

### M9 Orpheus TTS
- 網址：https://github.com/canopyai/Orpheus-TTS
- 重點：程式 Apache-2.0；模型以 "Llama-3b backbone" 為基礎（權重的授權頁面沒寫）；英文為主，多語研究版 7 組（語言沒列）；標記 `<laugh>` `<chuckle>` `<sigh>` `<cough>` `<sniffle>` `<groan>` `<yawn>` `<gasp>`；最新的日期是 2025/5。

### M10 Parler-TTS
- 網址：https://github.com/huggingface/parler-tts
- 重點：程式 Apache-2.0；用文字描述控制聲音（性別、語速、音高、殘響）；34 個具名聲音保持一致；英文；2024-08-08 釋出 Mini、Large。

### M11 Dia
- 網址：https://github.com/nari-labs/dia
- 重點："This project is licensed under the Apache License 2.0."；"only supports English generation at the moment."；非語言標記 (laughs) (sighs) (coughs) (gasps) (sniffs)；聲音不固定，要用參考音或固定種子；4090 上 bf16／fp16 約 4.4 GB、fp32 約 7.9 GB；11/19 釋出 Dia2。

### M12 Sesame CSM-1B
- 網址：https://github.com/SesameAILabs/csm
- 重點：Apache-2.0；英文為主（"likely won't do well" 其他語言）；要 Llama-3.2-1B 的存取權；研究和教育用途；"Do not use this model to generate speech that mimics real individuals without their explicit consent."；2025/03/13 釋出。

### M13 Microsoft VibeVoice
- 網址：https://github.com/microsoft/VibeVoice
- 重點：MIT；TTS-1.5B 2025-08-25 開源，2025-09-05 "we have removed the VibeVoice-TTS code from this repository."；Realtime-0.5B 2025-12-03（實驗性的多語聲音含 JP）；"This model is intended for research and development purposes only."；"We do not recommend using VibeVoice in commercial or real-world applications without further testing and development."

### M14 Chatterbox（Resemble AI）
- 網址：https://github.com/resemble-ai/chatterbox
- 重點：MIT；"As of August 2026, Chatterbox is retired research and is no longer maintained."；Multilingual V3 23 種以上語言含日中；每個輸出都有 Perth 浮水印（"Every audio file generated by Chatterbox includes" …）；要參考音。

### M15 Zonos
- 網址：https://github.com/Zyphra/Zonos
- 重點：Apache-2.0；"Zonos-v0.1 supports English, Japanese, Chinese, French, and German."；情緒（快樂、生氣、悲傷、恐懼）、語速、音高；參考音 10–30 秒；6 GB 以上 VRAM，混合模型要 30 系列以上。

### M16 MeloTTS
- 網址：https://github.com/myshell-ai/MeloTTS ；https://huggingface.co/myshell-ai/MeloTTS-Japanese
- 重點："This library is under MIT License, which means it is free for both commercial and non-commercial use."；英、西、法、中（可中英混合）、日、韓；CPU 即時；沒有情緒控制。

### M17 Piper（piper1-gpl）
- 網址：https://github.com/OHF-Voice/piper1-gpl
- 重點：GPL-3.0；每個聲音另有授權（docs/LICENSING.md，沒讀到）；有 C／C++ 函式庫；日文、中文有沒有聲音這一輪沒查到。

### M18 BreezyVoice（聯發科 MediaTek Research）
- 網址：https://github.com/mtkresearch/BreezyVoice ；模型 https://huggingface.co/MediaTek-Research/BreezyVoice ；示範 https://huggingface.co/spaces/Splend1dchan/BreezyVoice-Playground
- 重點：為台灣華語調整的參考音複製 TTS，「partially derived from CosyVoice」；可以用注音標記修正讀音（例 `[:ㄏㄠ3]`）；一定要參考音（逐字稿可選，沒有就用 Whisper 自動轉）；程式 Apache-2.0，HF 模型頁 "License: apache-2.0"；CPU 或 GPU。

### M19 sherpa-onnx
- 網址：https://github.com/k2-fsa/sherpa-onnx ；TTS 文件 https://k2-fsa.github.io/sherpa/onnx/tts/index.html
- 重點：Apache-2.0；Windows 等平台；C#（有 `dotnet-examples`）等十幾種語言的介面；TTS 支援 VITS（含 Piper）、Matcha、Kokoro、KittenTTS、ZipVoice 等；Unity 只有第三方的 `sherpa-onnx-unity`。

### M20 RTX 50 系列（sm_120）和 PyTorch
- 網址：PyTorch 論壇 https://discuss.pytorch.org/t/support-for-nvidia-rtx-5090-cuda-sm-120/223683 ；PyTorch 2.7 的釋出說明（搜尋摘要） https://pytorch.org/?p=3436
- 重點："PyTorch 2.7 introduces support for NVIDIA's new Blackwell GPU architecture and ships pre-built wheels for CUDA 12.8."；論壇建議用 2.7.0 以上、CUDA 12.8 以上的版本；有人在 Windows 上仍遇到問題（論壇回報）。

### M21 Apache License 2.0
- 網址：https://www.apache.org/licenses/LICENSE-2.0
- 原文（第 2 條）："a perpetual, worldwide, non-exclusive, no-charge, royalty-free, irrevocable copyright license"
- 說明：已經依 Apache-2.0 拿到的版本，授權不能收回。

---

## C：雲端服務和相關政策

### C1 Microsoft AI Services 的行為準則（含 Azure Speech）
- 網址：https://learn.microsoft.com/en-us/legal/ai-code-of-conduct （頁面更新 2026-12-03；文件版本 4.0 是 2026-05-01）
- 原文：
  - Sexually explicit content："Microsoft prohibits content that is erotic, pornographic, or otherwise sexually explicit, as well as the use of Microsoft AI Services in applications that are sexually explicit. This includes sexually suggestive content, depictions of sexual activity, and fetish content."
  - 使用限制第 13 條："For creating chatbots that (i) are erotic, romantic, or used for erotic or romantic purposes or (ii) are personas of specific people without their explicit consent; or to enable end users to create their own chatbots without oversight."
  - 揭露（第 3 條，摘）："Disclose when the output, decisions, or actions are generated by AI, including the synthetic nature of generated voices, …"
  - 說明：這份準則取代了舊的「Azure AI Speech text to speech」行為準則。
- 說明：管的不只是內容，還有「應用程式」本身 → 成人向的遊戲用 Azure 的聲音（連一般台詞）都有問題。

### C2 Azure 的 viseme
- 網址：https://learn.microsoft.com/en-us/azure/ai-services/speech-service/how-to-speech-synthesis-viseme （頁面更新 2026-11-30）
- 重點：22 個 viseme 編號＋時間（100 奈秒為單位）；3D 用 55 個臉部位置的 blend shape（60 FPS）；SVG 只支援 en-US；各語言是否支援見語言表。

### C3 Azure 的語言和聲音
- 網址：https://learn.microsoft.com/en-us/azure/ai-services/speech-service/language-support?tabs=tts
- 重點：zh-TW：`zh-TW-HsiaoChenNeural`（女）、`zh-TW-YunJheNeural`（男）、`zh-TW-HsiaoYuNeural`（女）、`zh-TW-HsiaoChen:DragonLatestNeural`（多語，預覽）；ja-JP：Nanami（風格 chat、cheerful、customerservice）、Aoi、Mayu、Shiori、Keita、Daichi、Naoki、Masaru 等，HD 版 Nanami、Masaru，預覽的 `ja-JP-Sakura:MAI-Voice-2-Flash`。

### C4 Azure 的價格
- 網址：https://azure.microsoft.com/en-us/pricing/details/speech/
- 重點：查證時單價顯示為「$-」（沒讀到數字）；Neural TTS 的免費層 "0.5 million characters free per month"。

### C5 Google 的生成式 AI 禁止使用政策
- 網址：https://policies.google.com/terms/generative-ai/use-policy （最後修改 2024-12-17；頁面預告 2027-01-05 更新）
- 原文："Do not engage in sexually explicit, violent, hateful, or harmful activities." "Sexually explicit content -- for example, content created for the purpose of pornography or sexual gratification."；"We may make exceptions to these policies based on educational, documentary, scientific, or artistic considerations."
- 說明：政策適用於「引用這份政策的 Google 產品」；Cloud TTS 是否引用，這一輪沒查到（見 open-questions）。

### C6 Google Cloud TTS：Chirp 3 HD
- 網址：https://docs.cloud.google.com/text-to-speech/docs/chirp3-hd ；配額頁（搜尋摘要） https://docs.cloud.google.com/text-to-speech/quotas
- 重點：支援 ja-JP、cmn-CN；**沒有 zh-TW／cmn-TW**（yue-HK 是預覽）；語速 0.25–2.0；`[pause]` 標記；SSML 支援 phoneme、sub 等，但 SSML 和聲音控制是預覽功能。配額頁："you can use the audio data files you create using Text-to-Speech in your applications or media in compliance with the Google Cloud Platform Terms of Service"。價格頁 https://cloud.google.com/text-to-speech/pricing 讀不到。

### C7 AWS 的使用政策
- 網址：https://aws.amazon.com/aup/ （"Last Updated: July 1, 2021"）；https://aws.amazon.com/ai/responsible-ai/policy/ （"Last Updated: January 13, 2025"）
- 原文：AUP 只有 "for any content or activity that promotes child sexual exploitation or abuse;"；Responsible AI Policy："including unauthorized impersonation and non-consensual sexual imagery"、"for harm or abuse of a minor, including grooming and child sexual exploitation"。
- 說明：沒有一般的成人內容條款；Responsible AI Policy 是否涵蓋 Polly 頁面沒寫。

### C8 Amazon Polly
- 網址：聲音表 https://docs.aws.amazon.com/polly/latest/dg/available-voices.html ；speech marks https://docs.aws.amazon.com/polly/latest/dg/speechmarks.html
- 重點：日文 Mizuki（standard）、Takumi（neural＋standard）、Kazuha（neural）、Tomoko（neural），都沒有 generative；中文只有 cmn-CN Zhiyu、粵語 yue-CN Hiujin，**沒有台灣**；"Speechmarks are available when using neural, long-form, or standard text-to-speech engines."（可以給 viseme 做嘴型）。

### C9 OpenAI
- 網址：使用政策 https://openai.com/policies/usage-policies/ （"Effective: November 20, 2026"；2026-10-21 更新）；TTS 指南 https://developers.openai.com/api/docs/guides/text-to-speech
- 使用政策：沒有單獨的成人內容條款；有 "sexual violence or non-consensual intimate content"、未成年相關的禁止（"underaged sexual or violent roleplay" 等）；"use of someone's likeness, including their photorealistic image or voice, without their consent"。
- TTS：`gpt-4o-mini-tts`、`tts-1`、`tts-1-hd` **"will shut down on January 6, 2027"**，建議改用 Realtime API 的 `gpt-realtime-2.1-mini`；13 個內建聲音；"Voices are currently optimized for English."；可以用指示控制口音、情緒、語速、語氣、悄悄話；PCM 是 24kHz；使用政策要求 "provide a clear disclosure to end users that the TTS voice they are hearing is AI-generated"；自訂聲音要有說話者本人的同意錄音。

### C10 ElevenLabs
- 網址：使用政策 https://elevenlabs.io/use-policy （"Last Updated: 09 October 2026"）；價格 https://elevenlabs.io/pricing/api ；能不能公開 https://elevenlabs.io/docs/help-center/legal/can-i-publish-the-content-i-generate-on-the-platform ；時間戳 https://elevenlabs.io/docs/api-reference/text-to-speech-with-timestamps
- 使用政策第 6 節原文："You may not use our Services to create or distribute certain forms of sexual or graphic content. This includes:" "Visual depictions of explicit sexual acts" "Erotic material involving incest, bestiality, or necrophilia" "Non-consensual intimate content" "Gratuitous graphic or gory content that revels in serious injury, death, or abuse"
- 未成年："You must be at least 18 to have an ElevenLabs account." "Apps, products, or experiences directed at individuals under 18 are prohibited"
- 複製聲音：禁止 "Cloning, synthesizing, or impersonating the voice, identity, or likeness of any living individual" without "explicit and informed consent or other valid authorization."
- 價格：Eleven v3、Multilingual v2 每 1,000 字元 0.08 美元；Flash／Turbo 0.04；方案 Free（v3 每月 10,000 字元）、Starter 6 美元（75,000）、Creator 22 美元（275,000）、Pro 99 美元…（照列的順序對應）。
- 授權（help center，搜尋摘要）：免費方案不能商用、公開要標示 "elevenlabs.io" 或 "11.ai"；付費期間產生的可以商用（"provided you're not using Beta Services"）。
- Voice Design：二手資料說 `eleven_ttv_v3`（70+ 語言、支援 audio tags）和 `eleven_multilingual_ttv_v2`（29 語言），官方文件說 32 種語言——說法不一；官方 Voice Design 文件頁查證時回 403。
- 時間戳：`/v1/text-to-speech/{voice_id}/with-timestamps` 回傳每個字元的開始、結束秒數（搜尋摘要）。

### C11 MiniMax
- 網址：Voice Design API https://platform.minimax.io/docs/api-reference/voice-design-design ；音樂的條款 https://www.minimax.io/audio/doc/terms-of-service-music.html
- 重點：有 Voice Design；**語音 API 的成人內容條款查不到**（只有音樂條款的「只能合法使用」）。

### C12 Fish Audio（雲端）
- 網址：https://fish.audio/terms ；企業條款 https://fish.audio/enterprise-terms/
- 重點：查證時沒讀到完整的禁止事項；**成人內容的規定查不到**。

### C13 Anthropic 的使用政策（D 路線用語言模型時）
- 網址：https://www.anthropic.com/legal/aup （"Effective Dec 8, 2026"）
- 原文："Do Not Generate Sexually Explicit Content"：禁止 "Depict or request sexual intercourse or sex acts" "Generate content related to sexual fetishes or fantasies" "Facilitate, promote, or depict incest or bestiality" "Engage in erotic chats"；面向消費者的聊天機器人 "must disclose to users that they are interacting with AI rather than a human"。
- 說明：之後成人內容層的台詞若要用語言模型翻譯，也要看這類條款。

### C14 Steam 的 AI 內容規則（二手）
- 網址：GamingOnLinux（2026-01-17） https://gamingonlinux.com/2026/01/valve-tweak-steam-ai-disclosure-form-for-developers-to-clarify-its-for-content-consumed-by-players ；2024 年的報導（搜尋摘要） https://www.theregister.com/2024/01/10/developers_steam_ai/ 、 https://techradar.com/gaming/steam-softens-its-stance-on-ai-generated-content-opening-the-floodgates-to-the-vast-majority-of-games-that-use-it
- 重點：開發者要申報「預先產生（Pre-Generated）」和「執行時產生（Live-Generated）」的 AI 內容；執行時產生的要說明防護措施；**用執行時產生的 AI 做 "Adult Only Sexual Content" 是禁止的**（2024 年的多家報導轉述）；2026-01 表單改成只管玩家實際看到、聽到的內容，例子包含 "artwork, sound, narrative, localization"。
- 說明：Valve 的原文頁面（steampowered、steamcommunity）查證時工具讀不到內容。這個遊戲目前不販售，只是先記下來。

---

## Y、U：Yarn Spinner、Unity、嘴型

### Y1 Yarn Spinner：語音和在地化的範例說明
- 網址：https://docs.yarnspinner.dev/yarn-spinner-for-unity/samples/sample-guide-voice-over-and-localisation
- 重點：有兩種 line provider（`BuiltinLocalisedLineProvider`、`UnityLocalisedLineProvider`）；內建的做法是每個語言一個資料夾、資產的名稱要對上行編號；Unity Localization 的做法用 Asset Table（Window -> Yarn Spinner -> Add Assets To Table Collection）；`VoiceOverPresenter` 會檢查這一行有沒有聲音資產，有就直接播；`LocalizedLine` 有一個可以放任何 Unity 物件的 `Asset` 欄位。

### Y2 Yarn Spinner：資產和在地化
- 網址：https://docs.yarnspinner.dev/yarn-spinner-for-unity/assets-and-localization
- 原文：行編號的例子 `#line:1a64a5`；「select your Yarn Project, and click 'Add Line Tags to Scripts'」、會 "re-write all of the script files, adding a line ID to any line that doesn't already have one"；"You can't generate a strings file unless all of the lines in all of the scripts in the Yarn Project have a line ID."

### Y3 Yarn Spinner：內建的在地化
- 網址：https://docs.yarnspinner.dev/yarn-spinner-for-unity/assets-and-localization/inbuilt-localisation
- 重點：每個在地化有自己的資產資料夾；line provider 負責依行和語言取得資產；**文字和語音可以設不同的語言**；某個語言沒有資產時退回基準語言。（頁面沒寫版本號。）

### Y4 `VoiceOverPresenter` 的 API
- 網址：https://docs.yarnspinner.dev/api/csharp/yarn.unity/yarn.unity.voiceoverpresenter
- 重點：`audioSource`、`endLineWhenVoiceoverComplete`、`fadeOutTimeOnLineFinish`、`waitTimeBeforeLineStart`、`waitTimeAfterLineComplete`。

### Y5 `BuiltinLocalisedLineProvider` 的 API
- 網址：https://docs.yarnspinner.dev/api/csharp/yarn.unity/yarn.unity.builtinlocalisedlineprovider
- 重點：公開屬性 `AssetLocaleCode`、`LocaleCode`（頁面沒有說明文字）。

### Y6 字串表的 `lock` 欄
- 網址：https://docs.yarnspinner.dev/api/csharp/yarn.unity/yarn.unity.stringtableentry/yarn.unity.stringtableentry.lock （2.x 的文件說得最清楚；3.x 是否完全一樣沒查到）
- 重點（搜尋摘要）：`lock` 是原文 SHA-256 的前 8 個字元；翻譯的那一列會複製基準的 `lock`，兩者不同就代表翻譯過期。

### U1 Unity 6 的 AudioClip 匯入設定
- 網址：https://docs.unity.com/en-us/engine/6000.0/manual/audio/reference/class-audio-clip （舊網址轉址過來）
- 原文（摘）：Force To Mono "Enable to mix multi-channel audio down to a mono track before packing occurs."；Decompress On Load 的 Vorbis 約 "ten times more memory than keeping them compressed"；Streaming "uses a minimal amount of memory"、每個串流檔 "an overhead of approximately 200KB"；Vorbis／MP3 "Create smaller files but lower quality audio compared to PCM audio"；品質滑桿："Start with high-quality compression and gradually reduce the setting until you notice the sound quality drops. Then, increase it again slightly until the perceived loss of quality disappears."；Preload Audio Data 關掉時 Play 會動態載入、大檔可能延遲。

### U2 uLipSync
- 網址：https://github.com/hecomi/uLipSync
- 重點：MIT；在 `OnAudioFilterRead()` 讀正在播的聲音、算 MFCC，和設定檔裡五個母音比對，驅動 blend shape；VRM 0.x 用 `uLipSyncBlendShapeVRM`、VRM 1.0 用 `uLipSyncExpressionVRM`（`USE_VRM10`）；可以事先烘成 `BakedData`、Timeline、AnimationClip；需要 Burst、Mathematics 套件；其他語言的準度官方沒寫。

---

## G：業界的部分語音例子

### G1 Game Informer：開發者談 Octopath Traveler 的部分語音（2018-07-17）
- 網址：https://gameinformer.com/2018/07/17/developers-weigh-in-on-octopath-travelers-partial-spoken-dialogue
- 原文："In these moments, characters offer just one or two words (and maybe even a grunt) instead of saying their lines."；念的 "I am ready" 和字幕 "Let the show begin" 對不上的例子；開發者的理由：預算和時程（"it was a budget/timeline thing"）、"doing the facial animation for ALL lines just wasn't feasible"、"recording every line of dialogue can massively impact your dev schedule"、"voice overs hold content hostage at a time when iteration is most valuable"。

### G2 Voice Grunting（粉絲 wiki，二手）
- 網址：https://tropedia.fandom.com/wiki/Voice_Grunting （TV Tropes 本站 https://tvtropes.org/pmwiki/pmwiki.php/Main/VoiceGrunting 查證時回 403）
- 重點（搜尋摘要）：Baldur's Gate 系列 "just the first sentence or page of dialog being spoken in a conversation"；薩爾達（曠野之息）大多用語氣聲、只有主要角色的過場是完整語音。

### G3 Famitsu：『美術部カノジョ』女主角四人的完整語音（2026-11）
- 網址：https://www.famitsu.com/article/202611/95247
- 原文（搜尋摘要）：「フルボイスの対象はヒロイン4名のみとなっており、サブキャラクターへのボイス実装は現状未定です。」

---

## P：專案內的檔案（不是網路來源；2026-12-10 讀）

| 檔案 | 讀到的 |
|---|---|
| `E:\Dev\TestGame2\DESIGN.md` §1、§3、§5 第八批 | 內容規則 R1–R18、分工和三種訊號、第八批的主軸和小傳摘要 |
| `E:\Dev\hb\tools-story\results\bible.md` | 她的小傳：24 歲、企劃、說話的方式和口頭禪、三個階段的示範台詞 |
| `E:\Dev\hb\tools-lines\results\readthrough.md` 前三場 | 台詞實際的樣子（短句、「……」、累的時候的說法） |
| `Homebound/Packages/manifest.json` | Yarn Spinner `#v3.3.2`、UniVRM `v0.131.4`（VRM10 套件） |
| `Assets/Homebound/Dialogue/Homebound.yarnproject` | `"baseLanguage": "zh-TW"`、`"localisation": {}` |
| `Assets/Homebound/Dialogue/**/*.yarn`（用指令數的） | 「她:」1,938 行（1,892 種）、約 27,700 字（不含標點）、平均 14.3 字；長度分佈 0–4 字 114、5–9 字 324、10–14 字 585、15–19 字 554、20–24 字 248、25 字以上 120；`#line:` 0 個；`title:` 263 個、有她台詞的 244 個；含 `{…}` 的 10 行；「你:」6 行；選項 `->` 671 個 |
| `Scripts/Runtime/Dialogue/DialogueHost.cs` | `DialogueRunner`＋`BuiltinLocalisedLineProvider`，設定 `LocaleCode`、`AssetLocaleCode` |
| `Scripts/Runtime/Dialogue/DialogueView.cs` | 自己的 `DialoguePresenterBase`，`RunLineAsync(LocalizedLine line, LineCancellationToken token)` |
| `Scripts/Runtime/Audio/AudioService.cs` | 「用 AudioSource.volume 相乘，不用 AudioMixer」；環境、音效、介面、音樂四個群組 |
