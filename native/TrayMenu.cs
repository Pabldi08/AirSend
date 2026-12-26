using System;
using System.Collections.Generic;
using System.Linq;

namespace AirSend;

public sealed partial class MainWindow
{
    private static readonly int[] TrayVolumes = { 100, 75, 50, 35, 20, 10, 0 };
    private bool trayHintChecked;

    /// <summary>Discovery is only read while the window is visible, so refresh it before the menu opens.</summary>
    private async void OnTrayMenu()
    {
        if (quitting) return;
        try { if (!busy) await ReadDevices(); }
        catch (Exception error) { System.Diagnostics.Trace.TraceError(error.ToString()); }
        if (!quitting) tray.OpenMenu(BuildTrayMenu());
    }

    private TrayItem[] BuildTrayMenu()
    {
        var canStop = CanStop;
        var speakers = receivers.Select(receiver =>
        {
            var connected = IsConnected(receiver);
            return new TrayItem(receiver.Name, () => OnTraySpeaker(receiver), CanToggle(receiver), connected);
        }).ToArray();
        var volume = (int)Math.Round(Volume.Value);
        return new[]
        {
            new TrayItem(AppWindow.IsVisible ? L("Ocultar ventana", "Hide window") : L("Abrir AirSend", "Open AirSend"), ToggleWindow),
            TrayItem.Separator,
            new TrayItem(L("Altavoces", "Speakers"), Children: speakers.Length != 0 ? speakers
                : new[] { new TrayItem(L("No se han encontrado altavoces", "No speakers found"), Enabled: false) }),
            new TrayItem($"{L("Volumen", "Volume")} · {volume} %", Enabled: !busy && output is not null,
                Children: TrayVolumes.Select(value => new TrayItem($"{value} %", () => Volume.Value = value, Checked: value == volume)).ToArray()),
            new TrayItem(canStop ? L("Parar reproducción", "Stop playback") : L("Enviar audio del PC", "Send PC audio"),
                () => OnPlay(this, new()), !busy && (canStop || output is not null)),
            TrayItem.Separator,
            new TrayItem(L("Salir", "Quit"), async () => await Quit())
        };
    }

    private async void OnTraySpeaker(Receiver receiver) => await Run(() => ToggleReceiver(receiver, confirmSwitch: false));

    private void UpdateTrayTip()
    {
        var playing = active.Count switch
        {
            0 => null,
            1 => output?.Name,
            var count => L($"{count} altavoces", $"{count} speakers")
        };
        tray.SetTip(playing is null ? "AirSend" : $"AirSend · {playing}");
    }

    /// <summary>Closing the window leaves the app running, which is explained once.</summary>
    private async void ShowTrayHint()
    {
        if (trayHintChecked) return;
        trayHintChecked = true;
        try
        {
            if ((await NativeEngine.Invoke(new { command = "get_tray_hint_seen" })).GetBoolean()) return;
            tray.Notify(L("AirSend sigue abierto", "AirSend is still running"),
                L("Está en el área de notificación. Haz clic derecho en el icono para elegir un altavoz o salir.",
                    "Find it in the notification area. Right-click the icon to choose a speaker or quit."));
            await NativeEngine.Invoke(new { command = "save_tray_hint_seen" });
        }
        catch (Exception error) { System.Diagnostics.Trace.TraceError(error.ToString()); }
    }
}
