using System.IO;
using InTheHand.Net;
using InTheHand.Net.Bluetooth;
using InTheHand.Net.Sockets;
using LcarsHome.Core.Bluetooth;

namespace LcarsHome.Gluon;

/// <summary>A Bluetooth device that can receive files.</summary>
public sealed record BluetoothDevice(string Name, BluetoothAddress Address);

/// <summary>A file to send (the original ObexTransferObject).</summary>
public sealed class TransferObject
{
    public required string Filename { get; init; }
    public required string MimeType { get; init; }
    public required byte[] Data { get; init; }
}

/// <summary>
/// The original ObexManager: looks for Bluetooth devices nearby while the transfer screen is open and
/// sends files with OBEX Object Push, one at a time in the background.
/// </summary>
public sealed class BluetoothManager
{
    private BluetoothDevice[] devices = [];
    private bool discovering;
    private Task sending = Task.CompletedTask;

    /// <summary>True when the computer has a Bluetooth radio that is switched on.</summary>
    public bool Available
    {
        get
        {
            try
            {
                return BluetoothRadio.Default is { Mode: not RadioMode.PowerOff };
            }
            catch (Exception)
            {
                return false;
            }
        }
    }

    /// <summary>The devices found so far; starts a new search in the background when none runs.</summary>
    public IReadOnlyList<BluetoothDevice> GetDevices()
    {
        if (!discovering)
        {
            discovering = true;
            _ = Task.Run(() =>
            {
                try
                {
                    using var cli = new BluetoothClient();
                    var found = new Dictionary<BluetoothAddress, BluetoothDevice>();
                    foreach (var d in cli.PairedDevices)
                        found[d.DeviceAddress] = new BluetoothDevice(Name(d), d.DeviceAddress);
                    foreach (var d in cli.DiscoverDevices(12))
                        found[d.DeviceAddress] = new BluetoothDevice(Name(d), d.DeviceAddress);
                    devices = found.Values.OrderBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
                }
                catch (Exception e)
                {
                    GluonApp.WriteLogLine("Bluetooth: " + e.Message);
                }
                finally
                {
                    discovering = false;
                }
            });
        }
        return devices;
    }

    private static string Name(BluetoothDeviceInfo d) =>
        string.IsNullOrWhiteSpace(d.DeviceName) ? d.DeviceAddress.ToString("C") : d.DeviceName;

    /// <summary>Sends files to a device in the background; plays a sound when done or failed.</summary>
    public void Send(BluetoothDevice target, IEnumerable<TransferObject> objects)
    {
        var list = objects.ToList();
        sending = sending.ContinueWith(async _ =>
        {
            foreach (var obj in list)
            {
                bool ok;
                try
                {
                    using var cli = new BluetoothClient();
                    cli.Connect(target.Address, BluetoothService.ObexObjectPush);
                    using var stream = cli.GetStream();
                    using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(5));
                    await ObexPush.SendAsync(stream, obj.Filename, obj.MimeType, obj.Data, cts.Token);
                    ok = true;
                    GluonApp.WriteLogLine($"Bluetooth: sent {obj.Filename} to {target.Name}.");
                }
                catch (Exception e)
                {
                    ok = false;
                    GluonApp.WriteLogLine($"Bluetooth: could not send {obj.Filename} to {target.Name}: {e.Message}");
                }
                System.Windows.Application.Current?.Dispatcher.BeginInvoke(() => GluonApp.Sounds.Play(ok ? "208" : "error"));
            }
        }, TaskScheduler.Default).Unwrap();
    }

    /// <summary>The file's MIME type from the Windows registry, as the original did.</summary>
    public static string MimeType(string filename)
    {
        try
        {
            using var key = Microsoft.Win32.Registry.ClassesRoot.OpenSubKey(Path.GetExtension(filename).ToLowerInvariant());
            if (key?.GetValue("Content Type") is string s)
                return s;
        }
        catch (Exception)
        {
        }
        return "application/octet-stream";
    }
}
