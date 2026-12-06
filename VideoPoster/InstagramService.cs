using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;

namespace VideoPoster
{
    /// <summary>
    /// Service to post videos to Instagram using Facebook Graph API
    /// </summary>
    public class InstagramService : IDisposable
    {
        private readonly HttpClient _httpClient;
        private readonly string _accessToken;
        private readonly string _pageId;
        private readonly string _instagramAccountId;
        private readonly string _apiVersion;
        private readonly string _baseUrl;
        private readonly IConfiguration _configuration;

        public InstagramService(IConfiguration configuration)
        {
            _configuration = configuration;
            _accessToken = configuration["Instagram:AccessToken"] ?? string.Empty;
            _pageId = configuration["Instagram:PageId"] ?? string.Empty;
            _instagramAccountId = configuration["Instagram:InstagramAccountId"] ?? string.Empty;
            _apiVersion = configuration["Instagram:ApiVersion"] ?? "v18.0";
            _baseUrl = configuration["Instagram:BaseUrl"] ?? "https://graph.facebook.com";

            _httpClient = new HttpClient();
            _httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        }

        /// <summary>
        /// Posts a video to Instagram
        /// </summary>
        /// <param name="videoPath">Full path to the video file</param>
        /// <param name="caption">Caption for the post</param>
        /// <returns>True if successful, false otherwise</returns>
        public async Task<bool> PostVideoAsync(string videoPath, string caption = "")
        {
            if (string.IsNullOrWhiteSpace(_accessToken))
            {
                Console.WriteLine("  ❌ Error: Instagram Access Token is not configured in appsettings.json");
                return false;
            }

            // Get Instagram Business Account ID from Page ID if not directly configured
            string igAccountId = _instagramAccountId;
            if (string.IsNullOrWhiteSpace(igAccountId) && !string.IsNullOrWhiteSpace(_pageId))
            {
                igAccountId = await GetInstagramBusinessAccountIdAsync();
                if (string.IsNullOrWhiteSpace(igAccountId))
                {
                    Console.WriteLine("  ❌ Error: Could not get Instagram Business Account ID from Page ID");
                    return false;
                }
                Console.WriteLine($"  ✓ Using Instagram Account ID: {igAccountId}");
            }

            if (string.IsNullOrWhiteSpace(igAccountId))
            {
                Console.WriteLine("  ❌ Error: Instagram Account ID is not configured in appsettings.json");
                return false;
            }

            // Validate URL format
            if (!Uri.TryCreate(videoPath, UriKind.Absolute, out var uriResult) ||
                (uriResult.Scheme != Uri.UriSchemeHttp && uriResult.Scheme != Uri.UriSchemeHttps))
            {
                Console.WriteLine($"  ❌ Error: Invalid video URL: {videoPath}");
                return false;
            }

            Console.WriteLine($"  📤 Uploading video: {Path.GetFileName(new Uri(videoPath).LocalPath)}");
            
            try
            {
                // Step 1: Initialize video upload container
                var containerId = await CreateMediaContainerAsync(igAccountId, videoPath, caption);
                if (string.IsNullOrWhiteSpace(containerId))
                {
                    return false;
                }

                // Step 2: Wait for container to be ready (Instagram needs time to download/process video)
                Console.WriteLine($"  ⏳ Waiting for video to be processed...");
                var isReady = await WaitForContainerReadyAsync(igAccountId, containerId);
                if (!isReady)
                {
                    Console.WriteLine($"  ❌ Video processing timed out or failed");
                    return false;
                }

                // Step 3: Publish the container
                var published = await PublishContainerAsync(igAccountId, containerId);
                if (published)
                {
                    Console.WriteLine($"  ✅ Successfully posted: {Path.GetFileName(videoPath)}");
                    return true;
                }

                return false;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"  ❌ Error posting video: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Posts a video to Instagram with native scheduling (Instagram's Schedule content feature)
        /// </summary>
        /// <param name="videoPath">Full path to the video file</param>
        /// <param name="caption">Caption for the post</param>
        /// <param name="publishTimeUtc">Unix timestamp when Instagram should publish the post</param>
        public async Task<bool> PostVideoScheduledAsync(string videoPath, string caption, long publishTimeUtc)
        {
            if (string.IsNullOrWhiteSpace(_accessToken))
            {
                Console.WriteLine("  ❌ Error: Instagram Access Token is not configured in appsettings.json");
                return false;
            }

            string igAccountId = _instagramAccountId;
            if (string.IsNullOrWhiteSpace(igAccountId) && !string.IsNullOrWhiteSpace(_pageId))
            {
                igAccountId = await GetInstagramBusinessAccountIdAsync();
                if (string.IsNullOrWhiteSpace(igAccountId))
                {
                    Console.WriteLine("  ❌ Error: Could not get Instagram Business Account ID from Page ID");
                    return false;
                }
                Console.WriteLine($"  ✓ Using Instagram Account ID: {igAccountId}");
            }

            if (string.IsNullOrWhiteSpace(igAccountId))
            {
                Console.WriteLine("  ❌ Error: Instagram Account ID is not configured in appsettings.json");
                return false;
            }

            if (!Uri.TryCreate(videoPath, UriKind.Absolute, out var uriResult) ||
                (uriResult.Scheme != Uri.UriSchemeHttp && uriResult.Scheme != Uri.UriSchemeHttps))
            {
                Console.WriteLine($"  ❌ Error: Invalid video URL: {videoPath}");
                return false;
            }

            var scheduledTime = DateTimeOffset.FromUnixTimeSeconds(publishTimeUtc).DateTime;
            Console.WriteLine($"  📤 Uploading video (scheduled): {Path.GetFileName(new Uri(videoPath).LocalPath)}");
            Console.WriteLine($"  🕐 Scheduled for: {scheduledTime:yyyy-MM-dd HH:mm:ss} UTC");

            try
            {
                // Step 1: Initialize video upload container
                var containerId = await CreateMediaContainerAsync(igAccountId, videoPath, caption);
                if (string.IsNullOrWhiteSpace(containerId))
                {
                    return false;
                }

                // Step 2: Wait for container to be ready (Instagram needs time to download/process video)
                Console.WriteLine($"  ⏳ Waiting for video to be processed...");
                var isReady = await WaitForContainerReadyAsync(igAccountId, containerId);
                if (!isReady)
                {
                    Console.WriteLine($"  ❌ Video processing timed out or failed");
                    return false;
                }

                // Step 3: Schedule the container via Instagram's native scheduling (publish_time)
                var scheduled = await PublishContainerAsync(igAccountId, containerId, publishTimeUtc);
                if (scheduled)
                {
                    Console.WriteLine($"  ✅ Successfully scheduled: {Path.GetFileName(videoPath)}");
                    return true;
                }

                return false;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"  ❌ Error scheduling video: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Gets Instagram Business Account ID from Facebook Page ID
        /// </summary>
        private async Task<string> GetInstagramBusinessAccountIdAsync()
        {
            try
            {
                var url = $"{_baseUrl}/{_apiVersion}/{_pageId}?fields=instagram_business_account&access_token={_accessToken}";
                var response = await _httpClient.GetAsync(url);
                var content = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    Console.WriteLine($"  ❌ Failed to get Instagram account from Page: {response.StatusCode}");
                    Console.WriteLine($"  Response: {content}");
                    return string.Empty;
                }

                using var doc = JsonDocument.Parse(content);
                if (doc.RootElement.TryGetProperty("instagram_business_account", out var igElement))
                {
                    if (igElement.TryGetProperty("id", out var idElement))
                    {
                        var igId = idElement.GetString();
                        Console.WriteLine($"  ✓ Got Instagram Business Account ID: {igId}");
                        return igId;
                    }
                }

                Console.WriteLine($"  ❌ No Instagram Business Account found for Page ID: {_pageId}");
                return string.Empty;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"  ❌ Error getting Instagram account: {ex.Message}");
                return string.Empty;
            }
        }

        /// <summary>
        /// Step 1: Create media container for video upload
        /// </summary>
        private async Task<string> CreateMediaContainerAsync(string igAccountId, string videoPath, string caption)
        {
            var uploadUrl = $"{_baseUrl}/{_apiVersion}/{igAccountId}/media";

            var formData = new MultipartFormDataContent();
            formData.Add(new StringContent(_accessToken), "access_token");
            formData.Add(new StringContent("REELS"), "media_type");  // Changed from REELS to VIDEO to support scheduling
            formData.Add(new StringContent(videoPath), "video_url");
            formData.Add(new StringContent(caption), "caption");
           
            var response = await _httpClient.PostAsync(uploadUrl, formData);
            var responseContent = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                Console.WriteLine($"  ❌ Failed to create container: {response.StatusCode}");
                Console.WriteLine($"  Response: {responseContent}");
                return string.Empty;
            }

            using var doc = JsonDocument.Parse(responseContent);
            if (doc.RootElement.TryGetProperty("id", out var idElement))
            {
                var containerId = idElement.GetString();
                Console.WriteLine($"  ✓ Container created: {containerId}");
                return containerId;
            }

            Console.WriteLine($"  ❌ No container ID in response: {responseContent}");
            return string.Empty;
        }

        /// <summary>
        /// Step 2: Publish the media container to Instagram immediately
        /// </summary>
        private async Task<bool> PublishContainerAsync(string igAccountId, string containerId)
        {
            return await PublishContainerAsync(igAccountId, containerId, null);
        }

        /// <summary>
        /// Step 2: Publish or schedule the media container to Instagram
        /// </summary>
        /// <param name="publishTimeUtc">Optional Unix timestamp for scheduled publishing. If null, publishes immediately.</param>
        private async Task<bool> PublishContainerAsync(string igAccountId, string containerId, long? publishTimeUtc)
        {
            var publishUrl = $"{_baseUrl}/{_apiVersion}/{igAccountId}/media_publish";

            var formFields = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("creation_id", containerId),
                new KeyValuePair<string, string>("access_token", _accessToken)
            };

            // If publish time is specified, schedule the post via Instagram's native scheduling API
            if (publishTimeUtc.HasValue)
            {
                formFields.Add(new KeyValuePair<string, string>("publish_time", publishTimeUtc.Value.ToString()));
            }

            var formData = new FormUrlEncodedContent(formFields);

            var response = await _httpClient.PostAsync(publishUrl, formData);
            var responseContent = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                Console.WriteLine($"  ❌ Failed to publish: {response.StatusCode}");
                Console.WriteLine($"  Response: {responseContent}");
                return false;
            }

