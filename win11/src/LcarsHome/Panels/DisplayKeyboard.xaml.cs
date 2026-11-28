#nullable disable
using System.Windows;
using LcarsHome.Gluon;
using MouseEventArgs = LcarsHome.Gluon.GMouseEventArgs;

namespace LcarsHome.Panels;

// Ported from Controls/DisplayKeyboard.cs
public partial class DisplayKeyboard
{
    private ColorIndex backcolor;

    private bool shift;

    public ColorIndex ColorBackground { get { return backcolor; } set { backcolor = value; } }

    // Constructor
    public DisplayKeyboard()
    {
        InitializeGluon();
    }

    // Setup colors
    protected override void ApplyColors(ColorPalette c)
    {
        BackBrush = c.Brush(backcolor);
        ForeBrush = c.Brush(ColorIndex.WindowText);
    }

    // This changes symbol and numeric buttons according to the shift state
    private void UpdateButtons()
    {
        if(shift)
        {
            num0.Text = ")"; num0.Tag = "{)}";
            num1.Text = "!"; num1.Tag = "!";
            num2.Text = "@"; num2.Tag = "@";
            num3.Text = "#"; num3.Tag = "#";
            num4.Text = "$"; num4.Tag = "$";
            num5.Text = "%"; num5.Tag = "{%}";
            num6.Text = "^"; num6.Tag = "{^}";
            num7.Text = "&"; num7.Tag = "&";
            num8.Text = "*"; num8.Tag = "*";
            num9.Text = "("; num9.Tag = "{(}";
            sym0.Text = ";"; sym0.Tag = ":";
            sym1.Text = "?"; sym1.Tag = "?";
            sym2.Text = "="; sym2.Tag = "=";
            sym3.Text = "_"; sym3.Tag = "_";
            sym4.Text = ","; sym4.Tag = ",";
        }
        else
        {
            num0.Text = "0"; num0.Tag = "0";
            num1.Text = "1"; num1.Tag = "1";
            num2.Text = "2"; num2.Tag = "2";
            num3.Text = "3"; num3.Tag = "3";
            num4.Text = "4"; num4.Tag = "4";
            num5.Text = "5"; num5.Tag = "5";
            num6.Text = "6"; num6.Tag = "6";
            num7.Text = "7"; num7.Tag = "7";
            num8.Text = "8"; num8.Tag = "8";
            num9.Text = "9"; num9.Tag = "9";
            sym0.Text = ":"; sym0.Tag = ":";
            sym1.Text = "/"; sym1.Tag = "/";
            sym2.Text = "+"; sym2.Tag = "{+}";
            sym3.Text = "-"; sym3.Tag = "-";
            sym4.Text = "."; sym4.Tag = ".";
        }
    }

    // This turns Shift off if it is on
    private void TurnShiftOff()
    {
        if(shift)
        {
            shift = false;
            buttonshiftleft.StopInfoFlash();
            UpdateButtons();
        }
    }

    // For basic keys we have a generalized event handler
    private void TaggedButtonPressUpperLower(object sender, MouseEventArgs e)
    {
        string tag = (string)(((FrameworkElement)sender).Tag);
        if(shift) tag = tag.ToUpperInvariant();
        if(!shift) tag = tag.ToLowerInvariant();
        SendKeys.Send(tag);
        TurnShiftOff();
    }

    // For basic keys we have a generalized event handler
    private void TaggedButtonPress(object sender, MouseEventArgs e)
    {
        string tag = (string)(((FrameworkElement)sender).Tag);
        SendKeys.Send(tag);
        TurnShiftOff();
    }

    // Click handler for both shift keys
    private void buttonshift_Click(object sender, EventArgs e)
    {
        if(!shift)
        {
            buttonshiftleft.StartInfoFlash();
            shift = true;
        }
        else
        {
            buttonshiftleft.StopInfoFlash();
            shift = false;
        }

        UpdateButtons();
    }
}
