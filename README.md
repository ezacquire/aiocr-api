# ezAcquire AI+OCR Flex — 開發者 API 使用說明

本文件說明如何使用 **開發者 API 金鑰（API Key）** 呼叫 ezAcquire AI+OCR Flex 的辨識 API，將文件影像轉為結構化 JSON。

---

## 1. 概觀

- 服務以 **RESTful API** 提供文件影像辨識（發票、身分證、護照、收據、全文辨識…）。
- 你只需要一把 **API 金鑰**（`flex_live_` 前綴），即可從自己的程式（Python / C# / Java / 任何 HTTP client）呼叫。
- 每次成功辨識會依張數從你帳戶餘額扣款（見 [§7 計費](#7-計費)）。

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

每個請求都必須在 HTTP 標頭帶上你的 API 金鑰：

```
Authorization: Bearer flex_live_xxx
```

（`Bearer` 與金鑰之間要有一個空格。）帶了**無效 / 格式錯誤**的金鑰 → 回 **401**。

> 每次成功辨識會從你 API 金鑰所屬帳號的餘額計費（見 [§7](#7-計費)）。請妥善保管金鑰、勿外流。

---

## 5. 端點：辨識文件

| 項目 | 內容 |
| :--- | :--- |
| 方法 / URL | `POST {BASE_URL}/api/ocr/process` |
| 內容型別 | `multipart/form-data` |
| 表單欄位 | `document_type`（字串，必填）、`files`（一或多個檔案；欄位名固定為 `files`） |

- **`document_type`**：文件類型代碼，須為系統已定義的類型（見 [§6](#6-document_type-文件類型)）。
- **`files`**：要辨識的影像檔（欄位名固定為 `files`）。⚠️ **開發者 API 每次請求辨識「一份文件」**：
  - **一般類型**：一份文件 = **1 張影像**。要辨識多份 → **分多次請求**（見 [§10](#10-快速開始curl)）。
  - **`id_card`（身分證）例外**：一份可帶 **2 張**（正面 + 背面），會**合併成一份**辨識；只傳單面也可以。
  - 超過上限（一般類型 1 張 / 身分證 2 張）→ 回 **422**，`detail` 會提示「多張請分次請求」。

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
| `apm` | 驗屍證明書 |
| `cod` | 死亡證明書 |

> 最新、完整的類型清單可打**公開端點**（免金鑰）取得：
> ```
> GET {BASE_URL}/api/schemas
> ```

---

## 7. 計費

- 依**張數**計費：目前 **NT$ 2 / 張影像**（單價未來可能調整，以實際扣款為準）。
- **每張影像算 1 張**：一般類型每次請求 1 張 = NT$ 2；`id_card`（身分證）正反 2 張 = NT$ 4（只傳單面則算 1 張）。
- 費用從**你 API 金鑰所屬帳號的餘額**扣除；餘額不足回 **402**（不會辨識、不扣款）。
- 只有**成功**的辨識才扣款；辨識失敗不扣款。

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
  "metrics": { "page_count": 1, "cost": 2.0 },
  "new_balance": 5535.5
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
| 計費資訊 | `metrics.page_count` | 本次實際計費的張數。 |
| 計費資訊 | `metrics.cost` | 本次請求的扣款金額。 |
| 計費資訊 | `new_balance` | 扣款完成後的帳戶餘額。 |

> **注意：** `summary` 僅為整體統計；每份文件的辨識結果請以 `results[]` 為準。

### 8.2 失敗回應

當請求無法正常完成時，依錯誤類型回傳對應的 HTTP Status Code：

| HTTP | 意義 | 說明 |
| :---: | :--- | :--- |
| `400` | 參數錯誤 | 請求參數不符規範，例如使用未定義的 `document_type`。 |
| `401` | 驗證失敗 | API 金鑰無效或格式錯誤。 |
| `402` | 餘額不足 | 帳戶餘額不足，本次不辨識、也不扣款。 |
| `422` | 無法處理 | 例如：上傳張數超過該類型上限（多張請分次，見 [§5](#5-端點辨識文件)）；或該次所有文件皆辨識失敗。`detail` 會說明原因。 |
| `429` | AI 服務繁忙 / 配額限制 | AI 服務供應商暫時繁忙或達配額（**非我方對你的呼叫頻率限制**）；回應含 `Retry-After`（秒），等待後重試。 |
| `503` | 服務暫時無法使用 | AI 服務供應商暫時忙碌，請稍後再試。 |

失敗回應內容為：

```json
{ "detail": "…錯誤訊息…" }
```

---

## 9. 限制與注意事項

- **PDF 目前一律擋**：初版僅支援影像（JPG / PNG / TIFF / BMP 等）；上傳 PDF 會被擋。PDF 逐頁辨識為未來功能。
- **開發者 API 每次一張**：每個請求只辨識 **1 張**影像；`id_card`（身分證）可 **2 張**（正反面）。超過即回 **422**，多張請**分次請求**（見 [§10](#10-快速開始curl) 的迴圈寫法）。
- **請上傳清晰、完整的文件影像**：非文件或模糊的影像可能辨識失敗（回 `FAILED`，**不扣款**）。
- **辨識逾時**：單次辨識可能需數秒到數十秒（複雜類型如診斷證明書更久），請將 client 逾時設得足夠長（建議 ≥ 300 秒）。
- **呼叫頻率**：本 API 無我方連線頻率限制；唯 AI 服務供應商繁忙 / 達配額時可能回 429（見 [§8.2](#82-失敗回應)），請依 `Retry-After` 重試。

---

## 10. 快速開始（curl）

### 單張影像（一般類型）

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

### 身分證（正反面，一次 2 張）

`id_card` 可一次帶 **2 張**（正 + 反），會**合併成一份**辨識（只傳單面也可以）：

```bash
curl -X POST {BASE_URL}/api/ocr/process \
  -H "Authorization: Bearer flex_live_xxx" \
  -F "document_type=id_card" \
  -F "files=@/path/to/id_front.jpg" \
  -F "files=@/path/to/id_back.jpg"
```

### 多張影像 → 分多次請求（每次一張）

開發者 API **每次請求只辨識一張**影像。要辨識多張，請對每張各送**一次請求**（一次塞多張的非 `id_card` 類型會被擋 **422**）：

```bash
# bash：逐張各送一次請求
for f in invoice_1.jpg invoice_2.jpg invoice_3.jpg; do
  curl -X POST {BASE_URL}/api/ocr/process \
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
