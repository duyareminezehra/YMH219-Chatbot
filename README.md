# YMH219-Chatbot — LLM ile Sohbet Botu (Chatbot) Uygulaması

**Nesne Tabanlı Programlama (YMH 219)** dersi ek uygulama ödevi kapsamında geliştirilmiş, **C#**, **Windows Forms (.NET)**, **`HttpClient`**, **`async/await`** ve **`System.Text.Json`** tabanlı Büyük Dil Modeli (LLM) sohbet uygulamasıdır. Uygulama, yerel çalışan bir LLM sunucusuna (**Ollama**) veya isteğe bağlı olarak OpenAI-uyumlu bulut API'lerine asenkron `POST` istekleri göndererek konuşma geçmişini (`List<ChatMessage>`) ve bağlamı koruyan etkileşimli bir sohbet deneyimi sunar.

> **Kapsam ve Güvenlik Notu:** Bu uygulama yalnızca yasal ve eğitsel amaçlarla geliştirilmiştir. Varsayılan olarak ücretsiz yerel **Ollama** servisini kullanır ve API anahtarı gerektirmez. Bulut API modu tercih edildiğinde API anahtarı **kesinlikle kaynak koda gömülmez ve repoya yüklenmez**; yalnızca çalışma zamanında ortam değişkeninden (`LLM_API_KEY`) veya arayüzden okunur (`.env`, `*.key`, `appsettings.local.json` dosyaları `.gitignore` ile hariç tutulmuştur).

---

## Kullanılan Teknoloji ve Kütüphaneler

* **Dil:** C#
* **Platform / Çerçeve:** .NET 10 (`Windows Forms`)
* **Ağ ve HTTP İletişimi:** `System.Net.Http` (`HttpClient`, `HttpRequestMessage`, `StringContent`, `AuthenticationHeaderValue`)
* **Asenkron Programlama:** `async` / `await`, `Task<ChatResponseResult>`, `CancellationToken`
* **JSON Serileştirme / Çözümleme:** `System.Text.Json` (`JsonSerializer`, `JsonDocument`, `JsonPropertyName`)
* **LLM Sağlayıcı Tercihi:**
  * **Birincil (Varsayılan): Yerel LLM — Ollama** (`http://localhost:11434/api/chat`, ücretsiz, API anahtarsız; önerilen modeller: `llama3.2`, `qwen2.5`, `gemma2`, `mistral`)
  * **İsteğe Bağlı: OpenAI-Uyumlu Bulut API** (`https://api.openai.com/v1/chat/completions`, ör. `gpt-4o-mini`)

---

## Sınıf ve Mimari Yapı (OOP Tasarımı)

* **`Models/ChatMessage.cs`:** Konuşma geçmişindeki her bir mesajın rolünü (`system`, `user`, `assistant`), içeriğini (`Content`), zaman damgasını (`Timestamp`) ve yanıt üreten model adını (`ModelName`) kapsülleyen OOP veri sınıfı.
* **`Models/LlmSettings.cs`:** Sağlayıcı türü (`LlmProviderType`), servis adresi (`EndpointUrl`), seçili model (`ModelName`), sistem talimatı (`SystemPrompt`), zaman aşımı (`TimeoutSeconds`) ve yanıt kapsayıcısını (`ChatResponseResult`) tanımlar.
* **`Services/ChatServisi.cs`:** Tüm sohbet mantığını kapsülleyen servis sınıfı. `HttpClient` ile JSON gövdeli `POST` isteği gönderme (`SendMessageAsync`), sistem talimatı + önceki mesajlardan bağlam oluşturma (`BuildContextPayload`), Ollama'daki yerel modelleri listeleme (`FetchOllamaModelsAsync`), hata yakalama (`HttpRequestException`, `TaskCanceledException`, `JsonException`) ve sohbet geçmişini JSON/`.txt` olarak kaydetme/yükleme işlemlerini yönetir.
* **`Forms/MainForm.cs`:** Sağlayıcı/model seçimi, sistem rolü düzenleyici, renkli ve zaman damgalı sohbet alanı (`RichTextBox`), `/temizle` komutu ve dosya işlemlerini barındıran ana form.

