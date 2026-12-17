namespace YMH219_Chatbot.Models
{
    /// <summary>
    /// Desteklenen LLM sağlayıcı türleri.
    /// Varsayılan: OllamaLocal (ücretsiz, yerel, API anahtarı gerektirmez).
    /// </summary>
    public enum LlmProviderType
    {
        OllamaLocal,
        OpenAiCompatibleCloud
    }

    /// <summary>
    /// LLM bağlantı ayarları ve sistem rolü yapılandırması.
    /// Not: Bulut API anahtarı asla kaynak koda gömülmez; yalnızca bellekten veya
    /// ortam değişkeninden (LLM_API_KEY) çalışma zamanında okunur.
    /// </summary>
    public class LlmSettings
    {
        public LlmProviderType Provider { get; set; } = LlmProviderType.OllamaLocal;
        public string EndpointUrl { get; set; } = "http://localhost:11434/api/chat";
        public string ModelName { get; set; } = "llama3.2";
        public string SystemPrompt { get; set; } =
            "Sen YMH 219 Nesne Tabanlı Programlama dersi için yardımcı bir yapay zeka asistanısın. " +
            "Sorulara açık, anlaşılır, Türkçe ve kısa kod örnekleriyle yanıt ver.";
        public int TimeoutSeconds { get; set; } = 60;
        public int MaxContextMessages { get; set; } = 20;

        /// <summary>Yalnızca çalışma zamanında bellektedir, diske/repoya kaydedilmez.</summary>
        public string? ApiKey { get; set; }
    }

    /// <summary>
    /// ChatServisi.SendMessageAsync çağrısının sonucunu kapsülleyen yanıt modeli.
    /// </summary>
    public class ChatResponseResult
    {
        public bool Success { get; set; }
        public string ReplyText { get; set; } = string.Empty;
        public string ErrorMessage { get; set; } = string.Empty;
        public double ElapsedSeconds { get; set; }
        public string UsedModel { get; set; } = string.Empty;
    }
}
