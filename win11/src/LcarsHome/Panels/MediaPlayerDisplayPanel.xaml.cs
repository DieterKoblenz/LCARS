#nullable disable
using System.IO;
using LcarsHome.Gluon;
using MouseEventArgs = LcarsHome.Gluon.GMouseEventArgs;

namespace LcarsHome.Panels;

// Ported from Multimedia/MediaPlayerDisplayPanel.cs. Windows Media Player is replaced by MediaHost
// (WPF MediaElement), and the separate on-screen process by ScreenDisplay (a second monitor).
public partial class MediaPlayerDisplayPanel
{
    private DisplayButton[] listitems;
    private DisplayButton[] muxlistitems;
    private List<string> playlist = new List<string>();
    private int listoffset;
    private int currentitem = -1;           // -1 when file is not in the playlist
    private int lastplaylistitem = -1;
    private int selecteditem = -1;
    private int scrolldelta;
    private bool onscreen = false;
    private bool stopintended = false;
    private bool stopeventblocker = false;
    // Files in a row that could not be played: when the whole playlist fails, stop instead of
    // trying them again and again (not in the original).
    private int failedinarow = 0;
    private Random rnd = new Random();
    private int currentmediapos = 0;
    private int medialength = 0;
    private bool seekbardragged = false;
    private bool isplaying = false;
    private bool ispaused = false;
    private string playingfile = "";

    private int muxlistoffset;
    private int muxscrolldelta;
    private string[] muxfileitems = new string[0];
    private string muxingfile = "";
    private string muxingfileplaying = "";

    // Constructor
    public MediaPlayerDisplayPanel()
    {
        InitializeGluon();

        GluonApp.Display.MediaEnded += () => { if (onscreen) MediaEnded(); };
        GluonApp.Display.MediaLength += l => { if (onscreen) { medialength = l; ShowMediaInfo(currentmediapos, medialength); } };
        GluonApp.Display.MediaPosition += p => { if (onscreen) { currentmediapos = p; ShowMediaInfo(currentmediapos, medialength); } };

        // Setup player
        player.uiMode = "none";
        player.stretchToFit = true;
        player.Ctlenabled = false;
        player.enableContextMenu = false;
        player.TabIndex = 20;
        player.windowlessVideo = true;
        player.settings.volume = 100;
        player.settings.enableErrorDialogs = false;
        muxplayer.uiMode = "none";
        muxplayer.stretchToFit = true;
        muxplayer.Ctlenabled = false;
        muxplayer.enableContextMenu = false;
        muxplayer.TabIndex = 20;
        muxplayer.windowlessVideo = true;
        muxplayer.settings.volume = 0;
        muxplayer.settings.enableErrorDialogs = false;
        muxplayer.settings.playCount = 99999999;
        muxplayer.Visible = false;

        // Make playlist array
        listitems = new DisplayButton[]
        {
            listitem1, listitem2, listitem3, listitem4, listitem5, listitem6, listitem7, listitem8, listitem9, listitem10,
            listitem11, listitem12, listitem13, listitem14, listitem15, listitem16, listitem17, listitem18, listitem19,
        };

        // Make mux array
        muxlistitems = new DisplayButton[]
        {
            videoitem0, videoitem1, videoitem2, videoitem3, videoitem4, videoitem5, videoitem6, videoitem7, videoitem8, videoitem9, videoitem10,
        };
    }

    public bool IsPlaying => isplaying;
    public bool IsPaused => ispaused;
    public string Title => itemtitle.Text;
    public int Position => currentmediapos;
    public int Length => medialength;

    // Add file to playlist
    public void Enqueue(string filepathname)
    {
        playlist.Add(filepathname);
        UpdatePlaylistItems();
    }

    // This clears the playlist
    public void ClearPlaylist()
    {
        playlist.Clear();
        currentitem = -1;
        lastplaylistitem = -1;
        selecteditem = -1;
        shufflebutton.StopInfoFlash();
        UpdatePlaylistItems();
        UpdateButtons();
    }

