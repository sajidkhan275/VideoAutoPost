# VideoAutoPost - Instagram & YouTube Auto Poster

A .NET 8.0 console application that automatically uploads videos to Instagram (as Reels) and YouTube using GitHub for video storage and Windows Task Scheduler for automated posting.

---

## 📋 Project Structure

```
InstagramAutoPost/
├── VideoAutoPost.sln                 # Solution file (open in Visual Studio)
├── VideoPoster/                      # Main posting application
│   ├── VideoPoster.csproj            # Project file with NuGet packages
│   ├── Program.cs                    # Main application logic
│   ├── InstagramService.cs           # Instagram Graph API integration
│   ├── YouTubeUploadService.cs       # YouTube Data API v3 integration
│   ├── GitHubService.cs              # GitHub Contents API (delete videos)
│   ├── VideoScanner.cs               # Parses videos.txt file
│   ├── appsettings.json              # Configuration file
│   ├── appsettings.Development.json  # Development config (optional)
│   ├── videos.txt                    # Video URLs to post (auto-updated)
│   └── bin/Release/net8.0/           # Built .exe output folder
└── GitHubUploader/                   # Utility to upload videos to GitHub
    ├── GitHubUploader.csproj
    ├── Program.cs                    # Upload videos to GitHub repo
    └── GitHubService.cs              # GitHub upload operations
```

---

## 🚀 Getting Started

### Prerequisites

1. **Windows 10 or 11**
2. **Visual Studio 2022** (Community, Professional, or Enterprise)
3. **.NET 8.0 Runtime** installed
4. **GitHub Repository** with videos uploaded
5. **Instagram Business Account** connected to a Facebook Page
6. **YouTube API credentials** (OAuth2 Client ID + Client Secret)

### Step 1: Open the Solution

1. Open Visual Studio 2022
2. Open `E:\Project\ClaudeSenseMove\InstagramAutoPost\VideoAutoPost.sln`
3. Wait for the solution to load

### Step 2: Configure appsettings.json

Edit `VideoPoster\appsettings.json` with your credentials:

```json
{
  "Instagram": {
    "AppId": "YOUR_APP_ID",
    "PageId": "YOUR_PAGE_ID",
    "AppSecret": "YOUR_APP_SECRET",
    "AccessToken": "YOUR_INSTAGRAM_ACCESS_TOKEN",
    "InstagramAccountId": "YOUR_IG_BUSINESS_ACCOUNT_ID",
    "ApiVersion": "v27.0",
    "BaseUrl": "https://graph.facebook.com"
  },
  "VideoSettings": {
    "VideoUrlFilePath": "E:\\Project\\ClaudeSenseMove\\InstagramAutoPost\\VideoPoster\\videos.txt",
    "SupportedExtensions": ".mp4",
    "VideoFolderPath": "C:\\Users\\SAJID\\Downloads\\post",
    "DelayBetweenMinutes": 120
  },
  "YouTube": {
    "Enabled": "true",
    "ClientId": "YOUR_YOUTUBE_CLIENT_ID",
    "ClientSecret": "YOUR_YOUTUBE_CLIENT_SECRET",
    "AccessToken": "",
    "RefreshToken": ""
  },
  "GitHub": {
    "Token": "YOUR_GITHUB_PERSONAL_ACCESS_TOKEN",
    "Owner": "sajidkhan275",
    "Repo": "raw_video",
    "Branch": "main"
  }
}
```

### Step 3: Get Required Credentials

