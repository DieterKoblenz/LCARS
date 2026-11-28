#nullable disable
using System.IO;
using LcarsHome.Gluon;
using MouseEventArgs = LcarsHome.Gluon.GMouseEventArgs;

namespace LcarsHome.Panels;

// Ported from Multimedia/LibraryBrowserDisplayPanel.cs.
public partial class LibraryBrowserDisplayPanel
{
    private const int SINGLE_COL_NUM_BUTTONS = 18;
    private const int DOUBLE_COL_NUM_BUTTONS = SINGLE_COL_NUM_BUTTONS * 2;

    public const string SUPPORTFORMATS = ".mp3 .ogg .avi .mkv .mpg .mpeg .mp4 .divx .wma .wmv .wav .m3u .m4v .flac .m4a .webm";

    private DisplayButton[] filebuttons;
    private DisplayButton[] dirbuttons;

    private string currentpath;
    private int listoffset;
    private DirectoryList allitems;
    private bool[] itemselected = new bool[0];
    private int scrolldelta;
    private int scrolloffset;
    private bool scrollpressed;
    private bool searchresults;
    private string searchstring;
    private bool searchbuttonplaced;
    private int numbuttons;
    private string dirbase = "";      // the directory the first directory button is in
    private bool downloads;          // browsing the Downloads folder instead of the library (new)

    /// <summary>The folder at the root button: the library, or Downloads.</summary>
    private string RootPath => downloads ? GluonApp.DownloadsPath : GluonApp.LibraryRoot;
    private string Formats => downloads ? null : SUPPORTFORMATS;

    // Constructor
    public LibraryBrowserDisplayPanel()
    {
        InitializeGluon();

        // Make file buttons array
        filebuttons = new DisplayButton[]
        {
            filebutton0, filebutton1, filebutton2, filebutton3, filebutton4, filebutton5, filebutton6, filebutton7, filebutton8,
            filebutton9, filebutton10, filebutton11, filebutton12, filebutton13, filebutton14, filebutton15, filebutton16, filebutton17,
            filebutton18, filebutton19, filebutton20, filebutton21, filebutton22, filebutton23, filebutton24, filebutton25, filebutton26,
            filebutton27, filebutton28, filebutton29, filebutton30, filebutton31, filebutton32, filebutton33, filebutton34, filebutton35,
        };
        for (int i = 0; i < DOUBLE_COL_NUM_BUTTONS; i++)
            filebuttons[i].Visible = false;

        // Make directory buttons array
        dirbuttons = new DisplayButton[]
        {
            directorybutton0, directorybutton1, directorybutton2, directorybutton3, directorybutton4,
            directorybutton5, directorybutton6, directorybutton7, directorybutton8,
        };

        // Setup root path
        currentpath = RootPath;
        allitems = new DirectoryList(currentpath, Formats, false);
        numbuttons = DOUBLE_COL_NUM_BUTTONS;
    }

    /// <summary>Shows the media library (the overview's Library button).</summary>
    public void ShowLibrary()
    {
        if (downloads || searchresults)
        {
            downloads = false;
            titlelabel.Text = "LIBRARY";
            ResetDirectory();
        }
    }

    /// <summary>Shows the Downloads folder, with all files (the overview's Downloads button; new).</summary>
    public void ShowDownloads()
    {
        downloads = true;
        titlelabel.Text = "DOWNLOADS";
        ResetDirectory();
    }

    // This resets the directory to the library root
    public void ResetDirectory()
    {
        currentpath = RootPath;
        searchresults = false;
        RefreshDirButtons();
        if (Visible)
            RefreshFilesList(true);
    }

