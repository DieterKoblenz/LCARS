#nullable disable
using System.Windows;
using LcarsHome.Gluon;
using MouseEventArgs = LcarsHome.Gluon.GMouseEventArgs;

namespace LcarsHome.Panels;

// Ported from Groceries/AddGroceriesDisplayPanel.cs
public partial class AddGroceriesDisplayPanel
{
    private int selectedlist;

    public int SelectedList { get { return selectedlist; } set { selectedlist = value; } }

    // Constructor
    public AddGroceriesDisplayPanel()
    {
        InitializeGluon();
    }

    // Setup colors
    public override void SetupColors(ColorPalette c)
    {
        base.SetupColors(c);

        itemname.Background = GluonApp.Colors.Brush(ColorIndex.ControlNormal);
        itemname.Foreground = GluonApp.Colors.Brush(ColorIndex.ControlNormalText);
        itemcount.Background = GluonApp.Colors.Brush(ColorIndex.ControlNormal);
        itemcount.Foreground = GluonApp.Colors.Brush(ColorIndex.ControlNormalText);
    }

    private void PlayFailSound()
    {
        GluonApp.Sounds.Play("error");
    }

    // When shown
    public override void OnShow()
    {
        itemname.Text = "";
        itemcount.Text = "1";

        int listnumber = selectedlist + 1;
        listlabel.Text = listnumber.ToString();

        base.OnShow();
    }

    // When done showing
    protected override void OnShowFinished()
    {
        itemname.Focus();
    }

    private void TextBox_Enter(object sender, RoutedEventArgs e)
    {
        ((DisplayTextBox)sender).SelectAll();
    }

    private void TextBox_MouseUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        ((DisplayTextBox)sender).SelectAll();
    }

    private void itemnamebar_Click(object sender, EventArgs e)
    {
        itemname.Focus();
    }

    private void itemcountbar_Click(object sender, EventArgs e)
    {
        itemcount.Focus();
    }

    // Accept pressed
    private void acceptbutton_Click(object sender, EventArgs e)
    {
        GroceriesItem newitem = new GroceriesItem();

        if(itemname.Text.Length == 0)
        {
            PlayFailSound();
            itemname.Focus();
            return;
        }

        newitem.name = itemname.Text;
        newitem.list = selectedlist;

        if(long.TryParse(itemcount.Text, out newitem.count))
        {
            GluonApp.Groceries.AddOrUpdateItem(newitem, true);
            GluonApp.MainWindow.GroceriesPanel.SelectedList = selectedlist;
            GluonApp.MainWindow.ShowTaggedPanel("groceries");
        }
        else
        {
            PlayFailSound();
            itemcount.Focus();
        }
    }

    // Back pressed
    private void backbutton_Click(object sender, EventArgs e)
    {
        GluonApp.MainWindow.GroceriesPanel.SelectedList = selectedlist;
        GluonApp.MainWindow.ShowTaggedPanel("groceries");
    }

    // Overview pressed
    private void overviewbutton_Click(object sender, EventArgs e)
    {
        GluonApp.MainWindow.ShowTaggedPanel("overview");
    }
}
