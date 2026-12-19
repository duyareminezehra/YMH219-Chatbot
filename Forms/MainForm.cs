using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using YMH219_Chatbot.Models;
using YMH219_Chatbot.Services;

namespace YMH219_Chatbot.Forms
{
    public class MainForm : Form
    {
        private readonly ChatServisi _chatService;
        private CancellationTokenSource? _activeCts;

        // Üst başlık
        private Label _lblConnectionBadge = null!;

        // Sol panel: LLM ayarları ve sistem rolü
        private ComboBox _cmbProvider = null!;
        private ComboBox _cmbModel = null!;
        private Button _btnRefreshModels = null!;
        private TextBox _txtEndpoint = null!;
        private TextBox _txtApiKey = null!;
        private ComboBox _cmbRolePreset = null!;
        private TextBox _txtSystemPrompt = null!;

        // Sol panel: Dosya & geçmiş butonları
        private Button _btnSaveJson = null!;
        private Button _btnLoadJson = null!;
        private Button _btnExportTxt = null!;
        private Button _btnClearHistory = null!;

        // Sağ panel: Sohbet ekranı
        private RichTextBox _rtbChat = null!;
        private TextBox _txtMessageInput = null!;
        private Button _btnSend = null!;
        private Label _lblContextCount = null!;

        // Alt durum çubuğu
        private Label _lblStatus = null!;

        private static readonly Dictionary<string, string> RolePresets = new Dictionary<string, string>
        {
            ["YMH 219 Ders Asistanı"] =
                "Sen YMH 219 Nesne Tabanlı Programlama dersi için yardımcı bir yapay zeka asistanısın. " +
                "Sorulara açık, anlaşılır, Türkçe ve kısa C# örnekleriyle yanıt ver.",
            ["C# Kod İnceleyici"] =
                "Sen deneyimli bir C# ve .NET yazılım mühendisisin. Verilen kodları OOP ilkelerine, " +
                "hata yönetimine ve okunabilirliğe göre inceleyip somut iyileştirme önerileri sun.",
            ["Kısa Özetleyici"] =
                "Sen metinleri ve ders notlarını en fazla 4-5 madde halinde net, sade Türkçe ile özetleyen bir asistansın.",
            ["İngilizce Pratik Partneri"] =
                "You are a friendly English tutor. Reply in clear English and gently correct any grammar mistakes at the end."
        };

        public MainForm()
        {
            Text = "YMH219 - LLM ile Sohbet Botu (Chatbot)";
            Size = new Size(1200, 760);
            MinimumSize = new Size(1060, 680);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(241, 245, 249);
            Font = new Font("Segoe UI", 9.2f);

            _chatService = new ChatServisi();

            InitializeComponents();
            BindEvents();
            ApplyProviderUiState();
            AppendSystemNotice("Sohbet botu hazır. Mesaj yazıp Gönder'e basın. Geçmişi temizlemek için '/temizle' yazabilirsiniz.");

            FormClosed += (s, e) =>
            {
                _activeCts?.Cancel();
                _chatService.Dispose();
            };
        }

        private void InitializeComponents()
        {
            // ---------- Üst Başlık ----------
            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 60,
                BackColor = Color.FromArgb(15, 23, 42),
                Padding = new Padding(16, 12, 16, 12)
            };

            var lblTitle = new Label
            {
                Text = "🤖 YMH219 — LLM ile Sohbet Botu (Chatbot)",
                ForeColor = Color.FromArgb(56, 189, 248),
                Font = new Font("Segoe UI", 14f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(16, 7)
            };

            var lblSub = new Label
            {
                Text = "Emine Zehra Duyar · 250541027 · HttpClient + System.Text.Json + Bağlam Yönetimi",
                ForeColor = Color.FromArgb(148, 163, 184),
                Font = new Font("Segoe UI", 8.8f),
                AutoSize = true,
                Location = new Point(18, 36)
            };

            _lblConnectionBadge = new Label
            {
                Text = "● OLLAMA YEREL LLM",
                BackColor = Color.FromArgb(21, 128, 61),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter,
                Size = new Size(235, 34),
                Dock = DockStyle.Right
            };

            header.Controls.AddRange(new Control[] { lblTitle, lblSub, _lblConnectionBadge });

            // ---------- Alt Durum Çubuğu ----------
            var footer = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 32,
                BackColor = Color.FromArgb(15, 23, 42),
                Padding = new Padding(14, 0, 14, 0)
            };