    // This shows search results in the browser
    public void ShowSearchResults(string searchword, List<string> searchdirectories)
    {
        downloads = false;
        titlelabel.Text = "LIBRARY";
        currentpath = RootPath;
        searchstring = searchword;
        searchresults = true;
        numbuttons = SINGLE_COL_NUM_BUTTONS;
        listoffset = 0;

        // Combine search results from all given directories
        allitems = null;
        foreach (string dirname in searchdirectories)
        {
            DirectoryList dirlist = new DirectoryList(dirname, SUPPORTFORMATS, true, "*" + searchword + "*");
            if (allitems == null)
                allitems = dirlist;
            else
                allitems += dirlist;
        }
        allitems ??= new DirectoryList(RootPath, SUPPORTFORMATS, false, "\u0001");

        RefreshDirButtons();
        if (Visible)
            RefreshFilesList(true);
    }

    private bool InRootPath =>
        string.Equals(Path.GetFullPath(currentpath).TrimEnd(Path.DirectorySeparatorChar),
                      Path.GetFullPath(RootPath).TrimEnd(Path.DirectorySeparatorChar),
                      StringComparison.OrdinalIgnoreCase) && !searchresults && !downloads;

    // This updates the file buttons
    private void UpdateFileItems()
    {
        // Presume we don't need these buttons
        searchbuttonplaced = false;
        searchbutton.Visible = false;
        for (int i = 0; i < DOUBLE_COL_NUM_BUTTONS; i++)
        {
            filebuttons[i].Text = "";
            filebuttons[i].Visible = false;
        }
        foreach (var b in new[] { largebutton0, largebutton1, largebutton2, largebutton3, largebutton4, largebutton5, largebutton6, largebutton7, largebutton8 })
        {
            b.Text = "";
            b.Visible = false;
        }

        // Determine if we are in the library root
        bool inrootpath = InRootPath;

        // If we're in the library root, we want to use the large buttons! yay
        if (inrootpath)
        {
            filebuttons[0] = largebutton0;
            filebuttons[1] = largebutton1;
            filebuttons[2] = largebutton2;
            filebuttons[3] = largebutton3;
            filebuttons[4] = largebutton4;
            filebuttons[5] = largebutton5;
            filebuttons[6] = largebutton6;
            filebuttons[7] = largebutton7;
            filebuttons[8] = largebutton8;
        }
        else
        {
            filebuttons[0] = filebutton0;
            filebuttons[1] = filebutton1;
            filebuttons[2] = filebutton2;
            filebuttons[3] = filebutton3;
            filebuttons[4] = filebutton4;
            filebuttons[5] = filebutton5;
            filebuttons[6] = filebutton6;
            filebuttons[7] = filebutton7;
            filebuttons[8] = filebutton8;
        }

        // In the root only the nine large buttons are used
        int count = inrootpath ? 9 : numbuttons;

        // Update buttons
        int itemindex = listoffset;
        for (int i = 0; i < count; i++)
        {
            if (itemindex < allitems.TotalCount)
            {
                DirectoryEntry de = allitems[itemindex];

                filebuttons[i].Text = de.filetitle;
                filebuttons[i].Tag = itemindex;
                filebuttons[i].Clickable = true;

                if (de.isdirectory)
                    filebuttons[i].ColorText = ColorIndex.InfoLight;
                else
                    filebuttons[i].ColorText = ColorIndex.WindowText;

                if (!itemselected[itemindex])
                    filebuttons[i].StopInfoFlash();
                else
                    filebuttons[i].StartInfoFlash();

                filebuttons[i].SetupColors(GluonApp.Colors);
                filebuttons[i].Visible = true;

                // In search results, we show the directory parts in the buttons next to the results
                if (searchresults)
                {
                    // Figure out path parts
                    string pathfromroot = de.path.Length >= RootPath.Length ? de.path.Substring(RootPath.Length) : de.path;
                    pathfromroot = pathfromroot.Trim(Path.DirectorySeparatorChar);

                    string[] pathparts;
                    string pathinfo = "";
                    if (pathfromroot.Length > 0)
                        pathparts = pathfromroot.Split(Path.DirectorySeparatorChar);
                    else
                        pathparts = new string[0];

                    // Make path info description
                    foreach (string pp in pathparts)
                    {
                        if (pathinfo.Length > 0)
                            pathinfo = pp + " - " + pathinfo;
                        else
                            pathinfo = pp;
                    }

                    int detailsindex = i + SINGLE_COL_NUM_BUTTONS;
                    filebuttons[detailsindex].Clickable = false;
                    filebuttons[detailsindex].ColorText = ColorIndex.ControlColor3;
                    filebuttons[detailsindex].Text = pathinfo;
                    filebuttons[detailsindex].Tag = -1;
                    filebuttons[detailsindex].SetupColors(GluonApp.Colors);
                    filebuttons[detailsindex].Visible = true;
                }
            }
            else
            {
                filebuttons[i].Text = "";
                filebuttons[i].Visible = false;

                // If we're in the library root, we always want the search button shown on the first next unused place
                if (inrootpath && !searchbuttonplaced)
                {
                    searchbutton.Text = "Search";
                    searchbutton.StopInfoFlash();
                    searchbutton.ColorText = ColorIndex.WindowText;
                    searchbutton.SetupColors(GluonApp.Colors);
                    searchbutton.Left = filebuttons[i].Left;
                    searchbutton.Top = filebuttons[i].Top;
                    searchbutton.Visible = true;
                    searchbuttonplaced = true;
                }
            }

            itemindex++;
        }
    }