#### Instagram Access Token
1. Go to [Facebook Developers](https://developers.facebook.com/)
2. Create an app and add Instagram Graph API
3. Generate a long-lived access token (60 days)
4. Get your Instagram Business Account ID linked to your Facebook Page

#### YouTube OAuth2
1. Go to [Google Cloud Console](https://console.cloud.google.com/)
2. Enable YouTube Data API v3
3. Create OAuth2 Client ID credentials
4. You'll need Client ID and Client Secret

#### GitHub Token
1. Go to [GitHub Settings > Personal Access Tokens](https://github.com/settings/tokens)
2. Generate a token with `repo` scope
3. Copy the token to appsettings.json

### Step 4: Build the Project

1. In Visual Studio, select **Release** configuration
2. Click **Build → Build Solution** (or press `Ctrl + Shift + B`)
3. Ensure build succeeds with no errors

### Step 5: Test the Application

1. Run `VideoPoster.exe` from the bin folder OR press F5 in Visual Studio
2. It will:
   - Read videos.txt
   - Post videos to Instagram and YouTube
   - Delete from GitHub after posting
   - Remove from videos.txt after posting
3. Check the console output for success/failure messages

---

## ⚙️ Configuration File (appsettings.json)

### Instagram Section

| Setting | Description | Required |
|---------|-------------|----------|
| AppId | Facebook App ID | Yes |
| PageId | Facebook Page ID linked to Instagram | Yes |
| AppSecret | Facebook App Secret | Yes |
| AccessToken | Instagram long-lived access token | Yes |
| InstagramAccountId | IG Business Account ID | Yes |
| ApiVersion | Graph API version (v27.0) | Yes |
| BaseUrl | Graph API base URL | Yes |

### VideoSettings Section

| Setting | Description | Example |
|---------|-------------|---------|
| VideoUrlFilePath | Path to videos.txt | E:\...\videos.txt |
| SupportedExtensions | Video file extensions | .mp4 |
| VideoFolderPath | Local folder for videos | C:\Users\SAJID\Downloads\post |
| DelayBetweenMinutes | Minutes between scheduled posts | 120 |

### YouTube Section

| Setting | Description |
|---------|-------------|
| Enabled | "true" or "false" |
| ClientId | Google OAuth2 Client ID |
| ClientSecret | Google OAuth2 Client Secret |
| AccessToken | Leave empty (auto-obtained) |
| RefreshToken | Leave empty (auto-obtained) |

### GitHub Section

| Setting | Description |
|---------|-------------|
| Token | GitHub Personal Access Token |
| Owner | GitHub username/org |
| Repo | Repository name |
| Branch | Branch name (usually "main") |

---

## 📄 videos.txt Format

Each video entry is separated by a blank line:

```
https://raw.githubusercontent.com/user/repo/main/video1.mp4 | Video Title 1
Description of video 1
#hashtag1 #hashtag2

https://raw.githubusercontent.com/user/repo/main/video2.mp4 | Video Title 2
Description of video 2
#hashtag1 #hashtag2
```

**Rules:**
- URL line must start with `https://`
- Title comes after `|` separator
- Description follows on next line
- Hashtags start with `#`
- Blank line separates entries

---

## ⏰ Windows Task Scheduler Setup

Since Instagram's API does not support scheduling Reels, use Windows Task Scheduler to run the app automatically.

### Create the Task

1. Press `Win + R`, type `taskschd.msc`, press Enter
2. Click **Create Basic Task...**
3. **Name**: Instagram Video Poster
4. **Trigger**: Daily, start time (e.g., 8:00 AM)
5. **Advanced settings** (click after creating basic task):
   - Repeat task every: **2 hours**
   - For a duration of: **8 hours** (gives 5 runs per day)
   - Enabled: ✓ Checked
6. **Action**: Start a program
   - Program: Browse to `VideoPoster.exe`
   - Start in: The bin folder path
7. **Properties** (right-click task → Properties):
   - ☑ Run whether user is logged on or not
   - ☑ Run with highest privileges
8. Click OK and enter Windows password if prompted

### Expected Schedule (8AM start, every 2 hours, 8 hours duration)

| Time | Action |
|------|--------|
| 8:00 AM | Post Video 1 |
| 10:00 AM | Post Video 2 |
| 12:00 PM | Post Video 3 |
| 2:00 PM | Post Video 4 |
| 4:00 PM | Post Video 5 |

---

## 🔄 Workflow

1. **GitHubUploader** uploads videos to GitHub and writes URLs to videos.txt
2. **VideoPoster** reads videos.txt, posts to Instagram + YouTube
3. After successful post: deletes from GitHub, removes from videos.txt
4. Failed videos stay in videos.txt for retry
5. Task Scheduler runs VideoPoster automatically every 2 hours

---

## 🛠️ Troubleshooting

| Problem | Solution |
|---------|----------|
| Task Scheduler error "arguments not valid" | Build project first! .exe must exist before scheduling |
| .exe not found | Build in Visual Studio (Release mode), check bin folder |
| Instagram token expired | Regenerate at Facebook Developers, update appsettings.json |
| Videos not posting | Check videos.txt format, verify URLs are accessible |
| YouTube upload fails | Run app manually, authenticate via browser when prompted |
| Hashtags not removed | Rebuild after the RemoveVideoFromFile fix |
| Task doesn't run | Check "Last Run Result" in Task Scheduler (0x0 = success) |

### Test Manually First

Before setting up Task Scheduler, test by running `VideoPoster.exe` directly:

```cmd
E:\Project\ClaudeSenseMove\InstagramAutoPost\VideoPoster\bin\Release\net8.0\VideoPoster.exe
```

---

## 📁 Important Paths

| Item | Path |
|------|------|
| Solution File | E:\Project\ClaudeSenseMove\InstagramAutoPost\VideoAutoPost.sln |
| Main Project | E:\Project\ClaudeSenseMove\InstagramAutoPost\VideoPoster\ |
| Config File | VideoPoster\appsettings.json |
| Video URLs File | VideoPoster\videos.txt |
| Built .exe | VideoPoster\bin\Release\net8.0\VideoPoster.exe |
| Video Source Folder | C:\Users\SAJID\Downloads\post |
| Task Scheduler Guide | TASK_SCHEDULER_SETUP.md |

---

## 🔑 Security Notes

- **Never share** your appsettings.json (contains tokens/secrets)
- Instagram access tokens expire after **60 days**
- GitHub tokens should have minimum required scopes
- Keep your .exe in a secure location
- Consider using environment variables for sensitive values in production

---

## 📝 License

Internal use only. Not for redistribution.
