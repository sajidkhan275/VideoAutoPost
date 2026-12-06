using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace VideoPoster
{
    /// <summary>
    /// Represents a video URL with its title, description, and hashtags
    /// </summary>
    public class VideoItem
    {
        public string Url { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Hashtags { get; set; } = string.Empty;

        /// <summary>
        /// Full caption for Instagram: Title + Description + Hashtags
        /// </summary>
        public string FullCaption
        {
            get
            {
                var parts = new List<string>();

                if (!string.IsNullOrWhiteSpace(Title))
                    parts.Add(Title.Trim());

                if (!string.IsNullOrWhiteSpace(Description))
                    parts.Add(Description.Trim());

                if (!string.IsNullOrWhiteSpace(Hashtags))
                    parts.Add(Hashtags.Trim());

                return string.Join("\n\n", parts);
            }
        }
    }

    /// <summary>
    /// Reads video URLs, titles, descriptions, and hashtags from a text file
    /// Format:
    ///   URL | Title
    ///   Description
    ///   #hashtag1 #hashtag2
    ///
    /// Entries separated by blank lines
    /// </summary>
    public class VideoScanner
    {
        private readonly string _urlFilePath;
        private readonly string[] _supportedExtensions;

        public VideoScanner(string urlFilePath, string supportedExtensions)
        {
            _urlFilePath = urlFilePath ?? string.Empty;
            _supportedExtensions = supportedExtensions
                ?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(ext => ext.Trim().ToLower())
                .ToArray() ?? Array.Empty<string>();
        }

        /// <summary>
        /// Gets all video items from the text file
        /// </summary>
        /// <returns>List of video items</returns>
        public List<VideoItem> GetVideoItems()
        {
            var videos = new List<VideoItem>();

            if (string.IsNullOrWhiteSpace(_urlFilePath))
            {
                Console.WriteLine("  ⚠️  Video URL file path is not configured in appsettings.json");
                return videos;
            }

            if (!File.Exists(_urlFilePath))
            {
                Console.WriteLine($"  ❌ Video URL file not found: {_urlFilePath}");
                Console.WriteLine($"  Please create a text file with video entries separated by blank lines");
                return videos;
            }

            try
            {
                // Try multiple locations for the URL file
                string[] searchPaths = new[]
                {
                    _urlFilePath,
                    Path.Combine(AppContext.BaseDirectory, _urlFilePath),
                    Path.Combine(Directory.GetCurrentDirectory(), _urlFilePath),
                    Path.Combine(AppContext.BaseDirectory, "..", "..", "..", _urlFilePath),
                    Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", _urlFilePath)),
                };

                string foundPath = null;
                foreach (var path in searchPaths)
                {
                    if (File.Exists(path))
                    {
                        foundPath = path;
                        break;
                    }
                }

                if (foundPath == null)
                {
                    Console.WriteLine($"  ❌ Video URL file not found in any location:");
                    foreach (var p in searchPaths)
                        Console.WriteLine($"     {p}");
                    return videos;
                }

                Console.WriteLine($"  ✓ Found URL file: {foundPath}");
                var allLines = File.ReadAllLines(foundPath);

                // Parse lines: a new video entry starts when a line begins with https://
                // Subsequent lines until the next https:// line belong to the same video
                VideoItem currentVideo = null;

                foreach (var rawLine in allLines)
                {
                    var line = rawLine.Trim();

                    // Skip empty lines
                    if (string.IsNullOrWhiteSpace(line))
                        continue;

                    // Check if this line starts a new video entry (starts with https://)
                    if (line.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                        line.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
                    {
                        // Save previous video if exists
                        if (currentVideo != null)
                        {
                            videos.Add(currentVideo);
                        }

                        // Parse new video entry: URL | Title
                        var urlParts = line.Split('|', 2);
                        var url = urlParts[0].Trim();
                        var title = urlParts.Length > 1 ? urlParts[1].Trim() : Path.GetFileNameWithoutExtension(new Uri(url).LocalPath);

                        // Check if URL has a supported extension
                        var extension = Path.GetExtension(new Uri(url).LocalPath).ToLower();
                        if (_supportedExtensions.Length == 0 || _supportedExtensions.Contains(extension))
                        {
                            currentVideo = new VideoItem
                            {
                                Url = url,
                                Title = title,
                                Description = string.Empty,
                                Hashtags = string.Empty
                            };
                        }
                        else
                        {
                            Console.WriteLine($"  ⚠️  Skipping unsupported URL: {url}");
                            currentVideo = null;
                        }
                    }
                    else
                    {
                        // This line belongs to the current video entry
                        if (currentVideo == null)
                        {
                            Console.WriteLine($"  ⚠️  Orphan line without URL: {line}");
                            continue;
                        }

                        // Determine if this line is description or hashtags
                        if (line.StartsWith("#"))
                        {
                            currentVideo.Hashtags = line.Trim();
                        }
                        else
                        {
                            currentVideo.Description = line.Trim();
                        }
                    }
                }

                // Add last video if exists
                if (currentVideo != null)
                {
                    videos.Add(currentVideo);
                }

                videos = videos.OrderBy(v => v.Url).ToList();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"  ❌ Error reading URL file: {ex.Message}");
            }

            return videos;
        }

        /// <summary>
        /// Validates that the URL file exists and contains videos
        /// </summary>
        public bool ValidateFile()
        {
            if (string.IsNullOrWhiteSpace(_urlFilePath))
            {
                Console.WriteLine("  ⚠️  VideoUrlFilePath is empty in appsettings.json");
                Console.WriteLine("  Please set VideoSettings:VideoUrlFilePath to your URLs text file");
                return false;
            }

            if (!File.Exists(_urlFilePath))
            {
                Console.WriteLine($"  ❌ URL file does not exist: {_urlFilePath}");
                return false;
            }

            var videos = GetVideoItems();
            if (videos.Count == 0)
            {
                Console.WriteLine($"  ⚠️  No video URLs found in: {_urlFilePath}");
                return false;
            }

            Console.WriteLine($"  ✓ Found {videos.Count} video URL(s) in: {_urlFilePath}");
            foreach (var video in videos)
            {
                Console.WriteLine($"     - {video.Url}");
                Console.WriteLine($"       Title: {video.Title}");
                if (!string.IsNullOrWhiteSpace(video.Description))
                    Console.WriteLine($"       Desc: {video.Description}");
                if (!string.IsNullOrWhiteSpace(video.Hashtags))
                    Console.WriteLine($"       Tags: {video.Hashtags}");
            }

            return true;
        }
    }
}