    private int VisibleCount => InRootPath ? 9 : numbuttons;

    private void ClampOffset()
    {
        if (listoffset > (allitems.TotalCount - VisibleCount))
            listoffset = allitems.TotalCount - VisibleCount;
        if (listoffset < 0)
            listoffset = 0;
    }

    // This shows all files/directories in the list for the given directory and offset
    private void RefreshFilesList(bool animate)
    {
        animatefilestimer.Stop();

        // Make list of files
        if (!searchresults)
        {
            numbuttons = DOUBLE_COL_NUM_BUTTONS;
            allitems = new DirectoryList(currentpath, Formats, false);
        }

        ClampOffset();

        // Make matching array for selection
        itemselected = new bool[allitems.TotalCount];

        UpdateFileItems();

        // Update visibility
        searchbutton.Visible = false;
        for (int i = 0; i < filebuttons.Length; i++)
        {
            filebuttons[i].Visible = !animate && !string.IsNullOrEmpty(filebuttons[i].Text);
            filebuttons[i].StopInfoFlash();
        }
        if (!animate && searchbuttonplaced)
            searchbutton.Visible = true;

        if (animate)
            animatefilestimer.Start();

        UpdateButtons();
    }

    // This sets up the directory buttons for the current path
    private void RefreshDirButtons()
    {
        bool titlehidden = false;
        DisplayButton lastdirbutton = rootbutton;

        // The original used fixed positions (777 and 1150) for 1280 wide; these follow the title and bar end
        int titlestart = titlelabel.Left - 6;
        int lastallowed = barend.Left - 14;

        if (searchresults)
        {
            // Hide all buttons
            for (int i = 0; i < dirbuttons.Length; i++)
                dirbuttons[i].Visible = false;

            // Setup buttons for search results
            dirbuttons[0].Visible = true;
            dirbuttons[0].Text = "Search results for \"" + searchstring + "\"";
            dirbuttons[0].W = Math.Min(dirsizelabel.PreferredWidth(dirbuttons[0].Text), titlelabel.Left - dirbuttons[0].Left - 20);
            dirbuttons[0].Clickable = false;
            lastdirbutton = dirbuttons[0];
        }
        else
        {
            // Figure out path parts
            string proot = Path.GetFullPath(RootPath).TrimEnd(Path.DirectorySeparatorChar);
            string pcur = Path.GetFullPath(currentpath).TrimEnd(Path.DirectorySeparatorChar);

            if (!pcur.StartsWith(proot, StringComparison.OrdinalIgnoreCase))
                pcur = proot;

            string relpath = pcur.Substring(proot.Length).Trim(Path.DirectorySeparatorChar);

            string[] pathparts;
            if (relpath.Length > 0)
                pathparts = relpath.Split(Path.DirectorySeparatorChar);
            else
                pathparts = new string[0];

            // Deeper than the buttons can show: keep the last directories
            dirbase = proot;
            if (pathparts.Length > dirbuttons.Length)
            {
                int skip = pathparts.Length - dirbuttons.Length;
                foreach (var part in pathparts.Take(skip))
                    dirbase = Path.Combine(dirbase, part);
                pathparts = pathparts.Skip(skip).ToArray();
            }

            // Setup buttons
            for (int i = 0; i < dirbuttons.Length; i++)
            {
                if (i < pathparts.Length)
                {
                    int width = Math.Min(dirsizelabel.PreferredWidth(pathparts[i]), 300);
                    dirbuttons[i].Text = pathparts[i];
                    dirbuttons[i].Visible = true;
                    dirbuttons[i].W = width;
                    dirbuttons[i].Clickable = true;
                    if (i > 0) dirbuttons[i].Left = dirbuttons[i - 1].Right + (int)dirbuttons[i].MarginWF.Left + (int)dirbuttons[i - 1].MarginWF.Right;
                    if (dirbuttons[i].Right > titlestart)
                    {
                        if (dirbuttons[i].Left > lastallowed)
                        {
                            // No room to display this button
                            dirbuttons[i].Visible = false;
                        }
                        else
                        {
                            // We have to hide the title to make room or the directory buttons
                            titlehidden = true;
                            if (dirbuttons[i].Right > barend.Left)
                                dirbuttons[i].W = barend.Left - dirbuttons[i].Left - (int)barend.MarginWF.Left - (int)barend.MarginWF.Right;
                            lastdirbutton = dirbuttons[i];
                        }
                    }
                    else
                    {
                        lastdirbutton = dirbuttons[i];
                    }
                }
                else
                {
                    dirbuttons[i].Visible = false;
                }
            }
        }

        // Adjust title label and directory filler
        titlelabel.Visible = !titlehidden;
        int fillerrightalign = titlehidden ? barend.Left : fillerright.Left;
        directoryfiller.Left = lastdirbutton.Right + (int)directoryfiller.MarginWF.Left + (int)lastdirbutton.MarginWF.Right;
        directoryfiller.W = Math.Max(0, fillerrightalign - directoryfiller.Left);
    }

