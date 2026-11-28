#nullable disable
using System.Windows.Controls;
using System.Windows.Threading;
using LcarsHome.Gluon;

namespace LcarsHome.Panels;

// Ported from Multimedia/LibrarySearchDisplayPanel.cs.
public partial class LibrarySearchDisplayPanel
{
    private DisplayButton[] dirbuttons;

    // Constructor
    public LibrarySearchDisplayPanel()
    {
        InitializeGluon();

        // Make directory buttons array
        dirbuttons = new DisplayButton[] { dirbutton0, dirbutton1, dirbutton2, dirbutton3, dirbutton4, dirbutton5, dirbutton6, dirbutton7 };

        // The original coloured the search box like a button
        searchtext.ColorBackground = ColorIndex.ControlNormal;
        searchtext.ColorText = ColorIndex.ControlNormalText;
    }

    private void PlayFailSound()
    {
        GluonApp.Sounds.Play("error");
    }

    private void UpdateSearchButton()
    {
        bool searchinfocomplete = true;

        if (searchtext.Text.Length < 2)
            searchinfocomplete = false;

        bool dirbuttonschosen = false;
        for (int i = 0; i < dirbuttons.Length; i++)
        {
            if (dirbuttons[i].IsInfoFlashing)
                dirbuttonschosen = true;
        }
        if (!dirbuttonschosen)
            searchinfocomplete = false;

        if (searchinfocomplete)
            acceptbutton.ColorNormal = ColorIndex.ControlColorAffirmative;
        else
            acceptbutton.ColorNormal = ColorIndex.ControlColorNegative;

        acceptbutton.SetupColors(GluonApp.Colors);
    }

    // When panel is about to be shown
    public override void OnShow()
    {
        searchingframe.Visible = false;
        inputframe.Visible = true;

        // Setup directory buttons
        DirectoryList dirs = new DirectoryList(GluonApp.LibraryRoot, null, false);
        for (int i = 0; i < dirbuttons.Length; i++)
        {
            if (i < dirs.DirectoryCount)
            {
                dirbuttons[i].Visible = true;
                dirbuttons[i].Text = dirs[i].filetitle;
                dirbuttons[i].Tag = dirs[i].filepathname;
                dirbuttons[i].StopInfoFlash();
            }
            else
            {
                dirbuttons[i].Visible = false;
            }
        }

        searchtext.Text = "";
        searchtext.SetupColors(GluonApp.Colors);

        UpdateSearchButton();

        base.OnShow();
    }

    // When done showing
    protected override void OnShowFinished()
    {
        base.OnShowFinished();
        searchtext.Focus();
    }

    // Perform the search
    private async void acceptbutton_Click(object sender, EventArgs e)
    {
        if (acceptbutton.ColorNormal == ColorIndex.ControlColorAffirmative)
        {
            inputframe.Visible = false;
            searchingframe.Visible = true;
            await Dispatcher.Yield(DispatcherPriority.Background);

            // Make list of directories to search in
            List<string> searchdirs = new List<string>(dirbuttons.Length);
            for (int i = 0; i < dirbuttons.Length; i++)
            {
                if (dirbuttons[i].IsInfoFlashing)
                    searchdirs.Add(dirbuttons[i].Tag.ToString());
            }

            // Show search results in library browser
            GluonApp.MainWindow.LibraryBrowser.ShowSearchResults(searchtext.Text, searchdirs);
            GluonApp.MainWindow.ShowTaggedPanel("librarybrowser");
        }
        else
        {
            PlayFailSound();
            searchtext.Focus();
        }
    }

    // Back to overview
    private void overviewbutton_Click(object sender, EventArgs e)
    {
        GluonApp.MainWindow.ShowTaggedPanel("overview");
    }

    // Back to library
    private void backbutton_Click(object sender, EventArgs e)
    {
        GluonApp.MainWindow.ShowTaggedPanel("librarybrowser");
    }

    // Directory button clicked
    private void dirbutton_Click(object sender, EventArgs e)
    {
        DisplayButton thisbutton = (DisplayButton)sender;

        if (thisbutton.IsInfoFlashing)
            thisbutton.StopInfoFlash();
        else
            thisbutton.StartInfoFlash();

        UpdateSearchButton();
    }

    // Text typed in search text box
    private void searchtext_TextChanged(object sender, TextChangedEventArgs e)
    {
        UpdateSearchButton();
    }
}
