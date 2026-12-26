using System;
using Microsoft.UI.Xaml;

namespace AirSend;

public sealed partial class MainWindow
{
    private const int SearchMilliseconds = 6000;
    private long searchStarted = Environment.TickCount64;

    private void LocalizeEmptySpeakers()
    {
        SearchingText.Text = L("Buscando altavoces en tu red…", "Looking for speakers on your network…");
        NoSpeakersTitle.Text = L("No se han encontrado altavoces AirPlay", "No AirPlay speakers found");
        NoSpeakersHelp.Text = L(
            "AirSend necesita un HomePod u otro altavoz compatible con AirPlay.\n"
            + "• Comprueba que está encendido y conectado a la misma red que este PC.\n"
            + "• Si usas una VPN o un cortafuegos de terceros, permite AirSend en la red local.\n"
            + "• Si conoces la dirección IP del altavoz, añádelo manualmente más abajo.",
            "AirSend needs a HomePod or another AirPlay-compatible speaker.\n"
            + "• Check that it is on and connected to the same network as this PC.\n"
            + "• If you use a VPN or a third-party firewall, allow AirSend on the local network.\n"
            + "• If you know the speaker's IP address, add it manually below.");
    }

    private void UpdateEmptySpeakers()
    {
        var searching = Environment.TickCount64 - searchStarted < SearchMilliseconds;
        EmptySpeakers.Visibility = receivers.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        SearchingPanel.Visibility = searching ? Visibility.Visible : Visibility.Collapsed;
        SearchingRing.IsActive = searching && receivers.Length == 0;
        NoSpeakersPanel.Visibility = searching ? Visibility.Collapsed : Visibility.Visible;
    }
}
