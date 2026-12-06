using Google.Apis.YouTube.v3.Data;
using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace VideoPoster
{
    class Program
    {
        static IConfigurationRoot Configuration { get; set; } = null!;
        static CancellationTokenSource? _cancellationTokenSource;

        static async Task Main(string[] args)
        {
            _cancellationTokenSource = new CancellationTokenSource();

            // Handle Ctrl+C gracefully
            Console.CancelKeyPress += (sender, e) =>
            {
                e.Cancel = true;
                Console.WriteLine("\n🛑 Shutting down...");
                _cancellationTokenSource.Cancel();
            };

            // Build configuration
            var builder = new ConfigurationBuilder()
                .SetBasePath(AppContext.BaseDirectory)
                .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
                .AddJsonFile("appsettings.Development.json", optional: true, reloadOnChange: true)
                .AddEnvironmentVariables();

            Configuration = builder.Build();

            // Read configuration
            var urlFilePath = Configuration["VideoSettings:VideoUrlFilePath"] ?? string.Empty;
            var videoFolderPath = Configuration["VideoSettings:VideoFolderPath"] ?? string.Empty;
            var delayMinutes = int.TryParse(Configuration["VideoSettings:DelayBetweenMinutes"], out var d) ? d : 5;
            var supportedExtensions = Configuration["VideoSettings:SupportedExtensions"] ?? ".mp4";
            var uploadToYouTube = bool.TryParse(Configuration["YouTube:Enabled"], out var yt) && yt;
            var githubToken = Configuration["GitHub:Token"] ?? string.Empty;
            var githubOwner = Configuration["GitHub:Owner"] ?? string.Empty;
            var githubRepo = Configuration["GitHub:Repo"] ?? string.Empty;
            var githubBranch = Configuration["GitHub:Branch"] ?? "main";

            Console.WriteLine("========================================");
            Console.WriteLine("   Instagram Video Scheduler (.NET)");
            Console.WriteLine("========================================");
            Console.WriteLine();
            Console.WriteLine($"⏱️  Schedule Interval: {delayMinutes} minute(s)");
            Console.WriteLine($"🕐 Current Time: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            Console.WriteLine();

            // Validate Instagram credentials
            using var instagramService = new InstagramService(Configuration);
            Console.WriteLine("Validating Instagram credentials...");
            var isValid = await instagramService.ValidateCredentialsAsync();
            Console.WriteLine();

            if (!isValid)
            {
                Console.WriteLine("❌ Cannot proceed without valid Instagram credentials.");
                Console.WriteLine("Press any key to exit...");
                Console.ReadKey();
                return;
            }

            // Initialize GitHub service
            using var githubService = new GitHubService(githubToken, githubOwner, githubRepo, githubBranch);

            // Initialize YouTube service
            using var youtubeService = new YouTubeUploadService(Configuration);

            // Main scheduling loop
            await RunSchedulerAsync(instagramService, githubService, youtubeService, uploadToYouTube, urlFilePath, videoFolderPath, supportedExtensions, delayMinutes);
        }

        /// <summary>
        /// Runs the video scheduler loop
        /// </summary>
        static async Task RunSchedulerAsync(
            InstagramService instagramService,
            GitHubService githubService,
            YouTubeUploadService youtubeService,
            bool uploadToYouTube,
            string urlFilePath,
            string videoFolderPath,
            string supportedExtensions,
            int delayMinutes)
        {
            while (!_cancellationTokenSource!.IsCancellationRequested)
            {
                try
                {
                    // Scan for video items
                    var scanner = new VideoScanner(urlFilePath, supportedExtensions);
                    var videos = scanner.GetVideoItems();

                    if (videos.Count == 0)
                    {
                        Console.WriteLine("📭 No videos found in videos.txt");
                        Console.WriteLine("💤 Waiting 60 seconds before checking again...");
                        Console.WriteLine("Press Ctrl+C to exit");
                        Console.WriteLine();
                        await Task.Delay(60000, _cancellationTokenSource.Token);
                        continue;
                    }

                    Console.WriteLine($"📹 Found {videos.Count} video(s) to schedule");
                    Console.WriteLine();

                    // Video 1: Post immediately
                    // Videos 2+: Schedule via native platform scheduling
                    for (int i = 0; i < videos.Count; i++)
                    {
                        
                        var videoItem = videos[i];
                        var videoUrl = videoItem.Url;
                        var caption = videoItem.FullCaption;
                        var fileName = Path.GetFileName(new Uri(videoUrl).LocalPath);
                        var localFilePath = string.IsNullOrWhiteSpace(videoFolderPath)
                            ? fileName
                            : Path.Combine(videoFolderPath, fileName);
                        if (i == 0)
                        {
                            // First video - post immediately to both Instagram and YouTube
                            Console.WriteLine($"[1/{videos.Count}] Video: {fileName}");
                            Console.WriteLine($"  🕐 Posting: IMMEDIATELY ({DateTime.Now:HH:mm:ss})");
                            Console.WriteLine($"  Caption: {caption.Replace("\n", " | ")}");

                            var instagramSuccess =  await instagramService.PostVideoAsync(videoUrl, caption);
                            var youtubeSuccess = true;

                            if (uploadToYouTube && youtubeService.IsConfigured)
                            {
                                string tagsInput = "viral, clips.ai, ai";
                                string[]? tags = string.IsNullOrWhiteSpace(tagsInput)
                                    ? null
                                    : tagsInput.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

                                youtubeSuccess = await youtubeService.UploadVideoAsync(localFilePath, videoItem.Title, videoItem.FullCaption, tags, "22", "public");
                            }

                            var success = instagramSuccess && youtubeSuccess;

                            if (success)
                            {
                                Console.WriteLine("  ✅ Posted to Instagram and YouTube successfully");

                                // Delete from GitHub
                                if (githubService.IsConfigured)
                                {
                                    var deleted = await githubService.DeleteVideoAsync(fileName);
                                    if (deleted)
                                        Console.WriteLine("  🗑️  Deleted from GitHub");
                                }

                                // Remove from videos.txt
                                RemoveVideoFromFile(urlFilePath, videoItem);
                                Console.WriteLine("  📝 Removed from videos.txt");
                            }
                            else
                            {
                                Console.WriteLine($"  ❌ Partial failure - Instagram: {(instagramSuccess ? "OK" : "FAILED")}, YouTube: {(youtubeSuccess ? "OK" : "FAILED")}");
                                Console.WriteLine("  Kept in videos.txt for retry");
                            }
                        }
                        else
                        {
                            break;
                        }
                        //else
                        //{
                        //    // Subsequent videos - schedule via Instagram native scheduling
                        //    // Instagram requires at least 10 minutes in the future, add extra buffer
                        //    DateTime scheduleTimeLocal;
                        //        scheduleTimeLocal = DateTime.Now.AddMinutes((delayMinutes * i) + 15);
                        //    
                        //    var scheduleTimeUtc = scheduleTimeLocal.ToUniversalTime();
                        //    var unixTimestamp = new DateTimeOffset(scheduleTimeUtc).ToUnixTimeSeconds();
                        //
                        //    Console.WriteLine($"[{i + 1}/{videos.Count}] Video: {fileName}");
                        //    Console.WriteLine($"  🕐 Scheduled via Instagram: {scheduleTimeLocal:yyyy-MM-dd HH:mm:ss} IST ({scheduleTimeUtc:HH:mm:ss} UTC)");
                        //    Console.WriteLine($"  Caption: {caption.Replace("\n", " | ")}");
                        //
                        //    var instagramSuccess = await instagramService.PostVideoScheduledAsync(videoUrl, caption, unixTimestamp);
                        //    var youtubeSuccess = false;
                        //
                        //    if (uploadToYouTube && youtubeService.IsConfigured)
                        //    {
                        //        string tagsInput = "viral, clips.ai, ai";
                        //        string[]? tags = string.IsNullOrWhiteSpace(tagsInput)
                        //            ? null
                        //            : tagsInput.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                        //
                        //        // YouTube also uses the same schedule time (already in UTC)
                        //       // youtubeSuccess = await youtubeService.UploadScheduledVideoAsync(localFilePath, videoItem.Title, videoItem.FullCaption, scheduleTimeUtc, tags, "22");
                        //    }
                        //
                        //    var success = instagramSuccess && youtubeSuccess;
                        //
                        //    if (success)
                        //    {
                        //        Console.WriteLine("  ✅ Scheduled to Instagram and YouTube successfully");
                        //
                        //        // Delete from GitHub
                        //        if (githubService.IsConfigured)
                        //        {
                        //            var deleted = await githubService.DeleteVideoAsync(fileName);
                        //            if (deleted)
                        //                Console.WriteLine("  🗑️  Deleted from GitHub");
                        //        }
                        //
                        //        // Remove from videos.txt
                        //        RemoveVideoFromFile(urlFilePath, videoItem);
                        //        Console.WriteLine("  📝 Removed from videos.txt");
                        //    }
                        //    else
                        //    {
                        //        Console.WriteLine($"  ❌ Partial failure - Instagram: {(instagramSuccess ? "OK" : "FAILED")}, YouTube: {(youtubeSuccess ? "OK" : "FAILED")}");
                        //        Console.WriteLine("  Kept in videos.txt for retry");
                        //    }
                        //}

                        Console.WriteLine();
                    }

                    // All videos processed
                    Console.WriteLine("✅ All videos processed!");
                    Console.WriteLine("👋 Exiting application...");
                    Console.WriteLine();

                    // Exit after processing (Task Scheduler will run again at next scheduled time)
                    return;
                }
                catch (OperationCanceledException)
                {
                    // Graceful shutdown
                    break;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"❌ Error: {ex.Message}");
                    Console.WriteLine("⏳ Waiting 60 seconds before retry...");
                    Console.WriteLine();
                    await Task.Delay(60000, _cancellationTokenSource.Token);
                }
            }

            Console.WriteLine("👋 Scheduler stopped");
        }

        /// <summary>
        /// Removes a video entry from videos.txt
        /// </summary>
        static void RemoveVideoFromFile(string filePath, VideoItem videoToRemove)
        {
            if (!File.Exists(filePath))
                return;

            var allLines = File.ReadAllLines(filePath).ToList();
            var newLines = new List<string>();
            var skipCurrentVideo = false;

            for (int i = 0; i < allLines.Count; i++)
            {
                var line = allLines[i].Trim();

                // Check if this line starts a new video entry (URL line)
                if (line.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                    line.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
                {
                    // If we were skipping and hit a new URL, stop skipping
                    skipCurrentVideo = false;

                    // If this is the URL we want to remove, start skipping
                    if (line.StartsWith(videoToRemove.Url, StringComparison.OrdinalIgnoreCase))
                    {
                        skipCurrentVideo = true;
                        continue;
                    }
                }

                if (skipCurrentVideo)
                {
                    continue;
                }

                newLines.Add(allLines[i]);
            }

            File.WriteAllLines(filePath, newLines);
        }
    }
}