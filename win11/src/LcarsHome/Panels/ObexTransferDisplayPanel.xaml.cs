#nullable disable
using LcarsHome.Gluon;

namespace LcarsHome.Panels;

// Ported from Obex/ObexTransferDisplayPanel.cs.
public partial class ObexTransferDisplayPanel
{
    public const int NUM_DEVICE_BUTTONS = 12;

    private DisplayButton[] devicebuttons;
    private DisplayButton[] transferbuttons;
    private int selecteddevice = -1;
    private List<TransferObject> transferobjs = new List<TransferObject>();

    public event VoidEventHandler BackEvent;

    public string ReturnPanel { get; set; } = "overview";

    // Constructor
    public ObexTransferDisplayPanel()
    {
        InitializeGluon();

        devicebuttons = new DisplayButton[]
        {
            devicebutton0, devicebutton1, devicebutton2, devicebutton3, devicebutton4, devicebutton5,
            devicebutton6, devicebutton7, devicebutton8, devicebutton9, devicebutton10, devicebutton11,
        };
        transferbuttons = new DisplayButton[]
        {
            transferbutton0, transferbutton1, transferbutton2, transferbutton3, transferbutton4, transferbutton5,
            transferbutton6, transferbutton7, transferbutton8, transferbutton9, transferbutton10, transferbutton11,
        };
    }

    public void TransferSingleObject(TransferObject obj)
    {
        TransferObjects(new List<TransferObject> { obj });
    }

    public void TransferObjects(List<TransferObject> objs)
    {
        transferobjs = new List<TransferObject>(objs);
    }

    private void Deselect()
    {
        if (selecteddevice > -1)
        {
            devicebuttons[selecteddevice].StopInfoFlash();
            transferbuttons[selecteddevice].Enabled = false;
            devicebuttons[selecteddevice].SetupColors(GluonApp.Colors);
            transferbuttons[selecteddevice].SetupColors(GluonApp.Colors);
            selecteddevice = -1;
        }
    }

    public override void OnShow()
    {
        transmitterstatus.StartInfoFlash();
        datastatus.StartInfoFlash();
        selecteddevice = -1;

        if (transferobjs.Count == 1)
        {
            numberlabel.Text = transferobjs.Count.ToString() + "  Object:";
            filenamelabel.Text = transferobjs[0].Filename;
        }
        else
        {
            numberlabel.Text = transferobjs.Count.ToString() + "  Objects";
            filenamelabel.Text = "";
        }

        long totalsize = 0;
        for (int i = 0; i < transferobjs.Count; i++)
            totalsize += transferobjs[i].Data.Length;
        sizelabel.Text = totalsize.ToString("n0", CultureInfo.CurrentCulture.NumberFormat) + " bytes";

        for (int i = 0; i < NUM_DEVICE_BUTTONS; i++)
        {
            devicebuttons[i].Visible = false;
            transferbuttons[i].Visible = false;
        }

        updatetimer_Tick(this, EventArgs.Empty);
        updatetimer.Start();

        base.OnShow();
    }

    public override void OnHide()
    {
        Deselect();
        updatetimer.Stop();
        transmitterstatus.StopInfoFlash();
        datastatus.StopInfoFlash();
        base.OnHide();
    }

    private void backbutton_Click(object sender, EventArgs e)
    {
        BackEvent?.Invoke();
        GluonApp.MainWindow.ShowTaggedPanel(ReturnPanel);
        BackEvent = null;
    }

    private void overviewbutton_Click(object sender, EventArgs e)
    {
        GluonApp.MainWindow.ShowTaggedPanel("overview");
        BackEvent = null;
    }

    private void devicebutton_Click(object sender, EventArgs e)
    {
        int thisindex = Array.IndexOf(devicebuttons, sender);
        if (thisindex < 0)
            return;

        if (thisindex == selecteddevice)
        {
            Deselect();
        }
        else
        {
            Deselect();
            selecteddevice = thisindex;
            devicebuttons[selecteddevice].StartInfoFlash();
            devicebuttons[selecteddevice].SetupColors(GluonApp.Colors);
            transferbuttons[selecteddevice].Enabled = true;
            transferbuttons[selecteddevice].SetupColors(GluonApp.Colors);
        }
    }

    private void transferbutton_Click(object sender, EventArgs e)
    {
        if (selecteddevice < 0 || Array.IndexOf(transferbuttons, sender) != selecteddevice)
            return;
        BluetoothDevice dev = (BluetoothDevice)devicebuttons[selecteddevice].Tag;
        GluonApp.Bluetooth.Send(dev, transferobjs);
        Deselect();
    }

    private void updatetimer_Tick(object sender, EventArgs e)
    {
        if (selecteddevice == -1)
        {
            var devices = GluonApp.Bluetooth.GetDevices();
            for (int i = 0; i < NUM_DEVICE_BUTTONS; i++)
            {
                if (i < devices.Count)
                {
                    BluetoothDevice d = devices[i];
                    if (devicebuttons[i].Visible && Equals(devicebuttons[i].Tag, d))
                        continue;
                    devicebuttons[i].Text = d.Name;
                    devicebuttons[i].Tag = d;
                    devicebuttons[i].SetupColors(GluonApp.Colors);
                    devicebuttons[i].Visible = true;
                    transferbuttons[i].Enabled = false;
                    transferbuttons[i].SetupColors(GluonApp.Colors);
                    transferbuttons[i].Visible = true;
                }
                else
                {
                    devicebuttons[i].Visible = false;
                    transferbuttons[i].Visible = false;
                }
            }
        }
    }
}
