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

public class OcrExample {

    // --- 設定（請自行代換）---
    static final String BASE_URL = "https://<your-domain>";  // 請替換為我方提供的實際 API 服務位址
    static final String API_KEY = "flex_live_xxx";
    static final String DOCUMENT_TYPE = "invoice";           // invoice / id_card / passport / receipt / ocr / mdc / APM / COD
    static final String[] FILE_PATHS = { "invoice.jpg" };    // 一或多個影像檔

    public static void main(String[] args) throws IOException, InterruptedException {
        String boundary = "----ezacquire" + System.currentTimeMillis();
        byte[] body = buildMultipartBody(boundary, DOCUMENT_TYPE, FILE_PATHS);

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
            return;
        }
        if (resp.statusCode() < 200 || resp.statusCode() >= 300) {
            System.out.println("辨識失敗（HTTP " + resp.statusCode() + "）：" + resp.body());
            return;
        }
        // 零相依：直接輸出原始 JSON。實務上可用 Jackson / Gson 解析 results[]。
        System.out.println(resp.body());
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
