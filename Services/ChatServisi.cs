using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using System.Threading;
using System.Threading.Tasks;
using YMH219_Chatbot.Models;

namespace YMH219_Chatbot.Services
{
    /// <summary>
    /// LLM sohbet mantığını kapsülleyen servis sınıfı.
    /// HttpClient ile asenkron POST istekleri gönderir, JSON gövdesini System.Text.Json ile
    /// serileştirir/çözümler, konuşma geçmişini (bağlamı) yönetir ve dosya işlemlerini yürütür.
    /// </summary>
    public class ChatServisi : IDisposable
    {
        private readonly HttpClient _httpClient;
        private readonly List<ChatMessage> _history = new List<ChatMessage>();
        private readonly JsonSerializerOptions _jsonOptions;

        public LlmSettings Settings { get; }
        public IReadOnlyList<ChatMessage> History => _history;

        public ChatServisi(LlmSettings? settings = null)
        {
            Settings = settings ?? new LlmSettings();

            // Ortam değişkeninden bulut API anahtarı varsa çalışma zamanında oku (kodda asla tutulmaz)
            if (string.IsNullOrWhiteSpace(Settings.ApiKey))
            {
                Settings.ApiKey = Environment.GetEnvironmentVariable("LLM_API_KEY")
                                  ?? Environment.GetEnvironmentVariable("OPENAI_API_KEY");
            }

            _httpClient = new HttpClient
            {
                Timeout = TimeSpan.FromSeconds(Math.Clamp(Settings.TimeoutSeconds, 10, 180))
            };

            _jsonOptions = new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
                PropertyNameCaseInsensitive = true
            };
        }

        /// <summary>
        /// Kullanıcı mesajını geçmişe ekler, sistem talimatı + önceki mesajlarla birlikte
        /// LLM servisine asenkron POST isteği gönderir ve yanıtı çözümler.
        /// </summary>
        public async Task<ChatResponseResult> SendMessageAsync(string userText, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(userText))
            {
                return new ChatResponseResult
                {
                    Success = false,
                    ErrorMessage = "Boş mesaj gönderilemez."
                };
            }

            var userMsg = new ChatMessage("user", userText.Trim());
            _history.Add(userMsg);

            var sw = Stopwatch.StartNew();

            try
            {
                // Bağlamı koruyacak mesaj dizisini oluştur (System Prompt + son N mesaj)
                var payloadMessages = BuildContextPayload();

                string endpoint = Settings.EndpointUrl.Trim();
                if (string.IsNullOrWhiteSpace(endpoint))
                {
                    throw new InvalidOperationException("LLM servis adresi (Endpoint URL) boş bırakılamaz.");
                }

                string requestJson;
                using var httpRequest = new HttpRequestMessage(HttpMethod.Post, endpoint);

                if (Settings.Provider == LlmProviderType.OllamaLocal)
                {
                    var ollamaBody = new
                    {
                        model = Settings.ModelName,
                        messages = payloadMessages,
                        stream = false
                    };
                    requestJson = JsonSerializer.Serialize(ollamaBody, _jsonOptions);
                }
                else
                {
                    if (string.IsNullOrWhiteSpace(Settings.ApiKey))
                    {
                        _history.Remove(userMsg);
                        return new ChatResponseResult
                        {
                            Success = false,
                            ErrorMessage = "Bulut API modu için API anahtarı gerekli. Lütfen 'LLM_API_KEY' ortam değişkenini ayarlayın veya arayüzdeki API anahtarı kutusuna girin (kaynak koda gömülmez)."
                        };
                    }

                    httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Settings.ApiKey.Trim());
                    var openAiBody = new
                    {
                        model = Settings.ModelName,
                        messages = payloadMessages,
                        temperature = 0.7
                    };
                    requestJson = JsonSerializer.Serialize(openAiBody, _jsonOptions);
                }

                httpRequest.Content = new StringContent(requestJson, Encoding.UTF8, "application/json");

                using HttpResponseMessage response = await _httpClient.SendAsync(httpRequest, cancellationToken);
                string responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

                if (!response.IsSuccessStatusCode)
                {
                    _history.Remove(userMsg);
                    string detail = TryExtractErrorMessage(responseBody);
                    return new ChatResponseResult
                    {
                        Success = false,
                        ErrorMessage = $"LLM servisi hata döndürdü (HTTP {(int)response.StatusCode} {response.ReasonPhrase}). {detail}"
                    };
                }