    // This updates the file buttons
    private void UpdateButtons()
    {
        int numselected = 0;
        foreach (bool s in itemselected)
            if (s) numselected++;

        playnowbutton.Enabled = (numselected == 1);
        enqueuebutton.Enabled = (numselected > 0);
        transferbutton.Enabled = (numselected == 1);
        playnowbutton.SetupColors(GluonApp.Colors);
        enqueuebutton.SetupColors(GluonApp.Colors);
        transferbutton.SetupColors(GluonApp.Colors);
    }

    // Panel is shown
    public override void OnShow()
    {
        // Bluetooth transfer is only possible when there is a Bluetooth adapter
        transferbutton.Visible = GluonApp.MainWindow.CanTransfer;
        listoffset = 0;
        RefreshDirButtons();
        RefreshFilesList(true);

        base.OnShow();
    }

    // Play selected file now
    private void playnowbutton_Click(object sender, EventArgs e)
    {
        if (!playnowbutton.Enabled) return;

        for (int i = 0; i < allitems.TotalCount; i++)
        {
            if (itemselected[i])
            {
                string filepathname = allitems[i].filepathname;

                // What to do with the file?
                string ext = allitems[i].extension.ToLowerInvariant();
                switch (ext)
                {
                    // PLAYLIST
                    case ".m3u":
                        GluonApp.MainWindow.MediaPlayerPanel.OpenPlaylist(filepathname, false);
                        GluonApp.MainWindow.MediaPlayerPanel.PlayNext();
                        break;

                    // EVERYTHING ELSE IS JUST MEDIA
                    default:
                        GluonApp.MainWindow.MediaPlayerPanel.InsertAndPlay(filepathname);
                        break;
                }
            }
        }
    }