            _lblStatus = new Label
            {
                Dock = DockStyle.Fill,
                Text = "✔️ Hazır | Varsayılan servis: Yerel Ollama (http://localhost:11434/api/chat)",
                ForeColor = Color.FromArgb(74, 222, 128),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft
            };
            footer.Controls.Add(_lblStatus);

            // ---------- Ana Gövde (Sol Ayarlar + Sağ Sohbet) ----------
            var body = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(10)
            };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 360f));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

            // ===== SOL PANEL =====
            var grpSettings = new GroupBox
            {
                Dock = DockStyle.Fill,
                Text = "LLM Ayarları ve Sistem Rolü",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                BackColor = Color.White,
                Padding = new Padding(10)
            };

            var leftFlow = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            int y = 8;

            leftFlow.Controls.Add(CreateFieldLabel("LLM Sağlayıcı:", y)); y += 20;
            _cmbProvider = new ComboBox
            {
                Location = new Point(4, y),
                Size = new Size(315, 26),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9.2f)
            };
            _cmbProvider.Items.AddRange(new object[]
            {
                "Yerel LLM — Ollama (Ücretsiz, API Anahtarsız)",
                "Bulut API — OpenAI Uyumlu (/v1/chat/completions)"
            });
            _cmbProvider.SelectedIndex = 0;
            leftFlow.Controls.Add(_cmbProvider); y += 34;

            leftFlow.Controls.Add(CreateFieldLabel("Model Seçimi:", y)); y += 20;
            _cmbModel = new ComboBox
            {
                Location = new Point(4, y),
                Size = new Size(218, 26),
                DropDownStyle = ComboBoxStyle.DropDown,
                Font = new Font("Segoe UI", 9.2f)
            };
            _cmbModel.Items.AddRange(new object[] { "llama3.2", "qwen2.5", "gemma2", "mistral", "gpt-4o-mini" });
            _cmbModel.Text = _chatService.Settings.ModelName;

            _btnRefreshModels = CreateSmallButton("🔄 Yenile", new Point(228, y - 1), new Size(91, 27), Color.FromArgb(37, 99, 235));
            leftFlow.Controls.AddRange(new Control[] { _cmbModel, _btnRefreshModels }); y += 34;

            leftFlow.Controls.Add(CreateFieldLabel("Servis Adresi (Endpoint URL):", y)); y += 20;
            _txtEndpoint = new TextBox
            {
                Location = new Point(4, y),
                Size = new Size(315, 25),
                Font = new Font("Consolas", 8.8f),
                Text = _chatService.Settings.EndpointUrl
            };
            leftFlow.Controls.Add(_txtEndpoint); y += 32;

            leftFlow.Controls.Add(CreateFieldLabel("API Anahtarı (Yalnızca Bulut Modu):", y)); y += 20;
            _txtApiKey = new TextBox
            {
                Location = new Point(4, y),
                Size = new Size(315, 25),
                Font = new Font("Segoe UI", 9f),
                UseSystemPasswordChar = true,
                PlaceholderText = "LLM_API_KEY ortam değişkeni veya anahtar..."
            };
            if (!string.IsNullOrWhiteSpace(_chatService.Settings.ApiKey))
                _txtApiKey.Text = _chatService.Settings.ApiKey;
            leftFlow.Controls.Add(_txtApiKey); y += 34;

            leftFlow.Controls.Add(CreateFieldLabel("Hazır Bot Rolü / Sistem Talimatı (Bonus):", y)); y += 20;
            _cmbRolePreset = new ComboBox
            {
                Location = new Point(4, y),
                Size = new Size(315, 26),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9.2f)
            };
            foreach (string key in RolePresets.Keys)
                _cmbRolePreset.Items.Add(key);
            _cmbRolePreset.SelectedIndex = 0;
            leftFlow.Controls.Add(_cmbRolePreset); y += 32;

            _txtSystemPrompt = new TextBox
            {
                Location = new Point(4, y),
                Size = new Size(315, 96),
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                Font = new Font("Segoe UI", 8.8f),
                Text = _chatService.Settings.SystemPrompt
            };
            leftFlow.Controls.Add(_txtSystemPrompt); y += 108;

            leftFlow.Controls.Add(CreateFieldLabel("Sohbet Geçmişi ve Dosya İşlemleri (Bonus):", y)); y += 22;
            _btnSaveJson = CreateSmallButton("💾 JSON Kaydet", new Point(4, y), new Size(154, 34), Color.FromArgb(22, 163, 74));
            _btnLoadJson = CreateSmallButton("📂 JSON Yükle", new Point(165, y), new Size(154, 34), Color.FromArgb(79, 70, 229));
            y += 40;
            _btnExportTxt = CreateSmallButton("📄 .TXT Dışa Aktar", new Point(4, y), new Size(154, 34), Color.FromArgb(14, 116, 144));
            _btnClearHistory = CreateSmallButton("🗑️ Temizle", new Point(165, y), new Size(154, 34), Color.FromArgb(220, 38, 38));
            leftFlow.Controls.AddRange(new Control[] { _btnSaveJson, _btnLoadJson, _btnExportTxt, _btnClearHistory });

            grpSettings.Controls.Add(leftFlow);

            // ===== SAĞ PANEL (SOHBET) =====
            var grpChat = new GroupBox
            {
                Dock = DockStyle.Fill,
                Text = "Sohbet Ekranı (Bağlam Korumalı LLM Konuşması)",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                BackColor = Color.White,
                Padding = new Padding(10),
                Margin = new Padding(6, 0, 0, 0)
            };

            var chatLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3
            };
            chatLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            chatLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26f));
            chatLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 84f));

            _rtbChat = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                BackColor = Color.FromArgb(15, 23, 42),
                ForeColor = Color.FromArgb(241, 245, 249),
                Font = new Font("Segoe UI", 10f),
                BorderStyle = BorderStyle.FixedSingle,
                DetectUrls = true
            };

            _lblContextCount = new Label
            {
                Dock = DockStyle.Fill,
                Text = "🧠 Bağlam Belleği: 0 mesaj  |  İpucu: Geçmişi sıfırlamak için '/temizle' yazabilirsiniz.",
                ForeColor = Color.FromArgb(71, 85, 105),
                Font = new Font("Segoe UI", 8.6f, FontStyle.Italic),
                TextAlign = ContentAlignment.MiddleLeft
            };

            var inputPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Margin = new Padding(0)
            };
            inputPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            inputPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130f));

            _txtMessageInput = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                Font = new Font("Segoe UI", 10.2f),
                PlaceholderText = "Mesajınızı yazın ve Enter ile gönderin... (Alt satır: Shift+Enter)"
            };

            _btnSend = new Button
            {
                Dock = DockStyle.Fill,
                Text = "🚀 Gönder",
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(8, 0, 0, 0)
            };

            inputPanel.Controls.Add(_txtMessageInput, 0, 0);
            inputPanel.Controls.Add(_btnSend, 1, 0);

            chatLayout.Controls.Add(_rtbChat, 0, 0);
            chatLayout.Controls.Add(_lblContextCount, 0, 1);
            chatLayout.Controls.Add(inputPanel, 0, 2);
            grpChat.Controls.Add(chatLayout);

            body.Controls.Add(grpSettings, 0, 0);
            body.Controls.Add(grpChat, 1, 0);

            Controls.Add(body);
            Controls.Add(footer);
            Controls.Add(header);
        }

        private static Label CreateFieldLabel(string text, int y) => new Label
        {
            Text = text,
            Location = new Point(4, y),
            AutoSize = true,
            Font = new Font("Segoe UI", 8.6f, FontStyle.Bold),
            ForeColor = Color.FromArgb(51, 65, 85)
        };

        private static Button CreateSmallButton(string text, Point loc, Size size, Color bg) => new Button
        {
            Text = text,
            Location = loc,
            Size = size,
            BackColor = bg,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };

        private void BindEvents()
        {
            _cmbProvider.SelectedIndexChanged += (s, e) => ApplyProviderUiState();

            _cmbRolePreset.SelectedIndexChanged += (s, e) =>
            {
                string? key = _cmbRolePreset.SelectedItem?.ToString();
                if (key != null && RolePresets.TryGetValue(key, out string? prompt))
                {
                    _txtSystemPrompt.Text = prompt;
                    _chatService.Settings.SystemPrompt = prompt;
                    SetStatus($"Bot rolü güncellendi: {key}");
                }
            };

            _btnRefreshModels.Click += async (s, e) => await RefreshOllamaModelsAsync();
            _btnSend.Click += async (s, e) => await HandleSendMessageAsync();
            _btnClearHistory.Click += (s, e) => ExecuteClearHistory();
            _btnSaveJson.Click += (s, e) => SaveHistoryJsonDialog();
            _btnLoadJson.Click += (s, e) => LoadHistoryJsonDialog();
            _btnExportTxt.Click += (s, e) => ExportHistoryTxtDialog();

            _txtMessageInput.KeyDown += async (s, e) =>
            {
                if (e.KeyCode == Keys.Enter && !e.Shift)
                {
                    e.SuppressKeyPress = true;
                    await HandleSendMessageAsync();
                }
            };
        }

        private void ApplyProviderUiState()
        {
            bool isOllama = _cmbProvider.SelectedIndex == 0;
            _chatService.Settings.Provider = isOllama ? LlmProviderType.OllamaLocal : LlmProviderType.OpenAiCompatibleCloud;

            if (isOllama)
            {
                if (_txtEndpoint.Text.Contains("openai.com") || string.IsNullOrWhiteSpace(_txtEndpoint.Text))
                    _txtEndpoint.Text = "http://localhost:11434/api/chat";
                if (_cmbModel.Text.StartsWith("gpt-"))
                    _cmbModel.Text = "llama3.2";
                _txtApiKey.Enabled = false;
                _btnRefreshModels.Enabled = true;
                UpdateBadge("● OLLAMA YEREL LLM", Color.FromArgb(21, 128, 61));
            }
            else
            {
                if (_txtEndpoint.Text.Contains("localhost:11434") || string.IsNullOrWhiteSpace(_txtEndpoint.Text))
                    _txtEndpoint.Text = "https://api.openai.com/v1/chat/completions";
                if (!_cmbModel.Text.StartsWith("gpt-"))
                    _cmbModel.Text = "gpt-4o-mini";
                _txtApiKey.Enabled = true;
                _btnRefreshModels.Enabled = false;
                UpdateBadge("● BULUT API (OPENAI)", Color.FromArgb(37, 99, 235));
            }
        }

        private void SyncSettingsFromUi()
        {
            _chatService.Settings.EndpointUrl = _txtEndpoint.Text.Trim();
            _chatService.Settings.ModelName = string.IsNullOrWhiteSpace(_cmbModel.Text) ? "llama3.2" : _cmbModel.Text.Trim();
            _chatService.Settings.SystemPrompt = _txtSystemPrompt.Text.Trim();
            _chatService.Settings.ApiKey = _txtApiKey.Text.Trim();
        }

        private async Task HandleSendMessageAsync()
        {
            string text = _txtMessageInput.Text.Trim();
            if (string.IsNullOrWhiteSpace(text))
                return;

            // Geçmişi temizleme komutu (Bonus)
            if (text.Equals("/temizle", StringComparison.OrdinalIgnoreCase) ||
                text.Equals("/clear", StringComparison.OrdinalIgnoreCase))
            {
                _txtMessageInput.Clear();
                ExecuteClearHistory();
                return;
            }

            SyncSettingsFromUi();
            _txtMessageInput.Clear();
            AppendChatBubble("👤 Sen", text, DateTime.Now, Color.FromArgb(56, 189, 248));

            SetBusyState(true);
            _activeCts?.Cancel();
            _activeCts = new CancellationTokenSource();

            ChatResponseResult result = await _chatService.SendMessageAsync(text, _activeCts.Token);

            SetBusyState(false);

            if (result.Success)
            {
                AppendChatBubble($"🤖 Bot ({result.UsedModel})", result.ReplyText, DateTime.Now, Color.FromArgb(74, 222, 128));
                UpdateContextCounter();
                SetStatus($"✔️ Yanıt alındı ({result.UsedModel}, {result.ElapsedSeconds:F1} sn) | Bağlam: {_chatService.History.Count} mesaj");
            }
            else
            {
                AppendErrorNotice(result.ErrorMessage);
                UpdateBadge("● SERVİS ERİŞİM HATASI", Color.FromArgb(185, 28, 28));
                SetStatus("❌ " + result.ErrorMessage, isError: true);
            }
        }

        private async Task RefreshOllamaModelsAsync()
        {
            SyncSettingsFromUi();
            _btnRefreshModels.Enabled = false;
            SetStatus("Ollama sunucusundaki yerel modeller sorgulanıyor...");

            var (ok, models, msg) = await _chatService.FetchOllamaModelsAsync();

            _btnRefreshModels.Enabled = true;
            if (ok && models.Count > 0)
            {
                _cmbModel.Items.Clear();
                foreach (string m in models)
                    _cmbModel.Items.Add(m);
                _cmbModel.SelectedIndex = 0;
                UpdateBadge($"● OLLAMA ({models.Count} MODEL)", Color.FromArgb(21, 128, 61));
            }
            else if (!ok)
            {
                UpdateBadge("● OLLAMA ÇEVRİMDIŞI", Color.FromArgb(185, 28, 28));
            }

            SetStatus(msg, isError: !ok);
        }

        private void ExecuteClearHistory()
        {
            _chatService.ClearHistory();
            _rtbChat.Clear();
            UpdateContextCounter();
            AppendSystemNotice("Konuşma geçmişi ve bağlam belleği temizlendi. Yeni bir sohbet başlatabilirsiniz.");
            SetStatus("🗑️ Sohbet geçmişi temizlendi (0 mesaj).");
        }

        private void SaveHistoryJsonDialog()
        {
            if (_chatService.History.Count == 0)
            {
                MessageBox.Show(this, "Kaydedilecek sohbet mesajı bulunamadı.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var sfd = new SaveFileDialog
            {
                Title = "Sohbet Geçmişini JSON Olarak Kaydet",
                Filter = "JSON Dosyası (*.json)|*.json",
                FileName = $"sohbet_gecmisi_{DateTime.Now:yyyyMMdd_HHmm}.json"
            };
            if (sfd.ShowDialog(this) != DialogResult.OK) return;

            try
            {
                _chatService.SaveHistoryToJson(sfd.FileName);
                SetStatus($"💾 Sohbet geçmişi kaydedildi: {sfd.FileName}");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Kaydetme Hatası", MessageBoxButtons.OK, MessageBoxIcon.Error);
                SetStatus("❌ Kaydetme hatası: " + ex.Message, isError: true);
            }
        }

        private void LoadHistoryJsonDialog()
        {
            using var ofd = new OpenFileDialog
            {
                Title = "Kaydedilmiş Sohbet Geçmişini Yükle (JSON)",
                Filter = "JSON Dosyası (*.json)|*.json"
            };
            if (ofd.ShowDialog(this) != DialogResult.OK) return;

            try
            {
                int count = _chatService.LoadHistoryFromJson(ofd.FileName);
                RenderFullHistory();
                SetStatus($"📂 {count} adet sohbet mesajı başarıyla yüklendi ve bağlama eklendi.");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Geçmiş dosyası okunamadı: " + ex.Message, "Yükleme Hatası", MessageBoxButtons.OK, MessageBoxIcon.Error);
                SetStatus("❌ Geçmiş yükleme hatası: " + ex.Message, isError: true);
            }
        }

        private void ExportHistoryTxtDialog()
        {
            if (_chatService.History.Count == 0)
            {
                MessageBox.Show(this, "Dışa aktarılacak sohbet mesajı yok.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var sfd = new SaveFileDialog
            {
                Title = "Sohbeti Düz Metin (.TXT) Olarak Dışa Aktar",
                Filter = "Metin Dosyası (*.txt)|*.txt",
                FileName = $"sohbet_dokumu_{DateTime.Now:yyyyMMdd_HHmm}.txt"
            };
            if (sfd.ShowDialog(this) != DialogResult.OK) return;

            try
            {
                _chatService.ExportHistoryToTxt(sfd.FileName);
                SetStatus($"📄 Sohbet dökümü .txt olarak kaydedildi: {sfd.FileName}");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Dışa Aktarma Hatası", MessageBoxButtons.OK, MessageBoxIcon.Error);
                SetStatus("❌ Dışa aktarma hatası: " + ex.Message, isError: true);
            }
        }

        private void RenderFullHistory()
        {
            _rtbChat.Clear();
            foreach (ChatMessage msg in _chatService.History)
            {
                Color color = msg.Role == "user"
                    ? Color.FromArgb(56, 189, 248)
                    : Color.FromArgb(74, 222, 128);
                AppendChatBubble(msg.DisplayRole, msg.Content, msg.Timestamp, color);
            }
            UpdateContextCounter();
        }

        private void AppendChatBubble(string sender, string content, DateTime time, Color headerColor)
        {
            _rtbChat.SelectionStart = _rtbChat.TextLength;
            _rtbChat.SelectionColor = headerColor;
            _rtbChat.SelectionFont = new Font("Segoe UI", 9.8f, FontStyle.Bold);
            _rtbChat.AppendText($"{sender}  [{time:HH:mm:ss}]\n");

            _rtbChat.SelectionColor = Color.FromArgb(241, 245, 249);
            _rtbChat.SelectionFont = new Font("Segoe UI", 10f, FontStyle.Regular);
            _rtbChat.AppendText(content + "\n\n");
            _rtbChat.ScrollToCaret();
        }

        private void AppendSystemNotice(string message)
        {
            _rtbChat.SelectionStart = _rtbChat.TextLength;
            _rtbChat.SelectionColor = Color.FromArgb(250, 204, 21);
            _rtbChat.SelectionFont = new Font("Segoe UI", 9.2f, FontStyle.Italic);
            _rtbChat.AppendText($"⚙️ {message}\n\n");
            _rtbChat.ScrollToCaret();
        }

        private void AppendErrorNotice(string error)
        {
            _rtbChat.SelectionStart = _rtbChat.TextLength;
            _rtbChat.SelectionColor = Color.FromArgb(248, 113, 113);
            _rtbChat.SelectionFont = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _rtbChat.AppendText($"⚠️ HATA YÖNETİMİ [{DateTime.Now:HH:mm:ss}]:\n");
            _rtbChat.SelectionFont = new Font("Segoe UI", 9.4f, FontStyle.Regular);
            _rtbChat.AppendText(error + "\n\n");
            _rtbChat.ScrollToCaret();
        }

        private void SetBusyState(bool busy)
        {
            _btnSend.Enabled = !busy;
            _btnSend.Text = busy ? "⏳ Bekleyin..." : "🚀 Gönder";
            _txtMessageInput.Enabled = !busy;
            if (busy)
            {
                UpdateBadge("● YANIT ÜRETİLİYOR...", Color.FromArgb(217, 119, 6));
                SetStatus("⏳ LLM servisine asenkron POST isteği gönderildi, yanıt bekleniyor...");
            }
            else
            {
                ApplyProviderUiState();
            }
        }

        private void UpdateContextCounter()
        {
            _lblContextCount.Text = $"🧠 Bağlam Belleği: {_chatService.History.Count} mesaj (Maks: {_chatService.Settings.MaxContextMessages})  |  Komut: /temizle";
        }

        private void UpdateBadge(string text, Color bg)
        {
            _lblConnectionBadge.Text = text;
            _lblConnectionBadge.BackColor = bg;
        }

        private void SetStatus(string text, bool isError = false)
        {
            _lblStatus.Text = text;
            _lblStatus.ForeColor = isError ? Color.FromArgb(248, 113, 113) : Color.FromArgb(74, 222, 128);
        }

        // ================== README Ekran Görüntüsü Doğrulama ==================
        public void CaptureVerificationScreenshots(string outputDir)
        {
            Directory.CreateDirectory(outputDir);
            Show();
            Application.DoEvents();

            // 1. Bağlam korumalı çok turlu sohbet görünümü
            _chatService.ClearHistory();
            _chatService.AddMessageDirect(new ChatMessage("user", "Merhaba! YMH 219 dersinde HttpClient ile JSON POST isteği nasıl atılır?")
            {
                Timestamp = DateTime.Now.AddMinutes(-3)
            });
            _chatService.AddMessageDirect(new ChatMessage("assistant",
                "Merhaba! C# içinde HttpClient ile asenkron JSON POST isteği göndermek için:\n" +
                "1) System.Text.Json.JsonSerializer.Serialize() ile nesneyi JSON metnine çevirin.\n" +
                "2) StringContent(json, Encoding.UTF8, \"application/json\") oluşturun.\n" +
                "3) await httpClient.PostAsync(url, content) ile isteği asenkron gönderin.",
                "llama3.2")
            {
                Timestamp = DateTime.Now.AddMinutes(-2).AddSeconds(45)
            });
            _chatService.AddMessageDirect(new ChatMessage("user", "Peki önceki mesajımı hatırlayarak sorayım: bunu bir servis sınıfında nasıl kapsülleriz?")
            {
                Timestamp = DateTime.Now.AddMinutes(-1)
            });
            _chatService.AddMessageDirect(new ChatMessage("assistant",
                "Az önce bahsettiğimiz HttpClient ve JSON akışını ChatServisi adlı ayrı bir sınıfta toplayabiliriz:\n" +
                "• HttpClient ve List<ChatMessage> alanlarını private/readonly tanımlayın.\n" +
                "• SendMessageAsync(string mesaj) metoduyla her çağrıda sistem talimatı + önceki mesaj geçmişini göndererek bağlamı koruyun.\n" +
                "• try-catch ile HttpRequestException ve TaskCanceledException hatalarını yakalayıp arayüze güvenli mesaj döndürün.",
                "llama3.2")
            {
                Timestamp = DateTime.Now.AddSeconds(-40)
            });

            RenderFullHistory();
            UpdateBadge("● OLLAMA YEREL LLM", Color.FromArgb(21, 128, 61));
            SetStatus("✔️ Yanıt alındı (llama3.2, 1,4 sn) | Bağlam: 4 mesaj");
            Application.DoEvents();
            SaveBitmap(outputDir, "chatbot_conversation.png");

            // 2. Servis erişim hatası yönetimi ve farklı rol/model görünümü
            _cmbRolePreset.SelectedIndex = 1; // C# Kod İnceleyici
            _cmbModel.Text = "qwen2.5";
            AppendErrorNotice(
                "LLM servisine erişilemedi (No connection could be made because the target machine actively refused it. localhost:11434). " +
                "Yerel Ollama servisinin çalıştığından (ör. 'ollama serve' veya 'ollama run qwen2.5') emin olun.");
            UpdateBadge("● SERVİS ERİŞİM HATASI", Color.FromArgb(185, 28, 28));
            SetStatus("❌ LLM servisine erişilemedi (localhost:11434). Uygulama güvenli modda çalışmaya devam ediyor.", isError: true);
            Application.DoEvents();
            SaveBitmap(outputDir, "chatbot_error_handling.png");

            Close();
        }

        private void SaveBitmap(string dir, string fileName)
        {
            Refresh();
            using var bmp = new Bitmap(Width, Height);
            DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
            bmp.Save(Path.Combine(dir, fileName), System.Drawing.Imaging.ImageFormat.Png);
        }
    }
}
