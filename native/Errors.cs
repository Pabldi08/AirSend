using System;
using System.Linq;

namespace AirSend;

public sealed partial class MainWindow
{
    /// <summary>An error whose message is already written for the user in their language.</summary>
    private sealed class UserException(string message) : Exception(message);

    private void ShowError(Exception error)
    {
        if (error is not UserException) System.Diagnostics.Trace.TraceError(error.ToString());
        ShowProblem(error is UserException ? error.Message : DescribeError(error.Message));
    }

    /// <summary>Shows a problem in the window, and as a notification while the window is in the tray.</summary>
    private void ShowProblem(string message)
    {
        var repeated = Status.Text == message;
        Status.Text = message;
        if (!repeated && !AppWindow.IsVisible) tray.Notify("AirSend", message);
    }

    private string DescribeError(string code) =>
        AppAudioError(code) ?? AirPlayError(code) ?? SessionError(code) ?? code switch
        {
            "receiver_in_use" => L("El altavoz está en uso por otro dispositivo.", "The speaker is in use by another device."),
            "receiver_unavailable" => L("El altavoz no está disponible. Comprueba que está encendido y en la misma red.",
                "The speaker is unavailable. Check that it is on and on the same network."),
            "receiver_format_mismatch" => L("Estos altavoces no pueden sonar a la vez porque usan formatos de audio distintos.",
                "These speakers cannot play together because they use different audio formats."),
            "incomplete_stereo_pair" => L("Falta uno de los altavoces de la pareja estéreo.", "One speaker of the stereo pair is missing."),
            "group_requires_two_receivers" => L("Elige dos altavoces distintos.", "Choose two different speakers."),
            "latency_mismatch" or "stop_before_group_change" or "stop_before_source_change" or "stop_before_buffer_change" =>
                L("Detén la reproducción y vuelve a intentarlo.", "Stop playback and try again."),
            "volume_timeout" => L("El altavoz no respondió al cambio de volumen.", "The speaker did not respond to the volume change."),
            _ when HasPrefix(code, "pairing") => L(
                "No se pudo conectar con el altavoz. Comprueba que está encendido y en la misma red. En un HomePod, revisa en la app Casa quién puede reproducir audio.",
                "Could not connect to the speaker. Check that it is on and on the same network. For a HomePod, check in the Home app who can play audio."),
            _ when HasPrefix(code, "not_airplay") => L("Ningún altavoz AirPlay responde en esa dirección.", "No AirPlay speaker responds at that address."),
            _ when HasPrefix(code, "invalid_address") => L("Esa dirección no es válida.", "That address is not valid."),
            _ when HasPrefix(code, "capture") => L("No se pudo capturar el audio de Windows. Prueba con otra fuente en Audio.",
                "Could not capture Windows audio. Try another source in Audio."),
            _ => L("No se pudo completar la operación. Vuelve a intentarlo.", "Could not complete the operation. Try again.")
                + (IsCode(code) ? $" ({code})" : "")
        };

    private string? SessionError(string? code) => code switch
    {
        "capture_interrupted" => L("Se interrumpió la captura de audio.", "Audio capture was interrupted."),
        "feedback_failed" => L("El altavoz dejó de responder.", "The speaker stopped responding."),
        "transport_failed" => L("Falló el envío de audio.", "Audio delivery failed."),
        _ => null
    };

    private static bool HasPrefix(string code, string prefix) => code.StartsWith(prefix + ": ", StringComparison.Ordinal);

    private static bool IsCode(string code) =>
        code.Length is > 0 and <= 60 && code.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');
}
