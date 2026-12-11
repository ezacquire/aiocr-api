// ezAcquire AI+OCR Flex — Java 範例
// 用 API 金鑰呼叫 /api/ocr/process 辨識文件影像。
// 需求：Java 11+（建議 Java 17/21）。僅用 JDK 內建 java.net.http，無外部相依。
// 編譯執行：javac OcrExample.java && java OcrExample
// JSON 解析可自行改用 Jackson / Gson；此範例為零相依，直接輸出原始回應。

import java.io.ByteArrayOutputStream;
import java.io.IOException;
import java.net.URI;
import java.net.http.HttpClient;
import java.net.http.HttpRequest;
import java.net.http.HttpResponse;
import java.nio.file.Files;
import java.nio.file.Path;
import java.time.Duration;
import java.util.ArrayList;
import java.util.List;
import java.util.concurrent.Callable;
import java.util.concurrent.ExecutionException;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.Future;

public class OcrExample {

    // --- 設定（請自行代換）---
    static final String BASE_URL = "https://aiocr.io";
    static final String API_KEY = "flex_live_xxx";
    static final String DOCUMENT_TYPE = "invoice";           // invoice / id_card / passport / receipt / ocr / mdc / apm / cod / official_doc
    // ⚠️ 開發者 API 每次請求只辨識「一張」影像；身分證(id_card)可一次兩張(正+反)；
    //    公文(official_doc)可一次最多 10 張影像(依頁序)或 1 個 PDF(只辨識前 10 頁)，兩者不可混合。
    //    要辨識多張 → 分多次請求（見 main 中的迴圈範例）。
    static final String IMAGE_PATH = "invoice.jpg";                          // 單張影像
    static final String[] IMAGE_PATHS = { "invoice_1.jpg", "invoice_2.jpg" };   // 多張 → 逐一分次請求

    public static void main(String[] args) throws IOException, InterruptedException {
        // 單張影像（開發者 API 每次一張）
        String body = recognize(DOCUMENT_TYPE, new String[] { IMAGE_PATH });
        if (body != null) {
            System.out.println(body);
        }

        // 多張影像 → 同時併發送出多個請求（每次一張，非循序）。取消下面註解即可執行：
        // for (String r : recognizeMany(DOCUMENT_TYPE, IMAGE_PATHS)) {
        //     if (r != null) System.out.println(r);
        // }

        // 身分證正反面（一次 2 張，會合併成一份）：
        // String idBody = recognize("id_card", new String[] { "id_front.jpg", "id_back.jpg" });
        // if (idBody != null) System.out.println(idBody);

        // 公文多張影像（一次最多 10 張，請依頁序，會合併成一份）：
        // String docBody = recognize("official_doc", new String[] { "page_1.jpg", "page_2.jpg", "page_3.jpg" });
        // if (docBody != null) System.out.println(docBody);

        // 公文 PDF（一次 1 個，只辨識前 10 頁；超過時回應的 notice 欄位會提示）：
        // String pdfBody = recognize("official_doc", new String[] { "official_doc.pdf" });
        // if (pdfBody != null) System.out.println(pdfBody);
    }

    // 多張影像 → 每張各送「一次」請求，且「同時併發」送出（非循序，模擬批次）。順序對應 filePaths。
    // 註：併發數量請自行斟酌 —— 同時送太多較容易撞上 AI 供應商的每分鐘配額（429）。
    static List<String> recognizeMany(String documentType, String[] filePaths) throws InterruptedException {
        ExecutorService pool = Executors.newFixedThreadPool(Math.max(1, filePaths.length));
        List<Callable<String>> tasks = new ArrayList<>();
        for (String p : filePaths) {
            tasks.add(() -> recognize(documentType, new String[] { p }));
        }
        List<Future<String>> futures = pool.invokeAll(tasks);   // 同時併發、等全部完成
        pool.shutdown();

        List<String> out = new ArrayList<>();
        for (Future<String> f : futures) {
            try {
                out.add(f.get());
            } catch (ExecutionException e) {
                System.out.println("辨識失敗：" + e.getCause());
                out.add(null);
            }
        }
        return out;
    }

    // 呼叫 /api/ocr/process 辨識「一次請求」，回傳回應 body（成功）或 null（已處理的錯誤）。
    // filePaths：一般類型放 1 張；身分證(id_card)可放 2 張(正+反，會合併成一份)；
    // 公文(official_doc)可放最多 10 張影像(依頁序)或 1 個 PDF(會合併成一份)。超過上限後端回 422。
    static String recognize(String documentType, String[] filePaths) throws IOException, InterruptedException {
        String boundary = "----ezacquire" + System.currentTimeMillis();
        byte[] body = buildMultipartBody(boundary, documentType, filePaths);

        HttpClient client = HttpClient.newBuilder()
                // 明確使用 HTTP/1.1：Java 預設 HTTP/2，對 cleartext http:// 會嘗試 h2c 升級，
                // 部分伺服器（如 uvicorn）不支援而導致請求解析失敗（回 422）。
                .version(HttpClient.Version.HTTP_1_1)
                .connectTimeout(Duration.ofSeconds(30))
                .build();

        HttpRequest request = HttpRequest.newBuilder()
                .uri(URI.create(BASE_URL + "/api/ocr/process"))
                .timeout(Duration.ofSeconds(300))
                // 以 Authorization: Bearer 帶上 API 金鑰
                .header("Authorization", "Bearer " + API_KEY)
                .header("Content-Type", "multipart/form-data; boundary=" + boundary)
                .POST(HttpRequest.BodyPublishers.ofByteArray(body))
                .build();

        HttpResponse<String> resp = client.send(request, HttpResponse.BodyHandlers.ofString());

        if (resp.statusCode() == 429) {
            String retryAfter = resp.headers().firstValue("Retry-After").orElse("?");
            System.out.println("操作過於頻繁（429），請於 " + retryAfter + " 秒後重試");
            return null;
        }
        if (resp.statusCode() < 200 || resp.statusCode() >= 300) {
            System.out.println("辨識失敗（HTTP " + resp.statusCode() + "）：" + resp.body());
            return null;
        }
        // 零相依：直接回傳原始 JSON。實務上可用 Jackson / Gson 解析 results[]。
        return resp.body();
    }

    // 手動組 multipart/form-data body：document_type 欄位 + 每個檔案（欄位名固定 "files"）
    static byte[] buildMultipartBody(String boundary, String documentType, String[] filePaths) throws IOException {
        ByteArrayOutputStream out = new ByteArrayOutputStream();
        String dashBoundary = "--" + boundary + "\r\n";

        // document_type 欄位
        out.write(dashBoundary.getBytes());
        out.write("Content-Disposition: form-data; name=\"document_type\"\r\n\r\n".getBytes());
        out.write((documentType + "\r\n").getBytes());

        // 各檔案（欄位名固定 "files"）
        for (String p : filePaths) {
            Path path = Path.of(p);
            String fileName = path.getFileName().toString();
            out.write(dashBoundary.getBytes());
            out.write(("Content-Disposition: form-data; name=\"files\"; filename=\"" + fileName + "\"\r\n").getBytes());
            out.write("Content-Type: application/octet-stream\r\n\r\n".getBytes());
            out.write(Files.readAllBytes(path));
            out.write("\r\n".getBytes());
        }

        out.write(("--" + boundary + "--\r\n").getBytes());
        return out.toByteArray();
    }
}