                string replyText = ParseReplyFromJson(responseBody, Settings.Provider);
                if (string.IsNullOrWhiteSpace(replyText))
                {
                    _history.Remove(userMsg);
                    return new ChatResponseResult
                    {
                        Success = false,
                        ErrorMessage = "LLM servisinden geçerli bir yanıt metni çözümlenemedi."
                    };
                }

                sw.Stop();
                var botMsg = new ChatMessage("assistant", replyText.Trim(), Settings.ModelName);
                _history.Add(botMsg);

                return new ChatResponseResult
                {
                    Success = true,
                    ReplyText = botMsg.Content,
                    ElapsedSeconds = sw.Elapsed.TotalSeconds,
                    UsedModel = Settings.ModelName
                };
            }
            catch (HttpRequestException hex)
            {
                _history.Remove(userMsg);
                string hint = Settings.Provider == LlmProviderType.OllamaLocal
                    ? "Yerel Ollama servisinin çalıştığından (ör. 'ollama serve' veya 'ollama run llama3.2') emin olun."
                    : "İnternet bağlantınızı ve API uç nokta adresini kontrol edin.";

                return new ChatResponseResult
                {
                    Success = false,
                    ErrorMessage = $"LLM servisine erişilemedi ({hex.Message}). {hint}"
                };
            }
            catch (TaskCanceledException)
            {
                _history.Remove(userMsg);
                return new ChatResponseResult
                {
                    Success = false,
                    ErrorMessage = $"İstek zaman aşımına uğradı ({Settings.TimeoutSeconds} sn) veya iptal edildi. Model yanıt vermekte gecikti."
                };
            }
            catch (JsonException jex)
            {
                _history.Remove(userMsg);
                return new ChatResponseResult
                {
                    Success = false,
                    ErrorMessage = $"JSON yanıt çözümleme hatası: {jex.Message}"
                };
            }
            catch (Exception ex)
            {
                _history.Remove(userMsg);
                return new ChatResponseResult
                {
                    Success = false,
                    ErrorMessage = $"Beklenmeyen hata: {ex.Message}"
                };
            }
        }

        /// <summary>
        /// Yerel Ollama sunucusunda kurulu modelleri (GET /api/tags) sorgular.
        /// Erişilemezse uygulama çökmeden boş liste ve hata mesajı döndürür.
        /// </summary>
        public async Task<(bool Success, List<string> Models, string Message)> FetchOllamaModelsAsync(CancellationToken ct = default)
        {
            try
            {
                var uri = new Uri(Settings.EndpointUrl);
                string tagsUrl = $"{uri.Scheme}://{uri.Host}:{uri.Port}/api/tags";

                using HttpResponseMessage resp = await _httpClient.GetAsync(tagsUrl, ct);
                if (!resp.IsSuccessStatusCode)
                {
                    return (false, new List<string>(), $"Ollama model listesi alınamadı (HTTP {(int)resp.StatusCode}).");
                }

                string json = await resp.Content.ReadAsStringAsync(ct);
                using JsonDocument doc = JsonDocument.Parse(json);
                var models = new List<string>();
                if (doc.RootElement.TryGetProperty("models", out JsonElement arr) && arr.ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement item in arr.EnumerateArray())
                    {
                        if (item.TryGetProperty("name", out JsonElement nameEl))
                        {
                            string? name = nameEl.GetString();
                            if (!string.IsNullOrWhiteSpace(name))
                                models.Add(name);
                        }
                    }
                }

                return (true, models, models.Count > 0
                    ? $"Ollama üzerinden {models.Count} yerel model bulundu."
                    : "Ollama çalışıyor ancak henüz indirilmiş model yok (ör. 'ollama pull llama3.2').");
            }
            catch (Exception ex)
            {
                return (false, new List<string>(), $"Ollama sunucusuna bağlanılamadı: {ex.Message}");
            }
        }

        /// <summary>Konuşma geçmişini tamamen temizler (/temizle komutu veya buton ile).</summary>
        public void ClearHistory()
        {
            _history.Clear();
        }

        /// <summary>Dışarıdan (ör. demo veya test senaryosu için) kontrollü mesaj eklemeye izin verir.</summary>
        public void AddMessageDirect(ChatMessage message)
        {
            _history.Add(message);
        }

        /// <summary>Sohbet geçmişini JSON dosyasına kaydeder (Bonus: Geçmişi Kaydetme).</summary>
        public void SaveHistoryToJson(string filePath)
        {
            string json = JsonSerializer.Serialize(_history, _jsonOptions);
            File.WriteAllText(filePath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }

        /// <summary>JSON dosyasından sohbet geçmişini okuyup bağlama geri yükler (Bonus: Geçmişi Okuma).</summary>
        public int LoadHistoryFromJson(string filePath)
        {
            if (!File.Exists(filePath))
                throw new FileNotFoundException("Sohbet geçmişi dosyası bulunamadı.", filePath);

            string json = File.ReadAllText(filePath, Encoding.UTF8);
            List<ChatMessage>? loaded = JsonSerializer.Deserialize<List<ChatMessage>>(json, _jsonOptions);
            if (loaded == null)
                throw new InvalidDataException("JSON dosyası geçerli bir sohbet geçmişi içermiyor.");

            _history.Clear();
            _history.AddRange(loaded);
            return _history.Count;
        }

        /// <summary>Sohbet geçmişini okunabilir düz metin (.txt) olarak dışa aktarır.</summary>
        public void ExportHistoryToTxt(string filePath)
        {
            var sb = new StringBuilder();
            sb.AppendLine("============================================================");
            sb.AppendLine("YMH 219 — LLM ile Sohbet Botu (Chatbot) Konuşma Dökümü");
            sb.AppendLine($"Tarih : {DateTime.Now:dd.MM.yyyy HH:mm:ss} | Model: {Settings.ModelName}");
            sb.AppendLine($"Rol   : {Settings.SystemPrompt}");
            sb.AppendLine("============================================================");
            sb.AppendLine();

            foreach (ChatMessage msg in _history)
            {
                sb.AppendLine($"[{msg.Timestamp:dd.MM.yyyy HH:mm:ss}] {msg.DisplayRole}:");
                sb.AppendLine(msg.Content);
                sb.AppendLine();
            }

            File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);
        }

        private List<object> BuildContextPayload()
        {
            var list = new List<object>();

            if (!string.IsNullOrWhiteSpace(Settings.SystemPrompt))
            {
                list.Add(new { role = "system", content = Settings.SystemPrompt.Trim() });
            }

            IEnumerable<ChatMessage> recent = _history.Count > Settings.MaxContextMessages
                ? _history.Skip(_history.Count - Settings.MaxContextMessages)
                : _history;

            foreach (ChatMessage m in recent)
            {
                list.Add(new { role = m.Role, content = m.Content });
            }

            return list;
        }

        private static string ParseReplyFromJson(string responseBody, LlmProviderType provider)
        {
            using JsonDocument doc = JsonDocument.Parse(responseBody);
            JsonElement root = doc.RootElement;

            if (provider == LlmProviderType.OllamaLocal)
            {
                // Ollama /api/chat formatı: { "message": { "role": "assistant", "content": "..." } }
                if (root.TryGetProperty("message", out JsonElement msgEl) &&
                    msgEl.TryGetProperty("content", out JsonElement contentEl))
                {
                    return contentEl.GetString() ?? string.Empty;
                }
                // Ollama /api/generate yedeği
                if (root.TryGetProperty("response", out JsonElement respEl))
                {
                    return respEl.GetString() ?? string.Empty;
                }
            }
            else
            {
                // OpenAI /v1/chat/completions formatı: { "choices": [ { "message": { "content": "..." } } ] }
                if (root.TryGetProperty("choices", out JsonElement choicesEl) &&
                    choicesEl.ValueKind == JsonValueKind.Array &&
                    choicesEl.GetArrayLength() > 0)
                {
                    JsonElement first = choicesEl[0];
                    if (first.TryGetProperty("message", out JsonElement msgEl) &&
                        msgEl.TryGetProperty("content", out JsonElement contentEl))
                    {
                        return contentEl.GetString() ?? string.Empty;
                    }
                }
            }

            return string.Empty;
        }

        private static string TryExtractErrorMessage(string responseBody)
        {
            try
            {
                using JsonDocument doc = JsonDocument.Parse(responseBody);
                if (doc.RootElement.TryGetProperty("error", out JsonElement errEl))
                {
                    if (errEl.ValueKind == JsonValueKind.String)
                        return errEl.GetString() ?? string.Empty;
                    if (errEl.ValueKind == JsonValueKind.Object && errEl.TryGetProperty("message", out JsonElement msgEl))
                        return msgEl.GetString() ?? string.Empty;
                }
            }
            catch { /* JSON değilse ham metin yoksayılır */ }

            return string.Empty;
        }

        public void Dispose()
        {
            _httpClient.Dispose();
        }
    }
}
