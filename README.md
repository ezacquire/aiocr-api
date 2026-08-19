# ezAcquire AI+OCR Flex — 開發者 API 使用說明

本文件說明如何使用 **開發者 API 金鑰（API Key）** 呼叫 ezAcquire AI+OCR Flex 的辨識 API，將文件影像轉為結構化 JSON。

---

## 1. 概觀

- 服務以 **RESTful API** 提供文件影像辨識（發票、身分證、護照、收據、全文辨識…）。
- 你只需要一把 **API 金鑰**（`flex_live_` 前綴），即可從自己的程式（Python / C# / Java / 任何 HTTP client）呼叫。
- 每次成功辨識會依頁數從你帳戶餘額扣款（見 [§7 計費](#7-計費)）。

---

## 2. 前置作業：取得 API 金鑰

1. 登入 ezAcquire AI+OCR Flex 網頁控制台。
2. 到左側選單 **「開發者 API 金鑰」**。
3. 輸入金鑰別名（例如 `Amy`、`Bob`）→ 點「產生 API 金鑰」。
4. 複製產生的金鑰（格式 `flex_live_xxxxxxxx...`）並**妥善保管**。

> ⚠️ **金鑰等同你的帳戶密碼**：請勿寫死在前端、勿提交進公開的版本庫、勿外流。金鑰外洩者可用你的餘額辨識。若外洩，請到金鑰管理頁**撤銷**該把金鑰。
>
> 金鑰的**產生 / 撤銷**只能在網頁控制台操作（需登入），無法用 API 金鑰本身管理金鑰。

---

## 3. API 服務位址（Base URL）

所有 API 請求都送往我們提供的服務位址。本文件與範例以 `{BASE_URL}` 表示，請替換為**我方提供給你的實際 API 服務位址**（例如 `https://<your-domain>`）。

---

## 4. 驗證方式

每個 API 請求都必須在 HTTP 標頭帶上你的 API 金鑰：

```
Authorization: Bearer flex_live_xxx
```

（`Bearer` 與金鑰之間要有一個空格。）未帶或帶錯金鑰 → 回 **401**。

---

## 5. 端點：辨識文件

| 項目 | 內容 |
| :--- | :--- |
| 方法 / URL | `POST {BASE_URL}/api/ocr/process` |
| 內容型別 | `multipart/form-data` |
| 表單欄位 | `document_type`（字串，必填）、`files`（一或多個檔案；欄位名固定為 `files`） |

- **`document_type`**：文件類型代碼，須為系統已定義的類型（見 [§6](#6-document_type-文件類型)）。
- **`files`**：要辨識的影像檔。可帶多個（欄位名都用 `files`）：
  - 一般類型：**每張影像各自辨識、各自計費**，回傳 `results[]` 逐張結果。
  - `id_card`（身分證）：多檔會**合併成一份**辨識（適合正反面一起上傳）。

---

## 6. document_type 文件類型

目前支援的代碼（英文代碼 → 中文說明）：

| 代碼 | 說明 |
| :--- | :--- |
| `invoice` | 發票 |
| `id_card` | 身分證（多檔合併） |
| `passport` | 護照 |
| `receipt` | 收據 |
| `ocr` | 全文辨識 |
| `mdc` | 診斷證明書 |
| `APM` | 驗屍證明書 |
| `COD` | 死亡證明書 |

> 最新、完整的類型清單可打**公開端點**（免金鑰）取得：
> ```
> GET {BASE_URL}/api/schemas
> ```

---

## 7. 計費

- 依**頁數**計費：目前 **NT$ 2 / 頁**（單價未來可能調整，以實際扣款為準）。
- 影像檔一律視為 **1 頁**；多張影像＝多頁，逐張計費。
- 費用從**你 API 金鑰所屬帳號的餘額**扣除；餘額不足回 **402**（不會辨識、不扣款）。
- 只有**成功**的辨識才扣款；失敗（如非文件被字數守門擋下）不扣款。

---

## 8. 回應格式

### 成功（HTTP 200）

至少一張成功即回 200。範例：

```jsonc
{
  "success": true,
  "guest": false,
  "document_type": "invoice",
  "results": [
    {
      "index": 0,
      "label": "invoice_a.jpg",
      "status": "SUCCESS",
      "extracted_data": { "vendor_name": "…", "total_amount": "…", "items": [ /* … */ ] }
    },
    {
      "index": 1,
      "label": "bad.jpg",
      "status": "FAILED",
      "reason": "char_check",
      "message": "此影像可能不是文件，已略過辨識。"
    }
  ],
  "summary": { "total": 2, "succeeded": 1, "failed": 1 },
  "metrics": { "page_count": 1, "cost": 2.0 },
  "new_balance": 5535.5
}
```

**重點欄位：**
- `results[]`：逐張結果（**辨識結果以此為準**）。每筆的 `status`（`SUCCESS` / `FAILED`）決定是否有 `extracted_data`；成功筆的 `extracted_data` 即該張的辨識內容，失敗筆帶 `reason` / `message`。
- `summary`：`total` / `succeeded` / `failed` 張數統計。
- `metrics.page_count`：本次計費頁數；`metrics.cost`：本次扣款金額。
- `new_balance`：扣款後帳戶餘額。

### 失敗

| HTTP | 意義 | 說明 |
| :---: | :--- | :--- |
| 400 | 參數錯誤 | 未定義的 `document_type` 等 |
| 401 | 驗證失敗 | 金鑰缺失/無效/格式錯 |
| 402 | 餘額不足 | 不會辨識、不扣款 |
| 422 | 全部失敗 | 批次內每張都失敗（`detail` 說明各張原因） |
| 429 | 過於頻繁 | 觸發限流；回應含 `Retry-After`（秒），請等待後重試 |
| 503 | 供應商忙碌 | AI 服務暫時忙碌，請稍後重試 |

失敗回應的內容為：`{ "detail": "…錯誤訊息…" }`。

> **429 重試建議**：讀取回應標頭 `Retry-After`（秒），等待該秒數後再重試，並建議加上指數退避（exponential backoff）。

---

## 9. 限制與注意事項

- **PDF 目前一律擋**：初版僅支援影像（JPG / PNG / TIFF / BMP 等）；上傳 PDF 會被擋（連偽造 content-type 也擋）。PDF 逐頁辨識為未來功能。
- **單次張數上限**：每個請求可上傳的影像張數有上限，超過會被擋（不處理）。
- **字數守門**：辨識前會先偵測影像是否為「有文字的文件」，字數過少（疑似非文件）會被擋下該張並回失敗（**不扣款**）。
- **辨識逾時**：單次辨識可能需數秒到數十秒（複雜類型如診斷證明書更久），請將 client 逾時設得足夠長（建議 ≥ 300 秒）。
- **限流**：短時間內連續呼叫可能回 429（見上）。

---

## 10. 快速開始（curl）

### 單張影像

```bash
curl -X POST {BASE_URL}/api/ocr/process \
  -H "Authorization: Bearer flex_live_xxx" \
  -F "document_type=invoice" \
  -F "files=@/path/to/invoice.jpg"
```

Windows PowerShell：

```bash
curl.exe -X POST {BASE_URL}/api/ocr/process -H "Authorization: Bearer flex_live_xxx" -F "document_type=invoice" -F "files=@C:\path\to\invoice.jpg"
```

### 多張影像

每個檔案都用一個獨立的 `-F "files=@..."`（欄位名都是 `files`）：

```bash
curl -X POST {BASE_URL}/api/ocr/process \
  -H "Authorization: Bearer flex_live_xxx" \
  -F "document_type=invoice" \
  -F "files=@/path/to/invoice_1.jpg" \
  -F "files=@/path/to/invoice_2.jpg" \
  -F "files=@/path/to/invoice_3.jpg"
```

Windows PowerShell：

```bash
curl.exe -X POST {BASE_URL}/api/ocr/process -H "Authorization: Bearer flex_live_xxx" -F "document_type=invoice" -F "files=@C:\path\to\invoice_1.jpg" -F "files=@C:\path\to\invoice_2.jpg" -F "files=@C:\path\to\invoice_3.jpg"
```

> 多張影像會**逐張各自辨識、各自計費**，回應的 `results[]` 會有對應筆數（上例為 3 筆，每張一筆）。
> 例外：`id_card`（身分證）多檔會**合併成一份**辨識（正反面一起上傳）。

---

## 11. 各語言範例

聚焦「用金鑰呼叫 `/api/ocr/process`」的最小可執行範例：

| 語言 | 路徑 |
| :--- | :--- |
| Python | [`examples/python/ocr_example.py`](examples/python/ocr_example.py) |
| C# (.NET) | [`examples/csharp/OcrExample.cs`](examples/csharp/OcrExample.cs) |
| Java | [`examples/java/OcrExample.java`](examples/java/OcrExample.java) |

每個範例都在檔案開頭以變數集中設定 `BASE_URL`、`API_KEY`、`DOCUMENT_TYPE`、檔案路徑，請自行代換。
