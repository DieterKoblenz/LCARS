#nullable disable
using System.Windows;
using LcarsHome.Gluon;
using MouseEventArgs = LcarsHome.Gluon.GMouseEventArgs;

namespace LcarsHome.Panels;

// Ported from Agenda/AgendaDayDisplay.cs
public partial class AgendaDayDisplay
{
    // Dynamic controls
    private List<DisplayLabel> labels;

    public event EventHandler ViewClicked;
    public event EventHandler AddClicked;

    private DateTime day;

    public DateTime Day { get { return day; } }

    // Constructor
    public AgendaDayDisplay()
    {
        InitializeGluon();
        labels = new List<DisplayLabel>();
    }

    // Setup colors
    public override void SetupColors(ColorPalette c)
    {
        BackBrush = c.Brush(ColorIndex.WindowBackground);
        base.SetupColors(c);
    }

    protected override void ApplyColors(ColorPalette c)
    {
        BackBrush = c.Brush(ColorIndex.WindowBackground);
    }

    // This sets the date that this control represents
    public void SetupDate(DateTime date)
    {
        day = date;

        // Day number and name
        daylabel.Text = date.Day.ToString();
        daynamelabel.Text = date.DayOfWeek.ToString();

        // Give today a special color
        DateTime now = DateTime.Now;
        if((date.Year == now.Year) && (date.Month == now.Month) && (date.Day == now.Day))
        {
            daybar.ColorNormal = ColorIndex.InfoLight;
            daylabel.ColorBackground = ColorIndex.InfoLight;
            daynamelabel.ColorBackground = ColorIndex.InfoLight;
            viewbutton.ColorNormal = ColorIndex.InfoDark;
            addbutton.ColorNormal = ColorIndex.InfoDark;
        }
        else
        {
            daybar.ColorNormal = ColorIndex.ControlNormal;
            daylabel.ColorBackground = ColorIndex.ControlNormal;
            daynamelabel.ColorBackground = ColorIndex.ControlNormal;
            viewbutton.ColorNormal = ColorIndex.ControlNormal;
            addbutton.ColorNormal = ColorIndex.ControlNormal;
        }

        // Update colors
        SetupColors(GluonApp.Colors);
    }

    // This sets up the control to show the given items
    public void SetupItems(List<AgendaItem> items, DateTime date)
    {
        DisplayLabel l1 = null;
        DisplayLabel l2 = null;

        CleanupControls();

        // Make labels
        int top = textlabel1.Top;
        foreach(AgendaItem i in items)
        {
            string timestr;

            // Determine how to display this item
            if((i.startdate.Year == date.Year) && (i.startdate.Month == date.Month) && (i.startdate.Day == date.Day))
            {
                if(i.recur == AgendaItemRecur.Annually)
                    timestr = "";
                else
                    timestr = i.startdate.Hour + ":" + i.startdate.Minute.ToString("00");
            }
            else if(i.recur == AgendaItemRecur.None)
                timestr = "";
            else
                continue;

            // Will this item reach the end of the control?
            if(((top + textlabel1.Height) >= this.H) && (l1 != null) && (l2 != null))
            {
                // Make the previous item display "More"
                l1.Text = "";
                l2.Text = "More...";
                l2.ColorText = ColorIndex.ControlNormal;
                l2.SetupColors(GluonApp.Colors);

                // We can't go any further
                break;
            }
            else
            {
                // Time
                l1 = new DisplayLabel();
                l1.AutoSize = timelabel1.AutoSize;
                l1.ColorBackground = timelabel1.ColorBackground;
                l1.ColorText = i.color;
                l1.FontName = timelabel1.FontName;
                l1.FontPt = timelabel1.FontPt;
                l1.FontBold = timelabel1.FontBold;
                l1.TextPadding = timelabel1.TextPadding;
                l1.MarginWF = timelabel1.MarginWF;
                l1.Left = timelabel1.Left;
                l1.Top = top;
                l1.Width = timelabel1.Width;
                l1.Height = timelabel1.Height;
                l1.Text = timestr;
                l1.TextAlign = timelabel1.TextAlign;
                l1.Visible = true;
                l1.SetupColors(GluonApp.Colors);
                Children.Add(l1);
                labels.Add(l1);
                l1.BringToFront();

                // Description
                l2 = new DisplayLabel();
                l2.AutoSize = textlabel1.AutoSize;
                l2.AutoEllipsis = textlabel1.AutoEllipsis;
                l2.Anchor = textlabel1.Anchor;
                l2.ColorBackground = textlabel1.ColorBackground;
                l2.ColorText = i.color;
                l2.FontName = textlabel1.FontName;
                l2.FontPt = textlabel1.FontPt;
                l2.FontBold = textlabel1.FontBold;
                l2.TextPadding = textlabel1.TextPadding;
                l2.MarginWF = textlabel1.MarginWF;
                l2.Left = textlabel1.Left;
                l2.Top = top;
                l2.Width = textlabel1.Width;
                l2.Height = textlabel1.Height;
                l2.Text = "\u2022  " + i.ToString();
                l2.TextAlign = textlabel1.TextAlign;
                l2.UseMnemonic = textlabel1.UseMnemonic;
                l2.Visible = true;
                l2.SetupColors(GluonApp.Colors);
                Children.Add(l2);
                labels.Add(l2);
                l2.BringToFront();

                // Position for next labels
                top += textlabel1.H + (int)textlabel1.MarginWF.Bottom + (int)textlabel1.MarginWF.Top;
            }
        }
    }

    // This cleans up the dynamic controls
    private void CleanupControls()
    {
        foreach(DisplayLabel lbl in labels)
        {
            Children.Remove(lbl);
        }

        labels.Clear();
    }

    // View clicked
    private void viewbutton_Click(object sender, EventArgs e)
    {
        if(ViewClicked != null)
            ViewClicked(this, e);
    }

    // Add clicked
    private void addbutton_Click(object sender, EventArgs e)
    {
        if(AddClicked != null)
            AddClicked(this, e);
    }
}
