using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using WebApplication1.Models;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;

namespace WebApplication1.Service
{
    public class RagGoogleAIService
    {
        private readonly HttpClient _httpClient;
        private readonly IConfiguration _config;
        private readonly ILogger<RagGoogleAIService> _logger;
        private readonly VectorStoreService _vectorStore;
        private readonly EmbeddingService _embeddingService;

        public RagGoogleAIService(
            HttpClient httpClient,
            IConfiguration config,
            ILogger<RagGoogleAIService> logger,
            VectorStoreService vectorStore,
            EmbeddingService embeddingService)
        {
            _httpClient = httpClient;
            _config = config;
            _logger = logger;
            _vectorStore = vectorStore;
            _embeddingService = embeddingService;
        }

        public async Task<string> AskAsync(string question, string pageContext)
        {
            try
            {
                var finalQuestion = string.IsNullOrWhiteSpace(pageContext)
                    ? question
                    : pageContext + "\n\nQuestion du client: " + question;

                var questionEmbedding = await _embeddingService.GenerateEmbeddingAsync(finalQuestion);
                var topDocs = await _vectorStore.SearchAsync(questionEmbedding, topK: 5);

                var prompt = BuildPrompt(finalQuestion, topDocs);

                var apiKey = _config["GoogleAI:ApiKey"];
                var textModel = _config["GoogleAI:ModelName"];
                var url = $"https://generativelanguage.googleapis.com/v1beta/models/{textModel}:generateContent?key={apiKey}";

                var requestBody = new
                {
                    contents = new[] { new { parts = new[] { new { text = prompt } } } },
                    generationConfig = new { temperature = 0.7, maxOutputTokens = 1500, topP = 0.95, topK = 40 }
                };

                var response = await _httpClient.PostAsJsonAsync(url, requestBody);
                response.EnsureSuccessStatusCode();

                var jsonResponse = await response.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(jsonResponse);

                var answer = doc.RootElement
                    .GetProperty("candidates")[0]
                    .GetProperty("content")
                    .GetProperty("parts")[0]
                    .GetProperty("text")
                    .GetString();

                return answer?.Trim() ?? "Désolé, je n'ai pas de réponse pour le moment.";
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Erreur dans RagGoogleAIService.AskAsync");
                return "Le service AI est temporairement indisponible.";
            }
        }

        private string BuildPrompt(string questionWithContext, List<ProductDocument> topDocs)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Tu es un assistant commercial expert pour une boutique en ligne.");
            sb.AppendLine("Réponds uniquement en français et de manière professionnelle.");
            sb.AppendLine("\nVoici les informations pertinentes sur les produits:");

            foreach (var doc in topDocs)
            {
                sb.AppendLine($"- {doc.Name} (Catégorie: {doc.Category})");
                sb.AppendLine($"  Description: {doc.Description}");
            }

            sb.AppendLine("\nQuestion du client:");
            sb.AppendLine(questionWithContext);
            sb.AppendLine("\nRéponse:");

            return sb.ToString();
        }
    }
}
