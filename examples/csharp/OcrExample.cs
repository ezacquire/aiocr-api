// ezAcquire AI+OCR Flex — C# (.NET) 範例
// 用 API 金鑰呼叫 /api/ocr/process 辨識文件影像。
// 需求：.NET 6+（建議 .NET 8/10）。將本檔放進 console 專案的 Program.cs，執行 `dotnet run`。

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading.Tasks;

namespace EzAcquire.Examples;

public class OcrExample {
    #region Config（請自行代換）
    private const string ApiKey = "flex_live_xxx";
    private const string BaseUrl = "https://aiocr.io";
    private const string DocumentType = "invoice";   // invoice / id_card / passport / receipt / ocr / mdc / apm / cod / official_doc
    // ⚠️ 開發者 API 每次請求只辨識「一張」影像；身分證(id_card)可一次兩張(正+反)；
    //    公文(official_doc)可一次最多 10 張影像(依頁序)或 1 個 PDF(只辨識前 10 頁)，兩者不可混合。
    //    要辨識多張 → 分多次請求（見 RecognizeManyAsync）。
    private const string ImagePath = "invoice.jpg";                       // 單張影像
    private static readonly string[] ImagePaths = { "invoice_1.jpg", "invoice_2.jpg" };   // 多張 → 逐一分次請求
    #endregion

    #region Public Methods
    public static async Task Main() {
        try {
            // 單張影像（開發者 API 每次一張）
            JsonElement result = await RecognizeAsync(BaseUrl, ApiKey, DocumentType, new[] { ImagePath });
            PrintResult(result);

            // 多張影像 → 分多次請求（每次一張）。取消下面註解即可執行：
            // foreach (JsonElement res in await RecognizeManyAsync(BaseUrl, ApiKey, DocumentType, ImagePaths)) {
            //     PrintResult(res);
            // }

            // 身分證正反面（一次 2 張，會合併成一份）：
            // JsonElement idResult = await RecognizeAsync(BaseUrl, ApiKey, "id_card", new[] { "id_front.jpg", "id_back.jpg" });
            // PrintResult(idResult);

            // 公文多張影像（一次最多 10 張，請依頁序，會合併成一份）：
            // JsonElement docResult = await RecognizeAsync(BaseUrl, ApiKey, "official_doc", new[] { "page_1.jpg", "page_2.jpg", "page_3.jpg" });
            // PrintResult(docResult);

            // 公文 PDF（一次 1 個，只辨識前 10 頁；超過時 notice 會提示）：
            // JsonElement pdfResult = await RecognizeAsync(BaseUrl, ApiKey, "official_doc", new[] { "official_doc.pdf" });
            // PrintResult(pdfResult);
        }
        catch (Exception ex) {
            Console.WriteLine($"錯誤：{ex.Message}");
        }
    }
    #endregion

    #region Private Methods
    // 印出單次請求的摘要與結果（results[]）。
    private static void PrintResult(JsonElement result) {
        JsonElement summary = result.GetProperty("summary");
        JsonElement metrics = result.GetProperty("metrics");
        Console.WriteLine($"成功 {summary.GetProperty("succeeded")} / 失敗 {summary.GetProperty("failed")} / 共 {summary.GetProperty("total")} 份");
        // metrics.cost / new_balance 單位為「次」（每成功一份文件扣 1 次）；page_count 僅供參考。
        string remaining = result.TryGetProperty("new_balance", out JsonElement balance) ? balance.ToString() : "—";
        Console.WriteLine($"本次扣除：{metrics.GetProperty("cost")} 次，剩餘次數：{remaining} 次（處理頁數：{metrics.GetProperty("page_count")}）");
        // notice 為選填提示，例如公文 PDF 超過 10 頁時只辨識前 10 頁。
        if (result.TryGetProperty("notice", out JsonElement notice) && (notice.ValueKind == JsonValueKind.String)) {
            Console.WriteLine($"提示：{notice.GetString()}");
        }

        foreach (JsonElement r in result.GetProperty("results").EnumerateArray()) {
            string status = r.GetProperty("status").GetString() ?? "";
            string label = r.GetProperty("label").GetString() ?? "";
            int index = r.GetProperty("index").GetInt32();
            if (status == "SUCCESS") {
                Console.WriteLine($"[{index}] {label} → 成功；extracted_data = {r.GetProperty("extracted_data")}");
            }
            else {
                string message = r.TryGetProperty("message", out JsonElement m) ? (m.GetString() ?? "") : "";
                Console.WriteLine($"[{index}] {label} → 失敗：{message}");
            }
        }
    }

    // 多張影像 → 每張各送「一次」請求，且「同時併發」送出（非循序，模擬批次）。順序對應 filePaths。
    // 註：併發數量請自行斟酌 —— 同時送太多較容易撞上 AI 供應商的每分鐘配額（429）。
    private static async Task<List<JsonElement>> RecognizeManyAsync(string baseUrl, string apiKey, string documentType, string[] filePaths) {
        IEnumerable<Task<JsonElement>> tasks = filePaths.Select(path => RecognizeAsync(baseUrl, apiKey, documentType, new[] { path }));
        JsonElement[] results = await Task.WhenAll(tasks);   // 同時併發、等全部完成
        return new List<JsonElement>(results);
    }

    // 呼叫 /api/ocr/process 辨識「一次請求」，回傳解析後的 JSON。失敗時 throw。
    // filePaths：一般類型放 1 張；身分證(id_card)可放 2 張(正+反，會合併成一份)；
    // 公文(official_doc)可放最多 10 張影像(依頁序)或 1 個 PDF(會合併成一份)。超過上限後端回 422。
    private static async Task<JsonElement> RecognizeAsync(string baseUrl, string apiKey, string documentType, string[] filePaths) {
        using HttpClient client = new HttpClient { Timeout = TimeSpan.FromSeconds(300) };
        // 以 Authorization: Bearer 帶上 API 金鑰
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        using MultipartFormDataContent form = new MultipartFormDataContent();
        form.Add(new StringContent(documentType), "document_type");

        List<Stream> streams = new List<Stream>();
        foreach (string path in filePaths) {
            FileStream fs = File.OpenRead(path);
            streams.Add(fs);
            StreamContent fileContent = new StreamContent(fs);
            fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            form.Add(fileContent, "files", Path.GetFileName(path));   // 欄位名固定 "files"
        }

        try {
            HttpResponseMessage resp = await client.PostAsync($"{baseUrl}/api/ocr/process", form);
            string body = await resp.Content.ReadAsStringAsync();

            if ((int)resp.StatusCode == 429) {
                string retryAfter = resp.Headers.RetryAfter?.Delta?.TotalSeconds.ToString() ?? "?";
                throw new Exception($"操作過於頻繁（429），請於 {retryAfter} 秒後重試");
            }
            if (!resp.IsSuccessStatusCode) {
                throw new Exception($"辨識失敗（HTTP {(int)resp.StatusCode}）：{body}");
            }
            return JsonDocument.Parse(body).RootElement.Clone();
        }
        finally {
            foreach (Stream s in streams) {
                s.Dispose();
            }
        }
    }
    #endregion
}