    // This changes or adds to the playlist
    public void OpenPlaylist(string filepathname, bool additive)
    {
        if (!additive)
        {
            playlist.Clear();
            currentitem = -1;
            lastplaylistitem = -1;
            selecteditem = -1;
        }

        // Read playlist (relative paths are relative to the playlist's folder)
        string[] lines = File.ReadAllLines(filepathname);
        string basepath = Path.GetDirectoryName(Path.GetFullPath(filepathname));
        foreach (string f in lines)
        {
            string file = f.Trim();
            if (!string.IsNullOrEmpty(file) && !file.StartsWith("#"))
            {
                // Expand path if relative
                if (!Path.IsPathRooted(file))
                    file = Path.GetFullPath(Path.Combine(basepath, file));

                playlist.Add(file);
            }
        }

        UpdatePlaylistItems();
    }

    // Play file
    public void InsertAndPlay(string filepathname)
    {
        if ((currentitem == -1) || (currentitem >= playlist.Count))
        {
            // Just add
            playlist.Add(filepathname);
            currentitem = playlist.Count - 1;
        }
        else
        {
            // Insert
            playlist.Insert(currentitem + 1, filepathname);
            currentitem++;
        }

        UpdatePlaylistItems();
        lastplaylistitem = currentitem;
        PlayFile(playlist[currentitem], 0);
    }

    // This tells the player to play a file
    private void PlayFile(string filepathname, int startpos)
    {
        if (!isplaying)
            GluonApp.Power.DisablePowerSave();

        // Show the last two directories the file is in
        string displayfilepath = Path.GetFullPath(filepathname);
        string[] pathparts = displayfilepath.Split(Path.DirectorySeparatorChar);
        string displaypathtitle = "";
        if (pathparts.Length > 2)
            displaypathtitle += pathparts[pathparts.Length - 3] + " - ";
        if (pathparts.Length > 1)
            displaypathtitle += pathparts[pathparts.Length - 2] + " - ";
        itemtitle.Text = displaypathtitle + Path.GetFileNameWithoutExtension(filepathname);

        timelabel.Visible = false;
        totaltimelabel.Visible = false;
        positionlabel.Visible = false;
        currentmediapos = startpos;
        medialength = 0;
        seekbar.MaxValue = 100;
        seekbar.MinValue = 0;
        seekbar.Value = 0;
        seekbar.Visible = true;
        stopbutton.Visible = true;
        pausebutton.StopInfoFlash();
        pausebutton.Text = "Pause";
        pausebutton.Visible = true;
        stopintended = false;
        isplaying = true;
        ispaused = false;
        playingfile = filepathname;
        player.close();

        if (onscreen)
        {
            onscreeninfo.Visible = true;
            GluonApp.Display.ShowMediaPlayer(filepathname, startpos, muxingfile);
        }
        else
        {
            if (!string.IsNullOrEmpty(muxingfile))
            {
                player.Visible = false;
                muxplayer.Visible = true;

                // Don't interrupt the muxed video if not needed
                if (muxingfile != muxingfileplaying)
                {
                    muxingfileplaying = muxingfile;
                    muxplayer.URL = muxingfile;
                    muxplayer.Ctlcontrols.play();
                }
            }
            else
            {
                player.Visible = true;
                muxplayer.Visible = false;
                muxplayer.close();
                muxingfileplaying = "";
            }

            // Play!
            player.URL = filepathname;
            player.Ctlcontrols.currentPosition = (double)startpos;
            player.Ctlcontrols.play();

            ShowMediaInfo(startpos, (int)player.currentMedia.duration);
            updatetimer.Start();
        }
    }

