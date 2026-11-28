#nullable disable
using System.IO;
using System.Windows.Controls;
using LcarsHome.Gluon;
using MouseEventArgs = LcarsHome.Gluon.GMouseEventArgs;

namespace LcarsHome.Panels;

// Ported from Multimedia/PlaylistsDisplayPanel.cs.
public partial class PlaylistsDisplayPanel
{
    private enum PlaylistOperation
    {
        None = 0,
        SaveAs = 1,
        Rename = 2
    }

    private PlaylistOperation operation;
    private DisplayButton[] listitems;
    private int listoffset;
    private int selecteditem = -1;
    private int scrolldelta;
    private string renamefile;
    private List<string> files = new List<string>();
    private List<string> saveplaylist;

    // Constructor
    public PlaylistsDisplayPanel()
    {
        InitializeGluon();

        // Make playlist array
        listitems = new DisplayButton[]
        {
            listitem1, listitem2, listitem3, listitem4, listitem5, listitem6, listitem7,
            listitem8, listitem9, listitem10, listitem11, listitem12, listitem13, listitem14,
        };

        // The original coloured the name box like a button
        inputname.ColorBackground = ColorIndex.ControlNormal;
        inputname.ColorText = ColorIndex.ControlNormalText;
    }

    private static List<string> FindPlaylists()
    {
        try
        {
            var list = new List<string>(Directory.GetFiles(GluonApp.PlaylistsPath, "*.m3u"));
            list.Sort(StringComparer.CurrentCultureIgnoreCase);
            return list;
        }
        catch (Exception)
        {
            return new List<string>();
        }
    }

    // This initiates a Rename operation
    public void SetupNormal()
    {
        operation = PlaylistOperation.None;
        inputlabel.Visible = false;
        inputbar.Visible = false;
        playlistlabel.Visible = false;
        namelabel.Visible = false;
    }

    // This initiates a Save As operation
    public void SetupSaveAs(List<string> playlist)
    {
        operation = PlaylistOperation.SaveAs;
        saveplaylist = new List<string>(playlist);
        inputlabel.Text = "Save current playlist as:";
        inputlabel.Visible = true;
        inputname.Text = "";
        inputbar.Visible = true;
        playlistlabel.Visible = false;
        namelabel.Visible = false;
        selecteditem = -1;
    }

    // This initiates a Rename operation
    private void SetupRename()
    {
        operation = PlaylistOperation.Rename;
        inputlabel.Text = "Rename playlist as:";
        inputlabel.Visible = true;
        inputname.Text = "";
        inputbar.Visible = true;
        playlistlabel.Visible = true;
        renamefile = files[selecteditem];
        namelabel.Text = Path.GetFileNameWithoutExtension(renamefile);
        namelabel.Visible = true;
        selecteditem = -1;
    }

    // This updates the list of playlist files
    private void UpdateFilesList()
    {
        for (int i = 0; i < listitems.Length; i++)
        {
            int realindex = listoffset + i;
            if (realindex < files.Count)
            {
                listitems[i].Visible = true;
                listitems[i].Text = Path.GetFileNameWithoutExtension(files[realindex]);

                if (realindex == selecteditem)
                    listitems[i].StartInfoFlash();
                else
                    listitems[i].StopInfoFlash();
            }
            else
            {
                listitems[i].Visible = false;
                listitems[i].StopInfoFlash();
            }
        }
    }

    // This updates the buttons
    public void UpdateButtons()
    {
        openbutton.StopWarningFlash();
        okbutton.StopWarningFlash();

        okbutton.Enabled = (operation != PlaylistOperation.None);
        cancelbutton.Enabled = (operation != PlaylistOperation.None);
        openbutton.Enabled = (selecteditem > -1);
        renamebutton.Enabled = (selecteditem > -1);
        deletebutton.Enabled = (selecteditem > -1);

        okbutton.SetupColors(GluonApp.Colors);
        cancelbutton.SetupColors(GluonApp.Colors);
        openbutton.SetupColors(GluonApp.Colors);
        renamebutton.SetupColors(GluonApp.Colors);
        deletebutton.SetupColors(GluonApp.Colors);

        inputname_TextChanged(null, null);
    }

    // When shown
    public override void OnShow()
    {
        // Find files
        files = FindPlaylists();
        selecteditem = -1;
        listoffset = 0;
        inputname.SetupColors(GluonApp.Colors);
        UpdateFilesList();
        UpdateButtons();

        base.OnShow();
    }

    // When completely shown
    protected override void OnShowFinished()
    {
        base.OnShowFinished();

        if (inputbar.Visible)
            inputname.Focus();
    }

    // When closed
    public override void OnHide()
    {
        base.OnHide();

        SetupNormal();
    }