            if (publishTimeUtc.HasValue)
            {
                var scheduledTime = DateTimeOffset.FromUnixTimeSeconds(publishTimeUtc.Value).DateTime;
                Console.WriteLine($"  ✓ Scheduled successfully for: {scheduledTime:yyyy-MM-dd HH:mm:ss} UTC");
            }
            else
            {
                Console.WriteLine($"  ✓ Published immediately");
            }

            return true;
        }

        /// <summary>
        /// Validates Instagram credentials by fetching Page info
        /// </summary>
        public async Task<bool> ValidateCredentialsAsync()
        {
            if (string.IsNullOrWhiteSpace(_accessToken))
            {
                Console.WriteLine("  ❌ Access Token not configured");
                return false;
            }

            try
            {
                // Validate using Page ID
                if (!string.IsNullOrWhiteSpace(_pageId))
                {
                    var url = $"{_baseUrl}/{_apiVersion}/{_pageId}?fields=id,name,instagram_business_account&access_token={_accessToken}";
                    var response = await _httpClient.GetAsync(url);
                    var content = await response.Content.ReadAsStringAsync();

                    if (response.IsSuccessStatusCode)
                    {
                        using var doc = JsonDocument.Parse(content);
                        var pageName = doc.RootElement.TryGetProperty("name", out var nameEl) ? nameEl.GetString() : "Unknown";
                        Console.WriteLine($"  ✓ Page validated: {pageName} (ID: {_pageId})");

                        if (doc.RootElement.TryGetProperty("instagram_business_account", out var igEl))
                        {
                            Console.WriteLine($"  ✓ Instagram Business Account linked");
                        }
                        else
                        {
                            Console.WriteLine($"  ⚠️  No Instagram Business Account linked to this Page");
                        }

                        return true;
                    }

                    Console.WriteLine($"  ❌ Validation failed: {response.StatusCode} - {content}");
                    return false;
                }

                // Fallback: validate with /me
                var meUrl = $"{_baseUrl}/{_apiVersion}/me?fields=id,name&access_token={_accessToken}";
                var meResponse = await _httpClient.GetAsync(meUrl);
                var meContent = await meResponse.Content.ReadAsStringAsync();

                if (meResponse.IsSuccessStatusCode)
                {
                    Console.WriteLine("  ✓ Instagram credentials validated");
                    return true;
                }

                Console.WriteLine($"  ❌ Validation failed: {meResponse.StatusCode} - {meContent}");
                return false;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"  ❌ Validation error: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Waits for Instagram to finish downloading and processing the video
        /// </summary>
        private async Task<bool> WaitForContainerReadyAsync(string igAccountId, string containerId)
        {
            var statusUrl = $"{_baseUrl}/{_apiVersion}/{containerId}?fields=status_code&access_token={_accessToken}";
            var maxAttempts = 60; // Try for up to 10 minutes (60 * 10 seconds)
            var delaySeconds = 10;

            for (int attempt = 1; attempt <= maxAttempts; attempt++)
            {
                try
                {
                    var response = await _httpClient.GetAsync(statusUrl);
                    var content = await response.Content.ReadAsStringAsync();

                    if (!response.IsSuccessStatusCode)
                    {
                        Console.WriteLine($"  ⚠️  Status check failed: {response.StatusCode}");
                        await Task.Delay(delaySeconds * 1000);
                        continue;
                    }

                    using var doc = JsonDocument.Parse(content);
                    if (doc.RootElement.TryGetProperty("status_code", out var statusElement))
                    {
                        var status = statusElement.GetString();
                        Console.WriteLine($"  📊 Status ({attempt}/{maxAttempts}): {status}");

                        if (status == "FINISHED")
                        {
                            Console.WriteLine($"  ✓ Video processing complete");
                            return true;
                        }
                        else if (status == "ERROR")
                        {
                            Console.WriteLine($"  ❌ Video processing failed");
                            return false;
                        }
                        // status is "IN_PROGRESS" - keep waiting
                    }

                    if (attempt < maxAttempts)
                    {
                        Console.WriteLine($"  ⏳ Waiting {delaySeconds} seconds...");
                        await Task.Delay(delaySeconds * 1000);
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"  ⚠️  Status check error: {ex.Message}");
                    await Task.Delay(delaySeconds * 1000);
                }
            }

            Console.WriteLine($"  ⏱️  Timed out waiting for video to be ready");
            return false;
        }

        public void Dispose()
        {
            _httpClient?.Dispose();
        }
    }
}