    // This updates the playlist items
    private void UpdatePlaylistItems()
    {
        for (int i = 0; i < listitems.Length; i++)
        {
            int realindex = listoffset + i;
            if (realindex < playlist.Count)
            {
                listitems[i].Visible = true;
                listitems[i].Text = Path.GetFileNameWithoutExtension(playlist[realindex]);
                listitems[i].BringToFront();

                if (realindex == selecteditem)
                {
                    // Selected
                    listitems[i].ColorText = ColorIndex.ControlColor1;
                    listitems[i].StartInfoFlash();
                }
                else if (realindex == currentitem)
                {
                    // Playing
                    listitems[i].ColorText = ColorIndex.ControlColorAffirmative;
                    listitems[i].StopInfoFlash();
                }
                else
                {
                    // Normal
                    listitems[i].ColorText = ColorIndex.ControlColor1;
                    listitems[i].StopInfoFlash();
                }

                listitems[i].SetupColors(GluonApp.Colors);
            }
            else
            {
                listitems[i].Visible = false;
                listitems[i].StopInfoFlash();
            }
        }
    }

    // This updates the mux file items
    private void UpdateMuxItems()
    {
        for (int i = 0; i < muxlistitems.Length; i++)
        {
            int realindex = muxlistoffset + i;
            if (realindex < muxfileitems.Length)
            {
                muxlistitems[i].Visible = true;
                muxlistitems[i].Text = Path.GetFileNameWithoutExtension(muxfileitems[realindex]);
            }
            else
            {
                muxlistitems[i].Visible = false;
            }
        }
    }

    // This updates the buttons on the playlist
    private void UpdateButtons()
    {
        savelistbutton.Enabled = (playlist.Count > 0);
        playbutton.Enabled = (selecteditem > -1);
        removebutton.Enabled = (selecteditem > -1);
        moveupbutton.Enabled = (selecteditem > -1);
        movedownbutton.Enabled = (selecteditem > -1);
        savelistbutton.SetupColors(GluonApp.Colors);
        playbutton.SetupColors(GluonApp.Colors);
        removebutton.SetupColors(GluonApp.Colors);
        moveupbutton.SetupColors(GluonApp.Colors);
        movedownbutton.SetupColors(GluonApp.Colors);
    }

    // This is called when the current file has ended playing
    public void PlayNext()
    {
        // File was not from playlist?
        if (currentitem == -1)
        {
            // Do we still have a last valid playlist position?
            if ((lastplaylistitem > -1) && (lastplaylistitem < playlist.Count))
            {
                // For now, consider this the item that was currently playing
                currentitem = lastplaylistitem;
            }
        }

        if (playlist.Count > 0)
        {
            if (shufflebutton.IsInfoFlashing && playlist.Count > 1)
            {
                PlayNextRandom();
            }
            else
            {
                // Next!
                currentitem++;
                if (currentitem >= playlist.Count)
                {
                    currentitem = 0;
                }

                if (currentitem > -1)
                {
                    lastplaylistitem = currentitem;
                    PlayFile(playlist[currentitem], 0);
                }

                UpdatePlaylistItems();
            }
        }
        else
        {
            // Stop
            currentitem = -1;
            stopbutton_Click(null, EventArgs.Empty);
        }
    }

    // This is called by PlayNext in case Shuffle is on
    private void PlayNextRandom()
    {
        int randomindex;

        do
        {
            randomindex = rnd.Next(0, playlist.Count);
        }
        while (randomindex == currentitem);

        currentitem = randomindex;
        lastplaylistitem = currentitem;
        PlayFile(playlist[currentitem], 0);
        UpdatePlaylistItems();
    }

    // This scrolls the list to make sure the given item index is visible
    private void EnsureVisible(int itemindex)
    {
        if (itemindex < listoffset)
            listoffset = itemindex;
        if (itemindex > listoffset + listitems.Length - 1)
            listoffset = itemindex - listitems.Length - 1;

        if (listoffset > playlist.Count - listitems.Length)
            listoffset = playlist.Count - listitems.Length;
        if (listoffset < 0)
            listoffset = 0;

        UpdatePlaylistItems();
    }

