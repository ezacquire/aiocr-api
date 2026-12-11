# ezAcquire AI+OCR Flex — 開發者 API 使用說明

本文件說明如何使用 **開發者 API 金鑰（API Key）** 呼叫 ezAcquire AI+OCR Flex 的辨識 API，將文件影像轉為結構化 JSON。

---

## 1. 概觀

- 服務以 **RESTful API** 提供文件影像辨識（發票、身分證、護照、醫療收據、公文、全文辨識…）。
- 你只需要一把 **API 金鑰**（`flex_live_` 前綴），即可從自己的程式（Python / C# / Java / 任何 HTTP client）呼叫。
- 每成功辨識**一份文件**，會從你帳戶的**剩餘次數**扣除 **1 次**（見 [§7 計費](#7-計費)）。

---

## 2. 前置作業：取得 API 金鑰

1. 登入 ezAcquire AI+OCR Flex 網頁控制台。
2. 到左側選單 **「開發者 API 金鑰」**。
3. 輸入金鑰別名（例如 `Amy`、`Bob`）→ 點「產生 API 金鑰」。
4. 複製產生的金鑰（格式 `flex_live_xxxxxxxx...`）並**妥善保管**。

> ⚠️ **金鑰等同你的帳戶密碼**：請勿寫死在前端、勿提交進公開的版本庫、勿外流。金鑰外洩者可用你的剩餘次數辨識。若外洩，請到金鑰管理頁**撤銷**該把金鑰。
>
> 金鑰的**產生 / 撤銷**只能在網頁控制台操作（需登入），無法用 API 金鑰本身管理金鑰。

---

## 3. API 服務位址（Base URL）

所有 API 請求都送往我方 API 服務位址 `https://aiocr.io`。以下文件與範例皆以此為基底位址。

---

## 4. 驗證方式

每個請求都必須在 HTTP 標頭帶上你的 API 金鑰：

```
Authorization: Bearer flex_live_xxx
```

（`Bearer` 與金鑰之間要有一個空格。）帶了**無效 / 格式錯誤**的金鑰 → 回 **401**。

> 每次成功辨識會從你 API 金鑰所屬帳號的剩餘次數扣除（見 [§7](#7-計費)）。請妥善保管金鑰、勿外流。

---

## 5. 端點：辨識文件

| 項目 | 內容 |
| :--- | :--- |
| 方法 / URL | `POST https://aiocr.io/api/ocr/process` |
| 內容型別 | `multipart/form-data` |
| 表單欄位 | `document_type`（字串，必填）、`files`（一或多個檔案；欄位名固定為 `files`） |

- **`document_type`**：文件類型代碼，須為系統已定義的類型（見 [§6](#6-document_type-文件類型)）。
- **`files`**：要辨識的影像檔（欄位名固定為 `files`）。⚠️ **開發者 API 每次請求辨識「一份文件」**：
  - **一般類型**：一份文件 = **1 張影像**。要辨識多份 → **分多次請求**（見 [§10](#10-快速開始curl)）。
  - **`id_card`（身分證）例外**：一份可帶 **2 張**（正面 + 背面），會**合併成一份**辨識；只傳單面也可以。
  - **`official_doc`（公文）例外**：一份公文可上傳**最多 10 張影像**（請依頁序上傳），**或 1 個 PDF 檔**（只辨識前 10 頁；超過的部分不辨識，回應會附提示，見 [§8.1](#81-成功回應http-200)），會**合併成一份**辨識。影像與 PDF 不可混合上傳，一次也只能上傳 1 個 PDF，否則回 **422**。
  - 超過上限（一般類型 1 張 / 身分證 2 張 / 公文 10 張）→ 回 **422**，`detail` 會提示「多張請分次請求」。

---

## 6. document_type 文件類型

目前支援的代碼（英文代碼 → 中文說明）：

| 代碼 | 說明 |
| :--- | :--- |
| `invoice` | 發票 |
| `id_card` | 身分證（多檔合併） |
| `passport` | 護照 |
| `receipt` | 醫療收據 |
| `ocr` | 全文辨識 |
| `mdc` | 診斷證明書 |
| `apm` | 相驗屍體證明書 |
| `cod` | 死亡證明書 |
| `official_doc` | 公文（多頁合併，支援 PDF） |

> 最新、完整的類型清單可打**公開端點**（免金鑰）取得：
> ```
> GET https://aiocr.io/api/schemas
> ```

---

## 7. 計費

- 依**次數**計費：每成功辨識**一份文件**扣 **1 次**。
- **一份文件 = 1 次**：一般類型每次請求 1 張影像 = 1 次；`id_card`（身分證）正反面 2 張**合併為一份 = 1 次**（只傳單面也是 1 次）；`official_doc`（公文）不論上傳幾張影像或 PDF 有幾頁，**一份公文 = 1 次**。
- 次數從**你 API 金鑰所屬帳號的剩餘次數**扣除；剩餘次數不足回 **402**（不會辨識、不扣除）。
- 只有**成功**的辨識才扣除次數；辨識失敗不扣除。
- 儲值次數請洽我方服務人員。

> 📌 **計費方式變更**：自 **2026 年 10 月 20 日**起，計費方式由「金額（NT$ 2 / 張影像）」改為「次數（每份文件 1 次）」。原有帳戶餘額**以 1:1 直接轉為次數**（例如原餘額 50 元 → 50 次）。API 回應的欄位名稱不變，`metrics.cost`、`new_balance` 的單位改為「次」（見 [§8.1](#81-成功回應http-200)）。

---

## 8. 回應格式

API 回應分為兩種情況：
- **成功回應（HTTP 200）**：請求成功完成，回傳辨識結果與本次計費資訊。
- **失敗回應**：請求或辨識過程發生問題，依錯誤類型回傳對應的 HTTP Status Code。

### 8.1 成功回應（HTTP 200）

當請求成功處理時回傳 `HTTP 200`。因每次請求只辨識一份文件（`id_card` 正反面合併為一份），`results[]` 通常只有 **1 筆**。範例：

```jsonc
{
  "success": true,
  "document_type": "invoice",
  "results": [
    {
      "index": 0,
      "label": "invoice.jpg",
      "status": "SUCCESS",
      "extracted_data": { "vendor_name": "…", "total_amount": "…", "items": [ /* … */ ] }
    }
  ],
  "summary": { "total": 1, "succeeded": 1, "failed": 0 },
  "metrics": { "page_count": 1, "cost": 1 },
  "new_balance": 249
}
```

#### 重要欄位

| 類別 | 欄位 | 說明 |
| :--- | :--- | :--- |
| 辨識結果 | `results[]` | **實際辨識結果，請以此欄位為準。** 每筆代表一份辨識結果。 |
| 辨識結果 | `results[].status` | `SUCCESS` 辨識成功；`FAILED` 辨識失敗。 |
| 辨識結果 | `results[].extracted_data` | 僅 `status = SUCCESS` 時提供，內容即該份文件的辨識結果。 |
| 辨識結果 | `results[].reason` / `message` | 僅 `status = FAILED` 時提供，說明該份文件的失敗原因。 |
| 處理統計 | `summary` | 整體統計（`total` / `succeeded` / `failed`）。開發者 API 每次請求辨識一份文件，成功回應時通常為 `1 / 1 / 0`。 |
| 計費資訊 | `metrics.cost` | 本次扣除的**次數**（成功辨識一份文件為 `1`）。 |
| 計費資訊 | `new_balance` | 扣除後帳戶的**剩餘次數**。 |
| 參考資訊 | `metrics.page_count` | 本次實際處理的影像頁數，**僅供參考，計費以 `metrics.cost` 為準**（例如身分證正反面 `page_count` 為 `2`，`cost` 為 `1`；公文多張影像為影像張數，PDF 為實際辨識的頁數，最多 `10`）。 |
| 提示資訊 | `notice` | 選填，需要提醒時才會出現。例如公文 PDF 超過 10 頁：「PDF 超過 10 頁上限（偵測約 N 頁），僅辨識前 10 頁。」 |
| 提示資訊 | `truncated_to_first` | 選填，出現 `notice` 時為 `true`，表示本次只辨識了部分內容。 |

> 欄位名稱沿用既有命名以維持相容；`cost`、`new_balance` 自 2026-10-20 起的單位為「次」，**不是金額**。

> **注意：** `summary` 僅為整體統計；每份文件的辨識結果請以 `results[]` 為準。

### 8.2 失敗回應

當請求無法正常完成時，依錯誤類型回傳對應的 HTTP Status Code：

| HTTP | 意義 | 說明 |
| :---: | :--- | :--- |
| `400` | 參數錯誤 | 請求參數不符規範，例如使用未定義的 `document_type`。 |
| `401` | 驗證失敗 | API 金鑰無效或格式錯誤。 |
| `402` | 剩餘次數不足 | 帳戶剩餘次數不足，本次不辨識、也不扣除次數。 |
| `422` | 無法處理 | 例如：上傳張數超過該類型上限（多張請分次，見 [§5](#5-端點辨識文件)）；公文的 PDF 與影像混合上傳、上傳多個 PDF、PDF 無法讀取（可能已加密或檔案損毀）、內容可能不是公文或影像不清晰；或該次所有文件皆辨識失敗。`detail` 會說明原因。 |
| `429` | AI 服務繁忙 / 配額限制 | AI 服務供應商暫時繁忙或達配額（**非我方對你的呼叫頻率限制**）；回應含 `Retry-After`（秒），等待後重試。 |
| `503` | 服務暫時無法使用 | AI 服務供應商暫時忙碌，請稍後再試。 |

失敗回應內容為：

```json
{ "detail": "…錯誤訊息…" }
```

---

## 9. 限制與注意事項

- **PDF 目前只有 `official_doc`（公文）支援**：其他類型僅支援影像（JPG / PNG / TIFF / BMP 等），上傳 PDF 回 **422**。
- **開發者 API 每次一張**：每個請求只辨識 **1 張**影像；`id_card`（身分證）可 **2 張**（正反面）；`official_doc`（公文）可一次上傳**最多 10 張影像或 1 個 PDF**（見 [§5](#5-端點辨識文件)）。超過即回 **422**，多張請**分次請求**（見 [§10](#10-快速開始curl) 的迴圈寫法）。
- **請上傳清晰、完整的文件影像**：非文件或模糊的影像可能辨識失敗（回 `FAILED`，**不扣除次數**）。
- **辨識逾時**：單次辨識可能需數秒到數十秒（複雜類型如診斷證明書更久），請將 client 逾時設得足夠長（建議 ≥ 300 秒）。
- **呼叫頻率**：本 API 無我方連線頻率限制；唯 AI 服務供應商繁忙 / 達配額時可能回 429（見 [§8.2](#82-失敗回應)），請依 `Retry-After` 重試。

---

## 10. 快速開始（curl）

### 單張影像（一般類型）

```bash
curl -X POST https://aiocr.io/api/ocr/process \
  -H "Authorization: Bearer flex_live_xxx" \
  -F "document_type=invoice" \
  -F "files=@/path/to/invoice.jpg"
```

Windows PowerShell：

```bash
curl.exe -X POST https://aiocr.io/api/ocr/process -H "Authorization: Bearer flex_live_xxx" -F "document_type=invoice" -F "files=@C:\path\to\invoice.jpg"
```

### 身分證（正反面，一次 2 張）

`id_card` 可一次帶 **2 張**（正 + 反），會**合併成一份**辨識（只傳單面也可以）：

```bash
curl -X POST https://aiocr.io/api/ocr/process \
  -H "Authorization: Bearer flex_live_xxx" \
  -F "document_type=id_card" \
  -F "files=@/path/to/id_front.jpg" \
  -F "files=@/path/to/id_back.jpg"
```

### 公文：多張影像（一次送出，依頁序）

`official_doc` 可一次帶**最多 10 張**影像，請**依頁序**上傳，會**合併成一份**辨識：

```bash
curl -X POST https://aiocr.io/api/ocr/process \
  -H "Authorization: Bearer flex_live_xxx" \
  -F "document_type=official_doc" \
  -F "files=@/path/to/page_1.jpg" \
  -F "files=@/path/to/page_2.jpg" \
  -F "files=@/path/to/page_3.jpg"
```

Windows PowerShell：

```bash
curl.exe -X POST https://aiocr.io/api/ocr/process -H "Authorization: Bearer flex_live_xxx" -F "document_type=official_doc" -F "files=@C:\path\to\page_1.jpg" -F "files=@C:\path\to\page_2.jpg" -F "files=@C:\path\to\page_3.jpg"
```

### 公文：PDF

`official_doc` 可上傳 **1 個 PDF**（只辨識前 10 頁；超過時回應附 `notice`，見 [§8.1](#81-成功回應http-200)）：

```bash
curl -X POST https://aiocr.io/api/ocr/process \
  -H "Authorization: Bearer flex_live_xxx" \
  -F "document_type=official_doc" \
  -F "files=@/path/to/official_doc.pdf"
```

Windows PowerShell：

```bash
curl.exe -X POST https://aiocr.io/api/ocr/process -H "Authorization: Bearer flex_live_xxx" -F "document_type=official_doc" -F "files=@C:\path\to\official_doc.pdf"
```

### 多張影像 → 分多次請求（每次一張）

開發者 API **每次請求只辨識一張**影像。要辨識多張，請對每張各送**一次請求**（一次塞多張的非 `id_card` 類型會被擋 **422**）：

```bash
# bash：逐張各送一次請求
for f in invoice_1.jpg invoice_2.jpg invoice_3.jpg; do
  curl -X POST https://aiocr.io/api/ocr/process \
    -H "Authorization: Bearer flex_live_xxx" \
    -F "document_type=invoice" \
    -F "files=@/path/to/$f"
done
```

> 程式化的「多張分次」寫法，請見 [§11](#11-各語言範例) 各語言範例中的 `recognize_many`（**同時併發**送出多個單張請求，模擬批次）。

---

## 11. 各語言範例

聚焦「用金鑰呼叫 `/api/ocr/process`」的最小可執行範例：

| 語言 | 路徑 |
| :--- | :--- |
| Python | [`examples/python/ocr_example.py`](examples/python/ocr_example.py) |
| C# (.NET) | [`examples/csharp/OcrExample.cs`](examples/csharp/OcrExample.cs) |
| Java | [`examples/java/OcrExample.java`](examples/java/OcrExample.java) |

每個範例都在檔案開頭以變數集中設定 `BASE_URL`、`API_KEY`、`DOCUMENT_TYPE`、檔案路徑，請自行代換。