    // Enqueue selected file
    private void enqueuebutton_Click(object sender, EventArgs e)
    {
        if (!enqueuebutton.Enabled) return;

        for (int i = 0; i < allitems.TotalCount; i++)
        {
            if (itemselected[i])
            {
                string filepathname = allitems[i].filepathname;

                // What to do with the file?
                string ext = allitems[i].extension.ToLowerInvariant();
                switch (ext)
                {
                    // PLAYLIST
                    case ".m3u":
                        GluonApp.MainWindow.MediaPlayerPanel.OpenPlaylist(filepathname, true);
                        break;

                    // EVERYTHING IS JUST MEDIA
                    default:
                        GluonApp.MainWindow.MediaPlayerPanel.Enqueue(filepathname);
                        break;
                }
            }
        }
    }

    // Transfer selected file
    private void transferbutton_Click(object sender, EventArgs e)
    {
        if (!transferbutton.Enabled) return;

        for (int i = 0; i < allitems.TotalCount; i++)
        {
            if (itemselected[i])
            {
                if (!GluonApp.MainWindow.TransferFile(allitems[i].filepathname, "librarybrowser"))
                    GluonApp.Sounds.Play("error");
                return;
            }
        }
    }

    // Back to overview
    private void overviewbutton_Click(object sender, EventArgs e)
    {
        GluonApp.MainWindow.ShowTaggedPanel("overview");
    }

    // To player
    private void playerbutton_Click(object sender, EventArgs e)
    {
        GluonApp.MainWindow.ShowTaggedPanel("mediaplayer");
    }

    // Back to root
    private void rootbutton_Click(object sender, EventArgs e)
    {
        listoffset = 0;
        searchresults = false;
        currentpath = RootPath;
        RefreshDirButtons();
        RefreshFilesList(true);
    }

    // File clicked
    private void filebutton_Click(object sender, EventArgs e)
    {
        // Check if this is a directory
        DisplayButton button = (sender as DisplayButton);
        if (button?.Tag is not int itemindex)
            return;
        if ((itemindex >= 0) && (itemindex < allitems.TotalCount))
        {
            if (allitems[itemindex].isdirectory)
            {
                currentpath = allitems[itemindex].filepathname;
                searchresults = false;
                listoffset = 0;
                RefreshDirButtons();
                RefreshFilesList(true);
            }
            else
            {
                // Select the file
                for (int i = 0; i < numbuttons; i++)
                {
                    if (filebuttons[i] == button)
                    {
                        if (itemselected[itemindex])
                        {
                            // Deselect
                            filebuttons[i].StopInfoFlash();
                            itemselected[itemindex] = false;
                        }
                        else
                        {
                            // Select
                            filebuttons[i].StartInfoFlash();
                            itemselected[itemindex] = true;
                        }

                        break;
                    }
                }

                UpdateButtons();
            }
        }
    }

    // Doubleclicking a file
    private void filebutton_DoubleClick(object sender, EventArgs e)
    {
        // Determine index
        DisplayButton button = (sender as DisplayButton);
        if (button?.Tag is not int realindex || realindex < 0 || realindex >= itemselected.Length)
            return;
        if (allitems[realindex].isdirectory)
            return;

        // Make selected state the same for all items
        bool thisstate = itemselected[realindex];
        for (int i = allitems.DirectoryCount; i < allitems.TotalCount; i++)
            itemselected[i] = thisstate;

        // After doubleclick there is another click event which must select this one
        itemselected[realindex] = !itemselected[realindex];

        UpdateFileItems();
        UpdateButtons();
    }

