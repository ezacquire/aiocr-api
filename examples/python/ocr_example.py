"""
ezAcquire AI+OCR Flex — Python 範例
用 API 金鑰呼叫 /api/ocr/process 辨識文件影像。

需求：Python 3.8+、requests（pip install requests）
執行：python ocr_example.py
"""

import requests

# --- 設定（請自行代換）---------------------------------------------------------
BASE_URL = "https://<your-domain>"          # 請替換為我方提供的實際 API 服務位址
API_KEY = "flex_live_xxx"                    # 你的 API 金鑰
DOCUMENT_TYPE = "invoice"                     # 文件類型：invoice / id_card / passport / receipt / ocr / mdc / APM / COD
FILE_PATHS = ["invoice.jpg"]                  # 一或多個影像檔（多張＝逐張辨識並計費）
TIMEOUT_SECONDS = 300                          # 辨識可能耗時數十秒，逾時設長一點
# -------------------------------------------------------------------------------


def recognize(base_url, api_key, document_type, file_paths, timeout=TIMEOUT_SECONDS):
    """呼叫 /api/ocr/process，回傳解析後的 JSON（dict）。失敗時 raise。"""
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


def main():
    result = recognize(BASE_URL, API_KEY, DOCUMENT_TYPE, FILE_PATHS)

    summary = result.get("summary", {})
    metrics = result.get("metrics", {})
    print(f"成功 {summary.get('succeeded')} / 失敗 {summary.get('failed')} / 共 {summary.get('total')} 張")
    print(f"計費頁數：{metrics.get('page_count')}，扣款：NT$ {metrics.get('cost')}，餘額：NT$ {result.get('new_balance')}")

    # 逐張結果請讀 results[]（每筆有 status；成功才有 extracted_data）
    for r in result.get("results", []):
        if r.get("status") == "SUCCESS":
            print(f"[{r['index']}] {r['label']} → 成功；extracted_data = {r['extracted_data']}")
        else:
            print(f"[{r['index']}] {r['label']} → 失敗（{r.get('reason')}）：{r.get('message')}")


if __name__ == "__main__":
    main()