    // This is called to update the media info
    private void ShowMediaInfo(int time, int totaltime)
    {
        if (isplaying)
        {
            TimeSpan tim = new TimeSpan(0, 0, time);
            timelabel.Text = tim.Hours.ToString() + " : " + tim.Minutes.ToString("00");
            timelabel.Visible = true;
            totaltimelabel.Visible = true;
            TimeSpan dur = new TimeSpan(0, 0, totaltime);
            totaltimelabel.Text = dur.Hours.ToString() + " : " + dur.Minutes.ToString("00");
            positionlabel.Visible = true;
            positionlabel.Text = time.ToString("000000");
            seekbar.MaxValue = Math.Max(1, totaltime);
            seekbar.MinValue = 0;
            seekbar.Value = Math.Min(time, Math.Max(1, totaltime));
        }
    }

    // Called when the media has ended playing
    private void MediaEnded()
    {
        ispaused = false;
        updatetimer.Stop();
        PlayNext();
    }

    // When shown
    public override void OnShow()
    {
        playerframe.Visible = true;
        muxframe.Visible = false;
        UpdatePlaylistItems();
        UpdateButtons();

        base.OnShow();
    }

    // Item clicked
    private void listitem_Click(object sender, EventArgs e)
    {
        // Find out which item is clicked
        int clickedindex = -1;
        for (int i = 0; i < listitems.Length; i++)
        {
            if (listitems[i] == sender)
                clickedindex = i;
        }

        // Toggle select
        if (selecteditem == (listoffset + clickedindex))
            selecteditem = -1;
        else
            selecteditem = listoffset + clickedindex;

        UpdatePlaylistItems();
        UpdateButtons();
    }

    // Back to overview
    private void overviewbutton_Click(object sender, EventArgs e)
    {
        GluonApp.MainWindow.ShowTaggedPanel("overview");
    }

    // To Library
    private void librarybutton_Click(object sender, EventArgs e)
    {
        GluonApp.MainWindow.ShowTaggedPanel("librarybrowser");
    }

    // To Playlist Manager
    private void openlistbutton_Click(object sender, EventArgs e)
    {
        GluonApp.MainWindow.PlaylistsPanel.SetupNormal();
        GluonApp.MainWindow.ShowTaggedPanel("playlists");
    }

    // Save Playlist
    private void savelistbutton_Click(object sender, EventArgs e)
    {
        if (!savelistbutton.Enabled) return;

        GluonApp.MainWindow.PlaylistsPanel.SetupSaveAs(playlist);
        GluonApp.MainWindow.ShowTaggedPanel("playlists");
    }

    // Pause / Resume
    private void pausebutton_Click(object sender, EventArgs e)
    {
        if (!isplaying) return;

        if (ispaused)
        {
            // Continue playing
            if (onscreen)
                GluonApp.Display.Resume();
            else
                player.Ctlcontrols.play();

            pausebutton.Text = "Pause";
            pausebutton.StopInfoFlash();
            ispaused = false;
        }
        else
        {
            // Pause
            if (onscreen)
                GluonApp.Display.Pause();
            else
                player.Ctlcontrols.pause();

            pausebutton.Text = "Resume";
            pausebutton.StartInfoFlash();
            ispaused = true;
        }
    }

    // Stop playing
    private void stopbutton_Click(object sender, EventArgs e)
    {
        if (isplaying)
            GluonApp.Power.EnablePowerSave();

        updatetimer.Stop();
        stopintended = true;
        currentitem = -1;
        isplaying = false;
        ispaused = false;
        playingfile = "";
        muxingfileplaying = "";
        currentmediapos = 0;
        medialength = 0;
        lastplaylistitem = -1;
        seekbar.Visible = false;
        stopbutton.Visible = false;
        pausebutton.StopInfoFlash();
        pausebutton.Visible = false;
        itemtitle.Text = "";
        timelabel.Visible = false;
        totaltimelabel.Visible = false;
        positionlabel.Visible = false;
        onscreeninfo.Visible = false;
        UpdatePlaylistItems();

        if (onscreen)
        {
            GluonApp.Display.Stop();
        }
        else
        {
            muxplayer.Ctlcontrols.stop();
            muxplayer.close();
            player.Ctlcontrols.stop();
            player.close();
        }
    }

    // Play selected item
    private void playbutton_Click(object sender, EventArgs e)
    {
        if (!playbutton.Enabled) return;

        currentitem = selecteditem;
        lastplaylistitem = currentitem;
        PlayFile(playlist[selecteditem], 0);
        UpdatePlaylistItems();
    }

