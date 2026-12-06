using System;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace GitHubUploader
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
            _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("token", token);
            _httpClient.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("PeakCutVideoUploader", "1.0"));
            _httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github.v3+json"));
        }

        /// <summary>
        /// Uploads or updates a video file to GitHub repository
        /// </summary>
        public async Task<bool> UploadVideoAsync(string fileName, byte[] fileContent, string message)
        {
            try
            {
                // Check if file already exists to get its SHA
                string existingSha = null;
                try
                {
                    var getUrl = $"https://api.github.com/repos/{_owner}/{_repo}/contents/{Uri.EscapeDataString(fileName)}?ref={_branch}";
                    var getResponse = await _httpClient.GetAsync(getUrl);
                    if (getResponse.IsSuccessStatusCode)
                    {
                        var getContent = await getResponse.Content.ReadAsStringAsync();
                        using var getDoc = JsonDocument.Parse(getContent);
                        if (getDoc.RootElement.TryGetProperty("sha", out var shaElement))
                        {
                            existingSha = shaElement.GetString();
                        }
                    }
                }
                catch
                {
                    // File doesn't exist yet
                }

                // Create or update file via GitHub API
                var putUrl = $"https://api.github.com/repos/{_owner}/{_repo}/contents/{Uri.EscapeDataString(fileName)}";
                var base64Content = Convert.ToBase64String(fileContent);

                var requestBody = new
                {
                    message = message,
                    content = base64Content,
                    branch = _branch,
                    sha = existingSha // null for new file, existing SHA for update
                };

                var json = JsonSerializer.Serialize(requestBody);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                var putResponse = await _httpClient.PutAsync(putUrl, content);

                return putResponse.IsSuccessStatusCode;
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
