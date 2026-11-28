#nullable disable
using System.Windows;
using LcarsHome.Gluon;
using MouseEventArgs = LcarsHome.Gluon.GMouseEventArgs;

namespace LcarsHome.Panels;

// Ported from Main/ErrorDisplayPanel.cs
public partial class ErrorDisplayPanel
{
    private bool flashstate;
    private int enablestate;

    // Constructor
    public ErrorDisplayPanel()
    {
        InitializeGluon();
    }

    // This updates colors of some controls
    private void UpdateColors()
    {
        progress1.SetupColors(GluonApp.Colors);
        progress2.SetupColors(GluonApp.Colors);
        progress3.SetupColors(GluonApp.Colors);
        progress4.SetupColors(GluonApp.Colors);
        progress5.SetupColors(GluonApp.Colors);
        systemlabel.SetupColors(GluonApp.Colors);
        failurelabel.SetupColors(GluonApp.Colors);
    }

    // When shown
    public override void OnShow()
    {
        if(GluonApp.ErrorMessage != descriptionlabel.Text)
        {
            descriptionlabel.Text = GluonApp.ErrorMessage ?? "";
            systemlabel.Visible = true;
            failurelabel.Visible = true;
            systemlabel.ColorText = ColorIndex.ControlColorNegative;
            failurelabel.ColorText = ColorIndex.ControlColorNegative;
            progress1.ColorBackground = ColorIndex.ControlColorNegative;
            progress2.ColorBackground = ColorIndex.ControlColorNegative;
            progress3.ColorBackground = ColorIndex.ControlColorNegative;
            progress4.ColorBackground = ColorIndex.ControlColorNegative;
            progress5.ColorBackground = ColorIndex.ControlColorNegative;
            UpdateColors();

            base.OnShow();

            GluonApp.Sounds.Play("accessdenied");
            GluonApp.AccessEnabled = false;
            flashstate = false;
            texttimer.Start();
            enablestate = 0;
            enabletimer.Start();

            GluonApp.MainWindow.DisableScreensaver();
        }
    }

    // When leaving
    public override void OnHide()
    {
        base.OnHide();
        texttimer.Stop();
        enabletimer.Stop();
    }

    // This flashes the text
    private void texttimer_Tick(object sender, EventArgs e)
    {
        if(flashstate)
        {
            systemlabel.ColorText = ColorIndex.ControlColorNegative;
            failurelabel.ColorText = ColorIndex.ControlColorNegative;
            flashstate = false;
        }
        else
        {
            systemlabel.ColorText = ColorIndex.WindowText;
            failurelabel.ColorText = ColorIndex.WindowText;
            flashstate = true;
        }

        systemlabel.SetupColors(GluonApp.Colors);
        failurelabel.SetupColors(GluonApp.Colors);
    }

