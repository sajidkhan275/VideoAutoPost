using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace VideoPoster
{
    /// <summary>
    /// Handles GitHub repository operations using GitHub Contents API
    /// </summary>
    public class GitHubService : IDisposable
    {
        private readonly HttpClient _httpClient;
        private readonly string _owner;
        private readonly string _repo;
        private readonly string _branch;

        public GitHubService(string token, string owner, string repo, string branch)
        {
            _owner = owner;
            _repo = repo;
            _branch = branch;

            _httpClient = new HttpClient();
            if (!string.IsNullOrWhiteSpace(token))
            {
                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("token", token);
            }
            _httpClient.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("InstagramPoster", "1.0"));
            _httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github.v3+json"));
        }

        public bool IsConfigured => !string.IsNullOrWhiteSpace(_owner) && !string.IsNullOrWhiteSpace(_repo);

        /// <summary>
        /// Deletes a video file from GitHub repository using GitHub Contents API
        /// </summary>
        public async Task<bool> DeleteVideoAsync(string fileName)
        {
            try
            {
                // Step 1: Get current file SHA (required for deletion)
                var encodedFileName = Uri.EscapeDataString(fileName);
                var getUrl = $"https://api.github.com/repos/{_owner}/{_repo}/contents/{encodedFileName}?ref={_branch}";
                var getResponse = await _httpClient.GetAsync(getUrl);

                // Treat 404 as success (file already deleted)
                if (getResponse.StatusCode == System.Net.HttpStatusCode.NotFound)
                    return true;

                if (!getResponse.IsSuccessStatusCode)
                    return false;

                var getContentStr = await getResponse.Content.ReadAsStringAsync();
                using var getDoc = JsonDocument.Parse(getContentStr);

                if (!getDoc.RootElement.TryGetProperty("sha", out var shaElement))
                    return false;

                var fileSha = shaElement.GetString();

                // Step 2: Delete the file using DELETE request with SHA
                var deleteUrl = $"https://api.github.com/repos/{_owner}/{_repo}/contents/{encodedFileName}?ref={_branch}";
                var deleteBody = new
                {
                    message = $"Delete {fileName}",
                    sha = fileSha,
                    branch = _branch
                };

                var json = JsonSerializer.Serialize(deleteBody);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                var deleteRequest = new HttpRequestMessage(HttpMethod.Delete, deleteUrl) { Content = content };
                var deleteResponse = await _httpClient.SendAsync(deleteRequest);

                return deleteResponse.IsSuccessStatusCode;
            }
            catch
            {
                return false;
            }
        }

        public void Dispose()
        {
            _httpClient?.Dispose();
        }
    }
}
