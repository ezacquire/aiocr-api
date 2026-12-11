"""
ezAcquire AI+OCR Flex — Python 範例
用 API 金鑰呼叫 /api/ocr/process 辨識文件影像。

需求：Python 3.8+、requests（pip install requests）
執行：python ocr_example.py
"""

import requests
from concurrent.futures import ThreadPoolExecutor

# --- 設定（請自行代換）---------------------------------------------------------
BASE_URL = "https://aiocr.io"
API_KEY = "flex_live_xxx"                    # 你的 API 金鑰
DOCUMENT_TYPE = "invoice"                     # 文件類型：invoice / id_card / passport / receipt / ocr / mdc / apm / cod / official_doc
# ⚠️ 開發者 API 每次請求只辨識「一張」影像；身分證(id_card)可一次兩張(正+反)；
#    公文(official_doc)可一次最多 10 張影像(依頁序)或 1 個 PDF(只辨識前 10 頁)，兩者不可混合。
#    要辨識多張 → 分多次請求（見 recognize_many）。
IMAGE_PATH = "invoice.jpg"                     # 單張影像
IMAGE_PATHS = ["invoice_1.jpg", "invoice_2.jpg"]   # 多張 → 逐一分次請求
TIMEOUT_SECONDS = 300                          # 辨識可能耗時數十秒，逾時設長一點
# -------------------------------------------------------------------------------


def recognize(base_url, api_key, document_type, file_paths, timeout=TIMEOUT_SECONDS):
    """呼叫 /api/ocr/process 辨識「一次請求」，回傳解析後的 JSON（dict）。失敗時 raise。
    file_paths：一般類型放 1 張；身分證(id_card)可放 2 張(正+反，會合併成一份)；
    公文(official_doc)可放最多 10 張影像(依頁序)或 1 個 PDF(會合併成一份)。
    超過上限（一般 1 張 / 身分證 2 張 / 公文 10 張）後端會回 422。"""
    url = f"{base_url}/api/ocr/process"

    # 以 Authorization: Bearer 帶上 API 金鑰
    headers = {"Authorization": f"Bearer {api_key}"}

    # multipart/form-data：document_type 為表單欄位；每個檔案的欄位名都用 "files"
    data = {"document_type": document_type}
    files = [("files", (p.split("/")[-1], open(p, "rb"), "application/octet-stream")) for p in file_paths]

    try:
        resp = requests.post(url, headers=headers, data=data, files=files, timeout=timeout)
    finally:
        for _, (_, fh, _) in files:          # 確保檔案 handle 關閉
            fh.close()

    if resp.status_code == 429:
        retry_after = resp.headers.get("Retry-After", "?")
        raise RuntimeError(f"操作過於頻繁（429），請於 {retry_after} 秒後重試")
    if not resp.ok:
        detail = ""
        try:
            detail = resp.json().get("detail", "")
        except Exception:
            detail = resp.text
        raise RuntimeError(f"辨識失敗（HTTP {resp.status_code}）：{detail}")

    return resp.json()


def recognize_many(base_url, api_key, document_type, file_paths, timeout=TIMEOUT_SECONDS):
    """多張影像 → 每張各送「一次」請求，並「同時併發」送出（非循序，模擬批次）。回傳 list，
    順序對應 file_paths；單張失敗以 {'error': ...} 占位，不影響其他張。
    註：併發數量請自行斟酌 —— 同時送太多較容易撞上 AI 供應商的每分鐘配額（429）。"""
    def _one(path):
        try:
            return recognize(base_url, api_key, document_type, [path], timeout)
        except Exception as exc:
            return {"error": str(exc), "file": path}
    with ThreadPoolExecutor(max_workers=max(1, len(file_paths))) as pool:
        return list(pool.map(_one, file_paths))   # 同時併發、順序對應


def print_result(result):
    """印出單次請求的摘要與結果。"""
    summary = result.get("summary", {})
    metrics = result.get("metrics", {})
    print(f"成功 {summary.get('succeeded')} / 失敗 {summary.get('failed')} / 共 {summary.get('total')} 份")
    # metrics.cost / new_balance 單位為「次」（每成功一份文件扣 1 次）；page_count 僅供參考。
    print(f"本次扣除：{metrics.get('cost')} 次，剩餘次數：{result.get('new_balance')} 次（處理頁數：{metrics.get('page_count')}）")
    # notice 為選填提示，例如公文 PDF 超過 10 頁時只辨識前 10 頁。
    if result.get("notice"):
        print(f"提示：{result['notice']}")
    # 辨識結果請讀 results[]（每筆有 status；成功才有 extracted_data）
    for r in result.get("results", []):
        if r.get("status") == "SUCCESS":
            print(f"[{r['index']}] {r['label']} → 成功；extracted_data = {r['extracted_data']}")
        else:
            print(f"[{r['index']}] {r['label']} → 失敗（{r.get('reason')}）：{r.get('message')}")


def main():
    # 單張影像（開發者 API 每次一張）
    result = recognize(BASE_URL, API_KEY, DOCUMENT_TYPE, [IMAGE_PATH])
    print_result(result)

    # 多張影像 → 同時併發送出多個請求（每次一張，非循序）。取消下面註解即可執行：
    # for res in recognize_many(BASE_URL, API_KEY, DOCUMENT_TYPE, IMAGE_PATHS):
    #     if "error" in res:
    #         print("辨識失敗：", res["error"])
    #     else:
    #         print_result(res)

    # 身分證正反面（一次 2 張，會合併成一份）：
    # id_result = recognize(BASE_URL, API_KEY, "id_card", ["id_front.jpg", "id_back.jpg"])
    # print_result(id_result)

    # 公文多張影像（一次最多 10 張，請依頁序，會合併成一份）：
    # doc_result = recognize(BASE_URL, API_KEY, "official_doc", ["page_1.jpg", "page_2.jpg", "page_3.jpg"])
    # print_result(doc_result)

    # 公文 PDF（一次 1 個，只辨識前 10 頁；超過時 notice 會提示）：
    # pdf_result = recognize(BASE_URL, API_KEY, "official_doc", ["official_doc.pdf"])
    # print_result(pdf_result)


if __name__ == "__main__":
    main()