    // Directory button clicked
    private void directorybutton_Click(object sender, EventArgs e)
    {
        listoffset = 0;

        if (!searchresults)
        {
            // Found out the index of the button
            string newpath = dirbase;
            for (int i = 0; i < dirbuttons.Length; i++)
            {
                newpath = Path.Combine(newpath, dirbuttons[i].Text);
                if (dirbuttons[i] == sender)
                {
                    currentpath = newpath;
                    RefreshDirButtons();
                    RefreshFilesList(true);
                    return;
                }
            }
        }
    }

    // Search button clicked
    private void searchbutton_Click(object sender, EventArgs e)
    {
        GluonApp.MainWindow.ShowTaggedPanel("searchlibrary");
    }

    // This animates all file items
    private void animatefilestimer_Tick(object sender, EventArgs e)
    {
        // Make the next item visible
        int cnt = 0;
        for (int i = 0; i < VisibleCount; i++)
        {
            if (!filebuttons[i].Visible && !string.IsNullOrEmpty(filebuttons[i].Text))
            {
                GluonApp.Sounds.Play("list");

                filebuttons[i].Visible = true;
                filebuttons[i].SetupColors(GluonApp.Colors);

                if (searchresults && !string.IsNullOrEmpty(filebuttons[i + SINGLE_COL_NUM_BUTTONS].Text))
                {
                    filebuttons[i + SINGLE_COL_NUM_BUTTONS].Visible = true;
                    filebuttons[i + SINGLE_COL_NUM_BUTTONS].SetupColors(GluonApp.Colors);
                }

                if (cnt == 3)
                    return;
                else
                    cnt++;
            }
        }

        if (searchbuttonplaced)
            searchbutton.Visible = true;

        animatefilestimer.Stop();
    }

    // Scroll up
    private void scrollupbutton_MouseDown(object sender, MouseEventArgs e)
    {
        scrolldelta = -2;
        scrolltimer.Start();
        scrolltimer_Tick(sender, EventArgs.Empty);
        GluonApp.Sounds.PlayLoop("list");
    }

    // Scroll down
    private void scrolldownbutton_MouseDown(object sender, MouseEventArgs e)
    {
        scrolldelta = 2;
        scrolltimer.Start();
        scrolltimer_Tick(sender, EventArgs.Empty);
        GluonApp.Sounds.PlayLoop("list");
    }

    // Stop scrolling
    private void scrollbutton_MouseUp(object sender, MouseEventArgs e)
    {
        scrolltimer.Stop();
        GluonApp.Sounds.Stop("list");
        GluonApp.Sounds.Play("214");
    }

    // Press on scrollbar
    private void scrollbar_MouseDown(object sender, MouseEventArgs e)
    {
        GluonApp.Sounds.PlayLoop("list");
        scrolloffset = e.Y;
        scrollpressed = true;
    }

    // Mouse over scrollbar
    private void scrollbar_MouseMove(object sender, MouseEventArgs e)
    {
        // Dragging?
        if (scrollpressed)
        {
            if (Math.Abs(e.Y - scrolloffset) > 1)
            {
                listoffset += (e.Y - scrolloffset) / 2;
                ClampOffset();
                UpdateFileItems();
                scrolloffset = e.Y;
            }
        }
    }

    // Release scrollbar
    private void scrollbar_MouseUp(object sender, MouseEventArgs e)
    {
        if (scrollpressed)
        {
            GluonApp.Sounds.Stop("list");
            GluonApp.Sounds.Play("214");
            scrollpressed = false;
        }
    }

    // This makes the list scroll
    private void scrolltimer_Tick(object sender, EventArgs e)
    {
        listoffset += scrolldelta;
        ClampOffset();
        UpdateFileItems();
    }
}