    // Play state changes
    private void player_PlayStateChange(object sender, PlayStateChangeEventArgs e)
    {
        // Media ended
        if ((e.newState == (int)WMPPlayState.wmppsStopped) && !stopintended && !stopeventblocker && isplaying && !onscreen)
        {
            stopeventblocker = true;
            if (player.Failed)
            {
                failedinarow++;
                if (failedinarow >= Math.Max(1, playlist.Count))
                {
                    var title = itemtitle.Text;
                    failedinarow = 0;
                    stopbutton_Click(null, EventArgs.Empty);
                    itemtitle.Text = "Unable to play: " + title;
                    return;
                }
            }
            MediaEnded();
        }
        else if (e.newState == (int)WMPPlayState.wmppsPlaying || e.newState == (int)WMPPlayState.wmppsTransitioning)
        {
            stopeventblocker = false;
            if (e.newState == (int)WMPPlayState.wmppsPlaying)
                failedinarow = 0;
        }
    }

    // Clear playlist
    private void clearbutton_Click(object sender, EventArgs e)
    {
        GluonApp.Sounds.Play("208");
        ClearPlaylist();
    }

    // Toggle shuffle
    private void shufflebutton_Click(object sender, EventArgs e)
    {
        if (shufflebutton.IsInfoFlashing)
            shufflebutton.StopInfoFlash();
        else
            shufflebutton.StartInfoFlash();
    }

    // Remove item from list
    private void removebutton_Click(object sender, EventArgs e)
    {
        if (!removebutton.Enabled) return;

        if (selecteditem == currentitem)
            currentitem = -1;
        else if (currentitem > selecteditem)
            currentitem--;

        playlist.RemoveAt(selecteditem);
        selecteditem = -1;

        UpdatePlaylistItems();
        UpdateButtons();
    }

    // Move selected item up
    private void moveupbutton_Click(object sender, EventArgs e)
    {
        if (!moveupbutton.Enabled) return;

        if (selecteditem > 0)
        {
            if (currentitem == selecteditem)
            {
                currentitem--;
                lastplaylistitem = currentitem;
            }
            else if (currentitem == selecteditem - 1)
            {
                currentitem++;
                lastplaylistitem = currentitem;
            }
            string filepathname = playlist[selecteditem];
            playlist.RemoveAt(selecteditem);
            selecteditem--;
            playlist.Insert(selecteditem, filepathname);
        }
        EnsureVisible(selecteditem);
    }

    // Move selected item down
    private void movedownbutton_Click(object sender, EventArgs e)
    {
        if (!movedownbutton.Enabled) return;

        if (selecteditem < (playlist.Count - 1))
        {
            if (currentitem == selecteditem)
            {
                currentitem++;
                lastplaylistitem = currentitem;
            }
            else if (currentitem == selecteditem + 1)
            {
                currentitem--;
                lastplaylistitem = currentitem;
            }
            string filepathname = playlist[selecteditem];
            playlist.RemoveAt(selecteditem);
            selecteditem++;
            playlist.Insert(selecteditem, filepathname);
        }
        EnsureVisible(selecteditem);
    }

    // Scroll list
    private void scrolltimer_Tick(object sender, EventArgs e)
    {
        listoffset += scrolldelta;

        if (listoffset > (playlist.Count - listitems.Length))
        {
            listoffset = playlist.Count - listitems.Length;
            scrolltimer.Stop();
            GluonApp.Sounds.Stop("list");
            GluonApp.Sounds.Play("214");
        }

        if (listoffset < 0)
        {
            listoffset = 0;
            scrolltimer.Stop();
            GluonApp.Sounds.Stop("list");
            GluonApp.Sounds.Play("214");
        }

        UpdatePlaylistItems();
    }

    // Scroll up
    private void quickscrollup_MouseDown(object sender, MouseEventArgs e)
    {
        scrolldelta = -1;
        scrolltimer.Start();
        scrolltimer_Tick(sender, EventArgs.Empty);
        GluonApp.Sounds.PlayLoop("list");
    }