---

## Kurulum ve Çalıştırma Adımları

1. Depoyu bilgisayarınıza klonlayın:
   ```bash
   git clone https://github.com/duyareminezehra/YMH219-Chatbot.git
   cd YMH219-Chatbot
   ```
2. **Yerel LLM (Ollama) Hazırlığı (Ücretsiz — Önerilen):**
   * [ollama.com](https://ollama.com) üzerinden Ollama'yı kurun ve terminalden bir model indirin:
     ```bash
     ollama pull llama3.2
     ollama serve
     ```
3. `YMH219-Chatbot.sln` dosyasını **Visual Studio** ile açıp **F5** tuşuna basın veya terminalden çalıştırın:
   ```bash
   dotnet build
   dotnet run
   ```
4. *(İsteğe Bağlı — Bulut API Modu):* Arayüzden sağlayıcıyı **Bulut API** seçip `LLM_API_KEY` ortam değişkenini ayarlayın veya anahtarı çalışma zamanında ilgili alana girin.

---

## Uygulamanın Temel Özellikleri

* **Asgari Gereksinimler:**
  * Kullanıcının mesaj yazıp gönderebilmesi (`Enter` veya **🚀 Gönder**) ve bot yanıtının arayüzde zaman damgasıyla görünmesi.
  * Konuşma geçmişinin `List<ChatMessage>` koleksiyonuyla tutulması ve her istekte önceki mesajların modele gönderilerek bağlamın korunması.
  * Yerel **Ollama** ve isteğe bağlı **OpenAI-uyumlu bulut API** desteği.
  * Servise erişilemediğinde, zaman aşımı olduğunda veya geçersiz JSON döndüğünde uygulamanın çökmeden anlaşılır hata mesajı göstermesi.
  * Sohbet mantığının tamamen `Services/ChatServisi.cs` sınıfında kapsüllenmesi.
* **Eklenen İsteğe Bağlı (Bonus) Özellikler:**
  * **Bota Sistem Talimatı / Rolü Verme:** Hazır roller (`YMH 219 Ders Asistanı`, `C# Kod İnceleyici`, `Kısa Özetleyici`, `İngilizce Pratik Partneri`) veya serbest özel sistem promptu.
  * **Sohbet Geçmişini Dosyaya Kaydetme / Okuma:** Sohbet geçmişini JSON olarak kaydetme, daha sonra tekrar yükleyip bağlama geri ekleme ve `.txt` olarak dışa aktarma.
  * **Kullanılacak Modeli Seçme:** Hazır model listesi veya **🔄 Yenile** butonu ile yerel Ollama'daki kurulu modelleri (`GET /api/tags`) otomatik çekme.
  * **Geçmişi Temizleme Komutu:** Sohbet kutusuna `/temizle` (veya `/clear`) yazarak ya da **🗑️ Temizle** butonuyla geçmişi ve bağlamı sıfırlama.

---

## Ekran Görüntüleri

### 1. Bağlam Korumalı Çok Turlu Sohbet, Sistem Rolü ve Model Seçimi Görünümü
![Chatbot Konuşma Ekranı](screenshots/chatbot_conversation.png)

### 2. LLM Servisine Erişilemediğinde Hata Yönetimi ve Farklı Rol / Model Görünümü
![Chatbot Hata Yönetimi Ekranı](screenshots/chatbot_error_handling.png)

---

## Bilinen Sınırlamalar ve Geliştirme Notları

* Yerel model yanıt süresi bilgisayarın CPU/RAM/GPU donanımına ve seçilen modelin parametre boyutuna göre değişebilir; varsayılan zaman aşımı 60 saniyedir.
* Bağlam penceresi bellek verimliliği için son 20 mesaj (`MaxContextMessages = 20`) ile sınırlandırılmıştır.

---

## Öğrenci Bilgileri

* **Adı Soyadı:** Emine Zehra Duyar
* **Öğrenci Numarası:** 250541027
* **Ders:** YMH 219 — Nesne Tabanlı Programlama
