using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;

namespace GitHubUploader
{
    class Program
    {
        static IConfigurationRoot Configuration { get; set; } = null!;

        static async Task Main(string[] args)
        {
            // Build configuration
            var builder = new ConfigurationBuilder()
                .SetBasePath(AppContext.BaseDirectory)
                .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
                .AddEnvironmentVariables();

            Configuration = builder.Build();

            // Read configuration
            var token = Configuration["GitHub:Token"] ?? string.Empty;
            var owner = Configuration["GitHub:Owner"] ?? string.Empty;
            var repoName = Configuration["GitHub:Repo"] ?? string.Empty;
            var branch = Configuration["GitHub:Branch"] ?? "main";
            var videoFolderPath = Configuration["VideoSettings:VideoFolderPath"] ?? string.Empty;
            var outputUrlFilePath = Configuration["VideoSettings:OutputUrlFilePath"] ?? string.Empty;

            // Validate configuration
            if (string.IsNullOrWhiteSpace(token) || token == "ghp_YOUR_TOKEN_HERE")
            {
                Console.WriteLine("❌ Error: Please set GitHub:Token in appsettings.json");
                Console.WriteLine("Get a token at: https://github.com/settings/tokens");
                Console.WriteLine("Press any key to exit...");
                Console.ReadKey();
                return;
            }

            if (string.IsNullOrWhiteSpace(owner) || string.IsNullOrWhiteSpace(repoName) || string.IsNullOrWhiteSpace(videoFolderPath))
            {
                Console.WriteLine("❌ Error: Please configure GitHub settings in appsettings.json");
                Console.WriteLine("Press any key to exit...");
                Console.ReadKey();
                return;
            }

            if (!Directory.Exists(videoFolderPath))
            {
                Console.WriteLine($"❌ Error: Folder not found: {videoFolderPath}");
                Console.WriteLine("Press any key to exit...");
                Console.ReadKey();
                return;
            }

            Console.WriteLine("========================================");
            Console.WriteLine("   GitHub Video Uploader");
            Console.WriteLine("========================================");
            Console.WriteLine();

            // Get video files
            var videoExtensions = new[] { ".mp4", ".mov", ".avi", ".mkv" };
            var videoFiles = Directory.GetFiles(videoFolderPath, "*.*", SearchOption.TopDirectoryOnly)
                .Where(f => videoExtensions.Contains(Path.GetExtension(f).ToLower()))
                .OrderBy(f => f)
                .ToList();

            if (videoFiles.Count == 0)
            {
                Console.WriteLine($"❌ No video files found in: {videoFolderPath}");
                Console.WriteLine("Press any key to exit...");
                Console.ReadKey();
                return;
            }

            Console.WriteLine($"Repository: {owner}/{repoName}");
            Console.WriteLine($"Branch: {branch}");
            Console.WriteLine($"Video Folder: {videoFolderPath}");
            Console.WriteLine($"Found {videoFiles.Count} video file(s):");
            foreach (var v in videoFiles)
                Console.WriteLine($"   - {Path.GetFileName(v)}");
            Console.WriteLine();

            // Initialize GitHub service
            using var githubService = new GitHubService(token, owner, repoName, branch);

            // Upload each video
            var uploadedUrls = new List<string>();

            for (int i = 0; i < videoFiles.Count; i++)
            {
                var filePath = videoFiles[i];
                var fileName = Path.GetFileName(filePath);

                Console.WriteLine($"[{i + 1}/{videoFiles.Count}] Uploading: {fileName}");

                try
                {
                    // Read file content
                    var fileContent = await File.ReadAllBytesAsync(filePath);
                    var message = $"Upload {fileName}";

                    var success = await githubService.UploadVideoAsync(fileName, fileContent, message);

                    if (success)
                    {
                        var rawUrl = $"https://raw.githubusercontent.com/{owner}/{repoName}/{branch}/{Uri.EscapeDataString(fileName)}";
                        uploadedUrls.Add(rawUrl);
                        Console.WriteLine($"   ✓ Uploaded: {rawUrl}");
                    }
                    else
                    {
                        Console.WriteLine($"   ✗ Failed to upload {fileName}");
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"   ✗ Failed to upload {fileName}: {ex.Message}");
                }

                Console.WriteLine();
            }

            // Write videos.txt to explicit path
            if (string.IsNullOrWhiteSpace(outputUrlFilePath))
            {
                Console.WriteLine("❌ Error: VideoSettings:OutputUrlFilePath is not configured in appsettings.json");
                Console.WriteLine("Press any key to exit...");
                Console.ReadKey();
                return;
            }

            var videosDir = Path.GetDirectoryName(outputUrlFilePath);
            if (!string.IsNullOrEmpty(videosDir))
                Directory.CreateDirectory(videosDir);
            File.WriteAllLines(outputUrlFilePath, new List<string> { });
            File.AppendAllLines(outputUrlFilePath, uploadedUrls);

            Console.WriteLine("========================================");
            Console.WriteLine("   Upload Complete");
            Console.WriteLine("========================================");
            Console.WriteLine($"✅ Successfully uploaded: {uploadedUrls.Count}");
            Console.WriteLine($"❌ Failed: {videoFiles.Count - uploadedUrls.Count}");
            Console.WriteLine($"📄 URLs written to: {outputUrlFilePath}");
            Console.WriteLine();
            Console.WriteLine("Next step: Run PeakCut Instagram Poster app to post these videos!");
            Console.WriteLine("Press any key to exit...");
            Console.ReadKey();
        }
    }
}