    // Scroll down
    private void quickscrolldown_MouseDown(object sender, MouseEventArgs e)
    {
        scrolldelta = 1;
        scrolltimer.Start();
        scrolltimer_Tick(sender, EventArgs.Empty);
        GluonApp.Sounds.PlayLoop("list");
    }

    // Release scroll button
    private void scrollbutton_MouseUp(object sender, MouseEventArgs e)
    {
        GluonApp.Sounds.Stop("list");
        if (scrolltimer.Enabled)
        {
            GluonApp.Sounds.Play("214");
            scrolltimer.Stop();
        }
    }

    // Scroll list
    private void muxscrolltimer_Tick(object sender, EventArgs e)
    {
        muxlistoffset += muxscrolldelta;

        if (muxlistoffset > (muxfileitems.Length - muxlistitems.Length))
        {
            muxlistoffset = muxfileitems.Length - muxlistitems.Length;
            muxscrolltimer.Stop();
            GluonApp.Sounds.Stop("list");
            GluonApp.Sounds.Play("214");
        }

        if (muxlistoffset < 0)
        {
            muxlistoffset = 0;
            muxscrolltimer.Stop();
            GluonApp.Sounds.Stop("list");
            GluonApp.Sounds.Play("214");
        }

        UpdateMuxItems();
    }

    // Scroll up
    private void muxscrollup_MouseDown(object sender, MouseEventArgs e)
    {
        muxscrolldelta = -1;
        muxscrolltimer.Start();
        muxscrolltimer_Tick(sender, EventArgs.Empty);
        GluonApp.Sounds.PlayLoop("list");
    }

    // Scroll down
    private void muxscrolldown_MouseDown(object sender, MouseEventArgs e)
    {
        muxscrolldelta = 1;
        muxscrolltimer.Start();
        muxscrolltimer_Tick(sender, EventArgs.Empty);
        GluonApp.Sounds.PlayLoop("list");
    }

    // Release scroll button
    private void muxscrollbutton_MouseUp(object sender, MouseEventArgs e)
    {
        GluonApp.Sounds.Stop("list");
        if (muxscrolltimer.Enabled)
        {
            GluonApp.Sounds.Play("214");
            muxscrolltimer.Stop();
        }
    }

    // Update local media info
    private void updatetimer_Tick(object sender, EventArgs e)
    {
        currentmediapos = (int)player.Ctlcontrols.currentPosition;
        medialength = (int)player.currentMedia.duration;
        if (!seekbardragged)
            ShowMediaInfo(currentmediapos, medialength);
    }

    // Mouse down on seek bar
    private void seekbar_MouseDown(object sender, MouseEventArgs e)
    {
        seekbardragged = true;
        seekbar_MouseMove(sender, e);
    }

    // Mouse move over seek bar
    private void seekbar_MouseMove(object sender, MouseEventArgs e)
    {
        if (seekbardragged)
        {
            if ((e.Y >= 0) && (e.Y < seekbar.H))
            {
                double u = Math.Clamp((double)e.X / (double)seekbar.W, 0.0d, 1.0d);
                int dragtime = (int)((double)medialength * u);
                ShowMediaInfo(dragtime, medialength);
            }
            else
            {
                ShowMediaInfo(currentmediapos, medialength);
            }
        }
    }

    // Mouse up on seek bar
    private void seekbar_MouseUp(object sender, MouseEventArgs e)
    {
        if (seekbardragged)
        {
            if ((e.Y >= 0) && (e.Y < seekbar.H))
            {
                // Seek!
                double u = Math.Clamp((double)e.X / (double)seekbar.W, 0.0d, 1.0d);
                double dragtime = (double)medialength * u;

                if (onscreen)
                    GluonApp.Display.Seek((int)dragtime);
                else
                    player.Ctlcontrols.currentPosition = dragtime;
                currentmediapos = (int)dragtime;
            }

            seekbardragged = false;
        }
    }

