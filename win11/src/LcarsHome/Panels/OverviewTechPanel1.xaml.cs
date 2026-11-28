#nullable disable
using System.IO;
using System.Windows;
using LcarsHome.Gluon;
using MouseEventArgs = LcarsHome.Gluon.GMouseEventArgs;

namespace LcarsHome.Panels;

// Ported from Main/OverviewTechPanel1.cs
public partial class OverviewTechPanel1
{
    // Constructor
    public OverviewTechPanel1()
    {
        InitializeGluon();

        interfacenumberlabel.Text = (typeof(OverviewTechPanel1).Assembly.GetName().Version?.Revision ?? 0).ToString();
    }

    private void updatetimer_Tick(object sender, EventArgs e)
    {
        // The original read these through WMI from drive D: (the media library disk).
        // This uses the drive of the configured library root, or the system drive.
        ulong disk_free = 0;
        ulong disk_size = 0;
        try
        {
            var root = Path.GetPathRoot(GluonApp.Setting("libraryroot", Environment.SystemDirectory));
            var drive = new DriveInfo(string.IsNullOrEmpty(root) ? "C:\\" : root);
            disk_free = (ulong)drive.AvailableFreeSpace;
            disk_size = (ulong)drive.TotalSize;
        }
        catch (Exception)
        {
            // Drive not available
        }
        if (disk_size == 0)
            disk_size = 1;

        NativeMethods.GetMemory(out ulong mem_size, out ulong mem_free);
        if (mem_size == 0)
            mem_size = 1;

        ulong disk_used = disk_size - disk_free;
        double disk_size_gb = (double)disk_size / 1000000000.0d;
        double disk_free_gb = (double)disk_free / 1000000000.0d;
        double disk_used_gb = (double)disk_used / 1000000000.0d;
        double disk_pfree = ((double)disk_free / (double)disk_size) * 100.0d;
        double disk_pused = ((double)disk_used / (double)disk_size) * 100.0d;
        librarysizelabel.Text = disk_size_gb.ToString("0.00") + " GB";
        libraryfreelabel.Text = disk_free_gb.ToString("0.00") + " GB";
        libraryusedlabel.Text = disk_used_gb.ToString("0.00") + " GB";
        libraryfreeplabel.Text = disk_pfree.ToString("0.0") + "%";
        libraryusedplabel.Text = disk_pused.ToString("0.0") + "%";

        ulong mem_used = mem_size - mem_free;
        double mem_size_mb = (double)mem_size / 1000000.0d;
        double mem_free_mb = (double)mem_free / 1000000.0d;
        double mem_used_mb = (double)mem_used / 1000000.0d;
        double mem_pfree = ((double)mem_free / (double)mem_size) * 100.0d;
        double mem_pused = ((double)mem_used / (double)mem_size) * 100.0d;
        memorysizelabel.Text = mem_size_mb.ToString("0") + " MB";
        memoryfreelabel.Text = mem_free_mb.ToString("0") + " MB";
        memoryusedlabel.Text = mem_used_mb.ToString("0") + " MB";
        memoryfreeplabel.Text = mem_pfree.ToString("0.0") + "%";
        memoryusedplabel.Text = mem_pused.ToString("0.0") + "%";
    }
}
