# Windows Task Scheduler Setup Guide

This guide explains how to schedule the VideoPoster application to run automatically at specific times using Windows Task Scheduler.

## How It Works

Instead of keeping the app running continuously, Windows Task Scheduler will:
1. Run VideoPoster.exe at your scheduled times (e.g., every 2 hours)
2. The app processes one video from videos.txt
3. Posts to Instagram and YouTube
4. Deletes from GitHub and removes from videos.txt
5. Exits automatically
6. Task Scheduler runs it again at the next scheduled time

## Setup Instructions

### Step 1: Build Your Application
1. Open `VideoAutoPost.sln` in Visual Studio
2. Build the solution in **Release** mode
3. Find the executable at:
   ```
   E:\Project\ClaudeSenseMove\InstagramAutoPost\VideoPoster\bin\Release\net8.0\VideoPoster.exe
   ```

### Step 2: Open Task Scheduler
1. Press `Win + R`
2. Type `taskschd.msc` and press Enter
3. Click "Create Basic Task..." in the right panel

### Step 3: Create the Task

#### Basic Information
- **Name**: `Instagram Video Poster`
- **Description**: `Automatically posts videos from videos.txt to Instagram and YouTube every 2 hours`

#### Trigger (Choose one option):

**Option A: Every 2 Hours**
1. Select "Daily"
2. Set start date and time (e.g., Today at 10:00 AM)
3. Recur every: 1 day
4. Click "Advanced settings" at the end
5. Check "Repeat task every:" → Select "2 hours"
6. For a duration of: "Indefinitely"

**Option B: Specific Times Daily**
1. Select "Daily"
2. Set start time (e.g., 10:00 AM)
3. After creating, edit the trigger to add more times:
   - 10:00 AM
   - 12:00 PM
   - 2:00 PM
   - 4:00 PM
   - 6:00 PM
   - 8:00 PM

#### Action
1. Select "Start a program"
2. Program/script:
   ```
   E:\Project\ClaudeSenseMove\InstagramAutoPost\VideoPoster\bin\Release\net8.0\VideoPoster.exe
   ```
3. Start in (optional):
   ```
   E:\Project\ClaudeSenseMove\InstagramAutoPost\VideoPoster\bin\Release\net8.0
   ```

### Step 4: Configure Advanced Settings
1. Right-click your task → Properties
2. **General Tab**:
   - ☑ Run whether user is logged on or not
   - ☑ Run with highest privileges
   - Configure for: Windows 10/11

3. **Conditions Tab**:
   - ☐ Start the task only if the computer is on AC power (uncheck this)
   - ☐ Stop if the computer switches to battery power (uncheck this)
   - ☑ Wake the computer to run this task (optional)

4. **Settings Tab**:
   - ☑ Allow task to be run on demand
   - ☑ Run task as soon as possible after a scheduled start is missed
   - ☐ Stop the task if it runs longer than: (uncheck or set to 1 hour)
   - If the running task does not end when requested: "Stop the existing instance"

### Step 5: Test the Task
1. Right-click your task
2. Click "Run"
3. Check if the video was posted successfully
4. Verify it was removed from videos.txt

## How Videos Are Posted

### Current Behavior
- **Instagram**: Posts ONE video immediately as a Reel
- **YouTube**: Posts ONE video immediately
- After successful posting: Deletes from GitHub, removes from videos.txt
- App exits

### Scheduling Strategy

**Example: 3 videos in videos.txt, Task Scheduler runs every 2 hours**

| Time    | Action                        | videos.txt Status |
|---------|-------------------------------|-------------------|
| 10:00 AM| Video 1 posted                | 2 videos left     |
| 12:00 PM| Video 2 posted                | 1 video left      |
| 2:00 PM | Video 3 posted                | Empty             |
| 4:00 PM | No videos, app exits quickly  | Empty             |

This achieves the same result as "2-hour scheduling" but works with Instagram's API limitations.

## Managing Videos

### Adding New Videos
1. Run GitHubUploader.exe to upload videos to GitHub
2. It automatically appends URLs to videos.txt
3. Task Scheduler will post them at the next scheduled run

### Checking Status
- Open: `E:\Project\ClaudeSenseMove\InstagramAutoPost\VideoPoster\videos.txt`
- Videos still in the file = not yet posted
- Videos removed = successfully posted

## Logs and Monitoring

### View Task History
1. Open Task Scheduler
2. Find your task
3. Click "History" tab (bottom panel)

### View Console Output (Optional)
To save console logs, modify the task action:
1. Program: `cmd.exe`
2. Arguments:
   ```
   /c "E:\Project\ClaudeSenseMove\InstagramAutoPost\VideoPoster\bin\Release\net8.0\VideoPoster.exe > E:\Project\ClaudeSenseMove\InstagramAutoPost\logs\%date:~-4,4%%date:~-10,2%%date:~-7,2%_%time:~0,2%%time:~3,2%.log 2>&1"
   ```

This creates log files like: `20261206_1430.log`

## Troubleshooting

### Task Doesn't Run
- Check "Last Run Result" in Task Scheduler (should be 0x0 for success)
- Verify path to VideoPoster.exe is correct
- Ensure .NET 8.0 Runtime is installed

### Videos Not Posting
- Run VideoPoster.exe manually to see error messages
- Check appsettings.json credentials are correct
- Verify videos.txt exists and has valid URLs

### Instagram Access Token Expired
- Instagram tokens expire after 60 days
- Regenerate token: https://developers.facebook.com/tools/explorer/
- Update in appsettings.json

## Benefits of Task Scheduler Approach

✅ **No need to keep app running** - Scheduled execution only when needed
✅ **Works with Instagram REELS** - Avoids API scheduling limitations
✅ **Reliable** - Windows Task Scheduler is very reliable
✅ **Easy to modify** - Change schedule without changing code
✅ **Background execution** - Runs even when you're not logged in
✅ **Resource efficient** - Only runs when posting, not 24/7

## Alternative: Run on Startup (Always Running)

If you prefer the app to run continuously:
1. Remove the "return;" statement in Program.cs
2. Uncomment the Task.Delay line
3. Add task to Windows Startup folder:
   ```
   C:\Users\SAJID\AppData\Roaming\Microsoft\Windows\Start Menu\Programs\Startup
   ```
4. Create a shortcut to VideoPoster.exe there

## Notes

- The app processes **one video per run**
- If you have 10 videos and run every 2 hours, it takes 20 hours to post all
- You can run the task manually anytime: Right-click → Run
- The DelayBetweenMinutes setting in appsettings.json is for the Task Scheduler interval (not used in code)