    /// <summary>Takes playback back from the screen (also when the screen itself is touched).</summary>
    public void ScreenOff()
    {
        if (onscreen)
            screenbutton_Click(screenbutton, EventArgs.Empty);
    }

    // Switch on screen
    private void screenbutton_Click(object sender, EventArgs e)
    {
        if (onscreen)
        {
            onscreen = false;
            screenbutton.StopInfoFlash();
            GluonApp.Display.ShowNothing();
            onscreeninfo.Visible = false;

            if (isplaying)
            {
                // Continue playing media here
                PlayFile(playingfile, currentmediapos);
            }
        }
        else
        {
            onscreen = true;
            screenbutton.StartInfoFlash();
            updatetimer.Stop();

            if (isplaying)
            {
                // Stop playing media here
                stopintended = true;
                muxplayer.Ctlcontrols.stop();
                muxplayer.close();
                player.Ctlcontrols.stop();
                player.close();
                ispaused = false;
                muxingfileplaying = "";
                pausebutton.StopInfoFlash();
                pausebutton.Text = "Pause";
                onscreeninfo.Visible = true;

                // Show media player and continue media
                GluonApp.Display.ShowMediaPlayer(playingfile, currentmediapos, muxingfile);
            }
            else
            {
                // Show media player without content
                GluonApp.Display.ShowMediaPlayer(null, 0, null);
            }
        }
    }

    /// <summary>Commands from the web remote (the original's RemoteServiceControl): STATUS, STOP, PAUSE.</summary>
    public string RemoteCommand(string cmd)
    {
        switch (cmd.ToUpperInvariant())
        {
            case "STATUS":
                if (!isplaying)
                    return "STOPPED\r\n";
                return (ispaused ? "PAUSED\r\n" : "PLAYING\r\n") + itemtitle.Text + "\r\n" + medialength + "\r\n" + currentmediapos + "\r\n";

            case "STOP":
                stopbutton_Click(stopbutton, EventArgs.Empty);
                return "OK";

            case "PAUSE":
                pausebutton_Click(pausebutton, EventArgs.Empty);
                return "OK";

            case "NEXT":
                if (isplaying) PlayNext();
                return "OK";
        }
        return "UNKNOWN";
    }

    // Show mux frame
    private void muxbutton_Click(object sender, EventArgs e)
    {
        if (muxframe.Visible)
        {
            cancelbutton_Click(sender, e);
        }
        else
        {
            muxfileitems = new DirectoryList(GluonApp.MultiplexRoot, ".avi .mkv .mpg .mpeg .mp4 .wmv .m4v .mov", false) is var d
                ? Enumerable.Range(0, d.TotalCount).Select(i => d[i]).Where(x => !x.isdirectory).Select(x => x.filepathname).ToArray()
                : new string[0];
            muxlistoffset = 0;
            UpdateMuxItems();
            playerframe.Visible = false;
            muxframe.Visible = true;
        }
    }

    // Cancel mux display
    private void cancelbutton_Click(object sender, EventArgs e)
    {
        playerframe.Visible = true;
        muxframe.Visible = false;
    }

    // Disable muxing
    private void nomuxbutton_Click(object sender, EventArgs e)
    {
        playerframe.Visible = true;
        muxframe.Visible = false;
        muxingfile = "";
        muxbutton.Text = "None";
        muxbutton.StopInfoFlash();

        if (isplaying)
            PlayFile(playingfile, currentmediapos);
    }

    private void videoitem_Click(object sender, EventArgs e)
    {
        // Determine index
        int clickedindex = -1;
        for (int i = 0; i < muxlistitems.Length; i++)
        {
            if (muxlistitems[i] == sender)
                clickedindex = muxlistoffset + i;
        }
        if (clickedindex < 0 || clickedindex >= muxfileitems.Length) return;

        muxingfile = muxfileitems[clickedindex];
        muxbutton.Text = Path.GetFileNameWithoutExtension(muxingfile);

        if (isplaying)
            PlayFile(playingfile, currentmediapos);

        playerframe.Visible = true;
        muxframe.Visible = false;
        muxbutton.StartInfoFlash();
    }
}
