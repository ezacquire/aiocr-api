// ezAcquire AI+OCR Flex — C# (.NET) 範例
// 用 API 金鑰呼叫 /api/ocr/process 辨識文件影像。
// 需求：.NET 6+（建議 .NET 8/10）。將本檔放進 console 專案的 Program.cs，執行 `dotnet run`。

using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading.Tasks;

namespace EzAcquire.Examples;

public class OcrExample {
    #region Config（請自行代換）
    private const string ApiKey = "flex_live_xxx";
    private const string BaseUrl = "https://<your-domain>";   // 請替換為我方提供的實際 API 服務位址
    private const string DocumentType = "invoice";   // invoice / id_card / passport / receipt / ocr / mdc / APM / COD
    private static readonly string[] FilePaths = { "invoice.jpg" };   // 一或多個影像檔
    #endregion

    #region Public Methods
    public static async Task Main() {
        try {
            JsonElement result = await RecognizeAsync(BaseUrl, ApiKey, DocumentType, FilePaths);
            PrintResult(result);
        }
        catch (Exception ex) {
            Console.WriteLine($"錯誤：{ex.Message}");
        }
    }
    #endregion

    #region Private Methods
    // 印出摘要與逐張結果（results[]）。
    private static void PrintResult(JsonElement result) {
        JsonElement summary = result.GetProperty("summary");
        JsonElement metrics = result.GetProperty("metrics");
        Console.WriteLine($"成功 {summary.GetProperty("succeeded")} / 失敗 {summary.GetProperty("failed")} / 共 {summary.GetProperty("total")} 張");
        Console.WriteLine($"計費頁數：{metrics.GetProperty("page_count")}，扣款：NT$ {metrics.GetProperty("cost")}");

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

    // 呼叫 /api/ocr/process，回傳解析後的 JSON。失敗時 throw。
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
