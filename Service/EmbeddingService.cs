using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using System.Threading.Tasks;
using System;
using System.Linq;

namespace WebApplication1.Service
{
    public class EmbeddingService
    {
        private readonly HttpClient _httpClient;
        private readonly IConfiguration _config;

        public EmbeddingService(HttpClient httpClient, IConfiguration config)
        {
            _httpClient = httpClient;
            _config = config;
        }

        public async Task<double[]> GenerateEmbeddingAsync(string text)
        {
            try
            {
                var apiKey = _config["GoogleAI:ApiKey"];
                var embeddingModel = _config["GoogleAI:EmbeddingModel"] ?? "gemini-embedding-001";

                var url = $"https://generativelanguage.googleapis.com/v1beta/models/{embeddingModel}:embedText?key={apiKey}";

                var requestBody = new { text = text };
                var response = await _httpClient.PostAsJsonAsync(url, requestBody);
                response.EnsureSuccessStatusCode();

                var json = await response.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(json);

                var embedding = doc.RootElement.GetProperty("embedding").EnumerateArray()
                    .Select(e => e.GetDouble())
                    .ToArray();

                return embedding;
            }
            catch (Exception ex)
            {
                Console.WriteLine("Erreur embedding: " + ex.Message);
                return Enumerable.Repeat(0.1, 10).ToArray();
            }
        }
    }
}