    // Scroll list
    private void scrolltimer_Tick(object sender, EventArgs e)
    {
        listoffset += scrolldelta;

        if (listoffset > (files.Count - listitems.Length))
        {
            listoffset = files.Count - listitems.Length;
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

        UpdateFilesList();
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

    // Item clicked
    private void listitem_Click(object sender, EventArgs e)
    {
        // Find out which item is clicked
        int clickedindex = Array.IndexOf(listitems, sender);
        if (clickedindex < 0)
            return;

        if (operation != PlaylistOperation.None)
        {
            selecteditem = -1;
            inputname.Text = listitems[clickedindex].Text;
        }
        else
        {
            // Toggle select
            if (selecteditem == (listoffset + clickedindex))
                selecteditem = -1;
            else
                selecteditem = listoffset + clickedindex;

            UpdateFilesList();
        }

        UpdateButtons();
    }

    // Back to overview
    private void overviewbutton_Click(object sender, EventArgs e)
    {
        GluonApp.MainWindow.ShowTaggedPanel("overview");
    }

    // To Media Player
    private void playerbutton_Click(object sender, EventArgs e)
    {
        GluonApp.MainWindow.ShowTaggedPanel("mediaplayer");
    }

    private static bool ValidName(string name) =>
        !string.IsNullOrEmpty(name) && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;

    // Input name for playlist
    private void inputname_TextChanged(object sender, TextChangedEventArgs e)
    {
        // Validate input
        if (!ValidName(inputname.Text))
            return;

        // Make new filename
        string newfilepathname = Path.Combine(GluonApp.PlaylistsPath, inputname.Text + ".m3u");

        // If the file exists, color the button red
        if (File.Exists(newfilepathname))
            okbutton.ColorNormal = ColorIndex.ControlColorNegative;
        else
            okbutton.ColorNormal = ColorIndex.ControlColorAffirmative;

        okbutton.SetupColors(GluonApp.Colors);
    }

    // Perform operation
    private void okbutton_Click(object sender, EventArgs e)
    {
        if (!okbutton.Enabled) return;

        // Validate input
        if (!ValidName(inputname.Text))
        {
            GluonApp.Sounds.Play("error");
            okbutton.StartWarningFlash();
            return;
        }

        // Make new filename
        string newfilepathname = Path.Combine(GluonApp.PlaylistsPath, inputname.Text + ".m3u");

        try
        {
            if (operation == PlaylistOperation.SaveAs)
            {
                if (File.Exists(newfilepathname))
                {
                    if (GluonApp.AccessEnabled)
                    {
                        File.Delete(newfilepathname);
                    }
                    else
                    {
                        GluonApp.Sounds.Play("error");
                        return;
                    }
                }

                // Make paths relative to the playlist folder, so the library can move (the original wrote ..\ paths too)
                string[] lines = new string[saveplaylist.Count];
                string libroot = Path.GetFullPath(GluonApp.LibraryRoot);
                for (int i = 0; i < saveplaylist.Count; i++)
                {
                    if (saveplaylist[i].StartsWith(libroot, StringComparison.InvariantCultureIgnoreCase))
                        lines[i] = Path.GetRelativePath(GluonApp.PlaylistsPath, saveplaylist[i]);
                    else
                        lines[i] = saveplaylist[i];     // Can't make path relative, because it doesnt begin with library root
                }

                File.WriteAllLines(newfilepathname, lines);
            }
            else if (operation == PlaylistOperation.Rename)
            {
                if (File.Exists(newfilepathname))
                {
                    if (GluonApp.AccessEnabled)
                    {
                        File.Delete(newfilepathname);
                    }
                    else
                    {
                        GluonApp.Sounds.Play("error");
                        return;
                    }
                }

                // Rename a file
                File.Move(renamefile, newfilepathname);
            }
        }
        catch (Exception)
        {
            GluonApp.Sounds.Play("error");
            okbutton.StartWarningFlash();
            return;
        }

        // Refresh playlists
        files = FindPlaylists();
        selecteditem = -1;
        SetupNormal();
        UpdateFilesList();
        UpdateButtons();
    }

    // Start rename operation
    private void renamebutton_Click(object sender, EventArgs e)
    {
        if (!renamebutton.Enabled) return;

        SetupRename();
        selecteditem = -1;
        UpdateFilesList();
        UpdateButtons();
        inputname.Focus();
    }

    // Cancel operation
    private void cancelbutton_Click(object sender, EventArgs e)
    {
        if (!cancelbutton.Enabled) return;

        SetupNormal();
        UpdateButtons();
    }

    // Delete playlist
    private void deletebutton_Click(object sender, EventArgs e)
    {
        if (!deletebutton.Enabled) return;

        if (GluonApp.AccessEnabled)
        {
            try
            {
                File.Delete(files[selecteditem]);
                selecteditem = -1;
                GluonApp.Sounds.Play("208");
            }
            catch (Exception)
            {
                GluonApp.Sounds.Play("error");
            }
        }
        else
        {
            GluonApp.Sounds.Play("error");
        }

        // Refresh playlists
        files = FindPlaylists();
        SetupNormal();
        UpdateFilesList();
        UpdateButtons();
    }

    // Open selected playlist
    private void openbutton_Click(object sender, EventArgs e)
    {
        if (!openbutton.Enabled) return;

        GluonApp.MainWindow.MediaPlayerPanel.OpenPlaylist(files[selecteditem], false);
        GluonApp.MainWindow.ShowTaggedPanel("mediaplayer");
    }
}
