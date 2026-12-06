using Google.Apis.Auth.OAuth2;
using Google.Apis.Services;
using Google.Apis.Upload;
using Google.Apis.Util.Store;
using Google.Apis.YouTube.v3;
using Google.Apis.YouTube.v3.Data;
using Microsoft.Extensions.Configuration;
using System;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace VideoPoster
{
    /// <summary>
    /// Service to upload and schedule videos to YouTube using Google.Apis.YouTube.v3 NuGet library
    /// Uses OAuth2 (ClientId + ClientSecret) to obtain/refresh access tokens
    /// </summary>
    public class YouTubeUploadService : IDisposable
    {
        private readonly string _clientId;
        private readonly string _clientSecret;
        private static readonly string[] Scopes = { YouTubeService.Scope.YoutubeUpload };

        public YouTubeUploadService(IConfiguration configuration)
        {
            _clientId = configuration["YouTube:ClientId"] ?? string.Empty;
            _clientSecret = configuration["YouTube:ClientSecret"] ?? string.Empty;
        }

        public bool IsConfigured =>
            !string.IsNullOrWhiteSpace(_clientId) &&
            !string.IsNullOrWhiteSpace(_clientSecret);

      
       public async Task<bool> UploadVideoAsync(string videoFilePath, string title, string description, string[] tags = null,
              string category = "22", // Default: People & Blogs
               string privacyStatus = "private") // Options: public, private, unlisted
        {

            if (!File.Exists(videoFilePath))
            {
                throw new FileNotFoundException($"Video file not found: {videoFilePath}");
            }

            UserCredential credential;

            try
            {
                // Create OAuth2 credential from client ID and secret
                var secrets = new ClientSecrets
                {
                    ClientId = _clientId,
                    ClientSecret = _clientSecret
                };

                credential = await GoogleWebAuthorizationBroker.AuthorizeAsync(
                    secrets,
                    Scopes,
                    "user",
                    CancellationToken.None,
                    new FileDataStore("YouTubeUploader.Auth.Store", true));

                Console.WriteLine("Authentication successful!");
            }
            catch (Exception ex)
            {
                throw new Exception($"Authentication failed: {ex.Message}", ex);
            }

            // Create YouTube service
            var youtubeService = new YouTubeService(new BaseClientService.Initializer()
            {
                HttpClientInitializer = credential,
                ApplicationName = Assembly.GetExecutingAssembly().GetName().Name
            });

            // Create video metadata
            var video = new Video
            {
                Snippet = new VideoSnippet
                {
                    Title = title,
                    Description = description,
                    Tags = tags,
                    CategoryId = category
                },
                Status = new VideoStatus
                {
                    PrivacyStatus = privacyStatus
                }
            };

            // Upload video
            using (var fileStream = new FileStream(videoFilePath, FileMode.Open))
            {
                var videosInsertRequest = youtubeService.Videos.Insert(video, "snippet,status", fileStream, "video/*");

                videosInsertRequest.ProgressChanged += (progress) =>
                {
                    switch (progress.Status)
                    {
                        case UploadStatus.Uploading:
                            Console.WriteLine($"Uploading: {progress.BytesSent} bytes sent.");
                            break;
                        case UploadStatus.Failed:
                            Console.WriteLine($"Upload failed: {progress.Exception}");
                            break;
                    }
                };

                videosInsertRequest.ResponseReceived += (video) =>
                {
                    Console.WriteLine($"Video uploaded successfully! Video ID: {video.Id}");
                };

                var uploadResult = await videosInsertRequest.UploadAsync();

                if (uploadResult.Status == UploadStatus.Failed)
                {
                    //throw new Exception($"Upload failed: {uploadResult.Exception?.Message}", uploadResult.Exception);
                    return false;
                }
                else
                {
                    return true;
                }

                //return videosInsertRequest.ResponseBody.Id;
            }

        }

        public async Task<bool> UploadScheduledVideoAsync(
         string videoFilePath,
         string title,
         string description,
         DateTime publishAt,
         string[]? tags = null,
         string category = "22")
        {
            if (publishAt <= DateTime.UtcNow)
            {
                throw new ArgumentException("Publish time must be in the future", nameof(publishAt));
            }

            // Convert to UTC for YouTube API
            var publishAtUtc = publishAt.ToUniversalTime();

            return await UploadVideoInternalAsync(
                videoFilePath,
                title,
                description,
                tags,
                category,
                "private", // Must be private for scheduled publishing
                publishAtUtc);
        }

        private async Task<bool> UploadVideoInternalAsync(
            string videoFilePath,
            string title,
            string description,
            string[]? tags,
            string category,
            string privacyStatus,
            DateTime? publishAt)
        {
            if (!File.Exists(videoFilePath))
            {
                throw new FileNotFoundException($"Video file not found: {videoFilePath}");
            }

            UserCredential credential;

            try
            {
                var secrets = new ClientSecrets
                {
                    ClientId = _clientId,
                    ClientSecret = _clientSecret
                };

                credential = await GoogleWebAuthorizationBroker.AuthorizeAsync(
                    secrets,
                    Scopes,
                    "user",
                    CancellationToken.None,
                    new FileDataStore("YouTubeUploader.Auth.Store", true));

                Console.WriteLine("Authentication successful!");
            }
            catch (Exception ex)
            {
                throw new Exception($"Authentication failed: {ex.Message}", ex);
            }

            var youtubeService = new YouTubeService(new BaseClientService.Initializer()
            {
                HttpClientInitializer = credential,
                ApplicationName = Assembly.GetExecutingAssembly().GetName().Name
            });

            var video = new Video
            {
                Snippet = new VideoSnippet
                {
                    Title = title,
                    Description = description,
                    Tags = tags,
                    CategoryId = category
                },
                Status = new VideoStatus
                {
                    PrivacyStatus = privacyStatus
                }
            };

            // Set scheduled publish time if provided
            if (publishAt.HasValue)
            {
                video.Status.PublishAtDateTimeOffset = publishAt.Value;
                Console.WriteLine($"Video will be published at: {publishAt.Value.ToLocalTime():yyyy-MM-dd HH:mm:ss}");
            }

            using (var fileStream = new FileStream(videoFilePath, FileMode.Open))
            {
                var videosInsertRequest = youtubeService.Videos.Insert(video, "snippet,status", fileStream, "video/*");

                videosInsertRequest.ProgressChanged += (progress) =>
                {
                    switch (progress.Status)
                    {
                        case UploadStatus.Uploading:
                            Console.WriteLine($"Uploading: {progress.BytesSent} bytes sent.");
                            break;
                        case UploadStatus.Failed:
                            Console.WriteLine($"Upload failed: {progress.Exception}");
                            break;
                    }
                };

                videosInsertRequest.ResponseReceived += (video) =>
                {
                    Console.WriteLine($"Video uploaded successfully! Video ID: {video.Id}");
                };

                var uploadResult = await videosInsertRequest.UploadAsync();

                if (uploadResult.Status == UploadStatus.Failed)
                {
                    return false;
                    //throw new Exception($"Upload failed: {uploadResult.Exception?.Message}", uploadResult.Exception);
                }
                else
                {
                    return true;
                }

               // return videosInsertRequest.ResponseBody.Id;
            }
        }


        public void Dispose()
        {
            // No managed resources to dispose
        }
    }
}