    // Restart software
    private void quickrestartbutton_Click(object sender, EventArgs e)
    {
        // The original ran restart_software.bat; this starts the program again.
        var exe = Environment.ProcessPath;
        if (exe != null)
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = false });
        Application.Current.Shutdown();
    }

    // Restart computer
    private void fullrestartbutton_Click(object sender, EventArgs e)
    {
        // The original ran restart_computer.bat.
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("shutdown", "/r /t 0") { CreateNoWindow = true, UseShellExecute = false });
        Application.Current.Shutdown();
    }

    // Fancy enable sequence
    private void enabletimer_Tick(object sender, EventArgs e)
    {
        switch(enablestate)
        {
            case 0:
                progress1.ColorBackground = ColorIndex.ControlColorNegative;
                progress2.ColorBackground = ColorIndex.ControlColorNegative;
                progress3.ColorBackground = ColorIndex.ControlColorNegative;
                progress4.ColorBackground = ColorIndex.WindowText;
                progress5.ColorBackground = ColorIndex.ControlColorNegative;
                break;

            case 1:
                progress1.ColorBackground = ColorIndex.ControlColorNegative;
                progress2.ColorBackground = ColorIndex.ControlColorNegative;
                progress3.ColorBackground = ColorIndex.WindowText;
                progress4.ColorBackground = ColorIndex.WindowText;
                progress5.ColorBackground = ColorIndex.ControlColorNegative;
                break;

            case 2:
                progress1.ColorBackground = ColorIndex.ControlColorNegative;
                progress2.ColorBackground = ColorIndex.ControlColorNegative;
                progress3.ColorBackground = ColorIndex.WindowText;
                progress4.ColorBackground = ColorIndex.WindowText;
                progress5.ColorBackground = ColorIndex.ControlColorNegative;
                break;

            case 3:
                systemlabel.Visible = true;
                progress1.ColorBackground = ColorIndex.ControlColorNegative;
                progress2.ColorBackground = ColorIndex.ControlColorNegative;
                progress3.ColorBackground = ColorIndex.WindowText;
                progress4.ColorBackground = ColorIndex.WindowText;
                progress5.ColorBackground = ColorIndex.ControlColorNegative;
                break;

            case 4:
                progress1.ColorBackground = ColorIndex.ControlColorNegative;
                progress2.ColorBackground = ColorIndex.ControlColorNegative;
                progress3.ColorBackground = ColorIndex.WindowText;
                progress4.ColorBackground = ColorIndex.WindowText;
                progress5.ColorBackground = ColorIndex.ControlColorNegative;
                break;

            case 5:
                failurelabel.Visible = true;
                texttimer.Start();
                progress1.ColorBackground = ColorIndex.ControlColorNegative;
                progress2.ColorBackground = ColorIndex.ControlColorNegative;
                progress3.ColorBackground = ColorIndex.WindowText;
                progress4.ColorBackground = ColorIndex.WindowText;
                progress5.ColorBackground = ColorIndex.ControlColorNegative;
                break;

            case 6:
                progress1.ColorBackground = ColorIndex.ControlColorNegative;
                progress2.ColorBackground = ColorIndex.ControlColorNegative;
                progress3.ColorBackground = ColorIndex.WindowText;
                progress4.ColorBackground = ColorIndex.WindowText;
                progress5.ColorBackground = ColorIndex.ControlColorNegative;
                break;

            case 7:
                progress1.ColorBackground = ColorIndex.ControlColorNegative;
                progress2.ColorBackground = ColorIndex.ControlColorNegative;
                progress3.ColorBackground = ColorIndex.WindowText;
                progress4.ColorBackground = ColorIndex.WindowText;
                progress5.ColorBackground = ColorIndex.ControlColorNegative;
                break;

            case 8:
                progress1.ColorBackground = ColorIndex.ControlColorNegative;
                progress2.ColorBackground = ColorIndex.ControlColorNegative;
                progress3.ColorBackground = ColorIndex.WindowText;
                progress4.ColorBackground = ColorIndex.WindowText;
                progress5.ColorBackground = ColorIndex.ControlColorNegative;
                break;

            case 9:
                progress1.ColorBackground = ColorIndex.ControlColorNegative;
                progress2.ColorBackground = ColorIndex.WindowText;
                progress3.ColorBackground = ColorIndex.ControlColorNegative;
                progress4.ColorBackground = ColorIndex.ControlColorNegative;
                progress5.ColorBackground = ColorIndex.ControlColorNegative;
                break;

            case 10:
                progress1.ColorBackground = ColorIndex.ControlColorNegative;
                progress2.ColorBackground = ColorIndex.ControlColorNegative;
                progress3.ColorBackground = ColorIndex.ControlColorNegative;
                progress4.ColorBackground = ColorIndex.ControlColorNegative;
                progress5.ColorBackground = ColorIndex.ControlColorNegative;
                break;

            case 11:
                progress1.ColorBackground = ColorIndex.ControlColorNegative;
                progress2.ColorBackground = ColorIndex.WindowText;
                progress3.ColorBackground = ColorIndex.ControlColorNegative;
                progress4.ColorBackground = ColorIndex.ControlColorNegative;
                progress5.ColorBackground = ColorIndex.ControlColorNegative;
                break;

            case 12:
                enabletimer.Stop();
                progress1.ColorBackground = ColorIndex.ControlColorNegative;
                progress2.ColorBackground = ColorIndex.ControlColorNegative;
                progress3.ColorBackground = ColorIndex.ControlColorNegative;
                progress4.ColorBackground = ColorIndex.ControlColorNegative;
                progress5.ColorBackground = ColorIndex.ControlColorNegative;
                break;

        }

        // Update
        UpdateColors();

        // Next state
        enablestate++;
    }
}
