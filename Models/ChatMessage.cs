using System;
using System.Text.Json.Serialization;

namespace YMH219_Chatbot.Models
{
    /// <summary>
    /// LLM sohbet geçmişindeki tek bir mesajı temsil eden OOP veri sınıfı.
    /// Role: "system", "user" veya "assistant".
    /// </summary>
    public class ChatMessage
    {
        [JsonPropertyName("role")]
        public string Role { get; set; } = "user";

        [JsonPropertyName("content")]
        public string Content { get; set; } = string.Empty;

        [JsonPropertyName("timestamp")]
        public DateTime Timestamp { get; set; } = DateTime.Now;

        [JsonPropertyName("model")]
        public string ModelName { get; set; } = string.Empty;

        public ChatMessage() { }

        public ChatMessage(string role, string content, string modelName = "")
        {
            Role = role;
            Content = content;
            ModelName = modelName;
            Timestamp = DateTime.Now;
        }

        [JsonIgnore]
        public string DisplayRole => Role switch
        {
            "user" => "👤 Sen",
            "assistant" => string.IsNullOrWhiteSpace(ModelName) ? "🤖 Bot" : $"🤖 Bot ({ModelName})",
            "system" => "⚙️ Sistem",
            _ => Role
        };
    }
}
